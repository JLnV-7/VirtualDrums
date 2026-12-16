using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class Phase2Setup
{
    private const string Phase1ScenePath = "Assets/Scenes/DrumKit_Phase1.unity";
    private const string Phase2ScenePath = "Assets/Scenes/DrumKit_Phase2.unity";

    [MenuItem("VirtualDrums/Setup Phase 2")]
    public static void Run()
    {
        if (!File.Exists(Phase1ScenePath))
        {
            Phase1Setup.Run();
        }

        var scene = EditorSceneManager.OpenScene(Phase1ScenePath, OpenSceneMode.Single);

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = new Vector3(0f, 1.05f, -0.95f);
            cam.transform.rotation = Quaternion.Euler(38f, 0f, 0f);
        }

        var hitDetectorGo = new GameObject("HitDetector");
        var hitDetector = hitDetectorGo.AddComponent<HitDetector>();

        var mouseInputGo = new GameObject("MouseInput");
        var mouseSource = mouseInputGo.AddComponent<MouseHandSource>();
        {
            var soMouse = new SerializedObject(mouseSource);
            soMouse.FindProperty("detector").objectReferenceValue = hitDetector;
            soMouse.FindProperty("handId").intValue = 0;
            soMouse.ApplyModifiedPropertiesWithoutUndo();
        }

        var zonesGo = new GameObject("Zones");
        var drumZones = zonesGo.AddComponent<DrumZones>();
        ConfigureZones(cam, drumZones, hitDetector);

        EditorSceneManager.SaveScene(scene, Phase2ScenePath);
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(Phase2ScenePath, true),
            new EditorBuildSettingsScene(Phase1ScenePath, true)
        };

        AssetDatabase.SaveAssets();
        Debug.Log("[Phase2Setup] Phase 2 scene created (HitDetector, MouseInput, Zones).");
    }

    private static void ConfigureZones(Camera cam, DrumZones drumZones, HitDetector detector)
    {
        DrumPad[] pads = Object.FindObjectsByType<DrumPad>(FindObjectsSortMode.None);
        string[] orderedIds = { "HiHat", "Snare", "Tom", "Crash" };

        var so = new SerializedObject(drumZones);
        so.FindProperty("detector").objectReferenceValue = detector;
        SerializedProperty zonesProp = so.FindProperty("zones");
        zonesProp.arraySize = orderedIds.Length;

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

            Rect rect = new Rect(0.05f + i * 0.24f, 0.45f, 0.21f, 0.35f);
            if (cam != null && matchedPad != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(matchedPad.transform.position);
                float cx = vp.x;
                float cyTop = 1f - vp.y;
                float w = 0.125f;
                float h = 0.28f;
                rect = new Rect(cx - w * 0.5f, cyTop - h * 0.5f, w, h);
            }

            SerializedProperty elem = zonesProp.GetArrayElementAtIndex(i);
            elem.FindPropertyRelative("name").stringValue = id;
            elem.FindPropertyRelative("area").rectValue = rect;
            elem.FindPropertyRelative("pad").objectReferenceValue = matchedPad;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
