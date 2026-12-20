using System;
using System.Collections;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;

namespace GanvestCompany
{
    /// <summary>
    /// Owns Ganvest's long-lived Unity resources independently from BepInEx's
    /// Manager GameObject. Some games destroy that manager during early scene
    /// cleanup; this isolated root survives without changing global BepInEx
    /// settings or affecting other plugins.
    /// </summary>
    internal sealed class GanvestRuntimeHost : MonoBehaviour
    {
        private const string BundleFileName = "ganvestcompany";
        private const string EnemyAssetName = "GanvestEnemyType";
        private const string PepePrefabAssetName = "assets/modassets/ganvestcompany/ganvestpepe.prefab";

        private static readonly string[][] VoiceFileCandidates =
        {
            new[] { "fa.wav" },
            new[] { "pepe.wav" },
            new[] { "shneine.wav", "sheine.wav", "shene.wav" },
            new[] { "watafa.wav" },
            new[] { "ehal-pepe-rmx.wav", "tongue_twister.wav", "ehali_pepe.wav" }
        };

        internal static GanvestRuntimeHost? Instance { get; private set; }

        private AssetBundle? _assetBundle;
        private ManualLogSource? _logger;
        private string _pluginDirectory = string.Empty;
        private bool _initialized;

        internal static void Initialize(string pluginAssemblyPath, ManualLogSource logger)
        {
            if (Instance != null)
            {
                Instance.InitializeOnce(pluginAssemblyPath, logger);
                return;
            }

            GameObject runtimeObject = new GameObject("GanvestCompany_IsolatedRuntime");
            // This flag applies only to Ganvest's private host, never to the
            // shared BepInEx Manager GameObject or other plugins.
            runtimeObject.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(runtimeObject);

            GanvestRuntimeHost host = runtimeObject.AddComponent<GanvestRuntimeHost>();
            host.InitializeOnce(pluginAssemblyPath, logger);
        }

        private void Awake()
        {
            if (Instance != null && !ReferenceEquals(Instance, this))
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        private void InitializeOnce(string pluginAssemblyPath, ManualLogSource logger)
        {
            if (_initialized)
                return;

            _initialized = true;
            _logger = logger;
            _pluginDirectory = Path.GetDirectoryName(pluginAssemblyPath) ?? Paths.PluginPath;

            logger.LogInfo($"Started isolated persistent runtime host (instance {GetInstanceID()}).");

            StartCoroutine(LoadVoiceClips());
            RegisterEnemyFromBundle();
        }

        private void RegisterEnemyFromBundle()
        {
            string bundlePath = Path.Combine(_pluginDirectory, BundleFileName);
            if (!File.Exists(bundlePath))
            {
                LogError($"AssetBundle is missing: {bundlePath}. Build it from the Unity project first; Ganvest will not spawn.");
                return;
            }

            _assetBundle = AssetBundle.LoadFromFile(bundlePath);
            if (_assetBundle == null)
            {
                LogError("Failed to load Ganvest AssetBundle. Check that it was built for Windows and matches the game Unity version.");
                return;
            }

            GameObject? pepePrefab = _assetBundle.LoadAsset<GameObject>(PepePrefabAssetName);
            GanvestPlugin.PepePrefab = pepePrefab;
            if (pepePrefab == null)
            {
                LogError($"Asset '{PepePrefabAssetName}' was not found in the AssetBundle. Ganvest will load, but cannot summon Pepe until the frog prefab is bundled.");
            }
            else if (pepePrefab.GetComponent<NetworkObject>() == null)
            {
                LogError($"Prefab '{PepePrefabAssetName}' has no NetworkObject. Pepe summoning is disabled.");
                GanvestPlugin.PepePrefab = null;
            }
            else
            {
                LethalLib.Modules.NetworkPrefabs.RegisterNetworkPrefab(pepePrefab);
                _logger?.LogInfo($"Pepe minion network prefab registered successfully (runtime host {GetInstanceID()}, prefab instance {pepePrefab.GetInstanceID()}).");
            }

            EnemyType enemyType = _assetBundle.LoadAsset<EnemyType>(EnemyAssetName);
            if (enemyType == null || enemyType.enemyPrefab == null)
            {
                LogError($"Asset '{EnemyAssetName}' or its enemy prefab was not found in the AssetBundle.");
                return;
            }

            if (GanvestPlugin.SpawnRarity.Value <= 0)
            {
                _logger?.LogInfo("Spawn rarity is 0; Ganvest registration skipped by configuration.");
                return;
            }

            LethalLib.Modules.NetworkPrefabs.RegisterNetworkPrefab(enemyType.enemyPrefab);
            Enemies.RegisterEnemy(
                enemyType,
                Math.Max(0, GanvestPlugin.SpawnRarity.Value),
                Levels.LevelTypes.All,
                Enemies.SpawnType.Default,
                (TerminalNode)null!,
                (TerminalKeyword)null!);

            _logger?.LogInfo("Ganvest enemy registered successfully.");
        }

        private IEnumerator LoadVoiceClips()
        {
            string audioDirectory = Path.Combine(_pluginDirectory, "Audio");
            AudioClip[] loaded = new AudioClip[VoiceFileCandidates.Length];

            for (int index = 0; index < VoiceFileCandidates.Length; index++)
            {
                string? selectedPath = FindAudioFile(audioDirectory, VoiceFileCandidates[index]);
                if (selectedPath == null)
                {
                    LogWarning($"Voice clip is missing. Expected one of: {string.Join(", ", VoiceFileCandidates[index])} in '{audioDirectory}'.");
                    yield return null;
                    continue;
                }

                AudioClip? clip = null;
                string? error = null;
                try
                {
                    WaveData wave = ReadPcm16Wave(selectedPath);
                    clip = CreateAudioClip(Path.GetFileNameWithoutExtension(selectedPath), wave, 0, wave.FrameCount);
                }
                catch (Exception exception)
                {
                    error = exception.Message;
                }

                if (clip != null)
                {
                    loaded[index] = clip;
                    _logger?.LogInfo($"Loaded Ganvest voice clip: {Path.GetFileName(selectedPath)} ({clip.length:0.00}s).");
                }
                else
                {
                    LogWarning($"Could not load '{selectedPath}': {error}");
                }

                // Spread decoding work across frames so the initial scene load
                // is not blocked by all six WAV files at once.
                yield return null;
            }

            GanvestPlugin.VoiceClips = loaded;

            string? ambientVoicePath = FindAudioFile(
                audioDirectory,
                new[] { "koko-shneine-pepe.wav", "random_phrases.wav" });
            if (ambientVoicePath != null)
            {
                AudioClip? ambientVoice = null;
                string? error = null;
                try
                {
                    WaveData wave = ReadPcm16Wave(ambientVoicePath);
                    // This recording is one complete spoken line. Keep every sample
                    // in its original order; do not segment it at pauses.
                    ambientVoice = CreateAudioClip("Ganvest_AmbientVoice", wave, 0, wave.FrameCount);
                }
                catch (Exception exception)
                {
                    error = exception.Message;
                }

                if (ambientVoice != null)
                {
                    GanvestPlugin.AmbientVoiceClip = ambientVoice;
                    _logger?.LogInfo($"Loaded complete Ganvest ambient voice recording: {Path.GetFileName(ambientVoicePath)} ({ambientVoice.length:0.00}s; no splitting).");
                }
                else
                {
                    GanvestPlugin.AmbientVoiceClip = null;
                    LogWarning($"Could not load {Path.GetFileName(ambientVoicePath)} as one complete recording: {error ?? "no usable audio data was found"}.");
                }
            }
            else
            {
                GanvestPlugin.AmbientVoiceClip = null;
                LogWarning($"Ambient voice recording is missing. Expected koko-shneine-pepe.wav or random_phrases.wav in '{audioDirectory}'.");
            }

            int loadedCount = 0;
            foreach (AudioClip clip in GanvestPlugin.VoiceClips)
                if (clip != null) loadedCount++;

            if (loadedCount == 0 && GanvestPlugin.AmbientVoiceClip == null)
                LogWarning("No Ganvest voice clips were loaded. Ganvest will be silent until WAV files are installed.");
            else
                _logger?.LogInfo($"Ganvest audio ready: {loadedCount}/{VoiceFileCandidates.Length} individual clips and {(GanvestPlugin.AmbientVoiceClip != null ? "one complete ambient recording" : "no ambient recording")}.");
        }

        private static string? FindAudioFile(string directory, string[] candidates)
        {
            foreach (string candidate in candidates)
            {
                string path = Path.Combine(directory, candidate);
                if (File.Exists(path))
                    return path;
            }

            return null;
        }

        private static WaveData ReadPcm16Wave(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (BinaryReader reader = new BinaryReader(stream))
            {
                if (new string(reader.ReadChars(4)) != "RIFF")
                    throw new InvalidDataException("File is not a RIFF WAV file.");

                reader.ReadUInt32();
                if (new string(reader.ReadChars(4)) != "WAVE")
                    throw new InvalidDataException("File is not a WAVE audio file.");

                int format = 0;
                int channels = 0;
                int sampleRate = 0;
                int blockAlign = 0;
                int bitsPerSample = 0;
                long dataOffset = -1;
                int dataSize = 0;

                while (stream.Position + 8 <= stream.Length)
                {
                    string chunkName = new string(reader.ReadChars(4));
                    int chunkSize = checked((int)reader.ReadUInt32());
                    long payloadStart = stream.Position;
                    long nextChunk = payloadStart + chunkSize + (chunkSize & 1);

                    if (chunkSize < 0 || nextChunk > stream.Length)
                        throw new InvalidDataException($"WAV chunk '{chunkName}' has an invalid size.");

                    if (chunkName == "fmt ")
                    {
                        if (chunkSize < 16)
                            throw new InvalidDataException("WAV fmt chunk is shorter than 16 bytes.");

                        format = reader.ReadUInt16();
                        channels = reader.ReadUInt16();
                        sampleRate = reader.ReadInt32();
                        reader.ReadInt32(); // Average bytes per second.
                        blockAlign = reader.ReadUInt16();
                        bitsPerSample = reader.ReadUInt16();
                    }
                    else if (chunkName == "data")
                    {
                        dataOffset = payloadStart;
                        dataSize = chunkSize;
                    }

                    stream.Position = nextChunk;
                }

                if (format != 1)
                    throw new InvalidDataException($"WAV encoding {format} is not PCM. Export as signed 16-bit PCM.");
                if (bitsPerSample != 16)
                    throw new InvalidDataException($"WAV bit depth is {bitsPerSample}; expected 16-bit PCM.");
                if (channels < 1 || channels > 2)
                    throw new InvalidDataException($"WAV channel count is {channels}; expected mono or stereo.");
                if (sampleRate < 8000 || blockAlign != channels * 2)
                    throw new InvalidDataException("WAV sample rate or PCM block alignment is invalid.");
                if (dataOffset < 0 || dataSize <= 0 || dataSize % blockAlign != 0)
                    throw new InvalidDataException("WAV data chunk is missing, empty, or not frame-aligned.");

                byte[] raw = new byte[dataSize];
                stream.Position = dataOffset;
                int bytesRead = 0;
                while (bytesRead < raw.Length)
                {
                    int read = stream.Read(raw, bytesRead, raw.Length - bytesRead);
                    if (read <= 0)
                        throw new EndOfStreamException("Unexpected end of WAV data.");
                    bytesRead += read;
                }

                float[] samples = new float[raw.Length / 2];
                for (int i = 0; i < samples.Length; i++)
                {
                    int low = raw[i * 2];
                    int high = raw[(i * 2) + 1] << 8;
                    short value = unchecked((short)(low | high));
                    samples[i] = value / 32768f;
                }

                return new WaveData(samples, channels, sampleRate, samples.Length / channels);
            }
        }

        private static AudioClip CreateAudioClip(string name, WaveData wave, int startFrame, int frameCount)
        {
            if (frameCount <= 0)
                throw new InvalidDataException($"Audio clip '{name}' has no samples.");

            int sampleStart = startFrame * wave.Channels;
            int sampleCount = frameCount * wave.Channels;
            float[] samples = new float[sampleCount];
            Array.Copy(wave.Samples, sampleStart, samples, 0, sampleCount);

            AudioClip clip = AudioClip.Create(name, frameCount, wave.Channels, wave.SampleRate, false);
            if (clip == null || !clip.SetData(samples, 0))
            {
                if (clip != null)
                    Destroy(clip);
                throw new InvalidOperationException($"Unity could not create audio clip '{name}'.");
            }

            return clip;
        }

        private void LogWarning(string message)
        {
            _logger?.LogWarning(message);
        }

        private void LogError(string message)
        {
            _logger?.LogError(message);
        }

        private void OnDestroy()
        {
            if (!ReferenceEquals(Instance, this))
                return;

            Instance = null;
            if (_assetBundle != null)
            {
                _assetBundle.Unload(false);
                _assetBundle = null;
            }

            GanvestPlugin.PepePrefab = null;
            GanvestPlugin.VoiceClips = Array.Empty<AudioClip>();
            GanvestPlugin.AmbientVoiceClip = null;
            _logger?.LogWarning("Ganvest isolated runtime host was destroyed; runtime references were released.");
        }

        private sealed class WaveData
        {
            internal readonly float[] Samples;
            internal readonly int Channels;
            internal readonly int SampleRate;
            internal readonly int FrameCount;

            internal WaveData(float[] samples, int channels, int sampleRate, int frameCount)
            {
                Samples = samples;
                Channels = channels;
                SampleRate = sampleRate;
                FrameCount = frameCount;
            }
        }

        private struct SampleRange
        {
            internal readonly int StartFrame;
            internal readonly int EndFrame;

            internal SampleRange(int startFrame, int endFrame)
            {
                StartFrame = startFrame;
                EndFrame = endFrame;
            }
        }
    }
}
