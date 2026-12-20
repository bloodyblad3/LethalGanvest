using System;
using System.Reflection;
using System.IO;
using System.Text;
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
            EnsureBepInExManagerHidden();
            Logger.LogInfo($"Loading {PluginName} v{PluginVersion} from '{Info.Location}' (plugin component {GetInstanceID()}).");
            InitializeNetcodePatcher();

            SpawnRarity = Config.Bind("Spawning", "Rarity", 60,
                "High relative spawn weight for Ganvest on indoor moons. This is a weight, not a percentage; set to 0 to disable spawning.");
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


        private void EnsureBepInExManagerHidden()
        {
            string configPath = Path.Combine(Paths.ConfigPath, "BepInEx.cfg");
            if (!File.Exists(configPath))
            {
                Logger.LogWarning($"Could not verify HideManagerGameObject because BepInEx.cfg was not found: {configPath}");
                return;
            }

            try
            {
                string original = File.ReadAllText(configPath);
                string[] lines = original.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                int sectionStart = -1;
                int sectionEnd = lines.Length;

                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (trimmed.Equals("[Chainloader]", StringComparison.OrdinalIgnoreCase))
                    {
                        sectionStart = i;
                        for (int j = i + 1; j < lines.Length; j++)
                        {
                            string next = lines[j].Trim();
                            if (next.StartsWith("[", StringComparison.Ordinal) && next.EndsWith("]", StringComparison.Ordinal))
                            {
                                sectionEnd = j;
                                break;
                            }
                        }
                        break;
                    }
                }

                if (sectionStart >= 0)
                {
                    for (int i = sectionStart + 1; i < sectionEnd; i++)
                    {
                        string trimmed = lines[i].Trim();
                        if (!trimmed.StartsWith("HideManagerGameObject", StringComparison.OrdinalIgnoreCase))
                            continue;

                        int equals = trimmed.IndexOf('=');
                        if (equals < 0)
                            continue;

                        string value = trimmed.Substring(equals + 1).Split('#')[0].Trim();
                        if (value.Equals("true", StringComparison.OrdinalIgnoreCase))
                        {
                            Logger.LogInfo("BepInEx Chainloader.HideManagerGameObject is already true; BepInEx.cfg was left untouched.");
                            return;
                        }

                        if (!value.Equals("false", StringComparison.OrdinalIgnoreCase))
                        {
                            Logger.LogWarning($"HideManagerGameObject has an unrecognized value '{value}'. BepInEx.cfg was left untouched.");
                            return;
                        }

                        lines[i] = System.Text.RegularExpressions.Regex.Replace(
                            lines[i],
                            @"(HideManagerGameObject\s*=\s*)false",
                            "$1true",
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        WriteBepInExConfigSafely(configPath, string.Join(Environment.NewLine, lines));
                        Logger.LogWarning("Changed BepInEx.cfg: [Chainloader] HideManagerGameObject=false -> true. This setting is read before plugins load; restart the game for it to take effect.");
                        return;
                    }

                    var updated = new System.Collections.Generic.List<string>(lines);
                    updated.Insert(sectionEnd, "HideManagerGameObject = true");
                    WriteBepInExConfigSafely(configPath, string.Join(Environment.NewLine, updated));
                    Logger.LogWarning("Added [Chainloader] HideManagerGameObject=true to BepInEx.cfg. Restart the game for it to take effect.");
                    return;
                }

                var appended = new System.Collections.Generic.List<string>(lines);
                if (appended.Count > 0 && !string.IsNullOrEmpty(appended[appended.Count - 1]))
                    appended.Add(string.Empty);
                appended.Add("[Chainloader]");
                appended.Add("HideManagerGameObject = true");
                WriteBepInExConfigSafely(configPath, string.Join(Environment.NewLine, appended));
                Logger.LogWarning("Added a [Chainloader] section with HideManagerGameObject=true to BepInEx.cfg. Restart the game for it to take effect.");
            }
            catch (Exception exception)
            {
                Logger.LogError("Could not update BepInEx.cfg safely: " + exception.Message);
            }
        }

        private static void WriteBepInExConfigSafely(string configPath, string contents)
        {
            string backupPath = configPath + ".ganvest-backup";
            if (!File.Exists(backupPath))
                File.Copy(configPath, backupPath, false);

            string temporaryPath = configPath + ".ganvest-tmp";
            File.WriteAllText(temporaryPath, contents, new UTF8Encoding(false));
            try
            {
                File.Replace(temporaryPath, configPath, null);
            }
            catch
            {
                File.Copy(temporaryPath, configPath, true);
                File.Delete(temporaryPath);
            }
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
