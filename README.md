# VirtualDrums

Simulador de batería virtual 3D en tiempo real controlado por webcam, sin hardware dedicado ni sensores externos. Combina tracking de manos en **Python (OpenCV + MediaPipe Hands)** con renderizado, detección de golpes y audio de baja latencia en **Unity 6 (URP)** comunicados por **UDP local**.

---

## Arquitectura general

```text
Webcam
  └─▶ Python/hand_tracker.py (OpenCV + MediaPipe Hands, 60 fps objetivo)
        ├── UDP :5005 ─▶ handId,x,y,timestamp          ─▶ UdpHandSource ─▶ HitDetector (One Euro Filter)
        └── UDP :5006 ─▶ handId,timestamp,21 landmarks  ─▶ HandSkeletonOverlay (esqueleto en pantalla)
                                                                │
                                                                ▼
                                                    DrumZones + KitZoneBinder
                                                                │
                                                                ▼
                                                 DrumPad (capas + round-robin + flash)
```

---

## Qué incluye el proyecto

### 1. Tracking de manos por webcam (`Python/`)
- **`hand_tracker.py`**: captura la cámara en vista espejo, detecta hasta 2 manos con `mediapipe.solutions.hands` (`model_complexity=0` para priorizar velocidad) y envía los datos por UDP al instante con timestamp de reloj monotónico (`perf_counter`).
- **Asignación estable de manos (`HandIdAssigner`)**: prioriza cercanía espacial entre frames para evitar que las etiquetas `Left`/`Right` se inviertan o dupliquen en movimientos rápidos o cruces.
- **Modos de punto de golpe (`--strike`)**:
  - `hand` *(por defecto)*: promedio de nudillos + puntas de los dedos.
  - `fingers`: puntas de índice, medio, anular y meñique.
  - `knuckles`: base de los nudillos.
- **Opciones útiles**: `--camera <idx>`, `--exposure <valor>` (exposición manual para sostener 60 fps con poca luz), `--no-skeleton`, `--no-preview`.

### 2. Detección de golpes y baja latencia (`Assets/Scripts/`)
- **`HitDetector.cs`**: implementa un **One Euro Filter** (suaviza el temblor en reposo y reduce el retardo al acelerar el golpe) y dispara eventos `HitEvent` al detectar una bajada rápida seguida de frenada (`downSpeedThreshold`, `brakeRatio`, `cooldown`), calculando la intensidad normalizada según la velocidad pico.
- **`UdpHandSource.cs`**: receptor UDP en hilo secundario con cola lock-free (`ConcurrentQueue`), VSync desactivado y contador de paquetes/s en pantalla.
- **`HandSkeletonOverlay.cs`**: dibuja en tiempo real los 21 puntos y conexiones de cada mano sobre la vista de Unity (puerto `5006`).
- **`FootPedals.cs`**: disparos de pie por teclado (`Espacio` = bombo, `Shift izquierdo` = pedal de hi-hat), compatible tanto con el New Input System como con pedales USB mapeados a teclas.
- **`DrumZones.cs` & `KitZoneBinder.cs`**:
  - En la escena realista, `KitZoneBinder` encuadra la cámara desde el trono del baterista y calcula automáticamente el rectángulo 2D de cada zona proyectando los límites 3D de cada pieza del kit.
  - Soporta calibración manual por golpes (`C` para calibrar, `Esc` para cancelar, `R` para restablecer), persistida en `drum_calibration.json`.

### 3. Audio dinámico de baja latencia (`DrumPad.cs` + `Assets/Audio/`)
- Audio configurado en Unity con **DSP Buffer Size de 256 samples** (`Best Latency`).
- Samples `.wav` configurados como `DecompressOnLoad`, `PCM`, `forceToMono` y `preloadAudioData`.
- **Capas suave/fuerte y round-robin** (`softLayer`, `hardLayer`, `volumeCurve`): alterna variantes sin repetir el mismo sample dos veces seguidas (`HiHat`, `Snare`, `Crash`) y ajusta volumen, hundimiento del parche y destello emissive según la fuerza del golpe.

### 4. Kit 3D a escala real y estudio de grabación (`Assets/Editor/`)
- **`DrumKitBuilder.cs`** (*Menú `VirtualDrums > Build Realistic Kit`*): genera mallas procedurales (toroides para aros y perfiles revolucionados para platillos) y arma un kit en proporciones reales en metros:
  - Bombo 22"×18" con pedal y mazo
  - Redoblante 14"×5.5" con soporte
  - Toms aéreos 12"×8" y 13"×9" + Floor Tom 16"×16"
  - Hi-Hat 14" con pedal, Crash 17" y Ride 20" en soportes boom
  - Banqueta y alfombra
- **`StudioBuilder.cs`** (*Menú `VirtualDrums > Build Studio`*): construye una sala de grabación de **6×6 m × 2.9 m** alrededor del kit:
  - Pared frontal con paneles acústicos en damero, trampas de graves en esquinas y luz `REC`
  - Pared derecha con difusor de listones de madera; pared izquierda con ventana hacia la sala de control
  - Piso de tablones de madera, nubes acústicas y tiras de luz en el techo
  - Amplificadores combo y half stack, micrófonos aéreos sobre platos, micrófono de sala y rack con LEDs
  - Iluminación con foco principal cálido (`Key_Spot`), relleno e iluminadores azul/ámbar de fondo, combinado con post-procesado URP (**Bloom + Vignette**).

---

## Requisitos

- **Unity**: `6000.3.30f1` (URP + New Input System)
- **Python**: `3.11.x` (probado en `3.11.9`)
  - `opencv-python==4.11.0.86`
  - `mediapipe==0.10.21` *(requerido para `mp.solutions.hands`)*

---

## Cómo ejecutarlo

1. **Preparar el entorno de Python** (una sola vez):
   ```bat
   cd Python
   python -m venv venv
   venv\Scripts\pip install -r requirements.txt
   ```
2. **Abrir Unity**:
   - Abrí el proyecto en Unity `6000.3.30f1` y cargá la escena `Assets/Scenes/DrumKit_Realistic.unity`.
   - En la pestaña **Game**, seleccioná relación de aspecto **4:3** (para coincidir con los `640x480` de la webcam) y presioná **Play**.
3. **Iniciar el tracker**:
   ```bat
   Python\run_tracker.bat
   ```
   Podés pasar argumentos extra al script, por ejemplo:
   ```bat
   Python\run_tracker.bat --camera 1 --strike fingers
   Python\run_tracker.bat --exposure -6
   ```
4. **Controles en ejecución**:
   - **Manos frente a la cámara**: golpear hacia abajo sobre cada pieza del kit.
   - **`Espacio`**: bombo (`Kick`).
   - **`Shift izquierdo`**: pedal de hi-hat (`HiHatPedal`).
   - **`C` / `Esc` / `R`**: calibrar zonas por golpes / cancelar / restablecer.

---

## Estructura del repositorio

```text
Assets/
  Audio/          Samples WAV base y carpeta Variants/ (capas Soft/Hard)
  Editor/         Builders de escenas por fase, DrumKitBuilder.cs y StudioBuilder.cs
  Generated/      Materiales y mallas procedurales generadas por los builders
  Materials/      Materiales base de los pads
  Scenes/         DrumKit_Phase1..5A y escena principal DrumKit_Realistic.unity
  Scripts/        Recepción UDP, One Euro Filter, zonas, pedales, audio y overlay
  Settings/       Perfiles URP (PC/Mobile) y VolumeProfile (Bloom + Vignette)
Packages/         Manifiesto y lock de paquetes de Unity
ProjectSettings/  Configuración de proyecto (Audio DSP 256, Input System, URP)
Python/           hand_tracker.py, hand_tracker_old.py, run_tracker.bat, requirements.txt
```

---

## Próximos pasos (Fase 5B)

- Metrónomo visual/sonoro configurable (BPM y subdivisión).
- Grabación y reproducción de sesiones tocadas.
- Ajuste fino opcional de detección por punta de dedo individual usando el stream completo de landmarks (`5006`).
