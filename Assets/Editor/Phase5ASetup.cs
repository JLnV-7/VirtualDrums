using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Phase5ASetup
{
    private const string Phase4ScenePath = "Assets/Scenes/DrumKit_Phase4.unity";
    private const string Phase5AScenePath = "Assets/Scenes/DrumKit_Phase5A.unity";
    private const string VolumeProfilePath = "Assets/Settings/Phase5AVolumeProfile.asset";

    [MenuItem("VirtualDrums/Setup Phase 5A")]
    public static void Run()
    {
        ConfigureAudioFile("Assets/Audio/Kick.wav");
        ConfigureAudioFile("Assets/Audio/HiHatPedal.wav");

        if (!File.Exists(Phase4ScenePath))
        {
            Phase4Setup.Run();
        }

        var scene = EditorSceneManager.OpenScene(Phase4ScenePath, OpenSceneMode.Single);

        // 1) Cámara: fondo oscuro sólido + ángulo 45° hacia abajo + post-procesado URP
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.035f, 0.045f, 0.085f, 1f);
            cam.transform.position = new Vector3(0f, 1.45f, -1.25f);
            cam.transform.rotation = Quaternion.Euler(45f, 0f, 0f);

            if (!cam.TryGetComponent<UniversalAdditionalCameraData>(out var camData))
            {
                camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            }
            camData.renderPostProcessing = true;
            EditorUtility.SetDirty(camData);
            EditorUtility.SetDirty(cam);
        }

        // 2) Materiales más definidos y platillos metálicos
        DrumPad[] existingPads = Object.FindObjectsByType<DrumPad>(FindObjectsSortMode.None);
        foreach (DrumPad pad in existingPads)
        {
            PolishPadMaterial(pad);
        }

        // 3) Bombo (Kick) y pedal de Hi-Hat fuera de las zonas
        GameObject drumKit = GameObject.Find("DrumKit");
        Transform parent = drumKit != null ? drumKit.transform : null;

        DrumPad kickPad = EnsureExtraPad(
            parent, "Pad_Kick", "Kick",
            new Vector3(0f, -0.35f, -0.15f),
            new Vector3(0.48f, 0.08f, 0.48f),
            new Color(0.75f, 0.14f, 0.18f, 1f),
            new Color(1f, 0.25f, 0.2f, 1f),
            0.25f, 0.75f,
            "Assets/Audio/Kick.wav");

        DrumPad hiHatPedalPad = EnsureExtraPad(
            parent, "Pad_HiHatPedal", "HiHatPedal",
            new Vector3(-0.48f, -0.35f, -0.15f),
            new Vector3(0.14f, 0.03f, 0.24f),
            new Color(0.28f, 0.34f, 0.42f, 1f),
            new Color(0.2f, 0.9f, 1f, 1f),
            0.1f, 0.5f,
            "Assets/Audio/HiHatPedal.wav");

        // 4) PadMapper
        DrumZones zones = Object.FindFirstObjectByType<DrumZones>();
        if (zones != null)
        {
            var soZones = new SerializedObject(zones);
            SerializedProperty syncProp = soZones.FindProperty("syncPadsToZones");
            if (syncProp != null) syncProp.boolValue = false;
            soZones.ApplyModifiedPropertiesWithoutUndo();
        }

        GameObject mapperGo = GameObject.Find("PadMapper");
        if (mapperGo == null) mapperGo = new GameObject("PadMapper");
        PadWorldMapper mapper = mapperGo.GetComponent<PadWorldMapper>();
        if (mapper == null) mapper = mapperGo.AddComponent<PadWorldMapper>();
        {
            var soMapper = new SerializedObject(mapper);
            soMapper.FindProperty("zones").objectReferenceValue = zones;
            soMapper.FindProperty("cam").objectReferenceValue = cam;
            soMapper.FindProperty("fill").floatValue = 0.8f;
            soMapper.ApplyModifiedPropertiesWithoutUndo();
        }

        // 5) Pedals (Espacio = Bombo, Shift izq = Pedal Hi-Hat)
        GameObject pedalsGo = GameObject.Find("Pedals");
        if (pedalsGo == null) pedalsGo = new GameObject("Pedals");
        FootPedals pedals = pedalsGo.GetComponent<FootPedals>();
        if (pedals == null) pedals = pedalsGo.AddComponent<FootPedals>();
        {
            var soPedals = new SerializedObject(pedals);
            soPedals.FindProperty("kickPad").objectReferenceValue = kickPad;
            soPedals.FindProperty("hiHatPedalPad").objectReferenceValue = hiHatPedalPad;
            soPedals.ApplyModifiedPropertiesWithoutUndo();
        }

        // 6) Esqueleto más fino
        HandSkeletonOverlay skeleton = Object.FindFirstObjectByType<HandSkeletonOverlay>();
        if (skeleton != null)
        {
            var soSkel = new SerializedObject(skeleton);
            soSkel.FindProperty("lineWidth").floatValue = 2f;
            soSkel.FindProperty("pointSize").floatValue = 5f;
            soSkel.ApplyModifiedPropertiesWithoutUndo();
        }

        // 7) Post-procesado URP: Bloom + Vignette
        SetupPostProcessing();

        EditorSceneManager.SaveScene(scene, Phase5AScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(Phase5AScenePath, true),
            new EditorBuildSettingsScene(Phase4ScenePath, true),
            new EditorBuildSettingsScene("Assets/Scenes/DrumKit_Phase3.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/DrumKit_Phase2.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/DrumKit_Phase1.unity", true)
        };

        AssetDatabase.SaveAssets();
        Debug.Log("[Phase5ASetup] Phase 5A scene created (PadWorldMapper, FootPedals, metallic visuals, Bloom+Vignette).");
    }

    private static void ConfigureAudioFile(string path)
    {
        if (!File.Exists(path)) return;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;

        importer.forceToMono = true;
        importer.loadInBackground = false;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        importer.defaultSampleSettings = settings;

        var so = new SerializedObject(importer);
        SerializedProperty preload = so.FindProperty("m_DefaultSettings.preloadAudioData");
        if (preload != null)
        {
            preload.boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        importer.SaveAndReimport();
    }

    private static void PolishPadMaterial(DrumPad pad)
    {
        Renderer rend = pad.GetComponent<Renderer>();
        if (rend == null || rend.sharedMaterial == null) return;
        Material mat = rend.sharedMaterial;

        switch (pad.PadId)
        {
            case "HiHat":
                SetMatProps(mat, new Color(0.88f, 0.78f, 0.34f, 1f), 0.85f, 0.85f);
                break;
            case "Crash":
                SetMatProps(mat, new Color(0.95f, 0.72f, 0.22f, 1f), 0.90f, 0.88f);
                break;
            case "Snare":
                SetMatProps(mat, new Color(0.92f, 0.93f, 0.96f, 1f), 0.15f, 0.45f);
                break;
            case "Tom":
                SetMatProps(mat, new Color(0.18f, 0.38f, 0.75f, 1f), 0.15f, 0.50f);
                break;
        }
    }

    private static void SetMatProps(Material mat, Color color, float metallic, float smoothness)
    {
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(mat);
    }

    private static DrumPad EnsureExtraPad(
        Transform parent,
        string objectName,
        string padId,
        Vector3 position,
        Vector3 scale,
        Color baseColor,
        Color flashColor,
        float metallic,
        float smoothness,
        string clipPath)
    {
        GameObject go = GameObject.Find(objectName);
        if (go == null)
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = objectName;
        }
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = scale;

        string matPath = $"Assets/Materials/Mat_{padId}.mat";
        Shader shader = GraphicsSettings.defaultRenderPipeline != null
            ? GraphicsSettings.defaultRenderPipeline.defaultShader
            : Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        SetMatProps(mat, baseColor, metallic, smoothness);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);

        go.GetComponent<Renderer>().sharedMaterial = mat;

        DrumPad pad = go.GetComponent<DrumPad>();
        if (pad == null) pad = go.AddComponent<DrumPad>();

        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        var so = new SerializedObject(pad);
        so.FindProperty("padId").stringValue = padId;
        so.FindProperty("clip").objectReferenceValue = clip;
        so.FindProperty("flashColor").colorValue = flashColor;
        so.ApplyModifiedPropertiesWithoutUndo();
        return pad;
    }

    private static void SetupPostProcessing()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);
        }

        if (!profile.TryGet(out Bloom bloom))
        {
            bloom = profile.Add<Bloom>(true);
        }
        bloom.threshold.overrideState = true;
        bloom.threshold.value = 0.85f;
        bloom.intensity.overrideState = true;
        bloom.intensity.value = 0.9f;
        bloom.scatter.overrideState = true;
        bloom.scatter.value = 0.65f;

        if (!profile.TryGet(out Vignette vignette))
        {
            vignette = profile.Add<Vignette>(true);
        }
        vignette.intensity.overrideState = true;
        vignette.intensity.value = 0.28f;
        vignette.smoothness.overrideState = true;
        vignette.smoothness.value = 0.45f;

        EditorUtility.SetDirty(profile);

        GameObject volGo = GameObject.Find("Global Volume");
        if (volGo == null) volGo = new GameObject("Global Volume");
        Volume vol = volGo.GetComponent<Volume>();
        if (vol == null) vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;
    }
}
