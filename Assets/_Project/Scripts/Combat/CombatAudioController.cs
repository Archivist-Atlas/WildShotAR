using UnityEngine;

namespace ARLaserTag.Combat
{
    /// <summary>
    /// Generates and plays crisp tactical combat sound effects:
    /// - Hitmarker confirmation tick (shooter)
    /// - Elimination confirmation chime (shooter)
    /// - Heavy body impact thud (victim)
    /// - Local player eliminated power-down (victim)
    /// - Round victory fanfare
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class CombatAudioController : MonoBehaviour
    {
        private const int SampleRate = 44100;

        private AudioSource _audioSource;
        private AudioClip _hitConfirmClip;
        private AudioClip _killConfirmClip;
        private AudioClip _damageTakenClip;
        private AudioClip _eliminatedClip;
        private AudioClip _victoryClip;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;

            _hitConfirmClip = CreateHitmarkerClip();
            _killConfirmClip = CreateKillConfirmClip();
            _damageTakenClip = CreateDamageTakenClip();
            _eliminatedClip = CreateEliminatedClip();
            _victoryClip = CreateVictoryClip();
        }

        public void PlayHitConfirm() => Play(_hitConfirmClip, 0.90f);
        public void PlayKillConfirm() => Play(_killConfirmClip, 0.95f);
        public void PlayDamageTaken() => Play(_damageTakenClip, 1.00f);
        public void PlayLocalEliminated() => Play(_eliminatedClip, 0.95f);
        public void PlayVictory() => Play(_victoryClip, 0.90f);

        private void Play(AudioClip clip, float volume)
        {
            if (_audioSource != null && clip != null)
            {
                _audioSource.pitch = 1f;
                _audioSource.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip CreateHitmarkerClip()
        {
            // Classic snappy FPS hitmarker "tik" (55ms)
            int n = Mathf.CeilToInt(SampleRate * 0.055f);
            float[] data = new float[n];
            System.Random rng = new System.Random(1337);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float tone = Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.55f +
                             Mathf.Sin(2f * Mathf.PI * 4100f * t) * 0.35f;
                float click = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 180f) * 0.45f;
                float env = Mathf.Exp(-t * 95f);
                data[i] = Mathf.Clamp((tone * env + click) * 0.9f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Hitmarker", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateKillConfirmClip()
        {
            // Crisp two-tone confirmation chime for elimination
            int n = Mathf.CeilToInt(SampleRate * 0.24f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float p1 = Mathf.Sin(2f * Mathf.PI * 1320f * t) * Mathf.Exp(-t * 28f) * 0.55f;
                float p2 = t >= 0.06f ? Mathf.Sin(2f * Mathf.PI * 1760f * (t - 0.06f)) * Mathf.Exp(-(t - 0.06f) * 18f) * 0.65f : 0f;
                data[i] = Mathf.Clamp((p1 + p2) * 0.9f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_KillConfirm", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDamageTakenClip()
        {
            // Heavy low-frequency impact thud + sharp crack so victim immediately feels hit
            int n = Mathf.CeilToInt(SampleRate * 0.26f);
            float[] data = new float[n];
            float phase = 0f;
            System.Random rng = new System.Random(7741);

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float freq = 52f + 130f * Mathf.Exp(-t * 26f);
                phase += 2f * Mathf.PI * freq / SampleRate;

                float thud = Mathf.Sin(phase) * Mathf.Exp(-t * 14f) * 0.95f;
                float slap = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 48f) * 0.65f;
                float buzz = Mathf.Sin(2f * Mathf.PI * 220f * t) * Mathf.Exp(-t * 22f) * 0.25f;

                data[i] = Mathf.Clamp((float)System.Math.Tanh((thud + slap + buzz) * 1.6f) * 0.95f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_DamageTaken", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateEliminatedClip()
        {
            // Descending tactical power-down alert
            int n = Mathf.CeilToInt(SampleRate * 0.55f);
            float[] data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / n;
                float freq = Mathf.Lerp(420f, 110f, norm);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = (1f - norm) * Mathf.Clamp01(t / 0.015f);
                float sample = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 0.5f) * 0.3f) * env;
                data[i] = Mathf.Clamp(sample * 0.9f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Eliminated", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateVictoryClip()
        {
            // Rising 3-note tactical victory chord
            int n = Mathf.CeilToInt(SampleRate * 0.55f);
            float[] data = new float[n];
            float[] freqs = { 523.25f, 659.25f, 783.99f };
            float[] starts = { 0.0f, 0.10f, 0.20f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    if (t >= starts[k])
                    {
                        float dt = t - starts[k];
                        s += Mathf.Sin(2f * Mathf.PI * freqs[k] * dt) * Mathf.Exp(-dt * 6.5f) * 0.35f;
                    }
                }
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_Victory", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_hitConfirmClip != null) Destroy(_hitConfirmClip);
            if (_killConfirmClip != null) Destroy(_killConfirmClip);
            if (_damageTakenClip != null) Destroy(_damageTakenClip);
            if (_eliminatedClip != null) Destroy(_eliminatedClip);
            if (_victoryClip != null) Destroy(_victoryClip);
        }
    }
}
