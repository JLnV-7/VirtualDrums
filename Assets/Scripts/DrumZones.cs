using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public partial class DrumZones : MonoBehaviour
{
    [Serializable]
    public class Zone
    {
        public string name;
        [Tooltip("Rectángulo normalizado 0..1, Y hacia abajo (0 = arriba)")]
        public Rect area;
        public DrumPad pad;
        [NonSerialized] public double lastHitTime = -10;
    }

    [Serializable]
    public class SavedZone
    {
        public string name;
        public float x, y, w, h;
    }

    [Serializable]
    public class SavedData
    {
        public List<SavedZone> zones = new List<SavedZone>();
    }

    [SerializeField] private HitDetector detector;
    [SerializeField] private List<Zone> zones = new List<Zone>();
    [SerializeField] private bool showOverlay = true;
    [SerializeField] private bool logHits = true;

    [Header("Calibración (C = calibrar, R = restablecer)")]
    [SerializeField] private bool loadSavedCalibration = true;
    [SerializeField] private bool syncPadsToZones = false;
    [Tooltip("Cuántos golpes por pad se promedian")]
    [SerializeField, Range(1, 6)] private int hitsPerZone = 3;

    private Rect[] defaultAreas;
    private Rect[] backupAreas;
    private float[] padCameraDepths;
    private bool calibrating;
    private int calIndex;
    private readonly List<Vector2> calHits = new List<Vector2>();
    private GUIStyle headerStyle;

    private static string SavePath
    {
        get { return Path.Combine(Application.persistentDataPath, "drum_calibration.json"); }
    }

    private void Reset()
    {
        string[] names = { "HiHat", "Snare", "Tom", "Crash" };
        zones.Clear();
        for (int i = 0; i < names.Length; i++)
        {
            zones.Add(new Zone
            {
                name = names[i],
                area = new Rect(0.05f + i * 0.24f, 0.45f, 0.21f, 0.35f)
            });
        }
    }

    private void Awake()
    {
        defaultAreas = new Rect[zones.Count];
        padCameraDepths = new float[zones.Count];
        Camera cam = Camera.main;

        for (int i = 0; i < zones.Count; i++)
        {
            defaultAreas[i] = zones[i].area;
            if (cam != null && zones[i].pad != null)
            {
                padCameraDepths[i] = Mathf.Max(0.5f,
                    Vector3.Dot(zones[i].pad.transform.position - cam.transform.position, cam.transform.forward));
            }
            else
            {
                padCameraDepths[i] = 1.6f;
            }
        }

        if (loadSavedCalibration) LoadCalibration();
    }

    private void Start()
    {
        if (syncPadsToZones) SyncPadsToZones();
    }

    private void OnEnable()
    {
        if (detector != null) detector.OnHit += HandleHit;
    }

    private void OnDisable()
    {
        if (detector != null) detector.OnHit -= HandleHit;
    }

    private void Update()
    {
        if (InputCompat.Pressed(HotKey.C))
        {
            if (calibrating) CancelCalibration();
            else StartCalibration();
        }

        if (calibrating && InputCompat.Pressed(HotKey.Escape))
            CancelCalibration();

        if (!calibrating && InputCompat.Pressed(HotKey.R))
            ResetCalibration();
    }

    private void HandleHit(HitEvent e)
    {
        if (calibrating)
        {
            HandleCalibrationHit(e);
            return;
        }

        foreach (var zone in zones)
        {
            if (!zone.area.Contains(e.Position)) continue;

            if (zone.pad != null) zone.pad.TriggerHit(e.Intensity);
            zone.lastHitTime = Time.unscaledTimeAsDouble;

            if (logHits)
                Debug.Log($"Golpe en {zone.name} | mano {e.HandId} | intensidad {e.Intensity:F2}");
            return; // una zona por golpe
        }

        if (logHits)
            Debug.Log($"Golpe en el aire (sin zona) en {e.Position} | intensidad {e.Intensity:F2}");
    }

    // ---------------- Calibración ----------------

    private void StartCalibration()
    {
        if (zones.Count == 0) return;

        backupAreas = new Rect[zones.Count];
        for (int i = 0; i < zones.Count; i++)
            backupAreas[i] = zones[i].area;

        calibrating = true;
        calIndex = 0;
        calHits.Clear();
        Debug.Log("Calibración iniciada: golpeá cada pad donde lo quieras.");
    }

    private void HandleCalibrationHit(HitEvent e)
    {
        if (calIndex >= zones.Count) return;

        calHits.Add(e.Position);
        if (logHits)
            Debug.Log($"Calibración {zones[calIndex].name}: golpe {calHits.Count}/{hitsPerZone} en {e.Position}");

        if (calHits.Count < hitsPerZone) return;

        // Promedio de los golpes = centro de la zona
        Vector2 sum = Vector2.zero;
        foreach (var p in calHits) sum += p;
        Vector2 center = sum / calHits.Count;

        Zone z = zones[calIndex];
        z.area = CenteredRect(center, z.area.width, z.area.height);

        calHits.Clear();
        calIndex++;

        if (calIndex >= zones.Count)
            FinishCalibration();
    }

    private static Rect CenteredRect(Vector2 center, float w, float h)
    {
        float x = Mathf.Clamp(center.x - w / 2f, 0f, Mathf.Max(0f, 1f - w));
        float y = Mathf.Clamp(center.y - h / 2f, 0f, Mathf.Max(0f, 1f - h));
        return new Rect(x, y, w, h);
    }

    private void FinishCalibration()
    {
        calibrating = false;
        calHits.Clear();
        SaveCalibration();
        if (syncPadsToZones) SyncPadsToZones();
        Debug.Log("Calibración terminada y guardada.");
    }

    private void CancelCalibration()
    {
        if (backupAreas != null)
        {
            for (int i = 0; i < zones.Count && i < backupAreas.Length; i++)
                zones[i].area = backupAreas[i];
        }

        calibrating = false;
        calHits.Clear();
        if (syncPadsToZones) SyncPadsToZones();
        Debug.Log("Calibración cancelada.");
    }

    private void ResetCalibration()
    {
        for (int i = 0; i < zones.Count && i < defaultAreas.Length; i++)
            zones[i].area = defaultAreas[i];

        try
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"No pude borrar la calibración guardada: {ex.Message}");
        }

        if (syncPadsToZones) SyncPadsToZones();
        Debug.Log("Zonas restablecidas a los valores originales.");
    }

    private void SyncPadsToZones()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        for (int i = 0; i < zones.Count; i++)
        {
            Zone z = zones[i];
            if (z.pad == null) continue;

            float depth = (padCameraDepths != null && i < padCameraDepths.Length) ? padCameraDepths[i] : 1.6f;
            Vector2 c = z.area.center;
            Vector3 worldPos = cam.ViewportToWorldPoint(new Vector3(c.x, 1f - c.y, depth));
            z.pad.SetWorldPosition(worldPos);
        }
    }

    private void SaveCalibration()
    {
        try
        {
            var data = new SavedData();
            foreach (var z in zones)
            {
                data.zones.Add(new SavedZone
                {
                    name = z.name,
                    x = z.area.x,
                    y = z.area.y,
                    w = z.area.width,
                    h = z.area.height
                });
            }

            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            Debug.Log($"Calibración guardada en {SavePath}");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"No pude guardar la calibración: {ex.Message}");
        }
    }

    private void LoadCalibration()
    {
        string path = SavePath;
        if (!File.Exists(path)) return;

        try
        {
            SavedData data = JsonUtility.FromJson<SavedData>(File.ReadAllText(path));
            if (data == null || data.zones == null) return;

            int applied = 0;
            foreach (var saved in data.zones)
            {
                foreach (var z in zones)
                {
                    if (z.name != saved.name) continue;
                    z.area = new Rect(saved.x, saved.y, saved.w, saved.h);
                    applied++;
                    break;
                }
            }

            Debug.Log($"Calibración cargada ({applied} zonas) desde {path}");
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"No pude cargar la calibración: {ex.Message}");
        }
    }

    // ---------------- Overlay ----------------

    private void OnGUI()
    {
        if (!showOverlay && !calibrating) return;

        if (headerStyle == null)
        {
            headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter
            };
        }

        Color prev = GUI.color;

        for (int i = 0; i < zones.Count; i++)
        {
            Zone z = zones[i];
            Rect r = new Rect(
                z.area.x * Screen.width,
                z.area.y * Screen.height,
                z.area.width * Screen.width,
                z.area.height * Screen.height);

            if (calibrating)
            {
                bool isTarget = i == calIndex;
                GUI.color = isTarget
                    ? new Color(1f, 0.85f, 0.1f, 0.45f)
                    : new Color(0.3f, 0.5f, 0.8f, 0.10f);
            }
            else
            {
                float flash = Mathf.Clamp01(1f - (float)((Time.unscaledTimeAsDouble - z.lastHitTime) / 0.15));
                GUI.color = new Color(0.2f + 0.8f * flash, 0.6f + 0.4f * flash, 1f, 0.15f + 0.45f * flash);
            }
            GUI.DrawTexture(r, Texture2D.whiteTexture);

            GUI.color = Color.white;
            GUI.Label(r, " " + z.name);
        }

        // Golpes de calibración ya registrados para el pad actual
        if (calibrating)
        {
            GUI.color = Color.yellow;
            foreach (var p in calHits)
            {
                float s = 12f;
                GUI.DrawTexture(
                    new Rect(p.x * Screen.width - s / 2f, p.y * Screen.height - s / 2f, s, s),
                    Texture2D.whiteTexture);
            }
        }

        // Cursores de las manos
        if (detector != null)
        {
            for (int id = 0; id < 2; id++)
            {
                if (!detector.TryGetPosition(id, out Vector2 p)) continue;

                // Rojo = "armado" (viene bajando rápido), blanco = reposo
                GUI.color = detector.IsArmed(id) ? Color.red : Color.white;
                float size = 16f;
                GUI.DrawTexture(
                    new Rect(p.x * Screen.width - size / 2f, p.y * Screen.height - size / 2f, size, size),
                    Texture2D.whiteTexture);
            }
        }

        // Textos de ayuda
        if (calibrating && calIndex < zones.Count)
        {
            GUI.color = Color.yellow;
            string msg = $"CALIBRACIÓN: golpeá {zones[calIndex].name} ({calHits.Count + 1}/{hitsPerZone})   [C o Esc = cancelar]";
            GUI.Label(new Rect(0, 8, Screen.width, 32), msg, headerStyle);
        }
        else
        {
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.Label(new Rect(10, Screen.height - 26, 400, 22), "C: calibrar  |  R: restablecer zonas");
        }

        GUI.color = prev;
    }
}
