using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Phase3Setup
{
    private const string Phase1ScenePath = "Assets/Scenes/DrumKit_Phase1.unity";
    private const string Phase2ScenePath = "Assets/Scenes/DrumKit_Phase2.unity";
    private const string Phase3ScenePath = "Assets/Scenes/DrumKit_Phase3.unity";

    [MenuItem("VirtualDrums/Setup Phase 3")]
    public static void Run()
    {
        if (!File.Exists(Phase2ScenePath))
        {
            Phase2Setup.Run();
        }

        var scene = EditorSceneManager.OpenScene(Phase2ScenePath, OpenSceneMode.Single);

        // Aleja levemente la cámara para que los 4 pads entren cómodos en pantalla
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 1.25f, -1.35f);
            cam.transform.rotation = Quaternion.Euler(38f, 0f, 0f);
        }

        GameObject mouseInput = GameObject.Find("MouseInput");
        if (mouseInput != null)
        {
            mouseInput.SetActive(false);
        }

        HitDetector detector = Object.FindFirstObjectByType<HitDetector>();
        if (detector != null)
        {
            var soDetector = new SerializedObject(detector);
            soDetector.FindProperty("minCutoffHz").floatValue = 2.0f;
            soDetector.FindProperty("speedBeta").floatValue = 4.0f;
            soDetector.FindProperty("derivativeCutoffHz").floatValue = 12f;
            soDetector.FindProperty("downSpeedThreshold").floatValue = 0.8f;
            soDetector.FindProperty("brakeRatio").floatValue = 0.5f;
            soDetector.FindProperty("cooldown").floatValue = 0.10f;
            soDetector.ApplyModifiedPropertiesWithoutUndo();
        }

        DrumZones drumZones = Object.FindFirstObjectByType<DrumZones>();
        if (drumZones != null)
        {
            ConfigureWideWebcamZones(drumZones);
        }

        GameObject udpInput = GameObject.Find("UdpInput");
        if (udpInput == null)
        {
            udpInput = new GameObject("UdpInput");
        }

        UdpHandSource udpSource = udpInput.GetComponent<UdpHandSource>();
        if (udpSource == null)
        {
            udpSource = udpInput.AddComponent<UdpHandSource>();
        }

        var soUdp = new SerializedObject(udpSource);
        soUdp.FindProperty("detector").objectReferenceValue = detector;
        soUdp.FindProperty("port").intValue = 5005;
        soUdp.ApplyModifiedPropertiesWithoutUndo();

        GameObject skeletonOverlay = GameObject.Find("SkeletonOverlay");
        if (skeletonOverlay == null)
        {
            skeletonOverlay = new GameObject("SkeletonOverlay");
        }
        if (skeletonOverlay.GetComponent<HandSkeletonOverlay>() == null)
        {
            skeletonOverlay.AddComponent<HandSkeletonOverlay>();
        }

        EditorSceneManager.SaveScene(scene, Phase3ScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(Phase3ScenePath, true),
            new EditorBuildSettingsScene(Phase2ScenePath, true),
            new EditorBuildSettingsScene(Phase1ScenePath, true)
        };

        AssetDatabase.SaveAssets();
        Debug.Log("[Phase3Setup] Phase 3 scene updated (One Euro Filter, wide zones, full 4-pad framing).");
    }

    private static void ConfigureWideWebcamZones(DrumZones drumZones)
    {
        DrumPad[] pads = Object.FindObjectsByType<DrumPad>(FindObjectsSortMode.None);
        string[] orderedIds = { "HiHat", "Snare", "Tom", "Crash" };

        var so = new SerializedObject(drumZones);
        SerializedProperty zonesProp = so.FindProperty("zones");
        zonesProp.arraySize = orderedIds.Length;

        float startX = 0.04f;
        float colWidth = 0.23f;

        for (int i = 0; i < orderedIds.Length; i++)
        {
            string id = orderedIds[i];
            DrumPad matchedPad = null;
            for (int p = 0; p < pads.Length; p++)
            {
                if (pads[p].PadId == id)
                {
                    matchedPad = pads[p];
                    break;
                }
            }

            SerializedProperty elem = zonesProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("name").stringValue = id;
            elem.FindPropertyRelative("area").rectValue = new Rect(startX + i * colWidth, 0.30f, colWidth, 0.62f);
            elem.FindPropertyRelative("pad").objectReferenceValue = matchedPad;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
