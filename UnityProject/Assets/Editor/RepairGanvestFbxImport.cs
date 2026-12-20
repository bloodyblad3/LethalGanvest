using System.Linq;
using UnityEditor;
using UnityEngine;

public static class RepairGanvestFbxImport
{
    private const string FbxPath =
        "Assets/GanvestCompany/Models/Ganvest_Cursed_Rigged.fbx";

    private static readonly string[] Expected =
    {
        "Attack", "Dance", "Death", "Idle", "Observe",
        "Run", "Stun", "Summon", "Talk", "Walk"
    };

    [MenuItem("Ganvest Company/Repair FBX Animation Clips (10)")]
    private static void Repair()
    {
        var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;

        if (importer == null)
        {
            Debug.LogError("[Ganvest Repair] ModelImporter not found.");
            return;
        }

        var defaults = importer.defaultClipAnimations;

        var missing = Expected
            .Where(name => !defaults.Any(clip =>
                clip.name == name ||
                clip.name.EndsWith("|" + name)))
            .ToArray();

        if (defaults.Length != 10 || missing.Length > 0)
        {
            Debug.LogError(
                "[Ganvest Repair] Unexpected FBX clips. Found: " +
                defaults.Length + ". Missing: " +
                string.Join(", ", missing)
            );
            return;
        }

        Debug.Log("[Ganvest Repair] Restoring all 10 FBX animation clips.");

        importer.clipAnimations = defaults;
        importer.SaveAndReimport();

        var updated = AssetImporter.GetAtPath(FbxPath) as ModelImporter;

        if (updated == null)
        {
            Debug.LogError("[Ganvest Repair] Importer unavailable after reimport.");
            return;
        }

        var clips = updated.clipAnimations;

        Debug.Log("========== GANVEST REPAIR RESULT ==========");
        Debug.Log("CUSTOM CLIPS AFTER REPAIR: " + clips.Length);

        foreach (var clip in clips)
        {
            Debug.Log(
                "[GANVEST CLIP] " + clip.name +
                " | Frames: " + clip.firstFrame + "-" + clip.lastFrame
            );
        }

        Debug.Log("========== END GANVEST REPAIR ==========");

        if (clips.Length == 10)
            Debug.Log("[Ganvest Repair] SUCCESS: all 10 clips configured.");
        else
            Debug.LogError("[Ganvest Repair] Expected 10 clips!");
    }
}
