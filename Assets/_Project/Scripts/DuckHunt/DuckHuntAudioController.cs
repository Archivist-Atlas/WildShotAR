using System.Collections;
using UnityEngine;

namespace ARLaserTag.DuckHunt
{
    /// <summary>
    /// Audio controller for Solo Duck Hunt (AR & Scenic 3D):
    /// - Plays authentic recorded CC0 duck quack calls (with natural single/double-quack & pitch variation).
    /// - Keeps crisp arcade feedback for duck hit, golden bonus chime, fall whistle, and round-over fanfare.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class DuckHuntAudioController : MonoBehaviour
    {
        private const int SampleRate = 44100;

        [Header("Real Recorded Duck Calls (CC0)")]
        [SerializeField] private AudioClip realQuackClip;

        private AudioSource _audioSource;
        private AudioClip _fallbackQuackClip;
        private AudioClip _hitClip;
        private AudioClip _goldenHitClip;
        private AudioClip _fallWhistleClip;
        private AudioClip _roundEndClip;
        private AudioClip _penaltyBuzzClip;
        private AudioClip _waveUpClip;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;

            _fallbackQuackClip = CreateDuckQuackClip();
            _hitClip = CreateDuckHitClip();
            _goldenHitClip = CreateGoldenHitClip();
            _fallWhistleClip = CreateFallWhistleClip();
            _roundEndClip = CreateRoundEndClip();
            _penaltyBuzzClip = CreatePenaltyBuzzClip();
            _waveUpClip = CreateWaveUpClip();
        }

        public void PlayQuack()
        {
            AudioClip clip = realQuackClip != null ? realQuackClip : _fallbackQuackClip;
            if (_audioSource == null || clip == null) return;

            float basePitch = Random.Range(0.88f, 1.14f);
            _audioSource.pitch = basePitch;
            _audioSource.PlayOneShot(clip, 0.85f);

            // 55% chance of a natural realistic second follow-up quack ("coin-coin!")
            if (realQuackClip != null && Random.value < 0.55f && isActiveAndEnabled)
            {
                StartCoroutine(DelayedFollowUpQuack(clip, basePitch * Random.Range(0.93f, 1.03f)));
            }
        }

        private IEnumerator DelayedFollowUpQuack(AudioClip clip, float pitch)
        {
            yield return new WaitForSeconds(Random.Range(0.18f, 0.27f));
            if (_audioSource != null && clip != null)
            {
                _audioSource.pitch = pitch;
                _audioSource.PlayOneShot(clip, 0.65f);
            }
        }

        public void PlayDuckHit(bool isGolden)
        {
            if (_audioSource == null) return;
            _audioSource.pitch = Random.Range(0.96f, 1.06f);
            _audioSource.PlayOneShot(isGolden ? _goldenHitClip : _hitClip, 0.92f);
        }

        public void PlayFallWhistle()
        {
            if (_audioSource == null || _fallWhistleClip == null) return;
            _audioSource.pitch = 1f;
            _audioSource.PlayOneShot(_fallWhistleClip, 0.55f);
        }

        public void PlayRoundEnd()
        {
            if (_audioSource == null || _roundEndClip == null) return;
            _audioSource.pitch = 1f;
            _audioSource.PlayOneShot(_roundEndClip, 0.90f);
        }

        public void PlayPenaltyBuzz()
        {
            if (_audioSource == null || _penaltyBuzzClip == null) return;
            _audioSource.pitch = 1f;
            _audioSource.PlayOneShot(_penaltyBuzzClip, 0.85f);
        }

        public void PlayWaveUpFanfare()
        {
            if (_audioSource == null || _waveUpClip == null) return;
            _audioSource.pitch = 1f;
            _audioSource.PlayOneShot(_waveUpClip, 0.72f);
        }

        private static AudioClip CreateDuckQuackClip()
        {
            // Two short nasal "coin-coin" formant bursts
            int n = Mathf.CeilToInt(SampleRate * 0.36f);
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float burstEnv = 0f;
                float localT = 0f;

                if (t < 0.13f)
                {
                    localT = t / 0.13f;
                    burstEnv = Mathf.Sin(localT * Mathf.PI);
                }
                else if (t >= 0.18f && t < 0.33f)
                {
                    localT = (t - 0.18f) / 0.15f;
                    burstEnv = Mathf.Sin(localT * Mathf.PI) * 0.88f;
                }

                float baseFreq = Mathf.Lerp(310f, 225f, localT);
                phase += 2f * Mathf.PI * baseFreq / SampleRate;

                // Saw-like nasal harmonics emphasize duck timbre (~900Hz & ~1500Hz formants)
                float raw = Mathf.Sin(phase) * 0.45f +
                            Mathf.Sin(phase * 2f) * 0.35f +
                            Mathf.Sin(phase * 3f) * 0.42f +
                            Mathf.Sin(phase * 5f) * 0.28f;

                data[i] = Mathf.Clamp((float)System.Math.Tanh(raw * 1.4f) * burstEnv * 0.72f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_DuckQuack", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDuckHitClip()
        {
            int n = Mathf.CeilToInt(SampleRate * 0.18f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float pop = Mathf.Sin(2f * Mathf.PI * 1150f * t) * Mathf.Exp(-t * 32f) * 0.55f;
                float ding = t >= 0.03f ? Mathf.Sin(2f * Mathf.PI * 1760f * (t - 0.03f)) * Mathf.Exp(-(t - 0.03f) * 20f) * 0.55f : 0f;
                data[i] = Mathf.Clamp((pop + ding) * 0.9f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_DuckHit", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateGoldenHitClip()
        {
            int n = Mathf.CeilToInt(SampleRate * 0.36f);
            float[] data = new float[n];
            float[] notes = { 1046.5f, 1318.5f, 1567.98f, 2093.0f };
            float[] starts = { 0f, 0.055f, 0.11f, 0.165f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    if (t >= starts[k])
                    {
                        float dt = t - starts[k];
                        s += Mathf.Sin(2f * Mathf.PI * notes[k] * dt) * Mathf.Exp(-dt * 12f) * 0.38f;
                    }
                }
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_DuckGoldenHit", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFallWhistleClip()
        {
            int n = Mathf.CeilToInt(SampleRate * 0.55f);
            float[] data = new float[n];
            float phase = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float norm = (float)i / n;
                float freq = Mathf.Lerp(1100f, 260f, norm) + Mathf.Sin(t * 45f) * 24f;
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Sin(Mathf.PI * norm) * 0.55f;
                data[i] = Mathf.Clamp(Mathf.Sin(phase) * env, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_DuckFallWhistle", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateRoundEndClip()
        {
            int n = Mathf.CeilToInt(SampleRate * 0.65f);
            float[] data = new float[n];
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            float[] starts = { 0.0f, 0.11f, 0.22f, 0.34f };

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    if (t >= starts[k])
                    {
                        float dt = t - starts[k];
                        s += Mathf.Sin(2f * Mathf.PI * notes[k] * dt) * Mathf.Exp(-dt * 6f) * 0.34f;
                    }
                }
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_DuckRoundEnd", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreatePenaltyBuzzClip()
        {
            int n = Mathf.CeilToInt(SampleRate * 0.34f);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 6.5f);
                float buzz = Mathf.Sin(2f * Mathf.PI * 145f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 218f * t) * 0.40f;
                data[i] = Mathf.Clamp((float)System.Math.Tanh(buzz * 2.2f) * env * 0.75f, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("SFX_DuckPenalty", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateWaveUpClip()
        {
            int n = Mathf.CeilToInt(SampleRate * 0.42f);
            float[] data = new float[n];
            float[] notes = { 587.33f, 783.99f, 1174.66f };
            float[] starts = { 0f, 0.08f, 0.16f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float s = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    if (t >= starts[k])
                    {
                        float dt = t - starts[k];
                        s += Mathf.Sin(2f * Mathf.PI * notes[k] * dt) * Mathf.Exp(-dt * 10f) * 0.36f;
                    }
                }
                data[i] = Mathf.Clamp(s, -1f, 1f);
            }
            AudioClip clip = AudioClip.Create("SFX_DuckWaveUp", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (_fallbackQuackClip != null) Destroy(_fallbackQuackClip);
            if (_hitClip != null) Destroy(_hitClip);
            if (_goldenHitClip != null) Destroy(_goldenHitClip);
            if (_fallWhistleClip != null) Destroy(_fallWhistleClip);
            if (_roundEndClip != null) Destroy(_roundEndClip);
            if (_penaltyBuzzClip != null) Destroy(_penaltyBuzzClip);
            if (_waveUpClip != null) Destroy(_waveUpClip);
        }
    }
}
