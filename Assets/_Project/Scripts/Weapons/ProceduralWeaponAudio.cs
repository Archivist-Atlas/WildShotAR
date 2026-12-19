using UnityEngine;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Generates clean, punchy sci-fi laser-tag AudioClips in memory (44.1 kHz PCM)
    /// when no external WAV/OGG files are assigned in WeaponConfigSO.
    /// </summary>
    public static class ProceduralWeaponAudio
    {
        private const int SampleRate = 44100;

        public static AudioClip CreateLaserShotClip()
        {
            const float duration = 0.19f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];

            float phase = 0f;
            float subPhase = 0f;
            System.Random rng = new System.Random(104729);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / sampleCount;

                // Fast downward sci-fi frequency sweep (1650 Hz -> 190 Hz)
                float freq = 190f + 1460f * Mathf.Exp(-t * 24f);
                phase += 2f * Mathf.PI * freq / SampleRate;

                // Subtle low punch body (140 Hz -> 55 Hz)
                float subFreq = 55f + 85f * Mathf.Exp(-t * 18f);
                subPhase += 2f * Mathf.PI * subFreq / SampleRate;

                // Crisp initial transient noise burst
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 65f) * 0.45f;

                float laserTone = (Mathf.Sin(phase) * 0.65f + Mathf.Sign(Mathf.Sin(phase * 1.5f)) * 0.12f);
                float subPunch = Mathf.Sin(subPhase) * Mathf.Exp(-t * 15f) * 0.45f;

                float attack = Mathf.Clamp01(t / 0.004f);
                float decay = Mathf.Exp(-norm * 4.8f);
                float sample = (laserTone * decay + subPunch + noise) * attack;

                data[i] = Mathf.Clamp(sample * 0.85f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_LaserShot_Procedural", sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateDryFireClip()
        {
            const float duration = 0.075f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];
            System.Random rng = new System.Random(48271);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                float click1 = Mathf.Exp(-t * 140f) * Mathf.Sin(2f * Mathf.PI * 1900f * t);
                float click2 = t > 0.022f ? Mathf.Exp(-(t - 0.022f) * 160f) * Mathf.Sin(2f * Mathf.PI * 1250f * (t - 0.022f)) * 0.7f : 0f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 110f) * 0.25f;

                data[i] = Mathf.Clamp((click1 + click2 + noise) * 0.75f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_DryFire_Procedural", sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateReloadStartClip()
        {
            const float duration = 0.28f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];
            float phase = 0f;
            System.Random rng = new System.Random(9137);

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / sampleCount;

                // Mechanical unlatch click + downward servo whirr
                float latch = Mathf.Exp(-t * 95f) * Mathf.Sin(2f * Mathf.PI * 1100f * t) * 0.6f;
                float freq = Mathf.Lerp(720f, 240f, norm);
                phase += 2f * Mathf.PI * freq / SampleRate;

                float servo = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * norm) * 0.35f;
                float slideNoise = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Sin(Mathf.PI * norm) * 0.12f;

                data[i] = Mathf.Clamp((latch + servo + slideNoise) * 0.8f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_ReloadStart_Procedural", sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static AudioClip CreateReloadCompleteClip()
        {
            const float duration = 0.34f;
            int sampleCount = Mathf.CeilToInt(SampleRate * duration);
            float[] data = new float[sampleCount];
            float phase = 0f;

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / sampleCount;

                // Rising energy charge sweep + crisp ready chime at t = 0.14s
                float freq = Mathf.Lerp(320f, 1180f, norm);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float charge = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * norm) * 0.35f;

                float chime = 0f;
                if (t >= 0.12f)
                {
                    float ct = t - 0.12f;
                    chime = (Mathf.Sin(2f * Mathf.PI * 1046.5f * ct) * 0.45f +
                             Mathf.Sin(2f * Mathf.PI * 1567.98f * ct) * 0.35f) * Mathf.Exp(-ct * 16f);
                }

                data[i] = Mathf.Clamp((charge + chime) * 0.85f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_ReloadComplete_Procedural", sampleCount, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
