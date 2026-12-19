using System;
using System.Collections;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace ARLaserTag.AR
{
    /// <summary>
    /// Manages the ARCore session lifecycle, rear camera feed configuration,
    /// Android camera permissions, and tracking state notifications.
    /// </summary>
    public class ARManager : MonoBehaviour
    {
        [Header("AR Foundation References")]
        [SerializeField] private ARSession arSession;
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private ARCameraManager arCameraManager;
        [SerializeField] private ARCameraBackground arCameraBackground;

        [Header("Mobile Device Settings")]
        [SerializeField] private bool preventScreenSleep = true;
        [SerializeField] private bool lockToLandscape = true;
        [SerializeField] private bool autoStartOnAwake = false;

        public ARSessionState CurrentState { get; private set; } = ARSessionState.None;
        public bool IsTracking => CurrentState == ARSessionState.SessionTracking;
        public bool HasCameraPermission { get; private set; }
        public Camera ARCamera => xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera : Camera.main;
        public ARCameraManager CameraManager => arCameraManager;
        public XROrigin Origin => xrOrigin;

        public event Action<ARSessionState> OnARStateChanged;
        public event Action<bool, bool> OnCameraPermissionResolved; // (granted, permanentlyDenied)

        private Coroutine _initRoutine;
        private bool _showCameraBackground = true;

        private void Awake()
        {
            ConfigureDeviceDisplay();
            ResolveMissingReferences();
            ConfigureRearCamera();

            // Keep AR session, camera manager & camera background inactive at launch so Solo 3D modes NEVER activate the rear camera!
            if (arSession != null && !autoStartOnAwake)
            {
                arSession.enabled = false;
            }
            if (arCameraManager != null && !autoStartOnAwake)
            {
                arCameraManager.enabled = false;
            }
            if (arCameraBackground != null && !autoStartOnAwake)
            {
                arCameraBackground.enabled = false;
            }
        }

        private void OnEnable()
        {
            ARSession.stateChanged += HandleARSessionStateChanged;
        }

        private void OnDisable()
        {
            ARSession.stateChanged -= HandleARSessionStateChanged;
        }

        private void Start()
        {
            if (autoStartOnAwake)
            {
                InitializeAR();
            }
        }

        /// <summary>
        /// Entry point called by GameManager (Multiplayer AR or silent 6DoF walking in 360° 3D modes).
        /// Requests camera permission on Android before starting ARCore.
        /// When showCameraBackground is false, ARCore tracks 6DoF position/rotation silently with zero video shown!
        /// </summary>
        public void InitializeAR(bool showCameraBackground = true)
        {
            _showCameraBackground = showCameraBackground;
            if (HasCameraPermission && arSession != null && arSession.enabled)
            {
                if (arCameraManager != null) arCameraManager.enabled = true;
                if (arCameraBackground != null) arCameraBackground.enabled = _showCameraBackground;
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                HasCameraPermission = true;
                OnCameraPermissionResolved?.Invoke(true, false);
                StartARAvailabilityCheck();
                return;
            }

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ =>
            {
                HasCameraPermission = true;
                OnCameraPermissionResolved?.Invoke(true, false);
                StartARAvailabilityCheck();
            };

            callbacks.PermissionDenied += permissionName =>
            {
                HasCameraPermission = false;
                bool permanentlyDenied = !Permission.ShouldShowRequestPermissionRationale(permissionName);
                Debug.LogWarning($"[ARManager] Camera permission denied. Permanently denied: {permanentlyDenied}");
                OnCameraPermissionResolved?.Invoke(false, permanentlyDenied);
            };

            Permission.RequestUserPermission(Permission.Camera, callbacks);
#else
            // Unity Editor / XR Simulation path
            HasCameraPermission = true;
            OnCameraPermissionResolved?.Invoke(true, false);
            StartARAvailabilityCheck();
#endif
        }

        /// <summary>
        /// Pauses or resumes the ARSession cleanly (used by the Pause menu).
        /// </summary>
        public void SetSessionPaused(bool paused)
        {
            if (arSession == null)
            {
                return;
            }

            arSession.enabled = !paused;
        }

        /// <summary>
        /// Completely disables the rear AR camera feed and ARSession (used outside Multiplayer so Solo 3D never uses the camera).
        /// </summary>
        public void ShutdownARCamera()
        {
            if (_initRoutine != null)
            {
                StopCoroutine(_initRoutine);
                _initRoutine = null;
            }

            if (arCameraBackground != null) arCameraBackground.enabled = false;
            if (arCameraManager != null) arCameraManager.enabled = false;
            if (arSession != null) arSession.enabled = false;
        }

        /// <summary>
        /// Resets ARCore tracking if the environment drifted or after returning from a long pause.
        /// </summary>
        public void ResetARSession()
        {
            if (arSession == null)
            {
                return;
            }

            arSession.Reset();
            Debug.Log("[ARManager] ARSession reset requested.");
        }

        /// <summary>
        /// Returns a user-friendly French status string for the HUD.
        /// </summary>
        public string GetTrackingStatusLabel()
        {
            return CurrentState switch
            {
                ARSessionState.None => "AR : En attente",
                ARSessionState.CheckingAvailability => "AR : Vérification ARCore...",
                ARSessionState.NeedsInstall => "AR : Installation ARCore requise",
                ARSessionState.Installing => "AR : Installation ARCore...",
                ARSessionState.Unsupported => "AR : Appareil non compatible ARCore",
                ARSessionState.Ready => "AR : Prêt",
                ARSessionState.SessionInitializing => "AR : Scan de l'environnement...",
                ARSessionState.SessionTracking => "AR : Tracking actif",
                _ => "AR : État inconnu"
            };
        }

        private void StartARAvailabilityCheck()
        {
            if (_initRoutine != null)
            {
                StopCoroutine(_initRoutine);
            }

            _initRoutine = StartCoroutine(CheckAvailabilityAndStartRoutine());
        }

        private IEnumerator CheckAvailabilityAndStartRoutine()
        {
            if (ARSession.state == ARSessionState.None ||
                ARSession.state == ARSessionState.CheckingAvailability)
            {
                yield return ARSession.CheckAvailability();
            }

            if (ARSession.state == ARSessionState.NeedsInstall)
            {
                yield return ARSession.Install();
            }

            CurrentState = ARSession.state;
            OnARStateChanged?.Invoke(CurrentState);

            if (ARSession.state == ARSessionState.Unsupported)
            {
                Debug.LogError("[ARManager] ARCore is not supported on this Android device.");
                yield break;
            }

            ConfigureRearCamera();

            if (arCameraManager != null)
            {
                arCameraManager.enabled = true;
            }

            if (arSession != null)
            {
                arSession.enabled = true;
            }

            if (arCameraBackground != null)
            {
                arCameraBackground.enabled = _showCameraBackground;
            }
        }

        private void HandleARSessionStateChanged(ARSessionStateChangedEventArgs args)
        {
            CurrentState = args.state;
            Debug.Log($"[ARManager] ARSession state -> {CurrentState}");
            OnARStateChanged?.Invoke(CurrentState);
        }

        private void ConfigureDeviceDisplay()
        {
            if (preventScreenSleep)
            {
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
            }

            if (lockToLandscape)
            {
                Screen.autorotateToPortrait = false;
                Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = true;
                Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
        }

        private void ConfigureRearCamera()
        {
            if (arCameraManager != null)
            {
                arCameraManager.requestedFacingDirection = CameraFacingDirection.World;
                arCameraManager.autoFocusRequested = true;
            }
        }

        private void ResolveMissingReferences()
        {
            if (arSession == null)
            {
                arSession = FindFirstObjectByType<ARSession>();
            }

            if (xrOrigin == null)
            {
                xrOrigin = FindFirstObjectByType<XROrigin>();
            }

            if (arCameraManager == null && xrOrigin != null && xrOrigin.Camera != null)
            {
                arCameraManager = xrOrigin.Camera.GetComponent<ARCameraManager>();
            }

            if (arCameraBackground == null && xrOrigin != null && xrOrigin.Camera != null)
            {
                arCameraBackground = xrOrigin.Camera.GetComponent<ARCameraBackground>();
            }
        }
    }
}
