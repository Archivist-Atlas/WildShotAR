using System;
using System.Collections;
using System.Collections.Generic;
using ARLaserTag.AR;
using ARLaserTag.Player;
using Unity.Collections;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace ARLaserTag.Vision
{
    public struct DetectedPerson
    {
        /// <summary>Normalized viewport bounding box (0..1, bottom-left origin).</summary>
        public Rect ViewportRect;
        /// <summary>Targetable silhouette zone (includes head and body).</summary>
        public Rect TorsoViewportRect;
        public float Confidence;
        public bool IsMatchedOpponent;
        public ulong MatchedClientId;
        public string MatchedPlayerName;
        public float EstimatedDistanceMeters;
        public NetworkPlayerAvatar MatchedAvatar;
    }

    /// <summary>
    /// On-device computer vision person detector + 2D/3D network player matcher (Phase 4).
    /// - Captures raw ARCore camera frames via ARCameraManager.TryAcquireLatestCpuImage (throttled to ~7 Hz).
    /// - Runs YOLOv8n-person ONNX (320x320) via Unity Inference Engine (GPUCompute with CPU fallback).
    /// - Associates detected 2D silhouettes with connected calibrated NetworkPlayerAvatars via 3D-to-2D projection.
    /// - Distinguishes real opponents from bystanders AND prevents shooting through walls/furniture!
    /// </summary>
    public class PlayerDetectionManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ARManager arManager;
        [SerializeField] private SharedSpaceManager sharedSpaceManager;
        [SerializeField] private PlayerManager playerManager;
        [SerializeField] private ModelAsset personDetectionModel;

        [Header("Inference Settings (Mobile Performance)")]
        [SerializeField] private int inputSize = 640;
        [SerializeField] private float inferenceIntervalSeconds = 0.25f; // ~4 Hz
        [Range(0.20f, 0.85f)] [SerializeField] private float confidenceThreshold = 0.32f;
        [Range(0.20f, 0.70f)] [SerializeField] private float nmsIouThreshold = 0.45f;

        [Header("2D-3D Matching Settings")]
        [Tooltip("Extra normalized viewport margin around a person box to absorb minor ARCore drift.")]
        [SerializeField] private float matchViewportMargin = 0.14f;
        [SerializeField] private float maxMatchDistanceMeters = 22f;

        public bool IsModelReady { get; private set; }
        public bool IsDetectionEnabled { get; private set; } = true;
        public int FramesProcessed { get; private set; }
        public float LastMaxConfidence { get; private set; }
        public string LastError { get; private set; } = "";
        public string ActiveBackendName { get; private set; } = "NONE";
        public IReadOnlyList<DetectedPerson> ActiveDetections => _detections;
        public event Action<IReadOnlyList<DetectedPerson>> OnDetectionsUpdated;

        private Model _runtimeModel;
        private Worker _worker;
        private Tensor<float> _inputTensor;
        private float[] _inputFloatBuffer;
        private NativeArray<byte> _conversionBuffer;
        private bool _hasConversionBuffer;
        private float _nextInferenceTime;
        private IEnumerator _activeSchedule;
        private int _schedOutW, _schedOutH, _schedPadX, _schedPadY;
        private const int LayersPerFrame = 16;

        private readonly List<DetectedPerson> _detections = new List<DetectedPerson>(8);
        private readonly List<RawBox> _rawCandidates = new List<RawBox>(32);

        public struct RawBox
        {
            public Rect ViewportRect;
            public float Confidence;
        }

        private void Awake()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            if (sharedSpaceManager == null) sharedSpaceManager = FindAnyObjectByType<SharedSpaceManager>();
            if (playerManager == null) playerManager = FindAnyObjectByType<PlayerManager>();
        }

        private void Start()
        {
            InitializeInferenceEngine();
        }

        public void SetDetectionEnabled(bool enabled)
        {
            IsDetectionEnabled = enabled;
            if (!enabled)
            {
                _activeSchedule = null;
                if (_detections.Count > 0)
                {
                    _detections.Clear();
                    OnDetectionsUpdated?.Invoke(_detections);
                }
            }
        }

        private void Update()
        {
            if (!IsModelReady || !IsDetectionEnabled || arManager == null || arManager.CameraManager == null)
            {
                return;
            }

            // Step active sliced YOLOv8n inference across multiple frames so Android stays smooth (no single-frame stall).
            if (_activeSchedule != null)
            {
                try
                {
                    bool finished = false;
                    for (int s = 0; s < LayersPerFrame; s++)
                    {
                        if (!_activeSchedule.MoveNext())
                        {
                            finished = true;
                            break;
                        }
                    }

                    if (finished)
                    {
                        _activeSchedule = null;
                        FinalizeInferenceOutput(_schedOutW, _schedOutH, _schedPadX, _schedPadY);
                        MatchDetectionsWithNetworkPlayers();
                        FramesProcessed++;
                        LastError = "";
                        OnDetectionsUpdated?.Invoke(_detections);
                        _nextInferenceTime = Time.unscaledTime + inferenceIntervalSeconds;
                    }
                }
                catch (Exception ex)
                {
                    _activeSchedule = null;
                    LastError = $"{ex.GetType().Name}: {ex.Message}";
                    Debug.LogWarning($"[PlayerDetectionManager] Sliced inference error: {LastError}");
                    _nextInferenceTime = Time.unscaledTime + inferenceIntervalSeconds;
                }
                return;
            }

            if (Time.unscaledTime < _nextInferenceTime)
            {
                return;
            }

            _nextInferenceTime = Time.unscaledTime + inferenceIntervalSeconds;
            TryStartNextCameraFrameInference();
        }

        private void OnDestroy()
        {
            _activeSchedule = null;
            _worker?.Dispose();
            _inputTensor?.Dispose();

            if (_hasConversionBuffer && _conversionBuffer.IsCreated)
            {
                _conversionBuffer.Dispose();
                _hasConversionBuffer = false;
            }
        }

        private void InitializeInferenceEngine()
        {
            if (personDetectionModel == null)
            {
                LastError = "Modèle ONNX manquant";
                Debug.LogWarning("[PlayerDetectionManager] No ONNX ModelAsset assigned. Vision detection inactive.");
                return;
            }

            try
            {
                _runtimeModel = ModelLoader.Load(personDetectionModel);
                // Use Burst CPU backend directly on Android: exact IEEE-754 float math,
                // zero GLES3 compute-shader/dynamic-dim bugs, and no GPU readback stall.
                _worker = new Worker(_runtimeModel, BackendType.CPU);
                ActiveBackendName = "CPU";

                _inputTensor = new Tensor<float>(new TensorShape(1, 3, inputSize, inputSize));
                _inputFloatBuffer = new float[3 * inputSize * inputSize];
                LastError = "";
                IsModelReady = true;
                Debug.Log($"[PlayerDetectionManager] YOLOv8n-person Worker initialized on {ActiveBackendName} ({inputSize}x{inputSize}, thr={confidenceThreshold:F2}).");
            }
            catch (Exception ex)
            {
                ActiveBackendName = "ERR";
                LastError = $"{ex.GetType().Name}: {ex.Message}";
                Debug.LogError($"[PlayerDetectionManager] Failed to initialize Inference Engine: {ex.Message}");
                IsModelReady = false;
            }
        }

        private void TryStartNextCameraFrameInference()
        {
            ARCameraManager camMgr = arManager.CameraManager;
            if (!camMgr.enabled)
            {
                return;
            }

            if (!camMgr.TryAcquireLatestCpuImage(out XRCpuImage cpuImage))
            {
                return;
            }

            int outW = inputSize;
            int outH = inputSize;
            int padX = 0;
            int padY = 0;

            try
            {
                // Compute screen-matched center-cropped inputRect so normalized boxes match ARCameraBackground 1:1.
                float screenAspect = (float)Mathf.Max(1, Screen.width) / Mathf.Max(1, Screen.height);
                int srcW = cpuImage.width;
                int srcH = cpuImage.height;
                float srcAspect = (float)srcW / Mathf.Max(1, srcH);

                RectInt cropRect;
                if (srcAspect > screenAspect)
                {
                    int cropW = Mathf.Clamp(Mathf.RoundToInt(srcH * screenAspect), 1, srcW);
                    int cropX = (srcW - cropW) / 2;
                    cropRect = new RectInt(cropX, 0, cropW, srcH);
                }
                else
                {
                    int cropH = Mathf.Clamp(Mathf.RoundToInt(srcW / Mathf.Max(0.01f, screenAspect)), 1, srcH);
                    int cropY = (srcH - cropH) / 2;
                    cropRect = new RectInt(0, cropY, srcW, cropH);
                }

                // Ultralytics letterbox dimensions inside inputSize x inputSize preserving exact aspect ratio.
                ComputeLetterboxParams(cropRect.width, cropRect.height, inputSize, out outW, out outH, out padX, out padY);

                // ARCore native sensor rows are already top-to-bottom for LandscapeLeft (Transformation.None).
                // For LandscapeRight, rotate 180 degrees via MirrorX | MirrorY so person stays upright.
                XRCpuImage.Transformation transform = Screen.orientation == ScreenOrientation.LandscapeRight
                    ? (XRCpuImage.Transformation.MirrorX | XRCpuImage.Transformation.MirrorY)
                    : XRCpuImage.Transformation.None;

                var conversionParams = new XRCpuImage.ConversionParams
                {
                    inputRect = cropRect,
                    outputDimensions = new Vector2Int(outW, outH),
                    outputFormat = TextureFormat.RGB24,
                    transformation = transform
                };

                int requiredBytes = cpuImage.GetConvertedDataSize(conversionParams);
                if (!_hasConversionBuffer || !_conversionBuffer.IsCreated || _conversionBuffer.Length != requiredBytes)
                {
                    if (_hasConversionBuffer && _conversionBuffer.IsCreated)
                    {
                        _conversionBuffer.Dispose();
                    }
                    _conversionBuffer = new NativeArray<byte>(requiredBytes, Allocator.Persistent);
                    _hasConversionBuffer = true;
                }

                cpuImage.Convert(conversionParams, _conversionBuffer);
                FillLetterboxNchw(_conversionBuffer, outW, outH, inputSize, _inputFloatBuffer, out padX, out padY);
                _inputTensor.Upload(_inputFloatBuffer);

                _schedOutW = outW;
                _schedOutH = outH;
                _schedPadX = padX;
                _schedPadY = padY;
                _activeSchedule = _worker.ScheduleIterable(_inputTensor);
            }
            catch (Exception ex)
            {
                LastError = $"{ex.GetType().Name}: {ex.Message}";
                Debug.LogWarning($"[PlayerDetectionManager] Frame processing error: {LastError}");
            }
            finally
            {
                cpuImage.Dispose();
            }
        }

        public static void ComputeLetterboxParams(
            int srcWidth, int srcHeight, int inputSize,
            out int outW, out int outH, out int padX, out int padY)
        {
            float scale = Mathf.Min((float)inputSize / Mathf.Max(1, srcWidth), (float)inputSize / Mathf.Max(1, srcHeight));
            outW = Mathf.Clamp(Mathf.RoundToInt(srcWidth * scale), 1, inputSize);
            outH = Mathf.Clamp(Mathf.RoundToInt(srcHeight * scale), 1, inputSize);
            padX = (inputSize - outW) / 2;
            padY = (inputSize - outH) / 2;
        }

        public static void FillLetterboxNchw(
            NativeArray<byte> rgbTopLeftBytes, int outW, int outH, int inputSize,
            float[] dstNchw, out int padX, out int padY)
        {
            padX = (inputSize - outW) / 2;
            padY = (inputSize - outH) / 2;

            int planeSize = inputSize * inputSize;
            const float padVal = 114f / 255f;
            for (int i = 0; i < planeSize * 3; i++)
            {
                dstNchw[i] = padVal;
            }

            const float inv255 = 1f / 255f;
            int gOffset = planeSize;
            int bOffset = planeSize * 2;
            int srcStride = outW * 3;

            for (int y = 0; y < outH; y++)
            {
                int srcRow = y * srcStride;
                int dstRow = (y + padY) * inputSize + padX;
                for (int x = 0; x < outW; x++)
                {
                    int s = srcRow + x * 3;
                    int d = dstRow + x;
                    dstNchw[d] = rgbTopLeftBytes[s] * inv255;
                    dstNchw[gOffset + d] = rgbTopLeftBytes[s + 1] * inv255;
                    dstNchw[bOffset + d] = rgbTopLeftBytes[s + 2] * inv255;
                }
            }
        }

        public static void FillLetterboxNchw(
            byte[] rgbTopLeftBytes, int outW, int outH, int inputSize,
            float[] dstNchw, out int padX, out int padY)
        {
            padX = (inputSize - outW) / 2;
            padY = (inputSize - outH) / 2;

            int planeSize = inputSize * inputSize;
            const float padVal = 114f / 255f;
            for (int i = 0; i < planeSize * 3; i++)
            {
                dstNchw[i] = padVal;
            }

            const float inv255 = 1f / 255f;
            int gOffset = planeSize;
            int bOffset = planeSize * 2;
            int srcStride = outW * 3;

            for (int y = 0; y < outH; y++)
            {
                int srcRow = y * srcStride;
                int dstRow = (y + padY) * inputSize + padX;
                for (int x = 0; x < outW; x++)
                {
                    int s = srcRow + x * 3;
                    int d = dstRow + x;
                    dstNchw[d] = rgbTopLeftBytes[s] * inv255;
                    dstNchw[gOffset + d] = rgbTopLeftBytes[s + 1] * inv255;
                    dstNchw[bOffset + d] = rgbTopLeftBytes[s + 2] * inv255;
                }
            }
        }

        public static void DecodeYoloOutput(
            float[] data, TensorShape shape, int inputSize,
            int outW, int outH, int padX, int padY,
            float confThreshold, List<RawBox> outBoxes, out float maxConf)
        {
            outBoxes.Clear();
            maxConf = 0f;

            if (data == null || data.Length == 0 || shape.rank < 3)
            {
                return;
            }

            // Support both [1, 5, N] (standard YOLOv8) and [1, N, 5] layouts defensively.
            int dim1 = shape[1];
            int dim2 = shape[2];
            bool channelsFirst = dim1 <= dim2;
            int channels = channelsFirst ? dim1 : dim2;
            int numAnchors = channelsFirst ? dim2 : dim1;
            if (channels < 5 || numAnchors <= 0)
            {
                return;
            }

            // Auto-detect normalized (0..1) vs pixel (0..inputSize) box coordinates.
            float sampleMaxCoord = 0f;
            int sampleCount = Mathf.Min(numAnchors, 64);
            for (int i = 0; i < sampleCount; i++)
            {
                float sw = channelsFirst ? data[2 * numAnchors + i] : data[i * channels + 2];
                float sh = channelsFirst ? data[3 * numAnchors + i] : data[i * channels + 3];
                if (sw > sampleMaxCoord) sampleMaxCoord = sw;
                if (sh > sampleMaxCoord) sampleMaxCoord = sh;
            }
            bool coordsNormalized = sampleMaxCoord <= 1.5f;
            float coordScale = coordsNormalized ? inputSize : 1f;
            float invOutW = 1f / Mathf.Max(1, outW);
            float invOutH = 1f / Mathf.Max(1, outH);

            for (int i = 0; i < numAnchors; i++)
            {
                float conf = channelsFirst ? data[4 * numAnchors + i] : data[i * channels + 4];
                if (conf > maxConf)
                {
                    maxConf = conf;
                }

                if (conf < confThreshold)
                {
                    continue;
                }

                float rawCx = (channelsFirst ? data[0 * numAnchors + i] : data[i * channels + 0]) * coordScale;
                float rawCy = (channelsFirst ? data[1 * numAnchors + i] : data[i * channels + 1]) * coordScale;
                float rawW = (channelsFirst ? data[2 * numAnchors + i] : data[i * channels + 2]) * coordScale;
                float rawH = (channelsFirst ? data[3 * numAnchors + i] : data[i * channels + 3]) * coordScale;

                // Remove letterbox padding and normalize into [0..1] top-left image coordinates.
                float cx = (rawCx - padX) * invOutW;
                float cyTop = (rawCy - padY) * invOutH;
                float w = rawW * invOutW;
                float h = rawH * invOutH;

                float xMin = Mathf.Clamp01(cx - w * 0.5f);
                float xMax = Mathf.Clamp01(cx + w * 0.5f);
                float yTopMin = Mathf.Clamp01(cyTop - h * 0.5f);
                float yTopMax = Mathf.Clamp01(cyTop + h * 0.5f);

                // Convert top-left image Y to Unity bottom-left viewport Y.
                float yMinBottom = 1f - yTopMax;
                float yMaxBottom = 1f - yTopMin;
                float clampedW = xMax - xMin;
                float clampedH = yMaxBottom - yMinBottom;

                if (clampedW < 0.03f || clampedH < 0.06f)
                {
                    continue;
                }

                outBoxes.Add(new RawBox
                {
                    ViewportRect = new Rect(xMin, yMinBottom, clampedW, clampedH),
                    Confidence = conf
                });
            }
        }

        private void FinalizeInferenceOutput(int outW, int outH, int padX, int padY)
        {
            _rawCandidates.Clear();
            _detections.Clear();

            Tensor<float> rawOut = _worker.PeekOutput() as Tensor<float>;
            if (rawOut == null)
            {
                LastMaxConfidence = 0f;
                return;
            }

            using Tensor<float> cpuOut = rawOut.ReadbackAndClone();
            float[] data = cpuOut.DownloadToArray();
            DecodeYoloOutput(data, cpuOut.shape, inputSize, outW, outH, padX, padY, confidenceThreshold, _rawCandidates, out float maxConf);
            LastMaxConfidence = maxConf;

            ApplyNmsAndPopulateDetections();
        }

        private void ApplyNmsAndPopulateDetections()
        {
            _rawCandidates.Sort((a, b) => b.Confidence.CompareTo(a.Confidence));

            for (int i = 0; i < _rawCandidates.Count && _detections.Count < 6; i++)
            {
                RawBox candidate = _rawCandidates[i];
                bool suppressed = false;

                for (int j = 0; j < _detections.Count; j++)
                {
                    if (ComputeIoU(candidate.ViewportRect, _detections[j].ViewportRect) > nmsIouThreshold)
                    {
                        suppressed = true;
                        break;
                    }
                }

                if (suppressed)
                {
                    continue;
                }

                Rect full = candidate.ViewportRect;
                // Full silhouette target zone (includes head, torso, and body)
                Rect bodyZone = new Rect(
                    full.x + full.width * 0.08f,
                    full.y + full.height * 0.04f,
                    full.width * 0.84f,
                    full.height * 0.94f);

                _detections.Add(new DetectedPerson
                {
                    ViewportRect = full,
                    TorsoViewportRect = bodyZone,
                    Confidence = candidate.Confidence,
                    IsMatchedOpponent = false,
                    MatchedClientId = ulong.MaxValue,
                    MatchedPlayerName = "PASSANT",
                    EstimatedDistanceMeters = -1f,
                    MatchedAvatar = null
                });
            }
        }

        private void MatchDetectionsWithNetworkPlayers()
        {
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            if (cam == null || playerManager == null)
            {
                return;
            }

            IReadOnlyList<NetworkPlayerAvatar> players = playerManager.AllPlayers;
            bool localCalibrated = sharedSpaceManager != null && sharedSpaceManager.IsCalibrated;

            // Reset visual confirmation on all remote players before re-matching
            for (int p = 0; p < players.Count; p++)
            {
                if (players[p] != null && !players[p].IsOwner)
                {
                    players[p].SetVisuallyConfirmedByCamera(false);
                }
            }

            if (!localCalibrated || _detections.Count == 0)
            {
                return;
            }

            HashSet<ulong> alreadyMatchedClients = new HashSet<ulong>();

            for (int d = 0; d < _detections.Count; d++)
            {
                DetectedPerson det = _detections[d];
                NetworkPlayerAvatar bestAvatar = null;
                float bestScore = float.MaxValue;
                float bestDist = -1f;

                Rect expanded = new Rect(
                    det.ViewportRect.x - matchViewportMargin,
                    det.ViewportRect.y - matchViewportMargin,
                    det.ViewportRect.width + matchViewportMargin * 2f,
                    det.ViewportRect.height + matchViewportMargin * 2f);

                for (int p = 0; p < players.Count; p++)
                {
                    NetworkPlayerAvatar avatar = players[p];
                    if (avatar == null || avatar.IsOwner || !avatar.IsAlive.Value || !avatar.IsCalibrated.Value)
                    {
                        continue;
                    }

                    if (alreadyMatchedClients.Contains(avatar.OwnerClientId))
                    {
                        continue;
                    }

                    // Project opponent's torso center (~0.38m below their phone/head camera) into our screen
                    Vector3 torsoWorld = avatar.transform.position + Vector3.down * 0.38f;
                    Vector3 vp = cam.WorldToViewportPoint(torsoWorld);

                    if (vp.z < 0.35f || vp.z > maxMatchDistanceMeters)
                    {
                        continue;
                    }

                    Vector2 vp2 = new Vector2(vp.x, vp.y);
                    if (!expanded.Contains(vp2))
                    {
                        continue;
                    }

                    float distToBoxCenter = Vector2.Distance(vp2, det.ViewportRect.center);
                    if (distToBoxCenter < bestScore)
                    {
                        bestScore = distToBoxCenter;
                        bestAvatar = avatar;
                        bestDist = vp.z;
                    }
                }

                if (bestAvatar != null)
                {
                    alreadyMatchedClients.Add(bestAvatar.OwnerClientId);
                    det.IsMatchedOpponent = true;
                    det.MatchedClientId = bestAvatar.OwnerClientId;
                    det.MatchedPlayerName = bestAvatar.PlayerName.Value.ToString();
                    det.EstimatedDistanceMeters = bestDist;
                    det.MatchedAvatar = bestAvatar;
                    _detections[d] = det;

                    bestAvatar.SetVisuallyConfirmedByCamera(true);
                }
            }
        }

        private static float ComputeIoU(Rect a, Rect b)
        {
            float x1 = Mathf.Max(a.xMin, b.xMin);
            float y1 = Mathf.Max(a.yMin, b.yMin);
            float x2 = Mathf.Min(a.xMax, b.xMax);
            float y2 = Mathf.Min(a.yMax, b.yMax);

            float interW = Mathf.Max(0f, x2 - x1);
            float interH = Mathf.Max(0f, y2 - y1);
            float interArea = interW * interH;
            if (interArea <= 0f) return 0f;

            float unionArea = a.width * a.height + b.width * b.height - interArea;
            return unionArea > 0f ? interArea / unionArea : 0f;
        }
    }
}
