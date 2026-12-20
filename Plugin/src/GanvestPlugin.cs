using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace GanvestCompany
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInDependency(LethalLib.Plugin.ModGUID)]
    public sealed class GanvestPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ganvestcompany.ganvestcompany";
        public const string PluginName = "Ganvest Company";
        public const string PluginVersion = "0.3.1";

        private static GanvestPlugin? _activeInstance;

        internal static AudioClip[] VoiceClips { get; set; } = Array.Empty<AudioClip>();
        internal static AudioClip[] RandomPhraseClips { get; set; } = Array.Empty<AudioClip>();
        internal static GameObject? PepePrefab { get; set; }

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
            Logger.LogInfo($"Loading {PluginName} v{PluginVersion} from '{Info.Location}' (plugin component {GetInstanceID()}).");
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

            GanvestRuntimeHost.Initialize(Info.Location, Logger);
        }

        private static void InitializeNetcodePatcher()
        {
            // Required by UnityNetcodePatcher before NetworkPrefabs.RegisterNetworkPrefab.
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

        private void OnDestroy()
        {
            if (ReferenceEquals(_activeInstance, this))
            {
                _activeInstance = null;
                Logger.LogInfo($"Ganvest plugin component {GetInstanceID()} was destroyed; the isolated persistent runtime host retains the AssetBundle and audio references.");
            }
        }
    }
}
