using UnityEditor;
using UnityEngine;

public static class GanvestFbxImportAudit
{
    private const string FbxPath =
        "Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx";

    [MenuItem("Ganvest Company/Diagnose FBX Animation Import")]
    private static void Diagnose()
    {
        var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;

        if (importer == null)
        {
            Debug.LogError("[Ganvest Audit] ModelImporter not found: " + FbxPath);
            return;
        }

        Debug.Log("========== GANVEST UNITY IMPORT AUDIT ==========");
        Debug.Log("FBX: " + FbxPath);
        Debug.Log("Import Animation: " + importer.importAnimation);
        Debug.Log("Animation Type: " + importer.animationType);

        var customClips = importer.clipAnimations;
        var defaultClips = importer.defaultClipAnimations;

        Debug.Log("CUSTOM CLIPS: " + customClips.Length);
        foreach (var clip in customClips)
        {
            Debug.Log(
                "[CUSTOM] " + clip.name +
                " | Take: " + clip.takeName +
                " | Frames: " + clip.firstFrame + "-" + clip.lastFrame
            );
        }

        Debug.Log("DEFAULT CLIPS: " + defaultClips.Length);
        foreach (var clip in defaultClips)
        {
            Debug.Log(
                "[DEFAULT] " + clip.name +
                " | Take: " + clip.takeName +
                " | Frames: " + clip.firstFrame + "-" + clip.lastFrame
            );
        }

        Debug.Log("========== END GANVEST UNITY IMPORT AUDIT ==========");
    }
}
