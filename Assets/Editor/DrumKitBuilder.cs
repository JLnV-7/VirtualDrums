using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DrumKitBuilder
{
    private const string RootName = "DrumKit_Realistic";
    private const string GenRoot = "Assets/Generated";

    private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();
    private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
    private static readonly List<DrumPad> HitPads = new List<DrumPad>();
    private static readonly List<string> HitNames = new List<string>();
    private static DrumPad kickPad;
    private static DrumPad hatPedalPad;

    // ---------------- Materiales ----------------

    private static Material Wine => Mat("Shell_Wine", new Color(0.40f, 0.04f, 0.07f), 0.35f, 0.90f);
    private static Material BlackChrome => Mat("Shell_BlackChrome", new Color(0.04f, 0.04f, 0.05f), 0.90f, 0.85f);
    private static Material HeadMat => Mat("Drum_Head", new Color(0.93f, 0.90f, 0.82f), 0.00f, 0.30f);
    private static Material Chrome => Mat("Chrome", new Color(0.82f, 0.83f, 0.86f), 1.00f, 0.92f);
    private static Material Brass => Mat("Cymbal_Brass", new Color(0.78f, 0.60f, 0.25f), 1.00f, 0.70f);
    private static Material BlackMetal => Mat("Black_Metal", new Color(0.06f, 0.06f, 0.07f), 0.80f, 0.50f);
    private static Material Felt => Mat("Felt", new Color(0.90f, 0.88f, 0.80f), 0.00f, 0.10f);
    private static Material Leather => Mat("Throne_Seat", new Color(0.05f, 0.05f, 0.05f), 0.00f, 0.35f);
    private static Material Wood => Mat("Floor_Wood", new Color(0.42f, 0.27f, 0.15f), 0.00f, 0.50f);
    private static Material Rug => Mat("Rug", new Color(0.13f, 0.14f, 0.19f), 0.00f, 0.05f);

    // ---------------- Entrada ----------------

    [MenuItem("VirtualDrums/Build Realistic Kit")]
    public static void Build()
    {
        MaterialCache.Clear();
        MeshCache.Clear();
        HitPads.Clear();
        HitNames.Clear();
        kickPad = null;
        hatPedalPad = null;

        EnsureFolder("Assets", "Generated");
        EnsureFolder(GenRoot, "Materials");
        EnsureFolder(GenRoot, "Meshes");

        GameObject previous = GameObject.Find(RootName);
        if (previous != null) Object.DestroyImmediate(previous);

        GameObject oldKit = GameObject.Find("DrumKit");
        if (oldKit != null && oldKit.activeSelf)
        {
            oldKit.SetActive(false);
            Debug.Log("DrumKitBuilder: desactivé el kit viejo 'DrumKit' (no lo borré).");
        }

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build Realistic Kit");

        BuildFloor(root.transform);
        BuildKit(root.transform);
        WireScene();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;

        Debug.Log("DrumKitBuilder: kit armado. Seleccioná el objeto 'Zones' > KitZoneBinder > " +
                  "menú contextual 'Encuadrar y recalcular zonas' para previsualizarlo.");
    }

    // ---------------- Piso y kit ----------------

    private static void BuildFloor(Transform root)
    {
        GameObject floor = Prim(PrimitiveType.Plane, "Floor", root, Wood);
        floor.transform.localPosition = Vector3.zero;
        floor.transform.localScale = new Vector3(0.8f, 1f, 0.8f); // 8 x 8 m

        GameObject rug = Prim(PrimitiveType.Cube, "Rug", root, Rug);
        rug.transform.localPosition = new Vector3(0f, 0.006f, 0.45f);
        rug.transform.localScale = new Vector3(2.6f, 0.012f, 2.4f);
    }

    private static void BuildKit(Transform root)
    {
        Transform kit = new GameObject("Kit").transform;
        kit.SetParent(root, false);

        Color headFlash = new Color(1f, 0.93f, 0.80f);
        Color cymbalFlash = new Color(1f, 0.75f, 0.35f);

        // El baterista está en el origen, mirando hacia +Z

        // ---- Trono ----
        Cyl(kit, "Throne_Seat", 0.36f, 0.09f, new Vector3(0f, 0.47f, -0.10f), Leather);
        Rod(kit, "Throne_Post", new Vector3(0f, 0.05f, -0.10f), new Vector3(0f, 0.46f, -0.10f), 0.05f, Chrome);
        Tripod(kit, "Throne_Base", new Vector3(0f, 0f, -0.10f), 0.32f, 0.03f, BlackMetal, 90f);

        // ---- Bombo 22x18 (el parche de ataque mira al baterista) ----
        GameObject kickHead = BuildDrum(kit, "Kick", 0.56f, 0.46f,
            new Vector3(0f, 0.28f, 0.80f), new Vector3(-90f, 0f, 0f), Wine, 10);
        kickPad = MakePad(kickHead, "Kick", 0.008f, headFlash, 1.5f);
        TryAssignClip(kickPad, false, "kick", "bombo");

        GameObject kickPlate = Box(kit, "KickPedal_Plate", new Vector3(0.09f, 0.012f, 0.22f),
            new Vector3(0.10f, 0.035f, 0.30f), Chrome);
        kickPlate.transform.localEulerAngles = new Vector3(12f, 0f, 0f);
        Rod(kit, "KickBeater_Shaft", new Vector3(0.10f, 0.06f, 0.40f), new Vector3(0.10f, 0.23f, 0.55f), 0.008f, Chrome);
        Ball(kit, "KickBeater_Felt", 0.035f, new Vector3(0.10f, 0.235f, 0.552f), Felt);

        // ---- Redoblante 14x5.5 ----
        Vector3 sn = new Vector3(0f, 0.66f, 0.42f);
        GameObject snareHead = BuildDrum(kit, "Snare", 0.356f, 0.14f, sn, new Vector3(-4f, 0f, 0f), BlackChrome, 8);
        Rod(kit, "SnareStand_Pole", new Vector3(sn.x, 0.10f, sn.z), new Vector3(sn.x, 0.57f, sn.z), 0.028f, Chrome);
        Tripod(kit, "SnareStand_Base", new Vector3(sn.x, 0f, sn.z), 0.30f, 0.02f, Chrome, 90f);
        for (int i = 0; i < 3; i++)
        {
            float a = (90f + i * 120f) * Mathf.Deg2Rad;
            Rod(kit, "SnareStand_Arm" + i, new Vector3(sn.x, 0.57f, sn.z),
                new Vector3(sn.x + Mathf.Cos(a) * 0.14f, 0.60f, sn.z + Mathf.Sin(a) * 0.14f), 0.014f, Chrome);
        }

        // ---- Toms de colgar 12x8 y 13x9 ----
        GameObject tom1Head = BuildDrum(kit, "Tom1", 0.305f, 0.20f,
            new Vector3(-0.17f, 0.86f, 0.70f), new Vector3(-15f, 0f, 0f), Wine, 6);
        GameObject tom2Head = BuildDrum(kit, "Tom2", 0.330f, 0.23f,
            new Vector3(0.19f, 0.86f, 0.70f), new Vector3(-15f, 0f, 0f), Wine, 6);

        Rod(kit, "RackPost", new Vector3(0f, 0.56f, 0.80f), new Vector3(0f, 0.74f, 0.76f), 0.022f, Chrome);
        Rod(kit, "RackBar", new Vector3(-0.17f, 0.74f, 0.76f), new Vector3(0.19f, 0.74f, 0.76f), 0.016f, Chrome);
        Rod(kit, "Tom1_Post", new Vector3(-0.17f, 0.74f, 0.76f), new Vector3(-0.17f, 0.78f, 0.72f), 0.016f, Chrome);
        Rod(kit, "Tom2_Post", new Vector3(0.19f, 0.74f, 0.76f), new Vector3(0.19f, 0.78f, 0.72f), 0.016f, Chrome);

        // ---- Timbal de piso 16x16 con patas ----
        Vector3 ft = new Vector3(0.68f, 0.50f, 0.40f);
        GameObject floorHead = BuildDrum(kit, "FloorTom", 0.41f, 0.40f, ft, new Vector3(-3f, 0f, 0f), Wine, 8);
        for (int i = 0; i < 3; i++)
        {
            float a = (90f + i * 120f) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Rod(kit, "FloorTom_Leg" + i,
                ft + dir * 0.215f + new Vector3(0f, -0.12f, 0f),
                ft + dir * 0.260f + new Vector3(0f, -0.49f, 0f), 0.022f, Chrome);
        }

        // ---- Hi-hat 14" con pedal ----
        Vector3 hh = new Vector3(-0.58f, 0.94f, 0.30f);
        Rod(kit, "HiHat_Pole", new Vector3(hh.x, 0.06f, hh.z), new Vector3(hh.x, hh.y - 0.02f, hh.z), 0.022f, Chrome);
        Tripod(kit, "HiHat_Base", new Vector3(hh.x, 0f, hh.z), 0.30f, 0.018f, Chrome, 20f);

        GameObject hhBottom = AddMesh(kit, "HiHat_Bottom", CymbalMesh(0.356f), hh + new Vector3(0f, -0.025f, 0f), Brass);
        hhBottom.transform.localEulerAngles = new Vector3(180f, 0f, 0f);
        GameObject hhTop = AddMesh(kit, "HiHat_Top", CymbalMesh(0.356f), hh, Brass);
        hhTop.transform.localEulerAngles = new Vector3(-4f, 0f, 0f);
        Ball(kit, "HiHat_Clutch", 0.024f, hh + new Vector3(0f, 0.04f, 0f), Chrome);

        GameObject hhPlate = Box(kit, "HiHatPedal_Plate", new Vector3(0.10f, 0.016f, 0.24f),
            new Vector3(hh.x + 0.04f, 0.05f, 0.14f), Chrome);
        hhPlate.transform.localEulerAngles = new Vector3(14f, 0f, 0f);
        Box(kit, "HiHatPedal_Base", new Vector3(0.12f, 0.01f, 0.28f), new Vector3(hh.x + 0.04f, 0.005f, 0.14f), BlackMetal);
        Rod(kit, "HiHatPedal_Rod", new Vector3(hh.x + 0.04f, 0.08f, 0.20f), new Vector3(hh.x, 0.30f, hh.z), 0.012f, Chrome);
        hatPedalPad = MakePad(hhPlate, "HiHatPedal", 0.010f, cymbalFlash, 1.0f);
        TryAssignClip(hatPedalPad, false, "hihatpedal", "pedal", "chick");

        // ---- Platos con soporte de boom ----
        GameObject crash = BuildCymbalOnStand(kit, "Crash", 0.43f, new Vector3(-0.45f, 1.25f, 0.82f),
            new Vector3(-8f, 0f, 5f), new Vector2(-0.28f, 0.30f));
        GameObject ride = BuildCymbalOnStand(kit, "Ride", 0.51f, new Vector3(0.48f, 1.18f, 0.95f),
            new Vector3(-8f, 0f, -4f), new Vector2(0.30f, 0.30f));

        // ---- Registro de las piezas que se tocan con las manos (el orden define la prioridad) ----
        HitPad("HiHat", hhTop, 0.004f, cymbalFlash, 1.2f, true, "hihat", "hi-hat", "hi_hat", "hat");
        HitPad("Snare", snareHead, 0.006f, headFlash, 1.5f, true, "snare", "redoblante");
        HitPad("Tom1", tom1Head, 0.006f, headFlash, 1.5f, false, "tom1", "tom_1", "tom");
        HitPad("Tom2", tom2Head, 0.006f, headFlash, 1.5f, false, "tom2", "tom_2", "tom");
        HitPad("FloorTom", floorHead, 0.006f, headFlash, 1.5f, false, "floortom", "floor", "tom");
        HitPad("Crash", crash, 0.004f, cymbalFlash, 1.2f, true, "crash");
        HitPad("Ride", ride, 0.004f, cymbalFlash, 1.2f, false, "ride");
    }

    private static void HitPad(string zoneName, GameObject go, float sink, Color flash, float flashIntensity,
                               bool assignVariants, params string[] clipKeys)
    {
        DrumPad pad = MakePad(go, zoneName, sink, flash, flashIntensity);
        HitPads.Add(pad);
        HitNames.Add(zoneName);
        TryAssignClip(pad, assignVariants, clipKeys);
    }

    private static DrumPad MakePad(GameObject go, string padId, float sink, Color flash, float flashIntensity)
    {
        DrumPad pad = go.AddComponent<DrumPad>();

        var so = new SerializedObject(pad);
        so.FindProperty("padId").stringValue = padId;
        so.FindProperty("sinkDistance").floatValue = sink;
        so.FindProperty("flashColor").colorValue = flash;
        so.FindProperty("flashIntensity").floatValue = flashIntensity;
        so.ApplyModifiedProperties();

        return pad;
    }

    // ---------------- Piezas ----------------

    // Devuelve el objeto del parche de ataque (el que se toca)
    private static GameObject BuildDrum(Transform parent, string name, float diameter, float depth,
                                        Vector3 pos, Vector3 euler, Material shellMat, int lugs)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localEulerAngles = euler;

        const float headThickness = 0.008f;

        Cyl(g.transform, name + "_Shell", diameter, depth, Vector3.zero, shellMat);

        GameObject batter = Cyl(g.transform, name + "_Head", diameter * 0.99f, headThickness,
            new Vector3(0f, depth / 2f + headThickness / 2f, 0f), HeadMat);
        Cyl(g.transform, name + "_ResoHead", diameter * 0.99f, headThickness,
            new Vector3(0f, -depth / 2f - headThickness / 2f, 0f), HeadMat);

        Mesh hoop = Torus(diameter / 2f + 0.003f, 0.0045f);
        AddMesh(g.transform, name + "_HoopTop", hoop, new Vector3(0f, depth / 2f + headThickness, 0f), Chrome);
        AddMesh(g.transform, name + "_HoopBottom", hoop, new Vector3(0f, -depth / 2f - headThickness, 0f), Chrome);

        float lugRadius = diameter / 2f + 0.009f;
        float lugHeight = Mathf.Min(0.07f, depth * 0.55f);
        for (int i = 0; i < lugs; i++)
        {
            float a = i * 2f * Mathf.PI / lugs;
            GameObject lug = Box(g.transform, name + "_Lug" + i, new Vector3(0.014f, lugHeight, 0.014f),
                new Vector3(Mathf.Cos(a) * lugRadius, 0f, Mathf.Sin(a) * lugRadius), Chrome);
            lug.transform.localEulerAngles = new Vector3(0f, -a * Mathf.Rad2Deg, 0f);
        }

        return batter;
    }

    private static GameObject BuildCymbalOnStand(Transform parent, string name, float diameter, Vector3 pos,
                                                 Vector3 tiltEuler, Vector2 baseOffsetXZ)
    {
        GameObject cymbal = AddMesh(parent, name, CymbalMesh(diameter), pos, Brass);
        cymbal.transform.localEulerAngles = tiltEuler;

        Ball(parent, name + "_WingNut", 0.026f, pos + new Vector3(0f, 0.045f, 0f), Chrome);

        Vector3 basePos = new Vector3(pos.x + baseOffsetXZ.x, 0f, pos.z + baseOffsetXZ.y);
        Vector3 poleTop = new Vector3(basePos.x, pos.y - 0.14f, basePos.z);

        Rod(parent, name + "_Pole", new Vector3(basePos.x, 0.10f, basePos.z), poleTop, 0.025f, Chrome);
        Rod(parent, name + "_Boom", poleTop, pos + new Vector3(0f, -0.02f, 0f), 0.016f, Chrome);
        Tripod(parent, name + "_Base", new Vector3(basePos.x, 0f, basePos.z), 0.34f, 0.02f, Chrome, 30f);

        return cymbal;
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

    // El cilindro de Unity mide 1 de diámetro y 2 de alto con escala 1
    private static GameObject Cyl(Transform parent, string name, float diameter, float height, Vector3 localPos, Material mat)
    {
        GameObject go = Prim(PrimitiveType.Cylinder, name, parent, mat);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
        return go;
    }

    private static GameObject Box(Transform parent, string name, Vector3 size, Vector3 localPos, Material mat)
    {
        GameObject go = Prim(PrimitiveType.Cube, name, parent, mat);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        return go;
    }

    private static GameObject Ball(Transform parent, string name, float diameter, Vector3 localPos, Material mat)
    {
        GameObject go = Prim(PrimitiveType.Sphere, name, parent, mat);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * diameter;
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

    private static GameObject AddMesh(Transform parent, string name, Mesh mesh, Vector3 localPos, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ---------------- Mallas ----------------

    private static Mesh Torus(float majorRadius, float minorRadius)
    {
        string key = "Torus_R" + Mathf.RoundToInt(majorRadius * 1000f) + "_r" + Mathf.RoundToInt(minorRadius * 10000f);

        return GetMesh(key, () =>
        {
            const int sides = 12;
            var profile = new List<Vector2>();
            for (int k = 0; k <= sides; k++)
            {
                float th = -2f * Mathf.PI * k / sides; // sentido horario: normales hacia afuera
                profile.Add(new Vector2(majorRadius + minorRadius * Mathf.Cos(th), minorRadius * Mathf.Sin(th)));
            }
            return Revolve(profile, 40, true);
        });
    }

    private static Mesh CymbalMesh(float diameter)
    {
        string key = "Cymbal_D" + Mathf.RoundToInt(diameter * 1000f);

        return GetMesh(key, () =>
        {
            float R = diameter * 0.5f;
            float bellR = R * 0.17f;
            float bellH = R * 0.20f;
            float droop = R * 0.07f;
            const float thickness = 0.0025f;

            // Superficie superior: campana y arco que cae hacia el borde
            var top = new List<Vector2>
            {
                new Vector2(0f, bellH),
                new Vector2(bellR * 0.50f, bellH * 0.97f),
                new Vector2(bellR * 0.85f, bellH * 0.78f),
                new Vector2(bellR, bellH * 0.25f),
                new Vector2(bellR * 1.2f, 0f)
            };

            const int bowSteps = 8;
            for (int k = 1; k <= bowSteps; k++)
            {
                float u = k / (float)bowSteps;
                top.Add(new Vector2(Mathf.Lerp(bellR * 1.2f, R, u), -droop * u * u));
            }

            // Perfil completo: arriba hacia afuera, canto, y abajo hacia adentro
            var profile = new List<Vector2>(top);
            for (int i = top.Count - 1; i >= 0; i--)
                profile.Add(new Vector2(top[i].x, top[i].y - thickness));

            return Revolve(profile, 64, false);
        });
    }

    // Revolución de un perfil (r, y) alrededor del eje Y.
    // El perfil debe recorrerse de modo que la normal quede a su izquierda.
    private static Mesh Revolve(List<Vector2> p, int segments, bool closed)
    {
        int count = p.Count;
        int cols = segments + 1;
        int ring = closed ? count - 1 : count; // puntos únicos (el último repite al primero si es cerrado)

        var verts = new Vector3[count * cols];
        var norms = new Vector3[count * cols];
        var uvs = new Vector2[count * cols];
        var tris = new List<int>();

        for (int i = 0; i < count; i++)
        {
            int k = closed ? i % ring : i;
            Vector2 prev = closed ? p[(k - 1 + ring) % ring] : p[Mathf.Max(k - 1, 0)];
            Vector2 next = closed ? p[(k + 1) % ring] : p[Mathf.Min(k + 1, count - 1)];
            Vector2 tangent = next - prev;
            Vector2 n = new Vector2(-tangent.y, tangent.x).normalized;

            for (int j = 0; j < cols; j++)
            {
                float phi = 2f * Mathf.PI * j / segments;
                float c = Mathf.Cos(phi);
                float s = Mathf.Sin(phi);
                int idx = i * cols + j;

                verts[idx] = new Vector3(p[i].x * c, p[i].y, p[i].x * s);
                norms[idx] = new Vector3(n.x * c, n.y, n.x * s);
                uvs[idx] = new Vector2((float)j / segments, (float)i / (count - 1));
            }
        }

        for (int i = 0; i < count - 1; i++)
        {
            for (int j = 0; j < segments; j++)
            {
                int a = i * cols + j;
                int b = (i + 1) * cols + j;
                int c = a + 1;
                int d = b + 1;

                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }

        var mesh = new Mesh();
        mesh.vertices = verts;
        mesh.normals = norms;
        mesh.uv = uvs;
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh GetMesh(string key, System.Func<Mesh> factory)
    {
        if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

        Mesh mesh = factory();
        mesh.name = key;
        AssetDatabase.CreateAsset(mesh, GenRoot + "/Meshes/" + key + ".asset");
        MeshCache[key] = mesh;
        return mesh;
    }

    // ---------------- Materiales y assets ----------------

    private static Material Mat(string name, Color color, float metallic, float smoothness)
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
        m.EnableKeyword("_EMISSION");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        AssetDatabase.CreateAsset(m, GenRoot + "/Materials/" + name + ".mat");
        MaterialCache[name] = m;
        return m;
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name))
            AssetDatabase.CreateFolder(parent, name);
    }

    // Busca en el proyecto un sample cuyo nombre coincida (primero exacto, luego por subcadena, evitando Variants para el base)
    private static void TryAssignClip(DrumPad pad, bool assignVariants, params string[] keys)
    {
        string[] guids = AssetDatabase.FindAssets("t:AudioClip");
        AudioClip matched = null;

        // 1) Coincidencia exacta por nombre de archivo fuera de /Variants/
        foreach (string key in keys)
        {
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.IndexOf("/Variants/", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (file == key)
                {
                    matched = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (matched != null) break;
                }
            }
            if (matched != null) break;
        }

        // 2) Respaldo por subcadena fuera de /Variants/
        if (matched == null)
        {
            foreach (string key in keys)
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.IndexOf("/Variants/", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                    if (!file.Contains(key)) continue;

                    matched = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (matched != null) break;
                }
                if (matched != null) break;
            }
        }

        var so = new SerializedObject(pad);
        if (matched != null)
        {
            so.FindProperty("clip").objectReferenceValue = matched;
        }
        else
        {
            Debug.Log("DrumKitBuilder: no encontré un sample para '" + pad.name + "'. Asignalo a mano en el campo Clip.");
        }

        if (assignVariants && !string.IsNullOrEmpty(pad.PadId))
        {
            AudioClip soft1 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{pad.PadId}_Soft1.wav");
            AudioClip soft2 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{pad.PadId}_Soft2.wav");
            AudioClip hard1 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{pad.PadId}_Hard1.wav");
            AudioClip hard2 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{pad.PadId}_Hard2.wav");
            SetClipArray(so.FindProperty("softLayer"), soft1, soft2);
            SetClipArray(so.FindProperty("hardLayer"), hard1, hard2);
        }

        so.ApplyModifiedProperties();
    }

    private static void SetClipArray(SerializedProperty prop, params AudioClip[] clips)
    {
        if (prop == null) return;
        int count = 0;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null) count++;
        prop.arraySize = count;
        int idx = 0;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null)
                prop.GetArrayElementAtIndex(idx++).objectReferenceValue = clips[i];
    }

    // ---------------- Conexión con la escena ----------------

    private static void WireScene()
    {
        // Zonas: una por pad, en el orden de prioridad
        DrumZones zones = Object.FindFirstObjectByType<DrumZones>();
        if (zones == null) zones = new GameObject("Zones").AddComponent<DrumZones>();

        var zso = new SerializedObject(zones);

        HitDetector detector = Object.FindFirstObjectByType<HitDetector>();
        if (detector != null) zso.FindProperty("detector").objectReferenceValue = detector;

        SerializedProperty arr = zso.FindProperty("zones");
        arr.arraySize = HitPads.Count;
        for (int i = 0; i < HitPads.Count; i++)
        {
            SerializedProperty e = arr.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("name").stringValue = HitNames[i];
            e.FindPropertyRelative("pad").objectReferenceValue = HitPads[i];
            e.FindPropertyRelative("area").rectValue = new Rect(0.1f, 0.1f, 0.2f, 0.2f); // lo recalcula el binder
        }
        zso.ApplyModifiedProperties();

        // Binder: zonas a partir del kit
        KitZoneBinder binder = zones.GetComponent<KitZoneBinder>();
        if (binder == null) binder = zones.gameObject.AddComponent<KitZoneBinder>();

        Camera cam = Camera.main;
        var bso = new SerializedObject(binder);
        bso.FindProperty("zones").objectReferenceValue = zones;
        if (cam != null) bso.FindProperty("cam").objectReferenceValue = cam;
        bso.ApplyModifiedProperties();

        // Cámara en el trono
        if (cam != null)
        {
            Undo.RecordObject(cam.transform, "Posicionar cámara");
            cam.transform.position = new Vector3(0f, 1.38f, -0.45f);
            cam.transform.rotation = Quaternion.Euler(24f, 0f, 0f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
        }
        else
        {
            Debug.LogWarning("DrumKitBuilder: no encontré la cámara principal (tag MainCamera).");
        }

        // El mapper de la versión anterior ya no se usa
        foreach (MonoBehaviour mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
        {
            if (mb != null && mb.GetType().Name == "PadWorldMapper") mb.enabled = false;
        }

        // Pedales (bombo y pedal de hi-hat)
        System.Type pedalsType = FindType("FootPedals");
        if (pedalsType != null)
        {
            Component pedals = Object.FindFirstObjectByType(pedalsType) as Component;
            if (pedals == null) pedals = new GameObject("Pedals").AddComponent(pedalsType);

            var pso = new SerializedObject(pedals);
            SerializedProperty kick = pso.FindProperty("kickPad");
            if (kick != null) kick.objectReferenceValue = kickPad;
            SerializedProperty hat = pso.FindProperty("hiHatPedalPad");
            if (hat != null) hat.objectReferenceValue = hatPedalPad;
            pso.ApplyModifiedProperties();
        }
        else
        {
            Debug.LogWarning("DrumKitBuilder: no encontré el script FootPedals. Creálo (mensaje anterior) y " +
                             "arrastrale a mano los pads KickPad (Kick_Head) y el pedal del hi-hat.");
        }
    }

    private static System.Type FindType(string typeName)
    {
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            System.Type t = asm.GetType(typeName);
            if (t != null) return t;
        }
        return null;
    }
}
