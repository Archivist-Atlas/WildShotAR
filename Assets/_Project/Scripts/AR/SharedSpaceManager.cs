using System;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARLaserTag.AR
{
    public enum CalibrationSource
    {
        None = 0,
        FaceToFace = 1,
        VisualMarker = 2
    }

    /// <summary>
    /// Synchronizes a single shared physical coordinate frame across all smartphones in a house/arena.
    /// Supports two zero-cloud methods:
    /// 1) Automatic Visual Marker Calibration via ARTrackedImageManager (point at AR_Origin_Marker for ~0.5s
    ///    on a PC screen or printed sheet -> centimeter-accurate multi-room alignment!).
    /// 2) Instant Face-to-Face Calibration (stand ~2m apart looking at each other and tap CALIBRER AR:
    ///    Host sets origin at Host facing Client; Client computes exact 180-deg inverse origin 2m ahead!).
    /// </summary>
    public class SharedSpaceManager : MonoBehaviour
    {
        [Header("Calibration Settings")]
        [SerializeField] private float faceToFaceDistanceMeters = 2.0f;
        [SerializeField] private ARTrackedImageManager trackedImageManager;
        [SerializeField] private bool autoCalibrateOnMarker = true;

        public bool IsCalibrated { get; private set; }
        public CalibrationSource LastCalibrationSource { get; private set; } = CalibrationSource.None;
        public Vector3 OriginPosition => _originTransform != null ? _originTransform.position : Vector3.zero;
        public Quaternion OriginRotation => _originTransform != null ? _originTransform.rotation : Quaternion.identity;

        public event Action<bool> OnCalibrationStateChanged;
        public event Action<string> OnCalibrationFeedback;

        private Transform _originTransform;
        private GameObject _originAnchorObject;
        private bool _markerLockedOnce;

        private void Awake()
        {
            if (trackedImageManager == null)
            {
                trackedImageManager = FindAnyObjectByType<ARTrackedImageManager>();
            }

            EnsureOriginTransform();
        }

        private void OnEnable()
        {
            if (trackedImageManager != null)
            {
                trackedImageManager.trackablesChanged.AddListener(OnTrackedImagesChanged);
            }
        }

        private void OnDisable()
        {
            if (trackedImageManager != null)
            {
                trackedImageManager.trackablesChanged.RemoveListener(OnTrackedImagesChanged);
            }
        }

        /// <summary>
        /// Calibrates the shared coordinate frame when two players stand face-to-face (~2m apart) looking at each other.
        /// - Host: origin = Host's current position, facing Client (+Z). Host is at (0, 0, 0).
        /// - Client: origin = 2m directly in front of Client, rotated 180° (-Z). Client is at (0, 0, +2m) facing Host!
        /// After calibration, both players move freely anywhere in the house and ARCore 6DoF tracks both accurately.
        /// </summary>
        public void CalibrateFaceToFace(Camera arCamera, bool isHost)
        {
            if (arCamera == null) arCamera = Camera.main;
            if (arCamera == null) return;

            Vector3 flatForward = Vector3.ProjectOnPlane(arCamera.transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            Vector3 originPos;
            Quaternion originRot;

            if (isHost)
            {
                // Host defines shared origin (0, 0, 0) looking along +Z toward the opponent
                originPos = arCamera.transform.position;
                originRot = Quaternion.LookRotation(flatForward, Vector3.up);
            }
            else
            {
                // Client is standing faceToFaceDistanceMeters in front of Host, looking back at Host (-Z)
                originPos = arCamera.transform.position + flatForward * faceToFaceDistanceMeters;
                originRot = Quaternion.LookRotation(-flatForward, Vector3.up);
            }

            SetSharedOrigin(originPos, originRot, CalibrationSource.FaceToFace);
            string msg = isHost
                ? "Calibré (HÔTE) ! L'adversaire face à vous à ~2 m doit appuyer sur CALIBRER AR."
                : "Calibré (CLIENT) ! Repère aligné face à l'hôte — vous pouvez vous déplacer librement !";
            OnCalibrationFeedback?.Invoke(msg);
        }

        public void SetSharedOrigin(Vector3 worldPosition, Quaternion worldRotation, CalibrationSource source)
        {
            if (_originAnchorObject != null)
            {
                Destroy(_originAnchorObject);
            }

            _originAnchorObject = new GameObject("SharedArenaOrigin_Anchor");
            _originAnchorObject.transform.SetPositionAndRotation(worldPosition, worldRotation);
            _originAnchorObject.AddComponent<ARAnchor>();
            _originTransform = _originAnchorObject.transform;

            IsCalibrated = true;
            LastCalibrationSource = source;
            Debug.Log($"[SharedSpaceManager] Calibrated via {source} at {worldPosition}, yaw={worldRotation.eulerAngles.y:F1}°.");
            OnCalibrationStateChanged?.Invoke(true);
        }

        public void ResetCalibration()
        {
            if (_originAnchorObject != null)
            {
                Destroy(_originAnchorObject);
                _originAnchorObject = null;
            }

            _originTransform = null;
            _markerLockedOnce = false;
            IsCalibrated = false;
            LastCalibrationSource = CalibrationSource.None;
            EnsureOriginTransform();
            OnCalibrationStateChanged?.Invoke(false);
        }

        public Vector3 WorldToSharedPosition(Vector3 worldPos)
        {
            return _originTransform != null ? _originTransform.InverseTransformPoint(worldPos) : worldPos;
        }

        public Quaternion WorldToSharedRotation(Quaternion worldRot)
        {
            return _originTransform != null ? Quaternion.Inverse(_originTransform.rotation) * worldRot : worldRot;
        }

        public Vector3 SharedToWorldPosition(Vector3 sharedPos)
        {
            return _originTransform != null ? _originTransform.TransformPoint(sharedPos) : sharedPos;
        }

        public Quaternion SharedToWorldRotation(Quaternion sharedRot)
        {
            return _originTransform != null ? _originTransform.rotation * sharedRot : sharedRot;
        }

        private void OnTrackedImagesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
        {
            if (!autoCalibrateOnMarker)
            {
                return;
            }

            foreach (ARTrackedImage img in args.added)
            {
                TryLockToMarker(img);
            }

            foreach (ARTrackedImage img in args.updated)
            {
                TryLockToMarker(img);
            }
        }

        private void TryLockToMarker(ARTrackedImage img)
        {
            if (img == null || img.trackingState != TrackingState.Tracking)
            {
                return;
            }

            // Compute a consistent gravity-aligned horizontal forward vector whether the marker is
            // flat on a table (img.up = +Y, img.forward = horizontal) or vertical on a monitor (img.forward = +Y, img.up = horizontal)
            Vector3 horizForward = Vector3.ProjectOnPlane(img.transform.forward, Vector3.up);
            if (horizForward.sqrMagnitude < 0.15f)
            {
                horizForward = Vector3.ProjectOnPlane(img.transform.up, Vector3.up);
            }

            if (horizForward.sqrMagnitude < 0.001f)
            {
                horizForward = Vector3.forward;
            }

            horizForward.Normalize();
            Quaternion levelRot = Quaternion.LookRotation(horizForward, Vector3.up);

            // Re-lock smoothly if not calibrated yet or if marker drifts > 8 cm while looking directly at it
            bool shouldUpdate = !_markerLockedOnce ||
                                LastCalibrationSource != CalibrationSource.VisualMarker ||
                                Vector3.Distance(OriginPosition, img.transform.position) > 0.08f;

            if (shouldUpdate)
            {
                _markerLockedOnce = true;
                SetSharedOrigin(img.transform.position, levelRot, CalibrationSource.VisualMarker);
                OnCalibrationFeedback?.Invoke("Origine verrouillée par Marqueur AR ! Déplacez-vous librement.");
            }
        }

        private void EnsureOriginTransform()
        {
            if (_originTransform == null)
            {
                _originAnchorObject = new GameObject("SharedArenaOrigin_Default");
                _originAnchorObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                _originTransform = _originAnchorObject.transform;
            }
        }
    }
}
