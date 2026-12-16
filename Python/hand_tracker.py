"""
Tracking de manos para la batería virtual.

Captura la webcam, detecta manos con MediaPipe y manda a Unity por UDP:

1) Punto de golpe (puerto --port, por defecto 5005):
     handId,x,y,timestamp
2) Esqueleto completo (puerto --skeleton-port, por defecto 5006):
     handId,timestamp,x0,y0,x1,y1,...,x20,y20

handId: 0 = mano izquierda, 1 = mano derecha (del usuario)
x, y  : normalizados 0..1, Y hacia abajo (0 = arriba de la imagen)
timestamp: segundos, reloj monotónico (perf_counter) tomado al capturar el frame

La imagen se espeja (vista selfie) para que las etiquetas Left/Right coincidan
con tus manos reales.
"""
import argparse
import math
import socket
import sys
import time

import cv2
import mediapipe as mp

mp_hands = mp.solutions.hands
mp_draw = mp.solutions.drawing_utils

# Qué landmarks se promedian para el punto de golpe:
#   knuckles: base de los nudillos (índice, medio, anular)
#   fingers : puntas de índice, medio, anular y meñique
#   hand    : nudillos + puntas (compromiso)
STRIKE_SETS = {
    "knuckles": (5, 9, 13),
    "fingers": (8, 12, 16, 20),
    "hand": (5, 9, 13, 17, 8, 12, 16, 20),
}


def parse_args():
    p = argparse.ArgumentParser(description="Tracking de manos -> UDP para Unity")
    p.add_argument("--camera", type=int, default=0, help="índice de la cámara (0, 1, 2...)")
    p.add_argument("--port", type=int, default=5005, help="puerto UDP del punto de golpe")
    p.add_argument("--skeleton-port", type=int, default=5006, help="puerto UDP del esqueleto")
    p.add_argument("--no-skeleton", action="store_true", help="no enviar el esqueleto")
    p.add_argument("--strike", choices=list(STRIKE_SETS.keys()), default="hand",
                   help="landmarks usados para el punto de golpe")
    p.add_argument("--width", type=int, default=640)
    p.add_argument("--height", type=int, default=480)
    p.add_argument("--fps", type=int, default=60, help="fps pedidos a la cámara")
    p.add_argument("--exposure", type=float, default=None,
                   help="exposición manual (log2 de segundos, ej. -6). Más corta = más fps "
                        "y menos desenfoque, pero imagen más oscura. Algunas webcams la ignoran.")
    p.add_argument("--no-preview", action="store_true", help="no mostrar la ventana de vista previa")
    return p.parse_args()


def open_camera(index, width, height, fps, exposure):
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

    if exposure is not None:
        cap.set(cv2.CAP_PROP_AUTO_EXPOSURE, 0.25)  # 0.25 = manual en DirectShow
        cap.set(cv2.CAP_PROP_EXPOSURE, exposure)
        print(f"Exposición manual pedida: {exposure} (si la imagen no cambia, tu webcam no la soporta)")

    return cap


def clamp01(v):
    return max(0.0, min(1.0, v))


class HandIdAssigner:
    """
    Asigna ids 0/1 estables a las manos detectadas.
    MediaPipe a veces confunde Left/Right (sobre todo al cruzar las manos o con poca luz),
    así que se prioriza la cercanía a la última posición conocida de cada id.
    """
    MAX_AGE = 0.4    # segundos: cuánto tiempo recordamos la última posición de un id
    MAX_JUMP = 0.35  # distancia normalizada máxima para considerar que es la misma mano

    def __init__(self):
        self.last = {}  # id -> (x, y, t)

    def _recent(self, hid, t):
        entry = self.last.get(hid)
        if entry is not None and (t - entry[2]) <= self.MAX_AGE:
            return entry
        return None

    @staticmethod
    def _dist(ax, ay, bx, by):
        return math.hypot(ax - bx, ay - by)

    def assign(self, hands, t):
        """hands: lista de dicts con x, y, label_id. Devuelve ids en el mismo orden."""
        n = len(hands)
        if n == 0:
            return []

        e0 = self._recent(0, t)
        e1 = self._recent(1, t)

        if n == 1:
            h = hands[0]
            best_id, best_d = None, None
            for hid, e in ((0, e0), (1, e1)):
                if e is None:
                    continue
                d = self._dist(h["x"], h["y"], e[0], e[1])
                if best_d is None or d < best_d:
                    best_id, best_d = hid, d
            if best_id is not None and best_d <= self.MAX_JUMP:
                ids = [best_id]
            else:
                ids = [h["label_id"]]
        else:
            a, b = hands[0], hands[1]
            if e0 is not None and e1 is not None:
                straight = (self._dist(a["x"], a["y"], e0[0], e0[1]) +
                            self._dist(b["x"], b["y"], e1[0], e1[1]))
                swapped = (self._dist(a["x"], a["y"], e1[0], e1[1]) +
                           self._dist(b["x"], b["y"], e0[0], e0[1]))
                ids = [0, 1] if straight <= swapped else [1, 0]
            elif e0 is not None or e1 is not None:
                known_id = 0 if e0 is not None else 1
                e = e0 if e0 is not None else e1
                da = self._dist(a["x"], a["y"], e[0], e[1])
                db = self._dist(b["x"], b["y"], e[0], e[1])
                other = 1 - known_id
                ids = [known_id, other] if da <= db else [other, known_id]
            elif a["label_id"] != b["label_id"]:
                ids = [a["label_id"], b["label_id"]]
            else:
                # Misma etiqueta para las dos: desempata por posición
                ids = [0, 1] if a["x"] <= b["x"] else [1, 0]

        for h, hid in zip(hands, ids):
            self.last[hid] = (h["x"], h["y"], t)
        return ids


def main():
    args = parse_args()
    strike_idx = STRIKE_SETS[args.strike]

    cap = open_camera(args.camera, args.width, args.height, args.fps, args.exposure)
    if cap is None:
        print(f"No pude abrir la cámara {args.camera}. "
              "Revisá que no la esté usando otra app (Zoom, Discord, OBS) o probá con --camera 1.")
        return 1

    real_w = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH))
    real_h = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT))
    real_fps = cap.get(cv2.CAP_PROP_FPS)
    print(f"Cámara abierta: {real_w}x{real_h} @ {real_fps:.0f} fps (pedidos: {args.fps})")
    print(f"Punto de golpe: '{args.strike}' -> 127.0.0.1:{args.port}")
    if not args.no_skeleton:
        print(f"Esqueleto -> 127.0.0.1:{args.skeleton_port}")
    print("Ctrl+C o 'q' en la ventana para salir")

    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    strike_target = ("127.0.0.1", args.port)
    skeleton_target = ("127.0.0.1", args.skeleton_port)

    hands = mp_hands.Hands(
        static_image_mode=False,
        max_num_hands=2,
        model_complexity=0,          # modelo liviano: prioriza velocidad
        min_detection_confidence=0.5,
        min_tracking_confidence=0.5,
    )

    assigner = HandIdAssigner()

    frames = 0
    fps_t0 = time.perf_counter()
    measured_fps = 0.0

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

            found = []
            if results.multi_hand_landmarks:
                for lm, handed in zip(results.multi_hand_landmarks, results.multi_handedness):
                    label = handed.classification[0].label
                    pts = lm.landmark
                    sx = sum(pts[i].x for i in strike_idx) / len(strike_idx)
                    sy = sum(pts[i].y for i in strike_idx) / len(strike_idx)
                    found.append({
                        "lm": lm,
                        "label_id": 0 if label == "Left" else 1,
                        "x": clamp01(sx),
                        "y": clamp01(sy),
                    })

            ids = assigner.assign(found, t)

            for h, hid in zip(found, ids):
                # 1) punto de golpe
                msg = f"{hid},{h['x']:.4f},{h['y']:.4f},{t:.6f}"
                sock.sendto(msg.encode("ascii"), strike_target)

                # 2) esqueleto completo (21 landmarks)
                if not args.no_skeleton:
                    coords = ",".join(
                        f"{clamp01(p.x):.4f},{clamp01(p.y):.4f}" for p in h["lm"].landmark
                    )
                    skel = f"{hid},{t:.6f},{coords}"
                    sock.sendto(skel.encode("ascii"), skeleton_target)

            # fps reales de procesamiento
            frames += 1
            if frames >= 30:
                now = time.perf_counter()
                measured_fps = frames / (now - fps_t0)
                fps_t0 = now
                frames = 0

            if not args.no_preview:
                h_px, w_px = frame.shape[:2]
                for h, hid in zip(found, ids):
                    mp_draw.draw_landmarks(frame, h["lm"], mp_hands.HAND_CONNECTIONS)
                    color = (255, 160, 0) if hid == 0 else (0, 200, 255)
                    center = (int(h["x"] * w_px), int(h["y"] * h_px))
                    cv2.circle(frame, center, 12, color, -1)
                    cv2.putText(frame, str(hid), (center[0] + 14, center[1] - 8),
                                cv2.FONT_HERSHEY_SIMPLEX, 0.7, color, 2)
                cv2.putText(frame, f"{measured_fps:.0f} fps | strike: {args.strike}", (10, 28),
                            cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 0), 2)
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
