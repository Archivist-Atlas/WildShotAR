using ARLaserTag.Audio;
using ARLaserTag.DuckHunt;
using ARLaserTag.Haptics;
using UnityEngine;

namespace ARLaserTag.Core
{
    /// <summary>
    /// Persists and applies player audio, gyro/touch aiming sensitivity, and vibration preferences in PlayerPrefs.
    /// </summary>
    public class SettingsManager : MonoBehaviour
    {
        private const string KeyMasterVol = "ARFPS_Set_MasterVol";
        private const string KeyAmbientVol = "ARFPS_Set_AmbientVol";
        private const string KeyGyroSens = "ARFPS_Set_GyroSens";
        private const string KeyTouchSens = "ARFPS_Set_TouchSens";
        private const string KeyHaptics = "ARFPS_Set_Haptics";
        private const string KeyCardboardVR = "ARFPS_Set_CardboardVR";

        [SerializeField] private AmbientAudioManager ambientAudio;
        [SerializeField] private DuckHuntEnvironmentController envController;
        [SerializeField] private HapticManager hapticManager;

        public float MasterVolume { get; private set; } = 0.92f;
        public float AmbientVolume { get; private set; } = 0.72f;
        public float GyroSensitivity { get; private set; } = 1.25f;
        public float TouchSensitivity { get; private set; } = 0.14f;
        public bool HapticsEnabled { get; private set; } = true;
        public bool CardboardVREnabled { get; private set; }

        private void Awake()
        {
            if (ambientAudio == null) ambientAudio = FindAnyObjectByType<AmbientAudioManager>();
            if (envController == null) envController = FindAnyObjectByType<DuckHuntEnvironmentController>();
            if (hapticManager == null) hapticManager = FindAnyObjectByType<HapticManager>();

            Load();
            ApplyAll();
        }

        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            AudioListener.volume = MasterVolume;
            PlayerPrefs.SetFloat(KeyMasterVol, MasterVolume);
        }

        public void SetAmbientVolume(float value)
        {
            AmbientVolume = Mathf.Clamp01(value);
            ambientAudio?.SetAmbientVolume(AmbientVolume);
            PlayerPrefs.SetFloat(KeyAmbientVol, AmbientVolume);
        }

        public void SetGyroSensitivity(float value)
        {
            GyroSensitivity = Mathf.Clamp(value, 0.35f, 2.60f);
            envController?.SetAimSensitivities(GyroSensitivity, TouchSensitivity);
            PlayerPrefs.SetFloat(KeyGyroSens, GyroSensitivity);
        }

        public void SetTouchSensitivity(float value)
        {
            TouchSensitivity = Mathf.Clamp(value, 0.05f, 0.30f);
            envController?.SetAimSensitivities(GyroSensitivity, TouchSensitivity);
            PlayerPrefs.SetFloat(KeyTouchSens, TouchSensitivity);
        }

        public void SetHapticsEnabled(bool enabled)
        {
            HapticsEnabled = enabled;
            hapticManager?.SetEnabled(HapticsEnabled);
            PlayerPrefs.SetInt(KeyHaptics, HapticsEnabled ? 1 : 0);
        }

        public void SetCardboardVREnabled(bool enabled)
        {
            CardboardVREnabled = enabled;
            PlayerPrefs.SetInt(KeyCardboardVR, CardboardVREnabled ? 1 : 0);
        }

        public void ResetToDefaults()
        {
            SetMasterVolume(0.92f);
            SetAmbientVolume(0.72f);
            SetGyroSensitivity(1.25f);
            SetTouchSensitivity(0.14f);
            SetHapticsEnabled(true);
            SetCardboardVREnabled(false);
            Save();
        }

        public void Save()
        {
            PlayerPrefs.Save();
        }

        private void Load()
        {
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVol, 0.92f));
            AmbientVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyAmbientVol, 0.72f));
            GyroSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeyGyroSens, 1.25f), 0.35f, 2.60f);
            TouchSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeyTouchSens, 0.14f), 0.05f, 0.30f);
            HapticsEnabled = PlayerPrefs.GetInt(KeyHaptics, 1) != 0;
            CardboardVREnabled = PlayerPrefs.GetInt(KeyCardboardVR, 0) != 0;
        }

        private void ApplyAll()
        {
            AudioListener.volume = MasterVolume;
            ambientAudio?.SetAmbientVolume(AmbientVolume);
            envController?.SetAimSensitivities(GyroSensitivity, TouchSensitivity);
            hapticManager?.SetEnabled(HapticsEnabled);
        }
    }
}
