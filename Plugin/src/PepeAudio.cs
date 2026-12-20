using System;
using UnityEngine;

namespace GanvestCompany
{
    /// <summary>
    /// Tiny procedural Pepe sound set. Clips are synthesized once per game process,
    /// so the mod does not need to ship additional sound assets or Unity bundle files.
    /// </summary>
    internal static class PepeAudio
    {
        private const int SampleRate = 22050;
        private static AudioClip? _spawnClip;
        private static AudioClip? _biteClip;
        private static AudioClip? _hitClip;

        internal static AudioClip SpawnClip =>
            _spawnClip ?? (_spawnClip = CreateChirp("Pepe_Spawn", 0.24f, 720f, 1320f, 0.055f, 0.07f, 11));

        internal static AudioClip BiteClip =>
            _biteClip ?? (_biteClip = CreateChirp("Pepe_Bite", 0.14f, 1450f, 420f, 0.10f, 0.24f, 23));

        internal static AudioClip HitClip =>
            _hitClip ?? (_hitClip = CreateChirp("Pepe_Hit", 0.19f, 980f, 300f, 0.075f, 0.16f, 37));

        private static AudioClip CreateChirp(
            string clipName,
            float duration,
            float startFrequency,
            float endFrequency,
            float volume,
            float noiseAmount,
            int seed)
        {
            int sampleCount = Mathf.Max(1, Mathf.CeilToInt(SampleRate * duration));
            float[] samples = new float[sampleCount];
            System.Random random = new System.Random(seed);
            double phase = 0.0;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                float envelope = Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.75f);
                float frequency = Mathf.Lerp(startFrequency, endFrequency, t)
                    + Mathf.Sin(t * Mathf.PI * 10f) * 36f;
                phase += 2.0 * Math.PI * Math.Max(40.0, frequency) / SampleRate;

                float tone = (float)Math.Sin(phase) * 0.72f
                    + (float)Math.Sin(phase * 2.07) * 0.18f;
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                samples[i] = Mathf.Clamp((tone + noise * noiseAmount) * envelope * volume, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
