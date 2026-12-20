using System;
using System.Collections;
using System.Collections.Generic;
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

            string? randomPhrasesPath = FindAudioFile(
                audioDirectory,
                new[] { "koko-shneine-pepe.wav", "random_phrases.wav" });
            if (randomPhrasesPath != null)
            {
                AudioClip[]? phrases = null;
                string? error = null;
                try
                {
                    WaveData wave = ReadPcm16Wave(randomPhrasesPath);
                    phrases = CreatePhraseSegments(wave, "Ganvest_RandomPhrase");
                }
                catch (Exception exception)
                {
                    error = exception.Message;
                }

                if (phrases != null && phrases.Length > 0)
                {
                    GanvestPlugin.RandomPhraseClips = phrases;
                    _logger?.LogInfo($"Loaded random Ganvest phrase bank: {phrases.Length} phrase segment(s) from {Path.GetFileName(randomPhrasesPath)}.");
                }
                else
                {
                    GanvestPlugin.RandomPhraseClips = Array.Empty<AudioClip>();
                    LogWarning($"Could not split {Path.GetFileName(randomPhrasesPath)}: {error ?? "no usable audio segments were found"}.");
                }
            }
            else
            {
                GanvestPlugin.RandomPhraseClips = Array.Empty<AudioClip>();
                LogWarning($"Random phrase audio is missing. Expected koko-shneine-pepe.wav or random_phrases.wav in '{audioDirectory}'.");
            }

            int loadedCount = 0;
            foreach (AudioClip clip in GanvestPlugin.VoiceClips)
                if (clip != null) loadedCount++;

            if (loadedCount == 0 && GanvestPlugin.RandomPhraseClips.Length == 0)
                LogWarning("No Ganvest voice clips were loaded. Ganvest will be silent until WAV files are installed.");
            else
                _logger?.LogInfo($"Ganvest audio ready: {loadedCount}/{VoiceFileCandidates.Length} individual clips and {GanvestPlugin.RandomPhraseClips.Length} random phrase segment(s).");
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

        private static AudioClip[] CreatePhraseSegments(WaveData wave, string clipPrefix)
        {
            List<SampleRange> ranges = DetectPhraseRanges(wave);
            if (ranges.Count == 0)
                ranges.Add(new SampleRange(0, wave.FrameCount));

            List<AudioClip> clips = new List<AudioClip>(ranges.Count);
            for (int i = 0; i < ranges.Count; i++)
            {
                SampleRange range = ranges[i];
                AudioClip clip = CreateAudioClip($"{clipPrefix}_{i + 1:00}", wave, range.StartFrame, range.EndFrame - range.StartFrame);
                if (clip != null)
                    clips.Add(clip);
            }

            return clips.ToArray();
        }

        private static List<SampleRange> DetectPhraseRanges(WaveData wave)
        {
            const float SilenceRmsThreshold = 0.010f;
            int windowFrames = Math.Max(1, wave.SampleRate / 100);
            int minimumSilenceFrames = Math.Max(windowFrames * 18, wave.SampleRate / 5);
            int paddingFrames = Math.Max(1, wave.SampleRate / 40);
            int minimumPhraseFrames = Math.Max(1, wave.SampleRate / 4);
            List<SampleRange> ranges = new List<SampleRange>();

            int phraseStart = -1;
            int silenceStart = -1;

            for (int windowStart = 0; windowStart < wave.FrameCount; windowStart += windowFrames)
            {
                int windowEnd = Math.Min(wave.FrameCount, windowStart + windowFrames);
                double sumSquares = 0.0;
                int valueCount = (windowEnd - windowStart) * wave.Channels;

                for (int frame = windowStart; frame < windowEnd; frame++)
                {
                    int sampleStart = frame * wave.Channels;
                    for (int channel = 0; channel < wave.Channels; channel++)
                    {
                        float sample = wave.Samples[sampleStart + channel];
                        sumSquares += sample * sample;
                    }
                }

                float rms = valueCount > 0 ? (float)Math.Sqrt(sumSquares / valueCount) : 0f;
                if (rms >= SilenceRmsThreshold)
                {
                    if (phraseStart < 0)
                        phraseStart = Math.Max(0, windowStart - paddingFrames);
                    silenceStart = -1;
                }
                else if (phraseStart >= 0)
                {
                    if (silenceStart < 0)
                        silenceStart = windowStart;

                    if (windowEnd - silenceStart >= minimumSilenceFrames)
                    {
                        int phraseEnd = Math.Min(wave.FrameCount, silenceStart + paddingFrames);
                        if (phraseEnd - phraseStart >= minimumPhraseFrames)
                            ranges.Add(new SampleRange(phraseStart, phraseEnd));

                        phraseStart = -1;
                        silenceStart = -1;
                    }
                }
            }

            if (phraseStart >= 0)
            {
                int phraseEnd = silenceStart >= 0
                    ? Math.Min(wave.FrameCount, silenceStart + paddingFrames)
                    : wave.FrameCount;
                if (phraseEnd - phraseStart >= minimumPhraseFrames)
                    ranges.Add(new SampleRange(phraseStart, phraseEnd));
            }

            return ranges;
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
            GanvestPlugin.RandomPhraseClips = Array.Empty<AudioClip>();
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
