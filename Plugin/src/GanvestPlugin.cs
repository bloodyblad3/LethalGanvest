using System;
using System.Collections;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using LethalLib.Modules;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.Networking;

namespace GanvestCompany
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(LethalLib.Plugin.ModGUID)]
    public sealed class GanvestPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ganvestcompany.ganvestcompany";
        public const string PluginName = "Ganvest Company";
        public const string PluginVersion = "0.3.0";

        private const string BundleFileName = "ganvestcompany";
        private const string EnemyAssetName = "GanvestEnemyType";
        private const string PepePrefabAssetName = "assets/modassets/ganvestcompany/ganvestpepe.prefab";
        private static GanvestPlugin? _activeInstance;
        private AssetBundle? _assetBundle;

        internal static AudioClip[] VoiceClips { get; private set; } = Array.Empty<AudioClip>();
        internal static GameObject? PepePrefab { get; private set; }
        internal static ConfigEntry<int> SpawnRarity { get; private set; } = null!; 
        internal static ConfigEntry<float> AggressionChance { get; private set; } = null!; 
        internal static ConfigEntry<float> DanceChance { get; private set; } = null!; 
        internal static ConfigEntry<float> WalkSpeed { get; private set; } = null!; 
        internal static ConfigEntry<float> RunSpeed { get; private set; } = null!; 
        internal static ConfigEntry<float> PepeSummonCooldown { get; private set; } = null!;
        internal static ConfigEntry<int> PepeMaxActive { get; private set; } = null!;
        internal static ConfigEntry<float> StunDuration { get; private set; } = null!;
        internal static ConfigEntry<float> StunCooldown { get; private set; } = null!; 
        internal static ConfigEntry<float> VoiceVolume { get; private set; } = null!; 
        internal static ManualLogSource LoggerInstance { get; private set; } = null!; 

        private void Awake()
        {
            if (_activeInstance != null && !ReferenceEquals(_activeInstance, this))
            {
                Logger.LogWarning($"Duplicate {PluginName} component detected. Active DLL: '{_activeInstance.Info.Location}'. Ignoring duplicate from '{Info.Location}'.");
                enabled = false;
                Destroy(this);
                return;
            }

            _activeInstance = this;
            LoggerInstance = Logger;
            Logger.LogInfo($"Loading {PluginName} v{PluginVersion} from '{Info.Location}' (instance {GetInstanceID()}).");
            InitializeNetcodePatcher();

            SpawnRarity = Config.Bind("Spawning", "Rarity", 8,
                "Spawn weight on supported indoor moons. Set to 0 to disable spawning.");
            AggressionChance = Config.Bind("Behaviour", "AggressionChance", 0.68f,
                "Chance (0-1) to begin hunting when a player is within detection range.");
            DanceChance = Config.Bind("Behaviour", "DanceChance", 0.10f,
                "Chance (0-1) to dance during a wandering check when no player is nearby.");
            WalkSpeed = Config.Bind("Behaviour", "WalkSpeed", 2.6f,
                "Movement speed while wandering.");
            RunSpeed = Config.Bind("Behaviour", "RunSpeed", 5.5f,
                "Movement speed while hunting.");
            PepeSummonCooldown = Config.Bind("Minions", "SummonCooldown", 25f,
                "Cooldown between Pepe summoning attempts in seconds.");
            PepeMaxActive = Config.Bind("Minions", "MaxActivePepe", 3,
                "Maximum number of summoned Pepe minions alive at once (1-3).");
            StunDuration = Config.Bind("Combat", "StunDuration", 0.8f,
                "Brief movement stun applied by Ganvest; Ganvest deals no direct damage.");
            StunCooldown = Config.Bind("Combat", "StunCooldown", 12f,
                "Per-player cooldown between Ganvest stuns in seconds.");
            VoiceVolume = Config.Bind("Audio", "VoiceVolume", 0.95f,
                "Spatial voice clip volume (0-1).");

            StartCoroutine(LoadVoiceClips());
            RegisterEnemyFromBundle();
        }

        private static void InitializeNetcodePatcher()
        {
            // Required by UnityNetcodePatcher. Run once before NetworkPrefabs.RegisterNetworkPrefab.
            Assembly assembly = Assembly.GetExecutingAssembly();
            foreach (Type type in assembly.GetTypes())
            {
                MethodInfo[] methods = type.GetMethods(
                    BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                foreach (MethodInfo method in methods)
                {
                    object[] attributes = method.GetCustomAttributes(
                        typeof(RuntimeInitializeOnLoadMethodAttribute), false);
                    if (attributes.Length > 0)
                        method.Invoke(null, null);
                }
            }
        }

        private void RegisterEnemyFromBundle()
        {
            string pluginDirectory = Path.GetDirectoryName(Info.Location) ?? Paths.PluginPath;
            string bundlePath = Path.Combine(pluginDirectory, BundleFileName);

            if (!File.Exists(bundlePath))
            {
                Logger.LogError($"AssetBundle is missing: {bundlePath}. Build it from the Unity project first; Ganvest will not spawn.");
                return;
            }

            _assetBundle = AssetBundle.LoadFromFile(bundlePath);
            if (_assetBundle == null)
            {
                Logger.LogError("Failed to load Ganvest AssetBundle. Check that it was built for Windows and matches the game Unity version.");
                return;
            }

            GameObject? pepePrefab = _assetBundle.LoadAsset<GameObject>(PepePrefabAssetName);
            PepePrefab = pepePrefab;
            if (pepePrefab == null)
            {
                Logger.LogError($"Asset '{PepePrefabAssetName}' was not found in the AssetBundle. Ganvest will load, but cannot summon Pepe until the frog prefab is bundled.");
            }
            else if (pepePrefab.GetComponent<NetworkObject>() == null)
            {
                Logger.LogError($"Prefab '{PepePrefabAssetName}' has no NetworkObject. Pepe summoning is disabled.");
                PepePrefab = null;
            }
            else
            {
                LethalLib.Modules.NetworkPrefabs.RegisterNetworkPrefab(pepePrefab);
                Logger.LogInfo($"Pepe minion network prefab registered successfully (plugin instance {GetInstanceID()}, prefab instance {pepePrefab.GetInstanceID()}).");
            }

            EnemyType enemyType = _assetBundle.LoadAsset<EnemyType>(EnemyAssetName);
            if (enemyType == null || enemyType.enemyPrefab == null)
            {
                Logger.LogError($"Asset '{EnemyAssetName}' or its enemy prefab was not found in the AssetBundle.");
                return;
            }

            if (SpawnRarity.Value <= 0)
            {
                Logger.LogInfo("Spawn rarity is 0; Ganvest registration skipped by configuration.");
                return;
            }

            LethalLib.Modules.NetworkPrefabs.RegisterNetworkPrefab(enemyType.enemyPrefab);
            Enemies.RegisterEnemy(
                enemyType,
                Math.Max(0, SpawnRarity.Value),
                Levels.LevelTypes.All,
                Enemies.SpawnType.Default,
                (TerminalNode)null!,
                (TerminalKeyword)null!);

            Logger.LogInfo("Ganvest enemy registered successfully.");
        }

        private IEnumerator LoadVoiceClips()
        {
            string pluginDirectory = Path.GetDirectoryName(Info.Location) ?? Paths.PluginPath;
            string audioDirectory = Path.Combine(pluginDirectory, "Audio");
            string[] fileNames = { "pepe.wav", "shneine.wav", "fa.wav", "ehali_pepe.wav" };
            AudioClip[] loaded = new AudioClip[fileNames.Length];

            for (int clipIndex = 0; clipIndex < fileNames.Length; clipIndex++)
            {
                string fileName = fileNames[clipIndex];
                string filePath = Path.Combine(audioDirectory, fileName);
                if (!File.Exists(filePath))
                {
                    if (clipIndex < 3)
                        Logger.LogWarning($"Voice clip is missing: {filePath}");
                    else
                        Logger.LogInfo("Optional special Pepe tongue-twister audio is not installed yet (ehali_pepe.wav).");
                    continue;
                }

                string fileUri;
                try
                {
                    fileUri = new Uri(filePath).AbsoluteUri;
                }
                catch (UriFormatException exception)
                {
                    Logger.LogWarning($"Could not create a file URI for '{fileName}': {exception.Message}");
                    continue;
                }

                using (UnityWebRequest request = UnityWebRequestMultimedia.GetAudioClip(fileUri, AudioType.WAV))
                {
                    yield return request.SendWebRequest();
                    if (request.result != UnityWebRequest.Result.Success)
                    {
                        Logger.LogWarning($"Could not load '{fileName}': {request.error}");
                        continue;
                    }

                    AudioClip clip = DownloadHandlerAudioClip.GetContent(request);
                    if (clip == null)
                    {
                        Logger.LogWarning($"Audio loader returned an empty clip for '{fileName}'.");
                        continue;
                    }

                    clip.name = Path.GetFileNameWithoutExtension(fileName);
                    loaded[clipIndex] = clip;
                    Logger.LogInfo($"Loaded voice clip: {fileName}");
                }
            }

            VoiceClips = loaded;
            int loadedCount = 0;
            foreach (AudioClip clip in VoiceClips)
                if (clip != null) loadedCount++;

            if (loadedCount == 0)
                Logger.LogWarning("No voice clips were loaded. Ganvest will be silent until WAV files are installed.");
            else
                Logger.LogInfo($"Loaded {loadedCount}/{fileNames.Length} Ganvest voice clips.");
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_activeInstance, this))
            {
                _activeInstance = null;
                PepePrefab = null;
                VoiceClips = Array.Empty<AudioClip>();
                Logger.LogInfo($"Ganvest plugin instance {GetInstanceID()} released its shared runtime references.");
            }
            else
            {
                Logger.LogInfo($"Ganvest plugin instance {GetInstanceID()} was destroyed without clearing shared state owned by another instance.");
            }

            if (_assetBundle != null)
            {
                _assetBundle.Unload(false);
                _assetBundle = null;
            }
        }
    }
}
