using UnityEngine;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Handles first-person firearm sound effects (gunshot, dry-fire click,
    /// magazine eject, magazine insert, and slide rack).
    /// Plays real WAV AudioClips assigned in WeaponConfigSO with slight pitch variation.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class WeaponAudioController : MonoBehaviour
    {
        private AudioSource _audioSource;
        private WeaponConfigSO _config;

        private AudioClip _fallbackFireClip;
        private AudioClip _fallbackDryFireClip;
        private AudioClip _fallbackReloadStartClip;
        private AudioClip _fallbackReloadCompleteClip;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f; // Crisp 2D first-person audio

            // Kept strictly as safety fallbacks if a custom WeaponConfigSO has unassigned clips
            _fallbackFireClip = ProceduralWeaponAudio.CreateLaserShotClip();
            _fallbackDryFireClip = ProceduralWeaponAudio.CreateDryFireClip();
            _fallbackReloadStartClip = ProceduralWeaponAudio.CreateReloadStartClip();
            _fallbackReloadCompleteClip = ProceduralWeaponAudio.CreateReloadCompleteClip();
        }

        public void Configure(WeaponConfigSO config)
        {
            _config = config;
        }

        public void PlayFire()
        {
            AudioClip clip = _config != null && _config.fireClip != null ? _config.fireClip : _fallbackFireClip;
            PlayOneShotWithVariance(clip, 1.0f, applyVariance: true);
        }

        public void PlayDryFire()
        {
            AudioClip clip = _config != null && _config.dryFireClip != null ? _config.dryFireClip : _fallbackDryFireClip;
            PlayOneShotWithVariance(clip, 0.90f, applyVariance: true);
        }

        public void PlayReloadStart()
        {
            AudioClip clip = _config != null && _config.reloadStartClip != null ? _config.reloadStartClip : _fallbackReloadStartClip;
            PlayOneShotWithVariance(clip, 0.92f, applyVariance: false);
        }

        public void PlayReloadMagIn()
        {
            AudioClip clip = _config != null ? _config.reloadMagInClip : null;
            if (clip != null)
            {
                PlayOneShotWithVariance(clip, 0.95f, applyVariance: false);
            }
        }

        public void PlayReloadComplete()
        {
            AudioClip clip = _config != null && _config.reloadCompleteClip != null ? _config.reloadCompleteClip : _fallbackReloadCompleteClip;
            PlayOneShotWithVariance(clip, 0.95f, applyVariance: false);
        }

        private void PlayOneShotWithVariance(AudioClip clip, float volumeMultiplier, bool applyVariance)
        {
            if (clip == null || _audioSource == null)
            {
                return;
            }

            float baseVolume = _config != null ? _config.audioVolume : 0.92f;
            float basePitch = _config != null ? _config.basePitch : 1f;
            float variance = applyVariance && _config != null ? _config.pitchVariance : 0f;
            _audioSource.pitch = basePitch + Random.Range(-variance, variance);
            _audioSource.PlayOneShot(clip, Mathf.Clamp01(baseVolume * volumeMultiplier));
        }

        private void OnDestroy()
        {
            if (_fallbackFireClip != null) Destroy(_fallbackFireClip);
            if (_fallbackDryFireClip != null) Destroy(_fallbackDryFireClip);
            if (_fallbackReloadStartClip != null) Destroy(_fallbackReloadStartClip);
            if (_fallbackReloadCompleteClip != null) Destroy(_fallbackReloadCompleteClip);
        }
    }
}
