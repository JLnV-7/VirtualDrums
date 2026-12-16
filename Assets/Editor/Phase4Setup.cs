using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Phase4Setup
{
    private const string Phase1ScenePath = "Assets/Scenes/DrumKit_Phase1.unity";
    private const string Phase2ScenePath = "Assets/Scenes/DrumKit_Phase2.unity";
    private const string Phase3ScenePath = "Assets/Scenes/DrumKit_Phase3.unity";
    private const string Phase4ScenePath = "Assets/Scenes/DrumKit_Phase4.unity";

    [MenuItem("VirtualDrums/Setup Phase 4")]
    public static void Run()
    {
        ConfigureVariantAudioClips();

        if (!File.Exists(Phase3ScenePath))
        {
            Phase3Setup.Run();
        }

        var scene = EditorSceneManager.OpenScene(Phase3ScenePath, OpenSceneMode.Single);

        DrumPad[] pads = Object.FindObjectsByType<DrumPad>(FindObjectsSortMode.None);
        foreach (DrumPad pad in pads)
        {
            AssignPadAudioAndFlash(pad);
        }

        AlignZonesAndPads(Camera.main, Object.FindFirstObjectByType<DrumZones>(), pads);

        EditorSceneManager.SaveScene(scene, Phase4ScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(Phase4ScenePath, true),
            new EditorBuildSettingsScene(Phase3ScenePath, true),
            new EditorBuildSettingsScene(Phase2ScenePath, true),
            new EditorBuildSettingsScene(Phase1ScenePath, true)
        };

        AssetDatabase.SaveAssets();
        Debug.Log("[Phase4Setup] Phase 4 scene ready (calibration + soft/hard round-robin audio layers).");
    }

    private static void ConfigureVariantAudioClips()
    {
        if (!Directory.Exists("Assets/Audio/Variants")) return;

        string[] files = Directory.GetFiles("Assets/Audio/Variants", "*.wav");
        foreach (string rawPath in files)
        {
            string path = rawPath.Replace('\\', '/');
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

    private static void AssignPadAudioAndFlash(DrumPad pad)
    {
        string id = pad.PadId;
        if (string.IsNullOrEmpty(id)) return;

        AudioClip baseClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/{id}.wav");
        AudioClip soft1 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{id}_Soft1.wav");
        AudioClip soft2 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{id}_Soft2.wav");
        AudioClip hard1 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{id}_Hard1.wav");
        AudioClip hard2 = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Variants/{id}_Hard2.wav");

        Color flash = id switch
        {
            "HiHat" => new Color(0.2f, 0.9f, 1f, 1f),
            "Snare" => new Color(1f, 0.45f, 0.1f, 1f),
            "Tom" => new Color(0.25f, 1f, 0.45f, 1f),
            "Crash" => new Color(1f, 0.85f, 0.2f, 1f),
            _ => Color.white
        };

        var so = new SerializedObject(pad);
        so.FindProperty("clip").objectReferenceValue = baseClip;
        so.FindProperty("flashColor").colorValue = flash;
        SetClipArray(so.FindProperty("softLayer"), soft1, soft2);
        SetClipArray(so.FindProperty("hardLayer"), hard1, hard2);
        so.ApplyModifiedPropertiesWithoutUndo();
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
        {
            if (clips[i] == null) continue;
            prop.GetArrayElementAtIndex(idx++).objectReferenceValue = clips[i];
        }
    }

    private static void AlignZonesAndPads(Camera cam, DrumZones drumZones, DrumPad[] pads)
    {
        if (drumZones == null) return;

        string[] orderedIds = { "HiHat", "Snare", "Tom", "Crash" };
        var so = new SerializedObject(drumZones);
        SerializedProperty zonesProp = so.FindProperty("zones");
        zonesProp.arraySize = orderedIds.Length;

        float startX = 0.04f;
        float colWidth = 0.23f;

        for (int i = 0; i < orderedIds.Length; i++)
        {
            string id = orderedIds[i];
            DrumPad matched = null;
            for (int p = 0; p < pads.Length; p++)
            {
                if (pads[p].PadId == id) { matched = pads[p]; break; }
            }

            Rect rect = new Rect(startX + i * colWidth, 0.18f, colWidth, 0.78f);
            SerializedProperty elem = zonesProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("name").stringValue = id;
            elem.FindPropertyRelative("area").rectValue = rect;
            elem.FindPropertyRelative("pad").objectReferenceValue = matched;

            if (cam != null && matched != null)
            {
                float depth = Mathf.Max(0.5f,
                    Vector3.Dot(matched.transform.position - cam.transform.position, cam.transform.forward));
                Vector2 c = rect.center;
                matched.transform.position = cam.ViewportToWorldPoint(new Vector3(c.x, 1f - c.y, depth));
            }
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
