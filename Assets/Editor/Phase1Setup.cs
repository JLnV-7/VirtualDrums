using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class Phase1Setup
{
    private const string ScenePath = "Assets/Scenes/DrumKit_Phase1.unity";

    [MenuItem("VirtualDrums/Setup Phase 1")]
    public static void Run()
    {
        ConfigureAudioBestLatency();
        ConfigureAudioClips();
        BuildScene();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Phase1Setup] Phase 1 setup completed.");
    }

    private static void ConfigureAudioBestLatency()
    {
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
        if (assets != null && assets.Length > 0)
        {
            var so = new SerializedObject(assets[0]);
            SerializedProperty dsp = so.FindProperty("m_DSPBufferSize");
            SerializedProperty reqDsp = so.FindProperty("m_RequestedDSPBufferSize");
            if (dsp != null) dsp.intValue = 256;
            if (reqDsp != null) reqDsp.intValue = 256;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        AudioConfiguration cfg = AudioSettings.GetConfiguration();
        if (cfg.dspBufferSize != 256)
        {
            cfg.dspBufferSize = 256;
            AudioSettings.Reset(cfg);
        }
    }

    public static void ConfigureAudioClips()
    {
        string[] clipPaths =
        {
            "Assets/Audio/HiHat.wav",
            "Assets/Audio/Snare.wav",
            "Assets/Audio/Tom.wav",
            "Assets/Audio/Crash.wav"
        };

        foreach (string path in clipPaths)
        {
            if (!File.Exists(path)) continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) continue;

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
    }

    private static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 1.35f, -1.6f);
            cam.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
        }

        Light dirLight = Object.FindFirstObjectByType<Light>();
        if (dirLight != null)
        {
            dirLight.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        var inputManager = new GameObject("InputManager");
        inputManager.AddComponent<DebugKeyboardInput>();

        var drumKit = new GameObject("DrumKit");

        CreatePad(
            drumKit.transform, "Pad_HiHat", "HiHat",
            new Vector3(-0.65f, 0.25f, 0.20f),
            new Vector3(0.35f, 0.015f, 0.35f),
            new Color(0.85f, 0.78f, 0.35f, 1f),
            new Color(0.2f, 0.9f, 1f, 1f),
            "Assets/Audio/HiHat.wav");

        CreatePad(
            drumKit.transform, "Pad_Snare", "Snare",
            new Vector3(-0.22f, 0.05f, 0.00f),
            new Vector3(0.42f, 0.060f, 0.42f),
            new Color(0.90f, 0.90f, 0.92f, 1f),
            new Color(1f, 0.45f, 0.1f, 1f),
            "Assets/Audio/Snare.wav");

        CreatePad(
            drumKit.transform, "Pad_Tom", "Tom",
            new Vector3(0.25f, 0.15f, 0.25f),
            new Vector3(0.38f, 0.070f, 0.38f),
            new Color(0.25f, 0.32f, 0.45f, 1f),
            new Color(0.25f, 1f, 0.45f, 1f),
            "Assets/Audio/Tom.wav");

        CreatePad(
            drumKit.transform, "Pad_Crash", "Crash",
            new Vector3(0.70f, 0.35f, 0.30f),
            new Vector3(0.48f, 0.012f, 0.48f),
            new Color(0.92f, 0.72f, 0.25f, 1f),
            new Color(1f, 0.85f, 0.2f, 1f),
            "Assets/Audio/Crash.wav");

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(ScenePath, true)
        };
    }

    private static void CreatePad(
        Transform parent,
        string objectName,
        string padId,
        Vector3 position,
        Vector3 scale,
        Color baseColor,
        Color emissionColor,
        string clipPath)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = objectName;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;

        Material mat = CreateOrUpdatePadMaterial($"Assets/Materials/Mat_{padId}.mat", baseColor);
        go.GetComponent<Renderer>().sharedMaterial = mat;

        DrumPad pad = go.AddComponent<DrumPad>();
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);

        var so = new SerializedObject(pad);
        so.FindProperty("padId").stringValue = padId;
        so.FindProperty("flashColor").colorValue = emissionColor;
        so.FindProperty("clip").objectReferenceValue = clip;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material CreateOrUpdatePadMaterial(string assetPath, Color baseColor)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(assetPath));
        Shader shader = GraphicsSettings.defaultRenderPipeline != null
            ? GraphicsSettings.defaultRenderPipeline.defaultShader
            : Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        mat.EnableKeyword("_EMISSION");
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
