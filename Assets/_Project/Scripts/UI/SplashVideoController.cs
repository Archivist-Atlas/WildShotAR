using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ARLaserTag.UI
{
    /// <summary>
    /// Full-screen publisher intro video splash screen (HackOeil.mp4) played at app launch
    /// before entering the game UI. Supports hardware-accelerated H.264/AAC playback on Android,
    /// aspect-preserving 16:9 framing, discreet tap-to-skip after 1.2s, smooth fade-out,
    /// and complete RenderTexture VRAM release once finished.
    /// </summary>
    [RequireComponent(typeof(VideoPlayer))]
    [RequireComponent(typeof(AudioSource))]
    public class SplashVideoController : MonoBehaviour
    {
        [Header("Splash References")]
        [SerializeField] private VideoClip splashVideoClip;
        [SerializeField] private RawImage videoRawImage;
        [SerializeField] private CanvasGroup splashCanvasGroup;
        [SerializeField] private Button skipButton;
        [SerializeField] private TMP_Text skipHintText;

        [Header("Timing")]
        [SerializeField] private float minSecondsBeforeSkip = 1.2f;
        [SerializeField] private float fadeOutDuration = 0.40f;
        [SerializeField] private float prepareTimeoutSeconds = 4.0f;

        public event Action OnSplashFinished;

        private VideoPlayer _videoPlayer;
        private AudioSource _audioSource;
        private RenderTexture _renderTexture;
        private bool _isPlaying;
        private bool _isFinishing;
        private float _playElapsed;

        private void Awake()
        {
            _videoPlayer = GetComponent<VideoPlayer>();
            _audioSource = GetComponent<AudioSource>();

            if (skipButton != null)
            {
                skipButton.onClick.AddListener(HandleSkipPressed);
            }
        }

        private void OnDestroy()
        {
            if (skipButton != null)
            {
                skipButton.onClick.RemoveListener(HandleSkipPressed);
            }
            ReleaseResources();
        }

        public bool HasSplashClip => splashVideoClip != null;

        public void PlaySplash()
        {
            if (splashVideoClip == null)
            {
                Debug.LogWarning("[SplashVideoController] No splash VideoClip assigned; skipping splash.");
                gameObject.SetActive(false);
                OnSplashFinished?.Invoke();
                return;
            }

            gameObject.SetActive(true);
            _isFinishing = false;
            _isPlaying = false;
            _playElapsed = 0f;

            if (splashCanvasGroup != null)
            {
                splashCanvasGroup.alpha = 1f;
                splashCanvasGroup.blocksRaycasts = true;
                splashCanvasGroup.interactable = true;
            }

            if (skipHintText != null)
            {
                skipHintText.alpha = 0f;
            }

            StartCoroutine(PlaySplashRoutine());
        }

        private IEnumerator PlaySplashRoutine()
        {
            // Allocate crisp 1080p RenderTexture matching HackOeil.mp4
            ReleaseResources();
            _renderTexture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32)
            {
                name = "SplashVideoRT"
            };
            _renderTexture.Create();

            // Clear RenderTexture to pure black before first video frame decodes
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture.active = _renderTexture;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prevActive;

            if (videoRawImage != null)
            {
                videoRawImage.texture = _renderTexture;
                videoRawImage.color = Color.black;
            }

            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;
            _audioSource.volume = 1f;

            _videoPlayer.playOnAwake = false;
            _videoPlayer.isLooping = false;
            _videoPlayer.skipOnDrop = true;
            _videoPlayer.source = VideoSource.VideoClip;
            _videoPlayer.clip = splashVideoClip;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.targetTexture = _renderTexture;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _videoPlayer.controlledAudioTrackCount = 1;
            _videoPlayer.EnableAudioTrack(0, true);
            _videoPlayer.SetTargetAudioSource(0, _audioSource);

            bool hasError = false;
            bool ended = false;
            _videoPlayer.errorReceived += (_, msg) =>
            {
                Debug.LogWarning($"[SplashVideoController] VideoPlayer error: {msg}");
                hasError = true;
            };
            _videoPlayer.loopPointReached += _ => ended = true;

            _videoPlayer.Prepare();
            float waitElapsed = 0f;
            while (!_videoPlayer.isPrepared && !hasError && waitElapsed < prepareTimeoutSeconds)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (hasError || !_videoPlayer.isPrepared)
            {
                Debug.LogWarning("[SplashVideoController] Video prepare timed out or failed; continuing to menu.");
                FinishAndCloseImmediate();
                yield break;
            }

            _videoPlayer.Play();
            _isPlaying = true;

            // Reveal RawImage smoothly once first decoded frame is ready
            if (videoRawImage != null)
            {
                videoRawImage.color = Color.white;
            }

            float maxDuration = Mathf.Max(2f, (float)splashVideoClip.length + 1.0f);
            while (!ended && !hasError && !_isFinishing && _playElapsed < maxDuration)
            {
                _playElapsed += Time.unscaledDeltaTime;

                // Fade in discreet skip hint after minimum playback window
                if (skipHintText != null && _playElapsed > minSecondsBeforeSkip)
                {
                    float hintAlpha = Mathf.Clamp01((_playElapsed - minSecondsBeforeSkip) / 0.6f) * 0.65f;
                    skipHintText.alpha = hintAlpha;
                }

                yield return null;
            }

            if (!_isFinishing)
            {
                yield return FadeOutAndCloseRoutine();
            }
        }

        private void HandleSkipPressed()
        {
            if (!_isPlaying || _isFinishing || _playElapsed < minSecondsBeforeSkip)
            {
                return;
            }

            StartCoroutine(FadeOutAndCloseRoutine());
        }

        private IEnumerator FadeOutAndCloseRoutine()
        {
            if (_isFinishing) yield break;
            _isFinishing = true;

            float elapsed = 0f;
            float startVol = _audioSource != null ? _audioSource.volume : 1f;

            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / fadeOutDuration);
                if (splashCanvasGroup != null) splashCanvasGroup.alpha = 1f - t;
                if (_audioSource != null) _audioSource.volume = Mathf.Lerp(startVol, 0f, t);
                yield return null;
            }

            FinishAndCloseImmediate();
        }

        private void FinishAndCloseImmediate()
        {
            _isPlaying = false;
            _isFinishing = true;
            ReleaseResources();
            gameObject.SetActive(false);
            OnSplashFinished?.Invoke();
        }

        private void ReleaseResources()
        {
            if (_videoPlayer != null)
            {
                if (_videoPlayer.isPlaying) _videoPlayer.Stop();
                _videoPlayer.targetTexture = null;
            }

            if (videoRawImage != null)
            {
                videoRawImage.texture = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }
    }
}
