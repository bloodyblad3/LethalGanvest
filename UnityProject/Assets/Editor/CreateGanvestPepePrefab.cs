#if UNITY_EDITOR
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace GanvestCompany.Editor
{
    /// <summary>
    /// Creates the first playable low-poly Pepe prefab. The primitive model is
    /// deliberately simple and self-contained; it can later be replaced with a
    /// dedicated rig without changing the network/AI script contract.
    /// </summary>
    public static class CreateGanvestPepePrefab
    {
        private const string RootFolder = "Assets/ModAssets/GanvestCompany";
        private const string PrefabPath = RootFolder + "/GanvestPepe.prefab";
        private const string MaterialFolder = RootFolder + "/PepeMaterials";

        [MenuItem("Ganvest Company/Create or Rebuild Pepe Prefab")]
        public static void CreatePrefab()
        {
            EnsureFolder("Assets/ModAssets");
            EnsureFolder(RootFolder);
            EnsureFolder(MaterialFolder);

            // Lethal Company renders with HDRP. Standard/Built-in materials can
            // load from an AssetBundle but remain invisible in the game.
            Shader pepeShader = Shader.Find("HDRP/Lit");
            if (pepeShader == null)
                throw new IOException("HDRP/Lit shader is unavailable. Open the project with the Lethal Company HDRP template/packages before rebuilding Pepe.");

            Material green = LoadOrCreateMaterial("Pepe_Green", new Color(0.15f, 0.63f, 0.20f), pepeShader);
            Material belly = LoadOrCreateMaterial("Pepe_Belly", new Color(0.50f, 0.77f, 0.27f), pepeShader);
            Material dark = LoadOrCreateMaterial("Pepe_Dark", new Color(0.025f, 0.045f, 0.025f), pepeShader);
            Material white = LoadOrCreateMaterial("Pepe_Eyes", new Color(0.93f, 0.91f, 0.75f), pepeShader);
            Material tongue = LoadOrCreateMaterial("Pepe_Tongue", new Color(0.72f, 0.12f, 0.24f), pepeShader);

            GameObject root = new GameObject("GanvestPepe");
            try
            {
                SetEnemyLayerAndTag(root);

                NetworkObject networkObject = root.AddComponent<NetworkObject>();
                NetworkTransform networkTransform = root.AddComponent<NetworkTransform>();
                NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
                CapsuleCollider bodyCollider = root.AddComponent<CapsuleCollider>();
                GanvestPepeAI ai = root.AddComponent<GanvestPepeAI>();

                agent.radius = 0.24f;
                agent.height = 0.58f;
                agent.baseOffset = 0.05f;
                agent.speed = 4.5f;
                agent.acceleration = 18f;
                agent.angularSpeed = 720f;
                agent.stoppingDistance = 0.85f;
                agent.autoBraking = false;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
                agent.updateRotation = true;

                bodyCollider.direction = 1;
                bodyCollider.center = new Vector3(0f, 0.31f, 0f);
                bodyCollider.height = 0.62f;
                bodyCollider.radius = 0.30f;
                bodyCollider.isTrigger = false;

                GameObject visualRoot = new GameObject("VisualRoot");
                visualRoot.transform.SetParent(root.transform, false);
                visualRoot.transform.localPosition = Vector3.zero;

                // Main frog body and belly.
                CreatePrimitive("Body", PrimitiveType.Sphere, visualRoot.transform,
                    new Vector3(0f, 0.31f, 0f), new Vector3(0.38f, 0.25f, 0.34f), green);
                CreatePrimitive("Belly", PrimitiveType.Sphere, visualRoot.transform,
                    new Vector3(0f, 0.26f, 0.205f), new Vector3(0.245f, 0.17f, 0.18f), belly);
                CreatePrimitive("Head", PrimitiveType.Sphere, visualRoot.transform,
                    new Vector3(0f, 0.51f, 0.18f), new Vector3(0.31f, 0.27f, 0.27f), green);
                CreatePrimitive("Mouth", PrimitiveType.Sphere, visualRoot.transform,
                    new Vector3(0f, 0.405f, 0.414f), new Vector3(0.18f, 0.055f, 0.035f), dark);
                CreatePrimitive("Tongue", PrimitiveType.Sphere, visualRoot.transform,
                    new Vector3(0f, 0.392f, 0.444f), new Vector3(0.075f, 0.022f, 0.025f), tongue);

                // Bulging eyes with dark pupils.
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = 0.145f * side;
                    CreatePrimitive(side < 0 ? "Eye.L" : "Eye.R", PrimitiveType.Sphere, visualRoot.transform,
                        new Vector3(x, 0.70f, 0.30f), new Vector3(0.105f, 0.12f, 0.09f), white);
                    CreatePrimitive(side < 0 ? "Pupil.L" : "Pupil.R", PrimitiveType.Sphere, visualRoot.transform,
                        new Vector3(x, 0.70f, 0.378f), new Vector3(0.045f, 0.060f, 0.025f), dark);

                    CreatePrimitive(side < 0 ? "Haunch.L" : "Haunch.R", PrimitiveType.Sphere, visualRoot.transform,
                        new Vector3(0.26f * side, 0.20f, -0.04f), new Vector3(0.16f, 0.14f, 0.22f), green);
                    CreatePrimitive(side < 0 ? "Foot.L" : "Foot.R", PrimitiveType.Sphere, visualRoot.transform,
                        new Vector3(0.29f * side, 0.09f, 0.17f), new Vector3(0.16f, 0.075f, 0.18f), green);

                    CreatePrimitive(side < 0 ? "FrontLeg.L" : "FrontLeg.R", PrimitiveType.Capsule, visualRoot.transform,
                        new Vector3(0.22f * side, 0.18f, 0.24f), new Vector3(0.095f, 0.19f, 0.095f), green,
                        new Vector3(18f, 0f, -18f * side));
                    CreatePrimitive(side < 0 ? "Toes.L" : "Toes.R", PrimitiveType.Sphere, visualRoot.transform,
                        new Vector3(0.25f * side, 0.075f, 0.31f), new Vector3(0.12f, 0.045f, 0.09f), belly);
                }

                // Keep references explicit for auditability. The AI discovers its
                // NavMeshAgent and VisualRoot in Awake, so no Inspector wiring is needed.
                if (networkObject == null || networkTransform == null || agent == null || ai == null)
                    throw new IOException("Unity failed to add one or more required Pepe components.");

                if (File.Exists(PrefabPath))
                {
                    string backup = RootFolder + "/GanvestPepe.backup." + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".prefab";
                    AssetDatabase.CopyAsset(PrefabPath, backup);
                    Debug.Log("Existing Pepe prefab backed up to " + backup);
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("Ganvest Pepe prefab created: " + PrefabPath);
                EditorUtility.DisplayDialog("Ganvest Company", "Pepe prefab created. Rebuild the Windows AssetBundle before making the Release DLL.", "OK");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            if (!string.IsNullOrEmpty(parent))
                AssetDatabase.CreateFolder(parent, name);
        }

        private static Material LoadOrCreateMaterial(string name, Color color, Shader shader)
        {
            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                // Existing project materials were previously created with the
                // Built-in Standard shader. Upgrade them in place to HDRP/Lit.
                material.shader = shader;
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            material.renderQueue = -1;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreatePrimitive(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            Vector3? localEuler = null)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            if (localEuler.HasValue)
                part.transform.localEulerAngles = localEuler.Value;

            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = material;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
                Object.DestroyImmediate(collider);

            SetEnemyLayerAndTag(part);
        }

        private static void SetEnemyLayerAndTag(GameObject target)
        {
            int enemyLayer = LayerMask.NameToLayer("Enemies");
            if (enemyLayer >= 0)
                target.layer = enemyLayer;

            try
            {
                target.tag = "Enemy";
            }
            catch (UnityException)
            {
                // The root capsule and IHittable still work through the component;
                // some stripped Unity templates do not include the Enemy tag.
            }
        }
    }
}
#endif
