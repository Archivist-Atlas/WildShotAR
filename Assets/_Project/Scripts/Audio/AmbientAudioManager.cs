using System.Collections;
using ARLaserTag.DuckHunt;
using UnityEngine;

namespace ARLaserTag.Audio
{
    public enum AmbientSoundscape
    {
        None = 0,
        MenuTheme = 1,
        Forest = 2,
        Fields = 3,
        Lake = 4
    }

    /// <summary>
    /// Manages smooth crossfading outdoor nature soundscapes (Forêt, Champs, Étang),
    /// subtle menu music, and crisp tactile UI click / confirm / back sound effects.
    /// </summary>
    public class AmbientAudioManager : MonoBehaviour
    {
        [Header("Looping Soundscapes")]
        [SerializeField] private AudioClip menuThemeClip;
        [SerializeField] private AudioClip forestAmbientClip;
        [SerializeField] private AudioClip fieldsAmbientClip;
        [SerializeField] private AudioClip lakeAmbientClip;

        [Header("UI Click SFX")]
        [SerializeField] private AudioClip uiClickClip;
        [SerializeField] private AudioClip uiConfirmClip;
        [SerializeField] private AudioClip uiBackClip;

        [Header("Volume Tuning")]
        [SerializeField] private float crossfadeSeconds = 0.75f;

        private AudioSource _loopSourceA;
        private AudioSource _loopSourceB;
        private AudioSource _uiSfxSource;
        private bool _usingSourceA = true;

        private AmbientSoundscape _activeSoundscape = AmbientSoundscape.None;
        private float _ambientVolumeMultiplier = 0.70f;
        private float _activeBaseWeight = 0.35f;
        private Coroutine _fadeRoutine;

        private void Awake()
        {
            _loopSourceA = CreateSource("AmbientLoopA", loop: true);
            _loopSourceB = CreateSource("AmbientLoopB", loop: true);
            _uiSfxSource = CreateSource("UiSfxSource", loop: false);
        }

        public void SetAmbientVolume(float normalizedVolume)
        {
            _ambientVolumeMultiplier = Mathf.Clamp01(normalizedVolume);
            if (_fadeRoutine == null)
            {
                AudioSource active = _usingSourceA ? _loopSourceA : _loopSourceB;
                if (active != null && active.isPlaying)
                {
                    active.volume = _activeBaseWeight * _ambientVolumeMultiplier;
                }
            }
        }

        public void PlaySoundscape(AmbientSoundscape soundscape)
        {
            if (soundscape == _activeSoundscape)
            {
                return;
            }

            _activeSoundscape = soundscape;
            AudioClip nextClip = GetClipFor(soundscape);
            _activeBaseWeight = GetBaseWeightFor(soundscape);

            if (_fadeRoutine != null)
            {
                StopCoroutine(_fadeRoutine);
            }
            _fadeRoutine = StartCoroutine(CrossfadeRoutine(nextClip, _activeBaseWeight));
        }

        public void PlayForDuckEnvironment(DuckHuntEnvironment env)
        {
            switch (env)
            {
                case DuckHuntEnvironment.Forest:
                    PlaySoundscape(AmbientSoundscape.Forest);
                    break;
                case DuckHuntEnvironment.Fields:
                    PlaySoundscape(AmbientSoundscape.Fields);
                    break;
                case DuckHuntEnvironment.Lake:
                    PlaySoundscape(AmbientSoundscape.Lake);
                    break;
                default:
                    PlaySoundscape(AmbientSoundscape.None);
                    break;
            }
        }

        public void PlayUiClick()
        {
            if (_uiSfxSource != null && uiClickClip != null)
            {
                _uiSfxSource.pitch = Random.Range(0.97f, 1.03f);
                _uiSfxSource.PlayOneShot(uiClickClip, 0.70f);
            }
        }

        public void PlayUiConfirm()
        {
            if (_uiSfxSource != null && uiConfirmClip != null)
            {
                _uiSfxSource.pitch = 1f;
                _uiSfxSource.PlayOneShot(uiConfirmClip, 0.78f);
            }
        }

        public void PlayUiBack()
        {
            if (_uiSfxSource != null && uiBackClip != null)
            {
                _uiSfxSource.pitch = 1f;
                _uiSfxSource.PlayOneShot(uiBackClip, 0.65f);
            }
        }

        private IEnumerator CrossfadeRoutine(AudioClip nextClip, float targetBaseWeight)
        {
            AudioSource fadeOut = _usingSourceA ? _loopSourceA : _loopSourceB;
            AudioSource fadeIn = _usingSourceA ? _loopSourceB : _loopSourceA;
            _usingSourceA = !_usingSourceA;

            float startOutVol = fadeOut != null ? fadeOut.volume : 0f;

            if (fadeIn != null)
            {
                fadeIn.Stop();
                fadeIn.clip = nextClip;
                fadeIn.volume = 0f;
                if (nextClip != null)
                {
                    fadeIn.Play();
                }
            }

            float elapsed = 0f;
            float dur = Mathf.Max(0.05f, crossfadeSeconds);
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                if (fadeOut != null && fadeOut.isPlaying)
                {
                    fadeOut.volume = Mathf.Lerp(startOutVol, 0f, t);
                }
                if (fadeIn != null && nextClip != null)
                {
                    fadeIn.volume = Mathf.Lerp(0f, targetBaseWeight * _ambientVolumeMultiplier, t);
                }
                yield return null;
            }

            if (fadeOut != null)
            {
                fadeOut.volume = 0f;
                fadeOut.Stop();
            }

            if (fadeIn != null && nextClip != null)
            {
                fadeIn.volume = targetBaseWeight * _ambientVolumeMultiplier;
            }

            _fadeRoutine = null;
        }

        private AudioClip GetClipFor(AmbientSoundscape s)
        {
            return s switch
            {
                AmbientSoundscape.MenuTheme => menuThemeClip,
                AmbientSoundscape.Forest => forestAmbientClip,
                AmbientSoundscape.Fields => fieldsAmbientClip,
                AmbientSoundscape.Lake => lakeAmbientClip,
                _ => null
            };
        }

        private static float GetBaseWeightFor(AmbientSoundscape s)
        {
            return s switch
            {
                AmbientSoundscape.MenuTheme => 0.36f,
                AmbientSoundscape.Forest => 0.58f,
                AmbientSoundscape.Fields => 0.45f,
                AmbientSoundscape.Lake => 0.50f,
                _ => 0f
            };
        }

        private AudioSource CreateSource(string childName, bool loop)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }
    }
}
