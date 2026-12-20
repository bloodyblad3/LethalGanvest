#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace GanvestCompany.EditorTools
{
    /// <summary>
    /// Read-only audit for the local LC-ExampleEnemy-derived Unity project.
    /// It does not modify assets. Writes Ganvest_Unity_Audit.txt to the project root.
    /// </summary>
    public static class GanvestPrefabAudit
    {
        private const string ModelFileName = "Ganvest_Cursed_Rigged.fbx";

        [MenuItem("Ganvest Company/Diagnostics/Run Prefab Audit")]
        public static void Run()
        {
            var sb = new StringBuilder(16 * 1024);
            var projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;

            sb.AppendLine("========== GANVEST UNITY PREFAB AUDIT ==========");
            sb.AppendLine("Unity: " + Application.unityVersion);
            sb.AppendLine("Project: " + projectRoot);
            sb.AppendLine("Generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("NOTE: This audit is read-only; no assets were modified.");

            AuditTypes(sb);
            AuditModel(sb);
            AuditPrefabs(sb);
            AuditEnemyTypeAssets(sb);
            AuditPluginDlls(sb);

            var outputPath = Path.Combine(projectRoot, "Ganvest_Unity_Audit.txt");
            File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
            AssetDatabase.Refresh();
            Debug.Log("Ganvest audit completed: " + outputPath);
            EditorUtility.RevealInFinder(outputPath);
        }

        private static void AuditTypes(StringBuilder sb)
        {
            sb.AppendLine("\n--- SCRIPT TYPE RESOLUTION ---");
            AppendType(sb, "GanvestCompany.GanvestEnemyAI");
            AppendType(sb, "ExampleEnemy.ExampleEnemyAI");
            AppendType(sb, "EnemyAI");
            AppendType(sb, "EnemyType");
            AppendType(sb, "ScanNodeProperties");
            AppendType(sb, "EnemyAICollisionDetect");
            AppendType(sb, "MapDot");
            AppendType(sb, "CreatureVoice");
            AppendType(sb, "CreatureSFX");
        }

        private static void AppendType(StringBuilder sb, string fullOrShortName)
        {
            var matches = new List<string>();
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
                catch { continue; }

                foreach (var type in types)
                {
                    if (type == null) continue;
                    if (type.FullName == fullOrShortName || type.Name == fullOrShortName)
                        matches.Add(type.FullName + " [" + assembly.GetName().Name + "]");
                }
            }
            sb.AppendLine(fullOrShortName + ": " + (matches.Count == 0 ? "NOT RESOLVED" : string.Join(" | ", matches.Distinct())));
        }

        private static void AuditModel(StringBuilder sb)
        {
            sb.AppendLine("\n--- GANVEST FBX / ANIMATION CLIPS ---");
            var guids = AssetDatabase.FindAssets("t:Model");
            var paths = guids.Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => string.Equals(Path.GetFileName(p), ModelFileName, StringComparison.OrdinalIgnoreCase))
                .Distinct().ToList();

            if (paths.Count == 0)
            {
                sb.AppendLine("FBX NOT FOUND by expected filename: " + ModelFileName);
                return;
            }

            foreach (var path in paths)
            {
                sb.AppendLine("FBX: " + path);
                var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                foreach (var clip in assets.OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)))
                {
                    var bindings = AnimationUtility.GetCurveBindings(clip);
                    sb.AppendLine(string.Format("CLIP {0}: length={1:F2}s frames={2}-{3} bindings={4}",
                        clip.name, clip.length, clip.frameRate > 0 ? 1 : 0,
                        Mathf.RoundToInt(clip.length * clip.frameRate), bindings.Length));
                    var rootBindings = bindings.Where(b => b.path == "" || b.path.IndexOf("Armature", StringComparison.OrdinalIgnoreCase) >= 0)
                        .Take(12).ToList();
                    foreach (var b in rootBindings)
                        sb.AppendLine("  CURVE: path='" + b.path + "' type=" + b.type.Name + " property='" + b.propertyName + "'");
                }
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null)
                {
                    sb.AppendLine("MODEL IMPORTER: animationType=" + importer.animationType + ", importAnimation=" + importer.importAnimation + ", avatarSetup=" + importer.avatarSetup);
                    foreach (var clip in importer.clipAnimations)
                        sb.AppendLine("  IMPORT CLIP: " + clip.name + " loop=" + clip.loopTime + " start=" + clip.firstFrame + " end=" + clip.lastFrame);
                }
            }
        }

        private static void AuditPrefabs(StringBuilder sb)
        {
            sb.AppendLine("\n--- RELEVANT PREFABS ---");
            var guids = AssetDatabase.FindAssets("t:Prefab");
            var paths = guids.Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p).IndexOf("ExampleEnemy", StringComparison.OrdinalIgnoreCase) >= 0
                         || Path.GetFileNameWithoutExtension(p).IndexOf("Ganvest", StringComparison.OrdinalIgnoreCase) >= 0)
                .Take(30).ToList();

            if (paths.Count == 0)
            {
                sb.AppendLine("No prefab with name containing ExampleEnemy or Ganvest was found.");
                return;
            }

            foreach (var path in paths)
            {
                sb.AppendLine("PREFAB: " + path);
                GameObject root = null;
                try
                {
                    root = PrefabUtility.LoadPrefabContents(path);
                    AppendHierarchy(sb, root.transform, "", 0);
                }
                catch (Exception ex)
                {
                    sb.AppendLine("  ERROR loading prefab: " + ex.GetType().Name + ": " + ex.Message);
                }
                finally
                {
                    if (root != null) PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void AppendHierarchy(StringBuilder sb, Transform transform, string indent, int depth)
        {
            if (depth > 5) return;
            var go = transform.gameObject;
            var components = go.GetComponents<Component>();
            var componentNames = components.Select(c => c == null ? "<MISSING SCRIPT>" : c.GetType().FullName).ToArray();
            sb.AppendLine(indent + go.name + " [tag=" + go.tag + ", layer=" + LayerMask.LayerToName(go.layer) + "]");
            foreach (var name in componentNames) sb.AppendLine(indent + "  - " + name);
            foreach (Transform child in transform) AppendHierarchy(sb, child, indent + "  ", depth + 1);
        }

        private static void AuditEnemyTypeAssets(StringBuilder sb)
        {
            sb.AppendLine("\n--- ENEMYTYPE SCRIPTABLEOBJECT ASSETS ---");
            var guids = AssetDatabase.FindAssets("t:EnemyType");
            if (guids.Length == 0)
            {
                sb.AppendLine("No EnemyType assets found.");
                return;
            }
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                sb.AppendLine(path + " -> " + (asset == null ? "null" : asset.GetType().FullName));
                if (asset != null)
                {
                    var serialized = new SerializedObject(asset);
                    var property = serialized.FindProperty("enemyPrefab");
                    if (property != null)
                        sb.AppendLine("  enemyPrefab=" + (property.objectReferenceValue == null ? "<NULL>" : property.objectReferenceValue.name));
                }
            }
        }

        private static void AuditPluginDlls(StringBuilder sb)
        {
            sb.AppendLine("\n--- PLUGIN DLLS ---");
            var folder = "Assets/Plugins";
            if (!AssetDatabase.IsValidFolder(folder))
            {
                sb.AppendLine("Assets/Plugins folder not found.");
                return;
            }
            foreach (var guid in AssetDatabase.FindAssets("t:DefaultAsset", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    sb.AppendLine(path);
            }
        }
    }
}
#endif
