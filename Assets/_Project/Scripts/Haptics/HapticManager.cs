using UnityEngine;

namespace ARLaserTag.Haptics
{
    /// <summary>
    /// Android haptic feedback manager using native VibrationEffect (API 26+)
    /// with safe fallback for older APIs and no-op behavior in Unity Editor.
    /// </summary>
    public class HapticManager : MonoBehaviour
    {
        [SerializeField] private bool hapticsEnabled = true;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _vibrator;
        private AndroidJavaClass _vibrationEffectClass;
        private int _sdkInt;
#endif

        private void Awake()
        {
            InitializeAndroidVibrator();
        }

        public void SetEnabled(bool enabled)
        {
            hapticsEnabled = enabled;
        }

        public void TriggerLightTap()
        {
            Vibrate(20, 90);
        }

        public void TriggerShotFeedback()
        {
            Vibrate(35, 160);
        }

        public void TriggerShotgunFeedback()
        {
            Vibrate(70, 235);
        }

        public void TriggerDryFireFeedback()
        {
            Vibrate(15, 70);
        }

        public void TriggerHitReceivedFeedback()
        {
            Vibrate(200, 255);
        }

        public void TriggerEliminatedFeedback()
        {
            Vibrate(450, 255);
        }

        public void TriggerHitConfirmedFeedback()
        {
            Vibrate(45, 190);
        }

        public void TriggerHitConfirmFeedback() => TriggerHitConfirmedFeedback();
        public void TriggerKillFeedback() => Vibrate(95, 235);
        public void TriggerHeavyImpact() => Vibrate(280, 255);

        public void Vibrate(long milliseconds, int amplitude)
        {
            if (!hapticsEnabled)
            {
                return;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            if (_vibrator == null)
            {
                Handheld.Vibrate();
                return;
            }

            try
            {
                int clampedAmplitude = Mathf.Clamp(amplitude, 1, 255);
                if (_sdkInt >= 26 && _vibrationEffectClass != null)
                {
                    using AndroidJavaObject effect = _vibrationEffectClass.CallStatic<AndroidJavaObject>(
                        "createOneShot", milliseconds, clampedAmplitude);
                    _vibrator.Call("vibrate", effect);
                }
                else
                {
                    _vibrator.Call("vibrate", milliseconds);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[HapticManager] Native vibration failed, falling back: {ex.Message}");
                Handheld.Vibrate();
            }
#endif
        }

        private void InitializeAndroidVibrator()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using AndroidJavaClass versionClass = new AndroidJavaClass("android.os.Build$VERSION");
                _sdkInt = versionClass.GetStatic<int>("SDK_INT");

                using AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                _vibrator = currentActivity.Call<AndroidJavaObject>("getSystemService", "vibrator");

                if (_sdkInt >= 26)
                {
                    _vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[HapticManager] Could not initialize Android Vibrator: {ex.Message}");
            }
#endif
        }

        private void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            _vibrator?.Dispose();
            _vibrationEffectClass?.Dispose();
#endif
        }
    }
}
