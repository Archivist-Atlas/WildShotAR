using System;
using ARLaserTag.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARLaserTag.UI
{
    public enum MainMenuMode
    {
        SoloDuckHunt = 0,
        MultiplayerAR = 1
    }

    /// <summary>
    /// Controls the animated 'CHOISIR UN MODE' Main Menu inspired by the target AAA art direction:
    /// - Smoothly crossfades full-screen painted backgrounds (Lakeside Solo vs Tactical Arena Multi).
    /// - Animates chamfered mode card scale, brightness, and cyan/gold neon borders on selection.
    /// - Updates the bottom trophy tip banner and launch button color dynamically.
    /// - Tapping an unselected card previews it; tapping JOUER (or tapping the selected card again) launches it.
    /// </summary>
    public class ModeSelectMenuController : MonoBehaviour
    {
        [Header("Dynamic Backgrounds")]
        [SerializeField] private Image bgSoloImage;
        [SerializeField] private Image bgMultiImage;

        [Header("Solo Card")]
        [SerializeField] private Button soloCardButton;
        [SerializeField] private RectTransform soloCardRect;
        [SerializeField] private Image soloCardArtwork;
        [SerializeField] private Image soloCardGlowFrame;
        [SerializeField] private Image soloCardNeutralFrame;

        [Header("Multiplayer Card")]
        [SerializeField] private Button multiCardButton;
        [SerializeField] private RectTransform multiCardRect;
        [SerializeField] private Image multiCardArtwork;
        [SerializeField] private Image multiCardGlowFrame;
        [SerializeField] private Image multiCardNeutralFrame;

        [Header("Header & Bottom Banner")]
        [SerializeField] private Button backButton;
        [SerializeField] private Button playSelectedModeButton;
        [SerializeField] private Image playButtonImage;
        [SerializeField] private TMP_Text playButtonText;
        [SerializeField] private TMP_Text bottomTipText;
        [SerializeField] private Image bottomBannerBorder;

        [Header("Animation Tuning")]
        [SerializeField] private float selectedScale = 1.05f;
        [SerializeField] private float unselectedScale = 0.94f;
        [SerializeField] private float transitionSpeed = 9f;

        public MainMenuMode SelectedMode { get; private set; } = MainMenuMode.SoloDuckHunt;

        public event Action OnBackPressed;
        public event Action OnSoloModeConfirmed;
        public event Action OnMultiplayerModeConfirmed;
        public event Action OnSelectionTick;

        private float _multiBlend; // 0 = Solo, 1 = Multiplayer
        private int _savedHighScore;

        private void Awake()
        {
            if (soloCardButton != null) soloCardButton.onClick.AddListener(HandleSoloCardClick);
            if (multiCardButton != null) multiCardButton.onClick.AddListener(HandleMultiCardClick);
            if (playSelectedModeButton != null) playSelectedModeButton.onClick.AddListener(HandlePlaySelectedClick);
            if (backButton != null) backButton.onClick.AddListener(HandleBackClick);

            ApplySelectionImmediate(MainMenuMode.SoloDuckHunt);
        }

        private void OnDestroy()
        {
            if (soloCardButton != null) soloCardButton.onClick.RemoveListener(HandleSoloCardClick);
            if (multiCardButton != null) multiCardButton.onClick.RemoveListener(HandleMultiCardClick);
            if (playSelectedModeButton != null) playSelectedModeButton.onClick.RemoveListener(HandlePlaySelectedClick);
            if (backButton != null) backButton.onClick.RemoveListener(HandleBackClick);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            UpdateBottomBannerText();
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(AppLanguage _)
        {
            UpdateBottomBannerText();
        }

        private void Update()
        {
            float targetBlend = SelectedMode == MainMenuMode.MultiplayerAR ? 1f : 0f;
            _multiBlend = Mathf.MoveTowards(_multiBlend, targetBlend, Time.unscaledDeltaTime * transitionSpeed * 0.45f);
            UpdateVisualBlend(_multiBlend);
        }

        public void RefreshHighScore(int highScore)
        {
            _savedHighScore = highScore;
            UpdateBottomBannerText();
        }

        public void SelectMode(MainMenuMode mode)
        {
            SelectedMode = mode;
            UpdateBottomBannerText();
            UpdateCardBorderVisibility();
        }

        private void ApplySelectionImmediate(MainMenuMode mode)
        {
            SelectedMode = mode;
            _multiBlend = mode == MainMenuMode.MultiplayerAR ? 1f : 0f;
            UpdateCardBorderVisibility();
            UpdateBottomBannerText();
            UpdateVisualBlend(_multiBlend);
        }

        private void HandleSoloCardClick()
        {
            OnSelectionTick?.Invoke();
            if (SelectedMode == MainMenuMode.SoloDuckHunt)
            {
                OnSoloModeConfirmed?.Invoke();
            }
            else
            {
                SelectMode(MainMenuMode.SoloDuckHunt);
            }
        }

        private void HandleMultiCardClick()
        {
            OnSelectionTick?.Invoke();
            if (SelectedMode == MainMenuMode.MultiplayerAR)
            {
                OnMultiplayerModeConfirmed?.Invoke();
            }
            else
            {
                SelectMode(MainMenuMode.MultiplayerAR);
            }
        }

        private void HandlePlaySelectedClick()
        {
            OnSelectionTick?.Invoke();
            if (SelectedMode == MainMenuMode.SoloDuckHunt)
            {
                OnSoloModeConfirmed?.Invoke();
            }
            else
            {
                OnMultiplayerModeConfirmed?.Invoke();
            }
        }

        private void HandleBackClick()
        {
            OnSelectionTick?.Invoke();
            OnBackPressed?.Invoke();
        }

        private void UpdateCardBorderVisibility()
        {
            bool soloActive = SelectedMode == MainMenuMode.SoloDuckHunt;

            if (soloCardGlowFrame != null) soloCardGlowFrame.gameObject.SetActive(soloActive);
            if (soloCardNeutralFrame != null) soloCardNeutralFrame.gameObject.SetActive(!soloActive);

            if (multiCardGlowFrame != null) multiCardGlowFrame.gameObject.SetActive(!soloActive);
            if (multiCardNeutralFrame != null) multiCardNeutralFrame.gameObject.SetActive(soloActive);
        }

        private void UpdateBottomBannerText()
        {
            bool soloActive = SelectedMode == MainMenuMode.SoloDuckHunt;

            if (bottomTipText != null)
            {
                if (soloActive)
                {
                    bottomTipText.text = _savedHighScore > 0
                        ? LocalizationManager.Format("tip_solo_rec", _savedHighScore)
                        : LocalizationManager.Get("tip_solo");
                }
                else
                {
                    bottomTipText.text = LocalizationManager.Get("tip_multi");
                }
            }

            if (playButtonText != null)
            {
                playButtonText.text = soloActive
                    ? LocalizationManager.Get("btn_play_solo")
                    : LocalizationManager.Get("btn_play_multi");
            }

            Color accent = soloActive
                ? new Color(0.10f, 0.72f, 0.96f, 1f)
                : new Color(0.98f, 0.58f, 0.08f, 1f);

            if (playButtonImage != null)
            {
                playButtonImage.color = accent;
            }

            if (bottomBannerBorder != null)
            {
                bottomBannerBorder.color = accent;
            }
        }

        private void UpdateVisualBlend(float multiBlend)
        {
            // Crossfade painted fullscreen backgrounds
            if (bgSoloImage != null)
            {
                bgSoloImage.color = Color.white;
            }

            if (bgMultiImage != null)
            {
                Color c = bgMultiImage.color;
                c.a = multiBlend;
                bgMultiImage.color = c;
            }

            // Smooth card scale & artwork brightness
            float soloScale = Mathf.Lerp(selectedScale, unselectedScale, multiBlend);
            float multiScale = Mathf.Lerp(unselectedScale, selectedScale, multiBlend);

            if (soloCardRect != null)
            {
                soloCardRect.localScale = Vector3.Lerp(soloCardRect.localScale, Vector3.one * soloScale, Time.unscaledDeltaTime * transitionSpeed);
            }

            if (multiCardRect != null)
            {
                multiCardRect.localScale = Vector3.Lerp(multiCardRect.localScale, Vector3.one * multiScale, Time.unscaledDeltaTime * transitionSpeed);
            }

            if (soloCardArtwork != null)
            {
                float b = Mathf.Lerp(1.0f, 0.72f, multiBlend);
                soloCardArtwork.color = new Color(b, b, b, 1f);
            }

            if (multiCardArtwork != null)
            {
                float b = Mathf.Lerp(0.72f, 1.0f, multiBlend);
                multiCardArtwork.color = new Color(b, b, b, 1f);
            }
        }
    }
}
