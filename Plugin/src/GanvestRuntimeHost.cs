using System;
using System.Collections;
using System.IO;
using GameNetcodeStuff;
using BepInEx;
using BepInEx.Logging;
using LethalLib.Modules;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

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

        private const int JumpscarePepeVoiceClipIndex = 1;
        // Exclude index 4: the long remix is reserved for Ganvest's special summon.
        private static readonly int[] JumpscareOtherVoiceClipIndices = { 0, 2, 3 };

        internal static GanvestRuntimeHost? Instance { get; private set; }

        private AssetBundle? _assetBundle;
        private ManualLogSource? _logger;
        private string _pluginDirectory = string.Empty;
        private bool _initialized;

        private GameObject? _jumpscareCanvasObject;
        private CanvasGroup? _jumpscareCanvasGroup;
        private Image? _jumpscareFaceImage;
        private AudioSource? _jumpscareAudioSource;
        private Texture2D? _jumpscareWhiteTexture;
        private Texture2D? _jumpscareFaceTexture;
        private Sprite? _jumpscareWhiteSprite;
        private Sprite? _jumpscareFaceSprite;
        private Coroutine? _jumpscareCoroutine;
        private bool _isJumpscarePlaying;

        internal static void Initialize(string pluginAssemblyPath, ManualLogSource logger)
        {
            if (Instance != null)
            {
                Instance.InitializeOnce(pluginAssemblyPath, logger);
                return;
            }

            GameObject runtimeObject = new GameObject("LethalGanvest_IsolatedRuntime");
            // This flag applies only to Ganvest's private host, never to the
            // shared BepInEx Manager GameObject or other plugins.
            runtimeObject.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(runtimeObject);

            GanvestRuntimeHost host = runtimeObject.AddComponent<GanvestRuntimeHost>();
            host.InitializeOnce(pluginAssemblyPath, logger);
        }

        internal static void PlayJumpscare(float delay, float volume)
        {
            GanvestRuntimeHost? host = Instance;
            if (host == null)
                return;

            host.BeginJumpscare(delay, volume);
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
            SceneManager.sceneUnloaded += OnSceneUnloaded;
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


        private void BeginJumpscare(float delay, float volume)
        {
            if (_isJumpscarePlaying || _jumpscareCoroutine != null)
                return;

            _jumpscareCoroutine = StartCoroutine(PlayJumpscareSequence(delay, volume));
        }

        private IEnumerator PlayJumpscareSequence(float delay, float volume)
        {
            _isJumpscarePlaying = true;
            EnsureJumpscareUi();

            if (_jumpscareCanvasObject == null || _jumpscareCanvasGroup == null)
            {
                _jumpscareCoroutine = null;
                _isJumpscarePlaying = false;
                yield break;
            }

            float clampedDelay = Mathf.Clamp(delay, 0f, 2f);
            if (clampedDelay > 0f)
                yield return new WaitForSecondsRealtime(clampedDelay);

            if (!HasLivingLocalPlayer())
            {
                StopJumpscarePresentation();
                yield break;
            }

            _jumpscareCanvasObject.SetActive(true);
            _jumpscareCanvasGroup.alpha = 0f;

            AudioClip? clip = GetJumpscareVoiceClip();
            if (clip != null && _jumpscareAudioSource != null)
            {
                _jumpscareAudioSource.Stop();
                _jumpscareAudioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
            }

            yield return FadeJumpscare(0f, 0.96f, 0.12f);
            if (!_isJumpscarePlaying)
                yield break;

            yield return HoldJumpscare(0.28f);
            if (!_isJumpscarePlaying)
                yield break;

            yield return FadeJumpscare(0.96f, 0f, 0.24f);
            if (!_isJumpscarePlaying)
                yield break;

            StopJumpscareAudio();
            _jumpscareCanvasGroup.alpha = 0f;
            _jumpscareCanvasObject.SetActive(false);
            _jumpscareCoroutine = null;
            _isJumpscarePlaying = false;
        }

        private void EnsureJumpscareUi()
        {
            if (_jumpscareCanvasObject != null)
                return;

            _jumpscareCanvasObject = new GameObject("LethalGanvest_JumpscareCanvas");
            _jumpscareCanvasObject.transform.SetParent(transform, false);

            Canvas canvas = _jumpscareCanvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32760;

            CanvasScaler scaler = _jumpscareCanvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _jumpscareCanvasGroup = _jumpscareCanvasObject.AddComponent<CanvasGroup>();
            _jumpscareCanvasGroup.alpha = 0f;
            _jumpscareCanvasGroup.interactable = false;
            _jumpscareCanvasGroup.blocksRaycasts = false;

            _jumpscareWhiteTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _jumpscareWhiteTexture.SetPixel(0, 0, Color.white);
            _jumpscareWhiteTexture.Apply(false, true);
            _jumpscareWhiteSprite = Sprite.Create(
                _jumpscareWhiteTexture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                100f);

            _jumpscareFaceTexture = CreateJumpscareFaceTexture();
            _jumpscareFaceSprite = Sprite.Create(
                _jumpscareFaceTexture,
                new Rect(0f, 0f, _jumpscareFaceTexture.width, _jumpscareFaceTexture.height),
                new Vector2(0.5f, 0.5f),
                100f);

            GameObject shadeObject = new GameObject("JumpscareShade", typeof(RectTransform), typeof(Image));
            shadeObject.transform.SetParent(_jumpscareCanvasObject.transform, false);
            RectTransform shadeRect = shadeObject.GetComponent<RectTransform>();
            shadeRect.anchorMin = Vector2.zero;
            shadeRect.anchorMax = Vector2.one;
            shadeRect.offsetMin = Vector2.zero;
            shadeRect.offsetMax = Vector2.zero;

            Image shadeImage = shadeObject.GetComponent<Image>();
            shadeImage.sprite = _jumpscareWhiteSprite;
            shadeImage.color = new Color(0.008f, 0.005f, 0.01f, 0.94f);
            shadeImage.raycastTarget = false;

            GameObject faceObject = new GameObject("JumpscareFace", typeof(RectTransform), typeof(Image));
            faceObject.transform.SetParent(_jumpscareCanvasObject.transform, false);
            RectTransform faceRect = faceObject.GetComponent<RectTransform>();
            faceRect.anchorMin = new Vector2(0.20f, 0.04f);
            faceRect.anchorMax = new Vector2(0.80f, 0.96f);
            faceRect.offsetMin = Vector2.zero;
            faceRect.offsetMax = Vector2.zero;

            _jumpscareFaceImage = faceObject.GetComponent<Image>();
            _jumpscareFaceImage.sprite = _jumpscareFaceSprite;
            _jumpscareFaceImage.color = Color.white;
            _jumpscareFaceImage.preserveAspect = true;
            _jumpscareFaceImage.raycastTarget = false;

            _jumpscareAudioSource = _jumpscareCanvasObject.AddComponent<AudioSource>();
            _jumpscareAudioSource.playOnAwake = false;
            _jumpscareAudioSource.loop = false;
            _jumpscareAudioSource.spatialBlend = 0f;
            _jumpscareAudioSource.volume = 1f;
            _jumpscareAudioSource.priority = 16;

            _jumpscareCanvasObject.SetActive(false);
        }

        private static Texture2D CreateJumpscareFaceTexture()
        {
            const int width = 256;
            const int height = 320;
            Color32[] pixels = new Color32[width * height];

            Color32 hair = new Color32(12, 11, 14, 255);
            Color32 skin = new Color32(83, 72, 66, 255);
            Color32 skinShadow = new Color32(55, 47, 46, 255);
            Color32 highlight = new Color32(112, 94, 82, 255);
            Color32 socket = new Color32(8, 7, 10, 255);
            Color32 eye = new Color32(94, 35, 34, 255);
            Color32 mouth = new Color32(6, 4, 6, 255);
            Color32 teeth = new Color32(172, 158, 139, 255);
            Color32 scar = new Color32(35, 25, 26, 255);

            DrawEllipse(pixels, width, height, 128f, 171f, 111f, 148f, hair);
            DrawEllipse(pixels, width, height, 128f, 166f, 84f, 125f, skin);
            DrawEllipse(pixels, width, height, 128f, 115f, 68f, 59f, skinShadow);
            DrawEllipse(pixels, width, height, 128f, 232f, 54f, 30f, highlight);

            DrawEllipse(pixels, width, height, 84f, 202f, 29f, 25f, socket);
            DrawEllipse(pixels, width, height, 172f, 202f, 29f, 25f, socket);
            DrawEllipse(pixels, width, height, 87f, 202f, 7f, 5f, eye);
            DrawEllipse(pixels, width, height, 169f, 202f, 7f, 5f, eye);

            DrawLine(pixels, width, height, new Vector2(53f, 232f), new Vector2(111f, 224f), 5f, hair);
            DrawLine(pixels, width, height, new Vector2(145f, 224f), new Vector2(203f, 232f), 5f, hair);
            DrawEllipse(pixels, width, height, 128f, 165f, 13f, 37f, skinShadow);
            DrawLine(pixels, width, height, new Vector2(128f, 176f), new Vector2(116f, 148f), 3f, scar);

            DrawEllipse(pixels, width, height, 128f, 101f, 55f, 30f, mouth);
            DrawEllipse(pixels, width, height, 128f, 105f, 42f, 20f, scar);
            DrawRectangle(pixels, width, height, 91, 111, 107, 121, teeth);
            DrawRectangle(pixels, width, height, 111, 112, 127, 121, teeth);
            DrawRectangle(pixels, width, height, 132, 112, 148, 121, teeth);
            DrawRectangle(pixels, width, height, 151, 111, 166, 120, teeth);

            DrawLine(pixels, width, height, new Vector2(72f, 277f), new Vector2(100f, 251f), 8f, hair);
            DrawLine(pixels, width, height, new Vector2(183f, 277f), new Vector2(156f, 251f), 8f, hair);
            DrawLine(pixels, width, height, new Vector2(104f, 185f), new Vector2(91f, 155f), 2f, scar);
            DrawLine(pixels, width, height, new Vector2(162f, 178f), new Vector2(177f, 154f), 2f, scar);

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void DrawEllipse(
            Color32[] pixels,
            int width,
            int height,
            float centerX,
            float centerY,
            float radiusX,
            float radiusY,
            Color32 color)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(centerX - radiusX));
            int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(centerX + radiusX));
            int minY = Mathf.Max(0, Mathf.FloorToInt(centerY - radiusY));
            int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(centerY + radiusY));
            float inverseRadiusX = 1f / Mathf.Max(1f, radiusX * radiusX);
            float inverseRadiusY = 1f / Mathf.Max(1f, radiusY * radiusY);

            for (int y = minY; y <= maxY; y++)
            {
                float dy = y - centerY;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - centerX;
                    if (dx * dx * inverseRadiusX + dy * dy * inverseRadiusY <= 1f)
                        pixels[y * width + x] = color;
                }
            }
        }

        private static void DrawRectangle(
            Color32[] pixels,
            int width,
            int height,
            int minX,
            int minY,
            int maxX,
            int maxY,
            Color32 color)
        {
            minX = Mathf.Clamp(minX, 0, width - 1);
            maxX = Mathf.Clamp(maxX, 0, width - 1);
            minY = Mathf.Clamp(minY, 0, height - 1);
            maxY = Mathf.Clamp(maxY, 0, height - 1);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                    pixels[y * width + x] = color;
            }
        }

        private static void DrawLine(
            Color32[] pixels,
            int width,
            int height,
            Vector2 start,
            Vector2 end,
            float thickness,
            Color32 color)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, end)));
            float radius = Mathf.Max(1f, thickness * 0.5f);

            for (int i = 0; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(start, end, i / (float)steps);
                DrawEllipse(pixels, width, height, point.x, point.y, radius, radius, color);
            }
        }

        private IEnumerator FadeJumpscare(float from, float to, float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (!HasLivingLocalPlayer())
                {
                    StopJumpscarePresentation();
                    yield break;
                }

                elapsed += Time.unscaledDeltaTime;
                if (_jumpscareCanvasGroup != null)
                    _jumpscareCanvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            if (_jumpscareCanvasGroup != null && HasLivingLocalPlayer())
                _jumpscareCanvasGroup.alpha = to;
        }

        private IEnumerator HoldJumpscare(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (!HasLivingLocalPlayer())
                {
                    StopJumpscarePresentation();
                    yield break;
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static bool HasLivingLocalPlayer()
        {
            PlayerControllerB? localPlayer = GameNetworkManager.Instance != null
                ? GameNetworkManager.Instance.localPlayerController
                : null;
            return localPlayer != null && !localPlayer.isPlayerDead;
        }

        private static AudioClip? GetJumpscareVoiceClip()
        {
            AudioClip[] clips = GanvestPlugin.VoiceClips;
            AudioClip? pepeClip = JumpscarePepeVoiceClipIndex < clips.Length
                ? clips[JumpscarePepeVoiceClipIndex]
                : null;
            AudioClip?[] alternatives = new AudioClip?[JumpscareOtherVoiceClipIndices.Length];
            int alternativeCount = 0;

            foreach (int index in JumpscareOtherVoiceClipIndices)
            {
                if (index < clips.Length && clips[index] != null)
                    alternatives[alternativeCount++] = clips[index];
            }

            // With the full voice bank this is exactly 4/10 Pepe and 6/10 other clips.
            // Missing files are excluded from the pool instead of causing a null playback.
            if (pepeClip != null && alternativeCount > 0)
            {
                if (UnityEngine.Random.Range(0, 10) < 4)
                    return pepeClip;

                return alternatives[UnityEngine.Random.Range(0, alternativeCount)];
            }

            if (pepeClip != null)
                return pepeClip;

            if (alternativeCount > 0)
                return alternatives[UnityEngine.Random.Range(0, alternativeCount)];

            return null;
        }

        private void StopJumpscareAudio()
        {
            if (_jumpscareAudioSource != null && _jumpscareAudioSource.isPlaying)
                _jumpscareAudioSource.Stop();
        }

        private void StopJumpscarePresentation()
        {
            if (_jumpscareCoroutine != null)
                StopCoroutine(_jumpscareCoroutine);

            StopJumpscareAudio();

            if (_jumpscareCanvasGroup != null)
                _jumpscareCanvasGroup.alpha = 0f;
            if (_jumpscareCanvasObject != null)
                _jumpscareCanvasObject.SetActive(false);

            _jumpscareCoroutine = null;
            _isJumpscarePlaying = false;
        }

        private void OnSceneUnloaded(Scene scene)
        {
            StopJumpscarePresentation();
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

            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            StopJumpscarePresentation();

            if (_jumpscareCanvasObject != null)
                Destroy(_jumpscareCanvasObject);
            if (_jumpscareFaceSprite != null)
                Destroy(_jumpscareFaceSprite);
            if (_jumpscareFaceTexture != null)
                Destroy(_jumpscareFaceTexture);
            if (_jumpscareWhiteSprite != null)
                Destroy(_jumpscareWhiteSprite);
            if (_jumpscareWhiteTexture != null)
                Destroy(_jumpscareWhiteTexture);

            _jumpscareCanvasObject = null;
            _jumpscareCanvasGroup = null;
            _jumpscareFaceImage = null;
            _jumpscareAudioSource = null;
            _jumpscareFaceSprite = null;
            _jumpscareFaceTexture = null;
            _jumpscareWhiteSprite = null;
            _jumpscareWhiteTexture = null;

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

    }
}
