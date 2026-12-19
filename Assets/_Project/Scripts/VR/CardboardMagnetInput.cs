using System;
using System.Collections;
using ARLaserTag.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace ARLaserTag.VR
{
    /// <summary>
    /// Universal Google Cardboard VR trigger & reload input handler:
    /// - Cardboard v1 side magnet button (MagneticFieldSensor flux-spike detection with baseline EMA & calibration).
    /// - Cardboard v2 capacitive screen tap (any single touch anywhere on screen during VR gameplay).
    /// - Gamepad/keyboard Space fallback for testing.
    ///
    /// Gestures with a single button:
    /// - Short press/tap: Fire (or auto-reload when magazine is empty).
    /// - Hold (> 0.12s): Continuous AUTO fire on automatic weapons (UZI / AK-47).
    /// - Double-click (< 0.38s) OR long hold (> 0.65s on semi-auto): Manual Reload.
    /// </summary>
    public class CardboardMagnetInput : MonoBehaviour
    {
        private const string PrefsMagnetThreshold = "ARFPS_VR_MagnetThreshold";

        [Header("Magnet Detection Tuning")]
        [SerializeField] private float defaultThresholdMicroTesla = 48f;
        [SerializeField] private float minDebounceSeconds = 0.18f;
        [SerializeField] private float doubleClickWindowSeconds = 0.38f;
        [SerializeField] private float longPressReloadSeconds = 0.65f;

        public float TriggerThresholdMicroTesla { get; private set; }
        public float LastMagneticDelta { get; private set; }
        public bool IsActive { get; private set; }
        public bool IsCalibrating { get; private set; }
        public bool HasMagnetSensor => MagneticFieldSensor.current != null;

        public event Action OnTriggerPressed;
        public event Action<bool> OnTriggerHeldChanged;
        public event Action OnReloadTriggered;

        private bool _hasBaseline;
        private Vector3 _baselineField;
        private bool _magnetPulled;
        private bool _touchHeld;
        private bool _keyHeld;
        private bool _compositeHeld;
        private float _lastPressTime = -10f;
        private float _holdStartTime = -10f;
        private bool _longPressReloadFired;
        private Coroutine _calibrationRoutine;

        private void Awake()
        {
            TriggerThresholdMicroTesla = Mathf.Clamp(
                PlayerPrefs.GetFloat(PrefsMagnetThreshold, defaultThresholdMicroTesla),
                20f, 150f);
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            StopCalibration();
            ReleaseCompositeHold();
        }

        public void SetActive(bool active)
        {
            if (IsActive == active) return;
            IsActive = active;

            if (active)
            {
                EnableMagnetSensorIfPresent();
                _hasBaseline = false;
                _magnetPulled = false;
                _touchHeld = false;
                _keyHeld = false;
                _compositeHeld = false;
                _lastPressTime = -10f;
            }
            else
            {
                ReleaseCompositeHold();
            }
        }

        public void StartCalibration(Action<string> onStatus, Action<bool> onComplete)
        {
            StopCalibration();
            _calibrationRoutine = StartCoroutine(CalibrateMagnetRoutine(onStatus, onComplete));
        }

        public void StopCalibration()
        {
            if (_calibrationRoutine != null)
            {
                StopCoroutine(_calibrationRoutine);
                _calibrationRoutine = null;
            }
            IsCalibrating = false;
        }

        private IEnumerator CalibrateMagnetRoutine(Action<string> onStatus, Action<bool> onComplete)
        {
            IsCalibrating = true;
            EnableMagnetSensorIfPresent();

            MagneticFieldSensor sensor = MagneticFieldSensor.current;
            if (sensor == null)
            {
                IsCalibrating = false;
                onStatus?.Invoke(LocalizationManager.Get("vr_cal_fail"));
                onComplete?.Invoke(false);
                yield break;
            }

            // Phase 1: Sample resting baseline (~0.8s)
            onStatus?.Invoke(LocalizationManager.Get("vr_cal_rest"));
            Vector3 sum = Vector3.zero;
            int samples = 0;
            float tEnd = Time.unscaledTime + 0.8f;
            while (Time.unscaledTime < tEnd)
            {
                sum += sensor.magneticField.ReadValue();
                samples++;
                yield return null;
            }

            if (samples == 0)
            {
                IsCalibrating = false;
                onStatus?.Invoke(LocalizationManager.Get("vr_cal_fail"));
                onComplete?.Invoke(false);
                yield break;
            }

            Vector3 restBase = sum / samples;
            _baselineField = restBase;
            _hasBaseline = true;

            // Phase 2: Wait up to 4.2s for user to pull & release the magnet button once
            onStatus?.Invoke(LocalizationManager.Get("vr_cal_pull"));
            float peakDelta = 0f;
            tEnd = Time.unscaledTime + 4.2f;
            while (Time.unscaledTime < tEnd)
            {
                float d = (sensor.magneticField.ReadValue() - restBase).magnitude;
                if (d > peakDelta) peakDelta = d;
                if (peakDelta >= 26f && d < peakDelta * 0.55f)
                {
                    break;
                }
                yield return null;
            }

            IsCalibrating = false;
            _calibrationRoutine = null;

            if (peakDelta >= 22f)
            {
                TriggerThresholdMicroTesla = Mathf.Clamp(peakDelta * 0.48f, 22f, 140f);
                PlayerPrefs.SetFloat(PrefsMagnetThreshold, TriggerThresholdMicroTesla);
                PlayerPrefs.Save();
                onStatus?.Invoke(LocalizationManager.Format("vr_cal_done", Mathf.RoundToInt(TriggerThresholdMicroTesla)));
                onComplete?.Invoke(true);
            }
            else
            {
                onStatus?.Invoke(LocalizationManager.Get("vr_cal_fail"));
                onComplete?.Invoke(false);
            }
        }

        private void Update()
        {
            if (!IsActive || IsCalibrating || Time.timeScale <= 0.01f)
            {
                if (_compositeHeld) ReleaseCompositeHold();
                return;
            }

            PollMagneticButton();
            PollCapacitiveTap();
            PollHardwareFallback();

            bool heldNow = _magnetPulled || _touchHeld || _keyHeld;
            if (heldNow != _compositeHeld)
            {
                _compositeHeld = heldNow;
                OnTriggerHeldChanged?.Invoke(_compositeHeld);

                if (_compositeHeld)
                {
                    _holdStartTime = Time.unscaledTime;
                    _longPressReloadFired = false;

                    float sinceLast = Time.unscaledTime - _lastPressTime;
                    _lastPressTime = Time.unscaledTime;
                    if (sinceLast <= doubleClickWindowSeconds)
                    {
                        OnReloadTriggered?.Invoke();
                    }
                    else
                    {
                        OnTriggerPressed?.Invoke();
                    }
                }
            }
            else if (_compositeHeld && !_longPressReloadFired)
            {
                if (Time.unscaledTime - _holdStartTime >= longPressReloadSeconds)
                {
                    _longPressReloadFired = true;
                    OnReloadTriggered?.Invoke();
                }
            }
        }

        private void PollMagneticButton()
        {
            MagneticFieldSensor sensor = MagneticFieldSensor.current;
            if (sensor == null || !sensor.enabled)
            {
                _magnetPulled = false;
                return;
            }

            Vector3 field = sensor.magneticField.ReadValue();
            if (!_hasBaseline)
            {
                if (field.sqrMagnitude > 1f)
                {
                    _baselineField = field;
                    _hasBaseline = true;
                }
                return;
            }

            float delta = (field - _baselineField).magnitude;
            LastMagneticDelta = delta;

            if (!_magnetPulled)
            {
                if (delta >= TriggerThresholdMicroTesla && (Time.unscaledTime - _lastPressTime) >= minDebounceSeconds)
                {
                    _magnetPulled = true;
                }
                else
                {
                    // Slow EMA tracks natural ambient field drift without absorbing quick magnet pulls
                    _baselineField = Vector3.Lerp(_baselineField, field, Mathf.Clamp01(Time.unscaledDeltaTime * 1.4f));
                }
            }
            else
            {
                // Hysteresis release at 55% of trigger threshold
                if (delta <= TriggerThresholdMicroTesla * 0.55f)
                {
                    _magnetPulled = false;
                }
            }
        }

        private void PollCapacitiveTap()
        {
            var touches = Touch.activeTouches;
            bool anyDown = false;
            for (int i = 0; i < touches.Count; i++)
            {
                var ph = touches[i].phase;
                if (ph == UnityEngine.InputSystem.TouchPhase.Began ||
                    ph == UnityEngine.InputSystem.TouchPhase.Moved ||
                    ph == UnityEngine.InputSystem.TouchPhase.Stationary)
                {
                    anyDown = true;
                    break;
                }
            }
            _touchHeld = anyDown;
        }

        private void PollHardwareFallback()
        {
            bool down = false;
            if (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) down = true;
            if (Gamepad.current != null &&
                (Gamepad.current.rightTrigger.isPressed || Gamepad.current.buttonSouth.isPressed))
            {
                down = true;
            }
            _keyHeld = down;
        }

        private void ReleaseCompositeHold()
        {
            _magnetPulled = false;
            _touchHeld = false;
            _keyHeld = false;
            if (_compositeHeld)
            {
                _compositeHeld = false;
                OnTriggerHeldChanged?.Invoke(false);
            }
        }

        private static void EnableMagnetSensorIfPresent()
        {
            MagneticFieldSensor sensor = MagneticFieldSensor.current;
            if (sensor != null && !sensor.enabled)
            {
                InputSystem.EnableDevice(sensor);
            }
        }
    }
}
