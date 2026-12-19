using System.Collections.Generic;
using ARLaserTag.AR;
using ARLaserTag.ShootingRange;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace ARLaserTag.DuckHunt
{
    /// <summary>
    /// Manages switching between real ARCore camera feed and Non-AR 3D Scenic Environments
    /// (Étang & Roseaux, Champs & Prairie, Forêt & Montagne, Stand de Tir Tactique).
    /// Supports both Mode 180° (seated, zero rear camera) and Mode 360° (silent background 6DoF tracking).
    /// </summary>
    public class DuckHuntEnvironmentController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ARManager arManager;

        [Header("Full 3D Realistic Forest Asset Pack (Poly Haven CC0)")]
        [SerializeField] private RealisticForestAssetPack realisticForestAssets;

        [Header("Full 3D Realistic Fields Asset Pack (Poly Haven CC0)")]
        [SerializeField] private RealisticFieldsAssetPack realisticFieldsAssets;

        [Header("Full 3D Realistic Lake Asset Pack (Poly Haven CC0 + Animated Water)")]
        [SerializeField] private RealisticLakeAssetPack realisticLakeAssets;

        [Header("Seated 180° Aiming Tuning")]
        [SerializeField] private float maxYawDegrees = 62f;
        [SerializeField] private float minPitchDegrees = -14f;
        [SerializeField] private float maxPitchDegrees = 42f;
        [SerializeField] private float touchDragSensitivity = 0.14f;
        [SerializeField] private float gyroSensitivity = 1.25f;

        [Header("360° Silent ARCore 6DoF Walking Zone (~50 m² circle)")]
        [SerializeField] private float walkableRadiusMeters = 4.0f;

        public bool IsScenicNonArActive { get; private set; }
        public DuckHuntEnvironment ActiveEnvironment { get; private set; } = DuckHuntEnvironment.ARCamera;
        public Transform ScenicWorldRoot => _scenicWorldRoot != null ? _scenicWorldRoot.transform : null;

        private GameObject _scenicWorldRoot;
        private Transform _skyDomeTransform;
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Transform> _swayingProps = new List<Transform>();
        private readonly List<Quaternion> _swayBaseRotations = new List<Quaternion>();

        private ARCameraBackground _arCamBg;
        private TrackedPoseDriver _trackedPoseDriver;
        private Camera _mainCam;

        private bool _isFull360Yaw;
        private float _activeMaxYaw = 105f;
        private float _activeMinPitch = -34f;
        private float _activeMaxPitch = 82f;

        // Saved lighting/fog state so exiting Forest restores AR defaults cleanly
        private bool _savedRenderState;
        private bool _origFog;
        private Color _origFogColor;
        private FogMode _origFogMode;
        private float _origFogDensity;
        private UnityEngine.Rendering.AmbientMode _origAmbientMode;
        private Color _origAmbientSky;
        private Color _origAmbientEquator;
        private Color _origAmbientGround;
        private Light _sunLight;
        private Quaternion _origSunRot;
        private Color _origSunColor;
        private float _origSunIntensity;

        private float _aimYaw;
        private float _aimPitch;
        private float _touchExtraPitchDeg;
        private int _dragFingerId = -1;
        private Vector2 _lastTouchPos;
        private bool _lookControlEnabled = true;

        // Unified delta-tracking state (prevents ARCore <-> AttitudeSensor teleports, SLAM jumps & zenith gimbal snaps)
        private InputAction _arPosAction;
        private InputAction _arRotAction;
        private bool _hasPrevArPose;
        private Vector3 _prevArPos;
        private Quaternion _prevArRot;
        private float _arWalkYawOffsetDeg;
        private Vector2 _walkTargetXZ;
        private Vector2 _smoothedWalkXZ;
        private bool _hasPrevAttitude;
        private Quaternion _prevAttitudeRot;

        // Google Cardboard VR magnet-immune head tracking (pure Gyroscope + GravitySensor — ZERO magnetometer!)
        public bool IsCardboardVRActive { get; private set; }
        public event System.Action OnVRLookDownReloadGesture;
        private float _aimRoll;
        private float _vrLookDownTimer;
        private float _vrReloadGestureCooldown;

        public void SetCardboardVRActive(bool active)
        {
            IsCardboardVRActive = active;
            _vrLookDownTimer = 0f;
            _hasPrevAttitude = false;
            if (!active)
            {
                _aimRoll = 0f;
            }
            else
            {
                EnableMotionSensorsIfPresent();
            }
        }

        public void SetLookControlEnabled(bool enabled)
        {
            _lookControlEnabled = enabled;
        }

        public void ResetCameraOverride()
        {
            _lookControlEnabled = true;
        }

        private void Awake()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            ResolveCameraComponents();
            CreateArPoseInputActions();
            // Warm up Attitude, Gravity & Gyro sensors early so frame 0 orientation matches real-world tilt!
            EnableMotionSensorsIfPresent();
        }

        private void CreateArPoseInputActions()
        {
            _arPosAction = new InputAction("SilentArPos", InputActionType.Value, expectedControlType: "Vector3");
            _arPosAction.AddBinding("<HandheldARInputDevice>/devicePosition");
            _arPosAction.AddBinding("<XRHMD>/centerEyePosition");

            _arRotAction = new InputAction("SilentArRot", InputActionType.Value, expectedControlType: "Quaternion");
            _arRotAction.AddBinding("<HandheldARInputDevice>/deviceRotation");
            _arRotAction.AddBinding("<XRHMD>/centerEyeRotation");
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void OnDisable()
        {
            DisableArPoseInputActions();
            CleanupScenicWorld();
        }

        private void OnDestroy()
        {
            DisableArPoseInputActions();
            _arPosAction?.Dispose();
            _arRotAction?.Dispose();
        }

        private void EnableArPoseInputActions()
        {
            _arPosAction?.Enable();
            _arRotAction?.Enable();
        }

        private void DisableArPoseInputActions()
        {
            _arPosAction?.Disable();
            _arRotAction?.Disable();
        }

        public void ActivateEnvironment(DuckHuntEnvironment env, DuckHuntAngleMode angleMode = DuckHuntAngleMode.Mode180)
        {
            ResolveCameraComponents();
            CleanupScenicWorld();

            ActiveEnvironment = env;
            _isFull360Yaw = angleMode == DuckHuntAngleMode.Mode360;
            _dragFingerId = -1;
            _hasPrevArPose = false;
            _hasPrevAttitude = false;
            _arWalkYawOffsetDeg = 0f;
            _walkTargetXZ = Vector2.zero;
            _smoothedWalkXZ = Vector2.zero;
            _touchExtraPitchDeg = 0f;

            if (env == DuckHuntEnvironment.ARCamera)
            {
                DisableArPoseInputActions();
                IsScenicNonArActive = false;
                RestoreARCamera();
                return;
            }

            IsScenicNonArActive = true;
            EnableMotionSensorsIfPresent();
            if (_isFull360Yaw)
            {
                EnableArPoseInputActions();
                // Start silent background 6DoF ARCore tracking so walking moves player inside the ~3 m² zone
                // while the 3D world renders 100% fullscreen with ZERO rear camera video shown!
                arManager?.InitializeAR(showCameraBackground: false);
            }
            else
            {
                DisableArPoseInputActions();
                arManager?.ShutdownARCamera();
            }

            EnterScenicCameraMode(env);
            BuildScenicWorld(env);
        }

        public void DeactivateScenicEnvironment()
        {
            DisableArPoseInputActions();
            CleanupScenicWorld();
            if (IsScenicNonArActive)
            {
                IsScenicNonArActive = false;
                ActiveEnvironment = DuckHuntEnvironment.ARCamera;
                RestoreARCamera();
            }
        }

        public void RecenterScenicView()
        {
            // Recenter ONLY horizontal yaw anchor — keep real-world pitch locked to gravity / AttitudeSensor!
            _aimYaw = 0f;
            _hasPrevArPose = false;
            _hasPrevAttitude = false;
            _arWalkYawOffsetDeg = 0f;
            _walkTargetXZ = Vector2.zero;
            _smoothedWalkXZ = Vector2.zero;
            _touchExtraPitchDeg = 0f;

            if (TryReadCurrentRealWorldPitch(out float livePitch))
            {
                _aimPitch = Mathf.Clamp(livePitch, _activeMinPitch, _activeMaxPitch);
            }
        }

        public void SetAimSensitivities(float gyroSens, float touchSens)
        {
            gyroSensitivity = Mathf.Clamp(gyroSens, 0.35f, 2.60f);
            touchDragSensitivity = Mathf.Clamp(touchSens, 0.05f, 0.30f);
        }

        private void Update()
        {
            if (!IsScenicNonArActive || _mainCam == null)
            {
                return;
            }

            // Do not move camera when game is paused (Time.timeScale == 0 or pause menu active) or during defeat cinematic
            if (Time.timeScale <= 0.01f || !_lookControlEnabled)
            {
                // Clear previous pose anchors so unpausing never applies accumulated deltas as a sudden jump.
                _hasPrevArPose = false;
                _hasPrevAttitude = false;
            }
            else
            {
                float dt = Mathf.Max(Time.deltaTime, 0.001f);
                float maxPlausibleRotDeg = Mathf.Max(22f, dt * 500f);
                float maxPlausiblePosStep = Mathf.Max(0.25f, dt * 6.0f);

                // Always keep previous AttitudeSensor sample fresh for seamless ARCore <-> AttitudeSensor handoff.
                // In Cardboard VR mode, NEVER read AttitudeSensor (magnet button spikes magnetometer -> yaw jump!).
                Quaternion worldAttitudeRot = Quaternion.identity;
                bool hasAttitude = !IsCardboardVRActive && TryReadAbsoluteAttitude(out worldAttitudeRot);
                bool hasGravity = TryReadGravityPitch(out float gravPitchDeg);
                bool usingSilent6DoF = false;

                if (!IsCardboardVRActive && _isFull360Yaw && arManager != null && arManager.IsTracking && _arPosAction != null && _arRotAction != null)
                {
                    Vector3 rawPos = _arPosAction.ReadValue<Vector3>();
                    Quaternion rawRot = _arRotAction.ReadValue<Quaternion>();
                    float qLenSq = rawRot.x * rawRot.x + rawRot.y * rawRot.y + rawRot.z * rawRot.z + rawRot.w * rawRot.w;
                    if (qLenSq > 0.01f)
                    {
                        usingSilent6DoF = true;
                        rawRot = rawRot.normalized;

                        // Keep camera video strictly hidden while ARCore tracks 6DoF in background.
                        if (_arCamBg != null && _arCamBg.enabled) _arCamBg.enabled = false;
                        if (_trackedPoseDriver != null && _trackedPoseDriver.enabled) _trackedPoseDriver.enabled = false;

                        Vector3 rawFwd = rawRot * Vector3.forward;
                        Vector3 rawHoriz = Vector3.ProjectOnPlane(rawFwd, Vector3.up);

                        if (!_hasPrevArPose)
                        {
                            // First frame or post-tracking-loss recovery: re-anchor WITHOUT changing _aimYaw or _walkTargetXZ!
                            _hasPrevArPose = true;
                            _prevArPos = rawPos;
                            _prevArRot = rawRot;
                            if (rawHoriz.sqrMagnitude >= 0.04f)
                            {
                                float arYawNow = Mathf.Atan2(rawHoriz.x, rawHoriz.z) * Mathf.Rad2Deg;
                                _arWalkYawOffsetDeg = Mathf.DeltaAngle(arYawNow, _aimYaw);
                            }
                        }
                        else
                        {
                            float posStep = (rawPos - _prevArPos).magnitude;
                            bool rotOk = TryComputeSafeWorldYawDelta(_prevArRot, rawRot, maxPlausibleRotDeg, out float arYawStep);
                            if (rotOk && posStep <= maxPlausiblePosStep)
                            {
                                _aimYaw += arYawStep;

                                Vector3 worldStep = Quaternion.Euler(0f, _arWalkYawOffsetDeg, 0f) * (rawPos - _prevArPos);
                                _walkTargetXZ = Vector2.ClampMagnitude(_walkTargetXZ + new Vector2(worldStep.x, worldStep.z), walkableRadiusMeters);

                                float targetPitch = Mathf.Asin(Mathf.Clamp(rawFwd.y, -1f, 1f)) * Mathf.Rad2Deg + _touchExtraPitchDeg;
                                _aimPitch = Mathf.Abs(targetPitch - _aimPitch) <= 12f
                                    ? targetPitch
                                    : Mathf.Lerp(_aimPitch, targetPitch, Mathf.Clamp01(dt * 14f));
                            }

                            _prevArPos = rawPos;
                            _prevArRot = rawRot;
                            if (rawHoriz.sqrMagnitude >= 0.04f)
                            {
                                float arYawNow = Mathf.Atan2(rawHoriz.x, rawHoriz.z) * Mathf.Rad2Deg;
                                _arWalkYawOffsetDeg = Mathf.DeltaAngle(arYawNow, _aimYaw);
                            }
                        }

                        UpdateTouchDragAiming(useAbsolutePitch: true);
                    }
                }

                if (IsCardboardVRActive)
                {
                    // Pure magnet-immune VR tracking: 1:1 Gyroscope yaw/pitch/roll + GravitySensor complementary tilt stabilization
                    _hasPrevArPose = false;
                    UpdateVRGyroAndGravity(dt, hasGravity, gravPitchDeg);
                }
                else if (!usingSilent6DoF)
                {
                    // Re-anchor cleanly whenever ARCore resumes tracking, and hold current _walkTargetXZ (never teleport to 0,0!).
                    _hasPrevArPose = false;

                    bool useAbsolutePitch = hasAttitude || hasGravity;
                    UpdateTouchDragAiming(useAbsolutePitch: useAbsolutePitch);

                    if (hasAttitude)
                    {
                        if (_hasPrevAttitude && TryComputeSafeWorldYawDelta(_prevAttitudeRot, worldAttitudeRot, maxPlausibleRotDeg, out float attYawStep))
                        {
                            float yawSensMult = _isFull360Yaw ? 1.0f : Mathf.Clamp(gyroSensitivity / 1.25f, 0.55f, 1.85f);
                            _aimYaw += attYawStep * yawSensMult;
                        }

                        Vector3 worldFwd = worldAttitudeRot * Vector3.forward;
                        float targetPitch = Mathf.Asin(Mathf.Clamp(worldFwd.y, -1f, 1f)) * Mathf.Rad2Deg + _touchExtraPitchDeg;
                        _aimPitch = Mathf.Abs(targetPitch - _aimPitch) <= 12f
                            ? targetPitch
                            : Mathf.Lerp(_aimPitch, targetPitch, Mathf.Clamp01(dt * 14f));
                    }
                    else
                    {
                        UpdateGyroAiming(updatePitch: !hasGravity);
                        if (hasGravity)
                        {
                            _aimPitch = Mathf.Lerp(_aimPitch, gravPitchDeg + _touchExtraPitchDeg, Mathf.Clamp01(dt * 16f));
                        }
                    }
                }

                // Keep previous AttitudeSensor state updated continuously regardless of active tracking source.
                if (hasAttitude)
                {
                    _hasPrevAttitude = true;
                    _prevAttitudeRot = worldAttitudeRot;
                }
                else
                {
                    _hasPrevAttitude = false;
                }

                // Single unified camera transform application (continuous yaw, pitch & walked XZ).
                if (!_isFull360Yaw)
                {
                    _aimYaw = Mathf.Clamp(_aimYaw, -_activeMaxYaw, _activeMaxYaw);
                }
                else
                {
                    _aimYaw = Mathf.Repeat(_aimYaw + 180f, 360f) - 180f;
                }
                _aimPitch = Mathf.Clamp(_aimPitch, _activeMinPitch, _activeMaxPitch);

                _smoothedWalkXZ = Vector2.Lerp(_smoothedWalkXZ, _walkTargetXZ, Mathf.Clamp01(dt * 14f));
                float eyeY = ComputeActiveCameraEyeY(ActiveEnvironment, _smoothedWalkXZ.x, _smoothedWalkXZ.y);
                _mainCam.transform.position = new Vector3(_smoothedWalkXZ.x, eyeY, _smoothedWalkXZ.y);
                _mainCam.transform.rotation = Quaternion.Euler(-_aimPitch, _aimYaw, IsCardboardVRActive ? _aimRoll : 0f);

                if (IsCardboardVRActive)
                {
                    if (_vrReloadGestureCooldown > 0f) _vrReloadGestureCooldown -= dt;
                    if (_aimPitch < -55f && _vrReloadGestureCooldown <= 0f)
                    {
                        _vrLookDownTimer += dt;
                        if (_vrLookDownTimer >= 0.45f)
                        {
                            _vrLookDownTimer = 0f;
                            _vrReloadGestureCooldown = 2.2f;
                            OnVRLookDownReloadGesture?.Invoke();
                        }
                    }
                    else
                    {
                        _vrLookDownTimer = 0f;
                    }
                }

                if (_skyDomeTransform != null)
                {
                    _skyDomeTransform.position = _mainCam.transform.position;
                }
            }

            // Gentle wind sway on foreground reeds / cattails / ferns / tall grass / golden wheat around base slope rotation
            float t = Time.time;
            float swayAmp = ActiveEnvironment == DuckHuntEnvironment.Lake ? 2.1f : 1.8f;
            for (int i = 0; i < _swayingProps.Count; i++)
            {
                Transform tr = _swayingProps[i];
                if (tr == null) continue;
                float sway = Mathf.Sin(t * 1.35f + i * 0.9f) * swayAmp;
                Quaternion baseRot = i < _swayBaseRotations.Count ? _swayBaseRotations[i] : Quaternion.identity;
                tr.localRotation = baseRot * Quaternion.Euler(sway * 0.45f, 0f, sway);
            }
        }

        private void UpdateVRGyroAndGravity(float dt, bool hasGravity, float gravPitchDeg)
        {
            UnityEngine.InputSystem.Gyroscope gyro = UnityEngine.InputSystem.Gyroscope.current;
            if (gyro != null && gyro.enabled)
            {
                Vector3 angVel = gyro.angularVelocity.ReadValue();
                if (angVel.sqrMagnitude >= 0.00015f)
                {
                    float yawDelta = -angVel.y * Mathf.Rad2Deg * dt;
                    float pitchDelta = angVel.x * Mathf.Rad2Deg * dt;
                    float rollDelta = -angVel.z * Mathf.Rad2Deg * dt;
                    if (!InputSystem.settings.compensateForScreenOrientation && Screen.orientation == ScreenOrientation.LandscapeRight)
                    {
                        yawDelta = -yawDelta;
                        pitchDelta = -pitchDelta;
                        rollDelta = -rollDelta;
                    }
                    _aimYaw += yawDelta;
                    _aimPitch += pitchDelta;
                    _aimRoll += rollDelta;
                }
            }

            if (hasGravity)
            {
                _aimPitch = Mathf.Lerp(_aimPitch, gravPitchDeg, Mathf.Clamp01(dt * 2.4f));
                UnityEngine.InputSystem.GravitySensor grav = UnityEngine.InputSystem.GravitySensor.current;
                if (grav != null && grav.enabled)
                {
                    Vector3 g = grav.gravity.ReadValue();
                    float gravRollDeg = Mathf.Atan2(-g.x, -g.y) * Mathf.Rad2Deg;
                    if (!float.IsNaN(gravRollDeg) && Mathf.Abs(g.z) < 0.88f)
                    {
                        _aimRoll = Mathf.LerpAngle(_aimRoll, gravRollDeg, Mathf.Clamp01(dt * 3.0f));
                    }
                }
            }
            _aimRoll = Mathf.Clamp(_aimRoll, -45f, 45f);
        }

        private void UpdateGyroAiming(bool updatePitch)
        {
            UnityEngine.InputSystem.Gyroscope gyro = UnityEngine.InputSystem.Gyroscope.current;
            if (gyro == null || !gyro.enabled) return;

            Vector3 angVel = gyro.angularVelocity.ReadValue();
            if (angVel.sqrMagnitude < 0.00025f) return; // Ignore sensor noise deadzone

            // Map device angular velocity (rad/s) cleanly in landscape orientation
            float dt = Time.deltaTime;
            float yawDelta = -angVel.y * Mathf.Rad2Deg * dt * gyroSensitivity;
            float pitchDelta = angVel.x * Mathf.Rad2Deg * dt * gyroSensitivity;

            if (!InputSystem.settings.compensateForScreenOrientation && Screen.orientation == ScreenOrientation.LandscapeRight)
            {
                yawDelta = -yawDelta;
                pitchDelta = -pitchDelta;
            }

            _aimYaw += yawDelta;
            if (updatePitch)
            {
                _aimPitch += pitchDelta;
            }
        }

        private void UpdateTouchDragAiming(bool useAbsolutePitch)
        {
            var touches = Touch.activeTouches;
            bool trackedStillActive = false;

            for (int i = 0; i < touches.Count; i++)
            {
                Touch t = touches[i];

                if (_dragFingerId == -1 && t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    // Skip touches starting on UI buttons (FIRE, RELOAD, PAUSE)
                    if (IsTouchOverUI(t.touchId)) continue;
                    // Also leave bottom-right trigger cluster responsive to quick taps
                    if (t.screenPosition.x > Screen.width * 0.72f && t.screenPosition.y < Screen.height * 0.42f) continue;

                    _dragFingerId = t.touchId;
                    _lastTouchPos = t.screenPosition;
                    trackedStillActive = true;
                }
                else if (t.touchId == _dragFingerId)
                {
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Moved || t.phase == UnityEngine.InputSystem.TouchPhase.Stationary)
                    {
                        Vector2 delta = t.screenPosition - _lastTouchPos;
                        _lastTouchPos = t.screenPosition;
                        _aimYaw += delta.x * touchDragSensitivity;

                        if (useAbsolutePitch)
                        {
                            _touchExtraPitchDeg += delta.y * touchDragSensitivity;
                        }
                        else
                        {
                            _aimPitch += delta.y * touchDragSensitivity;
                        }
                        trackedStillActive = true;
                    }
                }
            }

            if (!trackedStillActive)
            {
                _dragFingerId = -1;
            }
        }

        private static bool IsTouchOverUI(int touchId)
        {
            if (EventSystem.current == null) return false;
            return EventSystem.current.IsPointerOverGameObject(touchId) || EventSystem.current.IsPointerOverGameObject();
        }

        private void EnterScenicCameraMode(DuckHuntEnvironment env)
        {
            // Keep ARSession running silently in Mode360 for real ~3 m² 6DoF room-scale walking!
            if (!_isFull360Yaw)
            {
                arManager?.SetSessionPaused(true);
            }

            if (_trackedPoseDriver != null) _trackedPoseDriver.enabled = false;
            if (_arCamBg != null) _arCamBg.enabled = false;

            // Full floor-to-sky real-world pitch range so pointing at the floor looks down and pointing up looks into the sky!
            if (env == DuckHuntEnvironment.ShootingRange)
            {
                _activeMaxYaw = 58f;
                _activeMinPitch = -65f;
                _activeMaxPitch = 65f;
            }
            else
            {
                _activeMaxYaw = 120f;
                _activeMinPitch = -78f;
                _activeMaxPitch = 85f;
            }

            if (_mainCam != null)
            {
                _mainCam.clearFlags = CameraClearFlags.SolidColor;
                _mainCam.backgroundColor = env == DuckHuntEnvironment.ShootingRange
                    ? new Color(0.16f, 0.17f, 0.20f, 1f)
                    : new Color(0.70f, 0.81f, 0.90f, 1f);
                _mainCam.fieldOfView = 62f;
                _mainCam.farClipPlane = 460f;
                _mainCam.transform.position = new Vector3(0f, ComputeActiveCameraEyeY(env), 0f);
                _aimYaw = 0f;
                if (TryReadCurrentRealWorldPitch(out float livePitch))
                {
                    _aimPitch = Mathf.Clamp(livePitch, _activeMinPitch, _activeMaxPitch);
                }
                else
                {
                    _aimPitch = 0f;
                }
                _mainCam.transform.rotation = Quaternion.Euler(-_aimPitch, _aimYaw, 0f);
            }
        }

        public float SampleGroundHeight(float x, float z)
        {
            return ActiveEnvironment switch
            {
                DuckHuntEnvironment.Forest => RealisticForestBuilder.SampleTerrainHeight(x, z),
                DuckHuntEnvironment.Fields => RealisticFieldsBuilder.SampleTerrainHeight(x, z),
                DuckHuntEnvironment.Lake => 0.05f,
                DuckHuntEnvironment.ShootingRange => 0f,
                _ => 0f
            };
        }

        private static float ComputeActiveCameraEyeY(DuckHuntEnvironment env, float x = 0f, float z = 0f)
        {
            return env switch
            {
                DuckHuntEnvironment.Forest => RealisticForestBuilder.SampleTerrainHeight(x, z) + 1.65f,
                DuckHuntEnvironment.Fields => RealisticFieldsBuilder.SampleTerrainHeight(x, z) + 1.65f,
                DuckHuntEnvironment.Lake => RealisticLakeBuilder.PlayerEyeHeightY,
                DuckHuntEnvironment.ShootingRange => 1.60f,
                _ => 1.65f
            };
        }

        private void RestoreARCamera()
        {
            RestoreRenderSettingsIfSaved();
            bool shouldRestoreAr = arManager != null && arManager.HasCameraPermission;
            if (_arCamBg != null) _arCamBg.enabled = shouldRestoreAr;
            if (_trackedPoseDriver != null) _trackedPoseDriver.enabled = shouldRestoreAr;
            if (_mainCam != null)
            {
                _mainCam.clearFlags = CameraClearFlags.SolidColor;
                _mainCam.backgroundColor = Color.black;
                _mainCam.fieldOfView = 60f;
                _mainCam.farClipPlane = 100f;
            }

            if (shouldRestoreAr)
            {
                arManager?.SetSessionPaused(false);
            }
        }

        private void BuildScenicWorld(DuckHuntEnvironment env)
        {
            _scenicWorldRoot = new GameObject($"ScenicWorld_{env}");

            // FOREST = 100% FULL 3D REALISTIC ENVIRONMENT (ZERO background image, 360° Sky + Slow Clouds + Poly Haven Vegetation!)
            if (env == DuckHuntEnvironment.Forest)
            {
                ApplyOutdoorAtmosphereAndLighting(isFields: false);
                RealisticForestBuilder.BuildFull3DForest(_scenicWorldRoot.transform, realisticForestAssets, _swayingProps, out _skyDomeTransform);
                EnableInstancingOnWorld(_scenicWorldRoot);
                CacheSwayBaseRotations();
                if (_skyDomeTransform != null && _mainCam != null)
                {
                    _skyDomeTransform.position = _mainCam.transform.position;
                }
                return;
            }

            // FIELDS = 100% FULL 3D REALISTIC COUNTRYSIDE (Same 360° Sky + Slow Clouds, Red Barn, Hero Oaks, Golden Wheat & Fences!)
            if (env == DuckHuntEnvironment.Fields)
            {
                ApplyOutdoorAtmosphereAndLighting(isFields: true);
                RealisticFieldsBuilder.BuildFull3DFields(_scenicWorldRoot.transform, realisticFieldsAssets, _swayingProps, out _skyDomeTransform);
                EnableInstancingOnWorld(_scenicWorldRoot);
                CacheSwayBaseRotations();
                if (_skyDomeTransform != null && _mainCam != null)
                {
                    _skyDomeTransform.position = _mainCam.transform.position;
                }
                return;
            }

            // LAKE = 100% FULL 3D REALISTIC LAKESIDE MARSH (Same 360° Sky + Slow Clouds, Animated Fresnel Water, Dock, Reeds & Lily Pads!)
            if (env == DuckHuntEnvironment.Lake)
            {
                ApplyOutdoorAtmosphereAndLighting(isFields: true);
                RealisticLakeBuilder.BuildFull3DLake(_scenicWorldRoot.transform, realisticLakeAssets, _swayingProps, out _skyDomeTransform);
                EnableInstancingOnWorld(_scenicWorldRoot);
                CacheSwayBaseRotations();
                if (_skyDomeTransform != null && _mainCam != null)
                {
                    _skyDomeTransform.position = _mainCam.transform.position;
                }
                return;
            }

            // SHOOTING RANGE = Realistic Indoor Tactical Range (5m, 10m, 25m, 50m)
            if (env == DuckHuntEnvironment.ShootingRange)
            {
                ApplyShootingRangeLighting();
                ShootingRangeBuilder.BuildShootingRange(_scenicWorldRoot.transform, out _skyDomeTransform, _runtimeMaterials);
                EnableInstancingOnWorld(_scenicWorldRoot);
                return;
            }

            RestoreRenderSettingsIfSaved();
        }

        private void CaptureOriginalRenderSettingsIfNeeded()
        {
            if (_savedRenderState) return;
            _origFog = RenderSettings.fog;
            _origFogColor = RenderSettings.fogColor;
            _origFogMode = RenderSettings.fogMode;
            _origFogDensity = RenderSettings.fogDensity;
            _origAmbientMode = RenderSettings.ambientMode;
            _origAmbientSky = RenderSettings.ambientSkyColor;
            _origAmbientEquator = RenderSettings.ambientEquatorColor;
            _origAmbientGround = RenderSettings.ambientGroundColor;

            foreach (Light l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional)
                {
                    _sunLight = l;
                    _origSunRot = l.transform.rotation;
                    _origSunColor = l.color;
                    _origSunIntensity = l.intensity;
                    break;
                }
            }
            _savedRenderState = true;
        }

        private void ApplyShootingRangeLighting()
        {
            CaptureOriginalRenderSettingsIfNeeded();
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.72f, 0.76f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.58f, 0.62f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.30f, 0.32f, 1f);

            if (_sunLight != null)
            {
                Vector3 dir = new Vector3(0.18f, 0.85f, -0.45f).normalized;
                _sunLight.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                _sunLight.color = new Color(0.98f, 0.99f, 1.0f, 1f);
                _sunLight.intensity = 1.15f;
            }
        }

        private void ApplyOutdoorAtmosphereAndLighting(bool isFields)
        {
            CaptureOriginalRenderSettingsIfNeeded();

            // Crisp natural atmospheric perspective mist matching RealisticForestSky horizon
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = isFields
                ? new Color(0.72f, 0.82f, 0.90f, 1f)
                : new Color(0.68f, 0.79f, 0.88f, 1f);
            RenderSettings.fogDensity = isFields ? 0.0068f : 0.0082f;

            // Rich outdoor hemisphere ambient lighting (warmer golden countryside bounce for Fields!)
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.64f, 0.84f, 1f);
            RenderSettings.ambientEquatorColor = isFields
                ? new Color(0.48f, 0.46f, 0.34f, 1f)
                : new Color(0.36f, 0.43f, 0.35f, 1f);
            RenderSettings.ambientGroundColor = isFields
                ? new Color(0.24f, 0.22f, 0.14f, 1f)
                : new Color(0.16f, 0.19f, 0.13f, 1f);

            // Align scene directional sunlight with sky sun disc direction (0.45, 0.54, 0.71)
            if (_sunLight != null)
            {
                Vector3 sunDir = new Vector3(0.45f, 0.54f, 0.71f).normalized;
                _sunLight.transform.rotation = Quaternion.LookRotation(-sunDir, Vector3.up);
                _sunLight.color = isFields ? new Color(1.0f, 0.96f, 0.84f, 1f) : new Color(1.0f, 0.95f, 0.85f, 1f);
                _sunLight.intensity = isFields ? 1.55f : 1.45f;
            }
        }

        private void RestoreRenderSettingsIfSaved()
        {
            if (!_savedRenderState) return;
            RenderSettings.fog = _origFog;
            RenderSettings.fogColor = _origFogColor;
            RenderSettings.fogMode = _origFogMode;
            RenderSettings.fogDensity = _origFogDensity;
            RenderSettings.ambientMode = _origAmbientMode;
            RenderSettings.ambientSkyColor = _origAmbientSky;
            RenderSettings.ambientEquatorColor = _origAmbientEquator;
            RenderSettings.ambientGroundColor = _origAmbientGround;

            if (_sunLight != null)
            {
                _sunLight.transform.rotation = _origSunRot;
                _sunLight.color = _origSunColor;
                _sunLight.intensity = _origSunIntensity;
            }
            _savedRenderState = false;
        }

        private static void EnableMotionSensorsIfPresent()
        {
            UnityEngine.InputSystem.AttitudeSensor att = UnityEngine.InputSystem.AttitudeSensor.current;
            if (att != null && !att.enabled)
            {
                InputSystem.EnableDevice(att);
            }

            UnityEngine.InputSystem.GravitySensor grav = UnityEngine.InputSystem.GravitySensor.current;
            if (grav != null && !grav.enabled)
            {
                InputSystem.EnableDevice(grav);
            }

            UnityEngine.InputSystem.Gyroscope gyro = UnityEngine.InputSystem.Gyroscope.current;
            if (gyro != null && !gyro.enabled)
            {
                InputSystem.EnableDevice(gyro);
            }
        }

        private static bool TryReadAbsoluteAttitude(out Quaternion worldRot)
        {
            worldRot = Quaternion.identity;
            UnityEngine.InputSystem.AttitudeSensor att = UnityEngine.InputSystem.AttitudeSensor.current;
            if (att == null || !att.enabled) return false;

            Quaternion rawAtt = att.attitude.ReadValue();
            float lenSq = rawAtt.x * rawAtt.x + rawAtt.y * rawAtt.y + rawAtt.z * rawAtt.z + rawAtt.w * rawAtt.w;
            if (lenSq < 0.01f) return false;

            // Verified AndroidCompensateRotationProcessor convention: already screen-orientation compensated!
            Quaternion unityQ = new Quaternion(rawAtt.x, rawAtt.y, -rawAtt.z, -rawAtt.w);
            if (!InputSystem.settings.compensateForScreenOrientation)
            {
                switch (Screen.orientation)
                {
                    case ScreenOrientation.PortraitUpsideDown: unityQ *= Quaternion.Euler(0f, 0f, 180f); break;
                    case ScreenOrientation.LandscapeLeft: unityQ *= Quaternion.Euler(0f, 0f, -90f); break;
                    case ScreenOrientation.LandscapeRight: unityQ *= Quaternion.Euler(0f, 0f, 90f); break;
                }
            }
            worldRot = Quaternion.Euler(90f, 0f, 0f) * unityQ;
            return true;
        }

        private static bool TryReadGravityPitch(out float pitchDeg)
        {
            pitchDeg = 0f;
            UnityEngine.InputSystem.GravitySensor grav = UnityEngine.InputSystem.GravitySensor.current;
            if (grav == null || !grav.enabled) return false;

            Vector3 g = grav.gravity.ReadValue();
            if (g.sqrMagnitude < 0.25f) return false;

            // Verified AndroidCompensateDirectionProcessor convention: g.z == 0 vertical, -1 facing floor, +1 facing sky
            Vector3 gn = g.normalized;
            pitchDeg = Mathf.Asin(Mathf.Clamp(gn.z, -1f, 1f)) * Mathf.Rad2Deg;
            return true;
        }

        private static bool TryReadCurrentRealWorldPitch(out float pitchDeg)
        {
            if (TryReadAbsoluteAttitude(out Quaternion worldRot))
            {
                Vector3 fwd = worldRot * Vector3.forward;
                pitchDeg = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                return true;
            }
            return TryReadGravityPitch(out pitchDeg);
        }

        private static bool TryComputeSafeWorldYawDelta(Quaternion prevRot, Quaternion currRot, float maxPlausibleAngleDeg, out float yawDeltaDeg)
        {
            yawDeltaDeg = 0f;
            Quaternion dq = currRot * Quaternion.Inverse(prevRot);
            float lenSq = dq.x * dq.x + dq.y * dq.y + dq.z * dq.z + dq.w * dq.w;
            if (lenSq < 0.0001f) return false;
            dq = dq.normalized;
            if (dq.w < 0f)
            {
                dq = new Quaternion(-dq.x, -dq.y, -dq.z, -dq.w);
            }

            dq.ToAngleAxis(out float angleDeg, out Vector3 axis);
            if (float.IsNaN(angleDeg) || float.IsInfinity(angleDeg)) return false;
            if (angleDeg > 180f) angleDeg -= 360f;
            if (Mathf.Abs(angleDeg) > maxPlausibleAngleDeg)
            {
                // Reject sudden ARCore relocalization jumps, magnetometer recalibration snaps, or screen-orientation flips!
                return false;
            }

            if (Mathf.Abs(angleDeg) < 0.001f || float.IsNaN(axis.y) || float.IsInfinity(axis.y))
            {
                return true;
            }

            yawDeltaDeg = axis.y * angleDeg;
            return true;
        }

        private static void EnableInstancingOnWorld(GameObject worldRoot)
        {
            if (worldRoot == null) return;
            HashSet<Material> seen = new HashSet<Material>();
            foreach (Renderer r in worldRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m != null && seen.Add(m) && !m.enableInstancing)
                    {
                        m.enableInstancing = true;
                    }
                }
            }
        }

        private void CacheSwayBaseRotations()
        {
            _swayBaseRotations.Clear();
            for (int i = 0; i < _swayingProps.Count; i++)
            {
                _swayBaseRotations.Add(_swayingProps[i] != null ? _swayingProps[i].localRotation : Quaternion.identity);
            }
        }

        private void CleanupScenicWorld()
        {
            _swayingProps.Clear();
            _swayBaseRotations.Clear();
            _skyDomeTransform = null;
            if (_scenicWorldRoot != null)
            {
                Destroy(_scenicWorldRoot);
                _scenicWorldRoot = null;
            }

            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                {
                    Destroy(_runtimeMaterials[i]);
                }
            }
            _runtimeMaterials.Clear();
        }

        private void ResolveCameraComponents()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            _mainCam = arManager != null && arManager.ARCamera != null ? arManager.ARCamera : Camera.main;
            if (_mainCam != null)
            {
                if (_arCamBg == null) _arCamBg = _mainCam.GetComponent<ARCameraBackground>();
                if (_trackedPoseDriver == null) _trackedPoseDriver = _mainCam.GetComponent<TrackedPoseDriver>();
            }
        }
    }
}
