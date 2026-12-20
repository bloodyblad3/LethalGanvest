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
    [BepInDependency("ainavt.lc.lethalconfig", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class GanvestPlugin : BaseUnityPlugin
    {
        public const string PluginGuid = "com.ganvestcompany.ganvestcompany";
        public const string PluginName = "Ganvest Company";
        public const string PluginVersion = "0.4.0";

        private static GanvestPlugin? _activeInstance;

        internal static AudioClip[] VoiceClips { get; set; } = Array.Empty<AudioClip>();
        internal static AudioClip? AmbientVoiceClip { get; set; }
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
        internal static ConfigEntry<int> LegBreakChancePercent { get; private set; } = null!;
        internal static ConfigEntry<int> SpecialSummonChancePercent { get; private set; } = null!;
        internal static ConfigEntry<int> PepeAttackDamage { get; private set; } = null!;
        internal static ConfigEntry<float> PepeSoundVolume { get; private set; } = null!;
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
            StunDuration = Config.Bind("Combat", "StunDuration", 1.6f,
                "Movement lock duration when Ganvest stuns a player, in seconds (0.3-4.0).");
            StunCooldown = Config.Bind("Combat", "StunCooldown", 12f,
                "Per-player cooldown between Ganvest stuns in seconds.");
            LegBreakChancePercent = Config.Bind("Combat", "LegBreakChancePercent", 10,
                "Chance (0-100%) that a successful Ganvest stun causes a persistent limp until death/revive or return to orbit.");
            SpecialSummonChancePercent = Config.Bind("Minions", "SpecialSummonChancePercent", 50,
                "Chance (0-100%) for the tongue-twister summon on each summon attempt when at least one Pepe slot is free.");
            PepeAttackDamage = Config.Bind("Minions", "PepeAttackDamage", 12,
                "Damage dealt by each Pepe bite (1-50).");
            PepeSoundVolume = Config.Bind("Audio", "PepeSoundVolume", 0.75f,
                "Volume of Pepe's generated spawn, bite and hit sounds (0-1).");
            VoiceVolume = Config.Bind("Audio", "VoiceVolume", 0.95f,
                "Spatial Ganvest voice clip volume (0-1).");

            GanvestRuntimeHost.Initialize(Info.Location, Logger);
        }


        private static void InitializeNetcodePatcher()
        {
            // Required by UnityNetcodePatcher before NetworkPrefabs.RegisterNetworkPrefab.
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                foreach (Type type in assembly.GetTypes())
                {
                    MethodInfo[] methods = type.GetMethods(
                        BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                    foreach (MethodInfo method in methods)
                    {
                        if (!method.IsStatic || method.GetParameters().Length != 0)
                            continue;

                        if (!method.IsDefined(typeof(RuntimeInitializeOnLoadMethodAttribute), false))
                            continue;

                        try
                        {
                            method.Invoke(null, null);
                        }
                        catch (TargetInvocationException exception)
                        {
                            Exception cause = exception.InnerException ?? exception;
                            LoggerInstance?.LogError(
                                $"NetcodePatcher initialization method '{type.FullName}.{method.Name}' failed: {cause.Message}");
                        }
                        catch (Exception exception)
                        {
                            LoggerInstance?.LogError(
                                $"Could not invoke NetcodePatcher initialization method '{type.FullName}.{method.Name}': {exception.Message}");
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                LoggerInstance?.LogError("Could not enumerate NetcodePatcher initialization methods: " + exception.Message);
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
