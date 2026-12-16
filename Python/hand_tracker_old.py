"""
Tracking de manos para la batería virtual.

Captura la webcam, detecta manos con MediaPipe y manda el punto de impacto
a Unity por UDP (127.0.0.1).

Formato de cada paquete (texto): handId,x,y,timestamp
  handId    : 0 = mano izquierda, 1 = mano derecha (del usuario)
  x, y      : normalizados 0..1, con Y hacia abajo (0 = arriba de la imagen)
  timestamp : segundos, reloj monotónico (perf_counter) tomado al capturar el frame

La imagen se espeja (vista "selfie"), así lo que ves en pantalla es como un espejo
y las etiquetas Left/Right de MediaPipe coinciden con tus manos reales.
"""
import argparse
import math
import socket
import sys
import time

import cv2
import mediapipe as mp

# Base de los nudillos: índice (5), medio (9) y anular (13).
# El promedio representa el centro de masa de la mano al golpear.
IMPACT_LANDMARKS = (5, 9, 13)


def parse_args():
    p = argparse.ArgumentParser(description="Tracking de manos -> UDP para Unity")
    p.add_argument("--camera", type=int, default=0, help="índice de la cámara (0, 1, 2...)")
    p.add_argument("--port", type=int, default=5005, help="puerto UDP de Unity")
    p.add_argument("--width", type=int, default=640)
    p.add_argument("--height", type=int, default=480)
    p.add_argument("--fps", type=int, default=60, help="fps pedidos a la cámara")
    p.add_argument("--no-preview", action="store_true", help="no mostrar la ventana de vista previa")
    return p.parse_args()


def open_camera(index, width, height, fps):
    if sys.platform.startswith("win"):
        cap = cv2.VideoCapture(index, cv2.CAP_DSHOW)
    else:
        cap = cv2.VideoCapture(index)

    if not cap.isOpened():
        return None

    # MJPG suele ser necesario para llegar a 60 fps en la mayoría de las webcams
    cap.set(cv2.CAP_PROP_FOURCC, cv2.VideoWriter_fourcc(*"MJPG"))
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, width)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, height)
    cap.set(cv2.CAP_PROP_FPS, fps)
    cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)  # sin cola de frames viejos
    return cap


def clamp01(v):
    return max(0.0, min(1.0, v))


def stabilize_hand_ids(raw_points, prev_hands, now, max_age=0.35, max_dist=0.25):
    """Mantiene identidad estable entre frames para evitar saltos Left/Right con poca luz."""
    active_prev = {
        hid: pos for hid, (pos, ts) in prev_hands.items() if (now - ts) <= max_age
    }

    if len(raw_points) == 1:
        x, y, mp_id = raw_points[0]
        if active_prev:
            best_id = min(
                active_prev,
                key=lambda hid: math.hypot(x - active_prev[hid][0], y - active_prev[hid][1]),
            )
            dist = math.hypot(x - active_prev[best_id][0], y - active_prev[best_id][1])
            chosen_id = best_id if dist <= max_dist else mp_id
        else:
            chosen_id = mp_id
        prev_hands[chosen_id] = ((x, y), now)
        return [(chosen_id, x, y)]

    if len(raw_points) == 2:
        (x0, y0, _), (x1, y1, _) = raw_points
        if 0 in active_prev and 1 in active_prev:
            cost_direct = math.hypot(x0 - active_prev[0][0], y0 - active_prev[0][1]) + \
                          math.hypot(x1 - active_prev[1][0], y1 - active_prev[1][1])
            cost_swap = math.hypot(x0 - active_prev[1][0], y0 - active_prev[1][1]) + \
                        math.hypot(x1 - active_prev[0][0], y1 - active_prev[0][1])
            if cost_direct <= cost_swap:
                out = [(0, x0, y0), (1, x1, y1)]
            else:
                out = [(1, x0, y0), (0, x1, y1)]
        else:
            # Desempate espacial: izquierda de la imagen = mano 0, derecha = mano 1
            ordered = sorted(raw_points, key=lambda p: p[0])
            out = [(0, ordered[0][0], ordered[0][1]), (1, ordered[1][0], ordered[1][1])]

        for hid, x, y in out:
            prev_hands[hid] = ((x, y), now)
        return out

    return []


def main():
    args = parse_args()

    cap = open_camera(args.camera, args.width, args.height, args.fps)
    if cap is None:
        print(f"No pude abrir la cámara {args.camera}. "
              "Revisá que no la esté usando otra app (Zoom, Discord, OBS) o probá con --camera 1.")
        return 1

    real_w = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
    real_h = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    real_fps = cap.get(cv2.CAP_PROP_FPS)
    print(f"Cámara abierta: {real_w}x{real_h} @ {real_fps:.0f} fps (pedidos: {args.fps})")
    print(f"Enviando a 127.0.0.1:{args.port} - Ctrl+C o 'q' en la ventana para salir")

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    target = ("127.0.0.1", args.port)

    hands = mp.solutions.hands.Hands(
        static_image_mode=False,
        max_num_hands=2,
        model_complexity=0,          # modelo liviano: prioriza velocidad
        min_detection_confidence=0.5,
        min_tracking_confidence=0.5,
    )

    frames = 0
    fps_t0 = time.perf_counter()
    measured_fps = 0.0
    prev_hands = {}

    try:
        while True:
            ok, frame = cap.read()
            if not ok:
                print("No pude leer un frame de la cámara.")
                break

            t = time.perf_counter()  # momento de captura

            frame = cv2.flip(frame, 1)  # espejo
            rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
            rgb.flags.writeable = False
            results = hands.process(rgb)

            raw_points = []
            if results.multi_hand_landmarks:
                for lm, handed in zip(results.multi_hand_landmarks, results.multi_handedness):
                    label = handed.classification[0].label
                    mp_id = 0 if label == "Left" else 1
                    x = clamp01(sum(lm.landmark[i].x for i in IMPACT_LANDMARKS) / len(IMPACT_LANDMARKS))
                    y = clamp01(sum(lm.landmark[i].y for i in IMPACT_LANDMARKS) / len(IMPACT_LANDMARKS))
                    raw_points.append((x, y, mp_id))

            detected = stabilize_hand_ids(raw_points, prev_hands, t)

            for hand_id, x, y in detected:
                msg = f"{hand_id},{x:.4f},{y:.4f},{t:.6f}"
                sock.sendto(msg.encode("ascii"), target)

            # fps reales de procesamiento
            frames += 1
            if frames >= 30:
                now = time.perf_counter()
                measured_fps = frames / (now - fps_t0)
                fps_t0 = now
                frames = 0

            if not args.no_preview:
                h, w = frame.shape[:2]
                for hand_id, x, y in detected:
                    color = (255, 160, 0) if hand_id == 0 else (0, 200, 255)
                    cv2.circle(frame, (int(x * w), int(y * h)), 12, color, -1)
                cv2.putText(frame, f"{measured_fps:.0f} fps", (10, 28),
                            cv2.FONT_HERSHEY_SIMPLEX, 0.8, (0, 255, 0), 2)
                cv2.imshow("Tracking bateria (q para salir)", frame)
                if cv2.waitKey(1) & 0xFF == ord("q"):
                    break

    except KeyboardInterrupt:
        pass
    finally:
        hands.close()
        cap.release()
        cv2.destroyAllWindows()
        sock.close()

    return 0


if __name__ == "__main__":
    sys.exit(main())
