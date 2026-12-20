#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GanvestCompany.Editor
{
    public static class BuildGanvestBundle
    {
        private const string EnemyTypeAssetName = "GanvestEnemyType";
        private const string PepePrefabPath = "Assets/ModAssets/GanvestCompany/GanvestPepe.prefab";
        private const string BundleName = "ganvestcompany";

        [MenuItem("Ganvest Company/Build Windows AssetBundle")]
        public static void BuildWindowsAssetBundle()
        {
            string[] guids = AssetDatabase.FindAssets("t:EnemyType");
            string enemyAssetPath = null;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == EnemyTypeAssetName)
                {
                    enemyAssetPath = path;
                    break;
                }
            }

            if (string.IsNullOrEmpty(enemyAssetPath))
            {
                Debug.LogError("Could not find EnemyType asset named 'GanvestEnemyType'. Create it in the Unity project and assign the Ganvest prefab first.");
                return;
            }

            GameObject pepePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PepePrefabPath);
            if (pepePrefab == null)
            {
                Debug.LogError("Could not find GanvestPepe prefab at " + PepePrefabPath + ". Run Ganvest Company > Create or Rebuild Pepe Prefab first.");
                return;
            }
            if (pepePrefab.GetComponent<GanvestPepeAI>() == null || pepePrefab.GetComponent<Unity.Netcode.NetworkObject>() == null)
            {
                Debug.LogError("GanvestPepe prefab is missing GanvestPepeAI or NetworkObject. Rebuild the prefab.");
                return;
            }

            AssetImporter pepeImporter = AssetImporter.GetAtPath(PepePrefabPath);
            if (pepeImporter == null)
            {
                Debug.LogError("Unity could not create an AssetImporter for " + PepePrefabPath);
                return;
            }
            pepeImporter.assetBundleName = BundleName;
            pepeImporter.SaveAndReimport();

            AssetImporter importer = AssetImporter.GetAtPath(enemyAssetPath);
            if (importer == null)
            {
                Debug.LogError("Unity could not create an AssetImporter for " + enemyAssetPath);
                return;
            }

            importer.assetBundleName = BundleName;
            importer.SaveAndReimport();

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outputDirectory = Path.Combine(projectRoot, "BuildOutput", "StandaloneWindows64");
            Directory.CreateDirectory(outputDirectory);

            AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
                outputDirectory,
                BuildAssetBundleOptions.ChunkBasedCompression,
                BuildTarget.StandaloneWindows64);

            string bundlePath = Path.Combine(outputDirectory, BundleName);
            if (manifest == null || !File.Exists(bundlePath))
            {
                Debug.LogError("AssetBundle build failed. Check the Unity Console for errors.");
                return;
            }

            Debug.Log("Ganvest AssetBundle built with GanvestEnemyType and GanvestPepe: " + bundlePath);
            EditorUtility.RevealInFinder(bundlePath);
        }
    }
}
#endif
