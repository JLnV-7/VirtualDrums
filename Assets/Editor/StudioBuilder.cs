using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StudioBuilder
{
    private const string RootName = "Studio";
    private const string GenRoot = "Assets/Generated";

    // Dimensiones interiores de la sala (metros).
    // El baterista está en el origen mirando hacia +Z.
    private const float MinX = -3f;
    private const float MaxX = 3f;
    private const float MinZ = -2.4f;
    private const float MaxZ = 3.6f;
    private const float RoomHeight = 2.9f;
    private const float WallThickness = 0.12f;

    private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

    // ---------------- Materiales ----------------

    private static Material WallPaint => Mat("Studio_WallPaint", new Color(0.20f, 0.16f, 0.14f), 0f, 0.15f);
    private static Material CeilingMat => Mat("Studio_Ceiling", new Color(0.11f, 0.10f, 0.10f), 0f, 0.10f);
    private static Material FoamA => Mat("Studio_FoamA", new Color(0.09f, 0.09f, 0.10f), 0f, 0.05f);
    private static Material FoamB => Mat("Studio_FoamB", new Color(0.14f, 0.14f, 0.16f), 0f, 0.05f);
    private static Material SlatA => Mat("Studio_SlatA", new Color(0.52f, 0.32f, 0.16f), 0f, 0.40f);
    private static Material SlatB => Mat("Studio_SlatB", new Color(0.44f, 0.26f, 0.13f), 0f, 0.40f);
    private static Material Backing => Mat("Studio_Backing", new Color(0.05f, 0.04f, 0.04f), 0f, 0.10f);
    private static Material BoardA => Mat("Studio_BoardA", new Color(0.42f, 0.27f, 0.15f), 0f, 0.50f);
    private static Material BoardB => Mat("Studio_BoardB", new Color(0.38f, 0.24f, 0.13f), 0f, 0.50f);
    private static Material BoardC => Mat("Studio_BoardC", new Color(0.46f, 0.30f, 0.17f), 0f, 0.50f);
    private static Material FloorGap => Mat("Studio_FloorGap", new Color(0.04f, 0.03f, 0.03f), 0f, 0.10f);
    private static Material FrameWood => Mat("Studio_FrameWood", new Color(0.25f, 0.15f, 0.08f), 0f, 0.35f);
    private static Material Tolex => Mat("Studio_Tolex", new Color(0.04f, 0.04f, 0.045f), 0f, 0.25f);
    private static Material Grille => Mat("Studio_Grille", new Color(0.33f, 0.26f, 0.18f), 0f, 0.05f);
    private static Material Chrome => Mat("Studio_Chrome", new Color(0.80f, 0.80f, 0.83f), 1f, 0.90f);
    private static Material MicBlack => Mat("Studio_MicBlack", new Color(0.03f, 0.03f, 0.035f), 0.6f, 0.50f);
    private static Material SpeakerCone => Mat("Studio_SpeakerCone", new Color(0.02f, 0.02f, 0.02f), 0f, 0.20f);

    private static Material Glass => Mat("Studio_Glass", new Color(0.03f, 0.05f, 0.08f), 0.2f, 0.95f,
        new Color(0.18f, 0.10f, 0.045f));
    private static Material LightStrip => Mat("Studio_LightStrip", new Color(1f, 0.85f, 0.60f), 0f, 0.20f,
        new Color(2.2f, 1.6f, 0.9f));
    private static Material RecRed => Mat("Studio_RecRed", new Color(0.80f, 0.05f, 0.05f), 0f, 0.30f,
        new Color(3f, 0.1f, 0.1f));
    private static Material LedGreen => Mat("Studio_LedGreen", new Color(0.1f, 0.8f, 0.2f), 0f, 0.30f,
        new Color(0.2f, 3f, 0.4f));
    private static Material LedAmber => Mat("Studio_LedAmber", new Color(0.9f, 0.5f, 0.1f), 0f, 0.30f,
        new Color(3f, 1.6f, 0.2f));

    // ---------------- Entrada ----------------

    [MenuItem("VirtualDrums/Build Studio")]
    public static void Build()
    {
        MaterialCache.Clear();
        EnsureFolder("Assets", "Generated");
        EnsureFolder(GenRoot, "Materials");

        GameObject previous = GameObject.Find(RootName);
        if (previous != null) Object.DestroyImmediate(previous);

        // El piso liso que generó el kit se reemplaza por el del estudio
        GameObject kitFloor = GameObject.Find("Floor");
        if (kitFloor != null) kitFloor.SetActive(false);

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Studio");
        Transform t = root.transform;

        BuildShell(t);
        BuildFloor(t);
        BuildFrontWall(t);
        BuildRightWall(t);
        BuildLeftWindow(t);
        BuildCeiling(t);
        BuildProps(t);
        BuildLights(t);
        SetupAmbient();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log("StudioBuilder: estudio armado. Si volvés a generar el kit, corré 'Build Studio' de nuevo.");
    }

    // ---------------- Estructura ----------------

    private static void BuildShell(Transform t)
    {
        float w = MaxX - MinX;
        float d = MaxZ - MinZ;
        float cx = (MinX + MaxX) * 0.5f;
        float cz = (MinZ + MaxZ) * 0.5f;
        float h = RoomHeight;
        float th = WallThickness;

        Box(t, "Wall_Front", new Vector3(w + 2f * th, h, th), new Vector3(cx, h / 2f, MaxZ + th / 2f), WallPaint);
        Box(t, "Wall_Rear", new Vector3(w + 2f * th, h, th), new Vector3(cx, h / 2f, MinZ - th / 2f), WallPaint);
        Box(t, "Wall_Left", new Vector3(th, h, d), new Vector3(MinX - th / 2f, h / 2f, cz), WallPaint);
        Box(t, "Wall_Right", new Vector3(th, h, d), new Vector3(MaxX + th / 2f, h / 2f, cz), WallPaint);
        Box(t, "Ceiling", new Vector3(w + 2f * th, th, d + 2f * th), new Vector3(cx, h + th / 2f, cz), CeilingMat);

        // Zócalos
        Box(t, "Baseboard_Front", new Vector3(w, 0.10f, 0.02f), new Vector3(cx, 0.05f, MaxZ - 0.01f), FrameWood);
        Box(t, "Baseboard_Rear", new Vector3(w, 0.10f, 0.02f), new Vector3(cx, 0.05f, MinZ + 0.01f), FrameWood);
        Box(t, "Baseboard_Left", new Vector3(0.02f, 0.10f, d), new Vector3(MinX + 0.01f, 0.05f, cz), FrameWood);
        Box(t, "Baseboard_Right", new Vector3(0.02f, 0.10f, d), new Vector3(MaxX - 0.01f, 0.05f, cz), FrameWood);
    }

    private static void BuildFloor(Transform t)
    {
        float width = MaxX - MinX;
        float depth = MaxZ - MinZ;
        float cx = (MinX + MaxX) * 0.5f;
        float cz = (MinZ + MaxZ) * 0.5f;

        Box(t, "Studio_FloorBase", new Vector3(width, 0.01f, depth), new Vector3(cx, -0.0225f, cz), FloorGap);

        Material[] boards = { BoardA, BoardB, BoardC };
        const float pitch = 0.19f;
        int count = Mathf.CeilToInt(width / pitch);

        for (int i = 0; i < count; i++)
        {
            float x = MinX + pitch * 0.5f + i * pitch;
            Material m = boards[(i * 5 + i / 3) % 3];
            Box(t, "Studio_Board" + i, new Vector3(0.185f, 0.02f, depth), new Vector3(x, -0.01f, cz), m);
        }
    }

    private static void BuildFrontWall(Transform t)
    {
        // Paneles de espuma en damero, con relieve
        for (int r = 0; r < 3; r++)
        {
            for (int c = 0; c < 5; c++)
            {
                float x = (c - 2) * 0.9f;
                float y = 0.95f + r * 0.8f;
                bool alt = (r + c) % 2 == 0;

                Box(t, "Foam_" + r + "_" + c, new Vector3(0.78f, 0.70f, 0.07f),
                    new Vector3(x, y, MaxZ - 0.035f), alt ? FoamA : FoamB);
                Box(t, "FoamRelief_" + r + "_" + c, new Vector3(0.54f, 0.46f, 0.05f),
                    new Vector3(x, y, MaxZ - 0.095f), alt ? FoamB : FoamA);
            }
        }

        // Trampas de graves en las esquinas
        GameObject trapL = Box(t, "BassTrap_L", new Vector3(0.42f, RoomHeight - 0.2f, 0.42f),
            new Vector3(MinX + 0.30f, RoomHeight / 2f, MaxZ - 0.30f), FoamA);
        trapL.transform.localEulerAngles = new Vector3(0f, 45f, 0f);

        GameObject trapR = Box(t, "BassTrap_R", new Vector3(0.42f, RoomHeight - 0.2f, 0.42f),
            new Vector3(MaxX - 0.30f, RoomHeight / 2f, MaxZ - 0.30f), FoamA);
        trapR.transform.localEulerAngles = new Vector3(0f, 45f, 0f);

        // Luz de grabación
        GameObject rec = Cyl(t, "RecLight", 0.14f, 0.03f, new Vector3(2.45f, 2.55f, MaxZ - 0.02f), RecRed);
        rec.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
    }

    private static void BuildRightWall(Transform t)
    {
        // Difusor de listones de madera
        Box(t, "Diffuser_Backing", new Vector3(0.04f, 2.5f, 3.2f), new Vector3(MaxX - 0.02f, 1.45f, 1.9f), Backing);

        const float pitch = 0.09f;
        int count = Mathf.FloorToInt(3.2f / pitch);
        for (int i = 0; i < count; i++)
        {
            float z = 0.3f + i * pitch;
            Material m = ((i * 3) % 5 < 2) ? SlatB : SlatA;
            Box(t, "Slat_" + i, new Vector3(0.06f, 2.5f, 0.05f), new Vector3(MaxX - 0.07f, 1.45f, z), m);
        }
    }

    private static void BuildLeftWindow(Transform t)
    {
        const float zc = 1.8f;
        const float yc = 1.5f;
        const float openW = 2.4f;
        const float openH = 1.1f;
        float x = MinX + 0.05f;

        // Vidrio de la sala de control (con un resplandor cálido adentro)
        Box(t, "ControlRoom_Glass", new Vector3(0.03f, openH, openW), new Vector3(MinX + 0.04f, yc, zc), Glass);

        // Marco de madera
        Box(t, "Window_FrameTop", new Vector3(0.10f, 0.08f, openW + 0.16f),
            new Vector3(x, yc + openH / 2f + 0.04f, zc), FrameWood);
        Box(t, "Window_FrameBottom", new Vector3(0.10f, 0.08f, openW + 0.16f),
            new Vector3(x, yc - openH / 2f - 0.04f, zc), FrameWood);
        Box(t, "Window_FrameFront", new Vector3(0.10f, openH, 0.08f),
            new Vector3(x, yc, zc + openW / 2f + 0.04f), FrameWood);
        Box(t, "Window_FrameRear", new Vector3(0.10f, openH, 0.08f),
            new Vector3(x, yc, zc - openW / 2f - 0.04f), FrameWood);
        Box(t, "Window_Mullion", new Vector3(0.08f, openH, 0.05f), new Vector3(x, yc, zc), FrameWood);

        // Panel de tela bajo la ventana
        Box(t, "Window_FabricPanel", new Vector3(0.06f, 0.70f, 2.60f), new Vector3(MinX + 0.03f, 0.55f, zc), FoamB);
    }

    private static void BuildCeiling(Transform t)
    {
        // Nubes acústicas
        Vector3[] clouds =
        {
            new Vector3(-1.2f, 2.62f, 1.2f),
            new Vector3(1.2f, 2.62f, 1.2f),
            new Vector3(0f, 2.62f, 2.6f)
        };
        for (int i = 0; i < clouds.Length; i++)
            Box(t, "AcousticCloud_" + i, new Vector3(1.5f, 0.08f, 1.1f), clouds[i], FoamB);

        // Tiras de luz
        float[] zs = { 0.2f, 1.5f, 2.8f };
        for (int i = 0; i < zs.Length; i++)
            Box(t, "LightStrip_" + i, new Vector3(1.6f, 0.04f, 0.10f), new Vector3(0f, RoomHeight - 0.03f, zs[i]), LightStrip);
    }

    // ---------------- Equipamiento ----------------

    private static void BuildProps(Transform t)
    {
        Vector3 kitCenter = new Vector3(0f, 0f, 0.7f);

        BuildComboAmp(t, new Vector3(-2.35f, 0f, 2.6f), kitCenter);
        BuildHalfStack(t, new Vector3(2.25f, 0f, 2.8f), kitCenter);

        // Micrófonos aéreos sobre los platos
        BuildMicStand(t, "Overhead_L", new Vector3(-1.05f, 0f, 0.35f), 1.65f,
            new Vector3(-0.60f, 1.60f, 0.45f), new Vector3(-0.45f, 1.20f, 0.82f));
        BuildMicStand(t, "Overhead_R", new Vector3(1.05f, 0f, 0.45f), 1.60f,
            new Vector3(0.65f, 1.55f, 0.55f), new Vector3(0.48f, 1.18f, 0.95f));

        // Micrófono de sala, al fondo
        BuildMicStand(t, "Room", new Vector3(0.9f, 0f, 2.5f), 1.60f,
            new Vector3(0.9f, 1.60f, 2.35f), new Vector3(0.0f, 1.0f, 0.7f));

        BuildRack(t, new Vector3(2.5f, 0f, 1.0f));
    }

    private static void BuildComboAmp(Transform parent, Vector3 pos, Vector3 towards)
    {
        Transform g = new GameObject("Amp_Combo").transform;
        g.SetParent(parent, false);
        g.position = new Vector3(pos.x, 0f, pos.z);

        // El frente del ampli (-Z local) mira al kit
        Vector3 away = new Vector3(g.position.x - towards.x, 0f, g.position.z - towards.z);
        g.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);

        Box(g, "Cab", new Vector3(0.68f, 0.55f, 0.30f), new Vector3(0f, 0.285f, 0f), Tolex);
        Box(g, "Grille", new Vector3(0.60f, 0.40f, 0.01f), new Vector3(0f, 0.25f, -0.155f), Grille);

        GameObject cone = Cyl(g, "Speaker", 0.30f, 0.01f, new Vector3(0f, 0.25f, -0.162f), SpeakerCone);
        cone.transform.localEulerAngles = new Vector3(90f, 0f, 0f);

        Box(g, "ControlPanel", new Vector3(0.68f, 0.07f, 0.02f), new Vector3(0f, 0.50f, -0.15f), Chrome);
        for (int i = 0; i < 5; i++)
        {
            GameObject knob = Cyl(g, "Knob" + i, 0.03f, 0.02f, new Vector3(-0.24f + i * 0.12f, 0.50f, -0.17f), MicBlack);
            knob.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
        }

        Box(g, "Handle", new Vector3(0.18f, 0.02f, 0.04f), new Vector3(0f, 0.575f, 0f), MicBlack);
    }

    private static void BuildHalfStack(Transform parent, Vector3 pos, Vector3 towards)
    {
        Transform g = new GameObject("Amp_HalfStack").transform;
        g.SetParent(parent, false);
        g.position = new Vector3(pos.x, 0f, pos.z);

        Vector3 away = new Vector3(g.position.x - towards.x, 0f, g.position.z - towards.z);
        g.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);

        // Gabinete 4x12
        Box(g, "Cab", new Vector3(0.76f, 0.76f, 0.36f), new Vector3(0f, 0.40f, 0f), Tolex);
        Box(g, "Grille", new Vector3(0.68f, 0.66f, 0.01f), new Vector3(0f, 0.40f, -0.185f), Grille);

        for (int ix = 0; ix < 2; ix++)
        {
            for (int iy = 0; iy < 2; iy++)
            {
                GameObject cone = Cyl(g, "Speaker_" + ix + "_" + iy, 0.25f, 0.01f,
                    new Vector3(-0.17f + ix * 0.34f, 0.23f + iy * 0.34f, -0.192f), SpeakerCone);
                cone.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            }
        }

        // Cabezal
        Box(g, "Head", new Vector3(0.72f, 0.24f, 0.26f), new Vector3(0f, 0.90f, 0f), Tolex);
        Box(g, "HeadPanel", new Vector3(0.72f, 0.06f, 0.02f), new Vector3(0f, 0.92f, -0.135f), Chrome);
        Box(g, "HeadLed", new Vector3(0.018f, 0.018f, 0.01f), new Vector3(0.30f, 0.86f, -0.135f), RecRed);
    }

    private static void BuildMicStand(Transform parent, string name, Vector3 basePos, float height,
                                      Vector3 micPos, Vector3 aimAt)
    {
        Vector3 poleTop = new Vector3(basePos.x, height, basePos.z);

        Rod(parent, name + "_Pole", new Vector3(basePos.x, 0.10f, basePos.z), poleTop, 0.022f, Chrome);
        Tripod(parent, name + "_Base", new Vector3(basePos.x, 0f, basePos.z), 0.28f, 0.018f, Chrome, 0f);
        Rod(parent, name + "_Boom", poleTop, micPos, 0.016f, Chrome);

        Vector3 dir = (aimAt - micPos).normalized;
        Vector3 micEnd = micPos + dir * 0.18f;
        Rod(parent, name + "_Mic", micPos, micEnd, 0.026f, MicBlack);

        GameObject capsule = Prim(PrimitiveType.Sphere, name + "_Capsule", parent, Chrome);
        capsule.transform.position = micEnd;
        capsule.transform.localScale = Vector3.one * 0.032f;
    }

    private static void BuildRack(Transform parent, Vector3 pos)
    {
        // El frente mira hacia -X (hacia el centro de la sala)
        Box(parent, "Rack", new Vector3(0.55f, 1.10f, 0.45f), new Vector3(pos.x, 0.55f, pos.z), Tolex);

        float frontX = pos.x - 0.275f;
        for (int row = 0; row < 4; row++)
        {
            float y = 0.25f + row * 0.25f;
            Box(parent, "Rack_Unit" + row, new Vector3(0.02f, 0.12f, 0.46f), new Vector3(frontX, y, pos.z), Chrome);

            for (int col = 0; col < 3; col++)
            {
                Material led = ((row + col) % 2 == 0) ? LedGreen : LedAmber;
                Box(parent, "Rack_Led" + row + "_" + col, new Vector3(0.012f, 0.015f, 0.015f),
                    new Vector3(frontX - 0.012f, y + 0.03f, pos.z - 0.14f + col * 0.07f), led);
            }
        }
    }

    // ---------------- Luces y ambiente ----------------

    private static void BuildLights(Transform t)
    {
        // Luz principal cálida sobre el kit
        AddSpot(t, "Key_Spot", new Vector3(0f, 2.75f, -0.3f), new Vector3(0f, 0.85f, 0.7f),
            new Color(1f, 0.88f, 0.70f), 30f, 9f, 75f, true);

        // Relleno suave
        AddPoint(t, "Fill_Point", new Vector3(0f, 2.5f, 2.2f), new Color(1f, 0.85f, 0.65f), 8f, 7f);

        // Luces de ambiente sobre la pared del fondo
        AddSpot(t, "Wash_Cool", new Vector3(-2.6f, 2.75f, 3.0f), new Vector3(-0.8f, 1.4f, 3.6f),
            new Color(0.45f, 0.60f, 1f), 12f, 8f, 70f, false);
        AddSpot(t, "Wash_Warm", new Vector3(2.6f, 2.75f, 3.0f), new Vector3(0.8f, 1.4f, 3.6f),
            new Color(1f, 0.55f, 0.25f), 12f, 8f, 70f, false);
    }

    private static void SetupAmbient()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.20f, 0.17f, 0.15f);

        // La luz direccional de la escena base queda muy tenue (las luces del estudio hacen el trabajo)
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type == LightType.Directional)
            {
                Undo.RecordObject(l, "Bajar luz direccional");
                l.intensity = 0.12f;
            }
        }
    }

    private static Light AddSpot(Transform parent, string name, Vector3 pos, Vector3 target, Color color,
                                 float intensity, float range, float angle, bool shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.LookRotation((target - pos).normalized, Vector3.up);

        Light l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.spotAngle = angle;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    private static Light AddPoint(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;

        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    // ---------------- Primitivas ----------------

    private static GameObject Prim(PrimitiveType type, string name, Transform parent, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = mat;
        go.transform.SetParent(parent, false);
        return go;
    }

    private static GameObject Box(Transform parent, string name, Vector3 size, Vector3 localPos, Material mat)
    {
        GameObject go = Prim(PrimitiveType.Cube, name, parent, mat);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        return go;
    }

    // El cilindro de Unity mide 1 de diámetro y 2 de alto con escala 1
    private static GameObject Cyl(Transform parent, string name, float diameter, float height, Vector3 localPos, Material mat)
    {
        GameObject go = Prim(PrimitiveType.Cylinder, name, parent, mat);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        return go;
    }

    // Varilla entre dos puntos (el padre debe estar en el origen, sin rotación ni escala)
    private static GameObject Rod(Transform parent, string name, Vector3 a, Vector3 b, float diameter, Material mat)
    {
        Vector3 dir = b - a;
        float length = dir.magnitude;

        GameObject go = Prim(PrimitiveType.Cylinder, name, parent, mat);
        go.transform.position = (a + b) * 0.5f;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        go.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
        return go;
    }

    private static void Tripod(Transform parent, string name, Vector3 center, float legLength, float legDiameter,
                               Material mat, float startAngleDeg)
    {
        for (int i = 0; i < 3; i++)
        {
            float a = (startAngleDeg + i * 120f) * Mathf.Deg2Rad;
            Vector3 start = center + new Vector3(0f, 0.12f, 0f);
            Vector3 end = center + new Vector3(Mathf.Cos(a) * legLength, 0.012f, Mathf.Sin(a) * legLength);
            Rod(parent, name + "_Leg" + i, start, end, legDiameter, mat);
        }
    }

    // ---------------- Materiales y assets ----------------

    private static Material Mat(string name, Color color, float metallic, float smoothness, Color? emission = null)
    {
        if (MaterialCache.TryGetValue(name, out Material cached) && cached != null) return cached;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        var m = new Material(shader);
        m.name = name;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);

        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        AssetDatabase.CreateAsset(m, GenRoot + "/Materials/" + name + ".mat");
        MaterialCache[name] = m;
        return m;
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            AssetDatabase.CreateFolder(parent, name);
    }
}
