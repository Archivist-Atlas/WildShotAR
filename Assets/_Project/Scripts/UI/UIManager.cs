using System;
using System.Collections;
using System.Collections.Generic;
using ARLaserTag.BallTrap;
using ARLaserTag.Core;
using ARLaserTag.DuckHunt;
using ARLaserTag.Player;
using ARLaserTag.ShootingRange;
using ARLaserTag.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ARLaserTag.UI
{
    /// <summary>
    /// Manages the mobile AR FPS HUD, Multiplayer Lobby (Create / Join by Code or IP / LAN Quick-Join / Solo),
    /// in-game AR Calibration & Pause player list, touch controls, reload bar, and safety disclaimer.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("HUD Root & Panels")]
        [SerializeField] private SplashVideoController splashVideoController;
        [SerializeField] private GameObject persistentMenuBackdrop;
        [SerializeField] private GameObject languageSelectPanel;
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private GameObject safetyDisclaimerPanel;
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private ModeSelectMenuController modeSelectMenu;
        [SerializeField] private GameObject soloGameSelectPanel;
        [SerializeField] private GameObject multiGameSelectPanel;
        [SerializeField] private GameObject soloAngleMenuPanel;
        [SerializeField] private GameObject soloEnvMenuPanel;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject errorOverlayPanel;
        [SerializeField] private GameObject eliminatedBannerPanel;
        [SerializeField] private GameObject matchEndPanel;

        [Header("Solo Sub-Menus (Game Select -> Angle 180°/360° -> Environment)")]
        [SerializeField] private Button soloGameBackButton;
        [SerializeField] private Button soloGameDuckButton;
        [SerializeField] private Button soloGameBallTrapButton;
        [SerializeField] private Button soloGameRangeButton;
        [SerializeField] private TMP_Text recordBadgeDuckGameText;
        [SerializeField] private TMP_Text recordBadgeBallTrapGameText;
        [SerializeField] private Button soloAngleBackButton;
        [SerializeField] private Button soloMode360Button;
        [SerializeField] private Button soloMode180Button;
        [SerializeField] private Button soloEnvBackButton;
        [SerializeField] private Button soloEnvLakeButton;
        [SerializeField] private Button soloEnvFieldsButton;
        [SerializeField] private Button soloEnvForestButton;
        [SerializeField] private TMP_Text recordBadge180Text;
        [SerializeField] private TMP_Text recordBadge360Text;
        [SerializeField] private TMP_Text recordBadgeLakeText;
        [SerializeField] private TMP_Text recordBadgeFieldsText;
        [SerializeField] private TMP_Text recordBadgeForestText;

        [Header("Multi Game Select & Duck Hunt Multi Lobby Host Options")]
        [SerializeField] private Button multiGameBackButton;
        [SerializeField] private Button multiGameLaserTagButton;
        [SerializeField] private Button multiGameDuckHuntButton;
        [SerializeField] private GameObject lobbyMultiDuckOptionsRoot;
        [SerializeField] private Button lobbyDuckAngleToggleButton;
        [SerializeField] private TMP_Text lobbyDuckAngleToggleLabel;
        [SerializeField] private Button lobbyDuckEnvCycleButton;
        [SerializeField] private TMP_Text lobbyDuckEnvCycleLabel;
        [SerializeField] private TMP_Text lobbyHeaderTitleText;

        [Header("Language Selector UI (6 Languages)")]
        [SerializeField] private Button openLanguageMainButton;
        [SerializeField] private TMP_Text openLanguageMainLabel;
        [SerializeField] private Button langEnglishButton;
        [SerializeField] private Button langFrenchButton;
        [SerializeField] private Button langGermanButton;
        [SerializeField] private Button langItalianButton;
        [SerializeField] private Button langSpanishButton;
        [SerializeField] private Button langPortugueseButton;
        [SerializeField] private Image langEnglishFrame;
        [SerializeField] private Image langFrenchFrame;
        [SerializeField] private Image langGermanFrame;
        [SerializeField] private Image langItalianFrame;
        [SerializeField] private Image langSpanishFrame;
        [SerializeField] private Image langPortugueseFrame;
        [SerializeField] private Button confirmLanguageButton;

        [Header("Settings Modal (Volume, Gyro/Touch Sensitivity, Haptics)")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button openSettingsMainButton;
        [SerializeField] private Button quitGameMainButton;
        [SerializeField] private Button openSettingsPauseButton;
        [SerializeField] private Button closeSettingsButton;
        [SerializeField] private Button resetSettingsButton;
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private TMP_Text masterVolumeValueText;
        [SerializeField] private Slider ambientVolumeSlider;
        [SerializeField] private TMP_Text ambientVolumeValueText;
        [SerializeField] private Slider gyroSensitivitySlider;
        [SerializeField] private TMP_Text gyroSensitivityValueText;
        [SerializeField] private Slider touchSensitivitySlider;
        [SerializeField] private TMP_Text touchSensitivityValueText;
        [SerializeField] private Button hapticsToggleButton;
        [SerializeField] private TMP_Text hapticsToggleText;
        [SerializeField] private Image hapticsToggleImage;

        [Header("GitHub Auto-Update UI")]
        [SerializeField] private Button versionUpdateButton;
        [SerializeField] private TMP_Text versionUpdateLabel;
        [SerializeField] private Image versionUpdateImage;
        [SerializeField] private GameObject updateModalPanel;
        [SerializeField] private TMP_Text updateVersionText;
        [SerializeField] private TMP_Text updateNotesText;
        [SerializeField] private GameObject updateProgressContainer;
        [SerializeField] private Slider updateProgressSlider;
        [SerializeField] private TMP_Text updateStatusText;
        [SerializeField] private Button updateDismissButton;
        [SerializeField] private TMP_Text updateDismissLabel;
        [SerializeField] private Button updateBrowserButton;
        [SerializeField] private Button updateInstallButton;
        [SerializeField] private TMP_Text updateInstallLabel;

        [Header("Lobby Controls")]
        [SerializeField] private Button lobbyBackButton;
        [SerializeField] private TMP_InputField playerNameInput;
        [SerializeField] private TMP_InputField sessionCodeInput;
        [SerializeField] private Button hostGameButton;
        [SerializeField] private Button joinGameButton;
        [SerializeField] private Button soloGameButton;
        [SerializeField] private Button quickJoinLanButton;
        [SerializeField] private TMP_Text quickJoinLanButtonText;
        [SerializeField] private TMP_Text lobbyStatusText;
        [SerializeField] private TMP_Text lobbyDiscoveredSessionsText;

        [Header("Gameplay Touch Controls")]
        [SerializeField] private Button fireButton;
        [SerializeField] private HoldPointerButton fireHoldButton;
        [SerializeField] private Button fireModeButton;
        [SerializeField] private TMP_Text fireModeButtonText;
        [SerializeField] private Button reloadButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button calibrateArButton;

        [Header("Shooting Range Live Control Bar")]
        [SerializeField] private GameObject shootingRangeHudBar;
        [SerializeField] private Button rangeBtnClose;
        [SerializeField] private Button rangeBtn5m;
        [SerializeField] private Button rangeBtn10m;
        [SerializeField] private Button rangeBtn25m;
        [SerializeField] private Button rangeBtn50m;
        [SerializeField] private Button rangeBtnReset;

        [Header("Overlay Buttons")]
        [SerializeField] private Button acceptSafetyButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button resetARButton;
        [SerializeField] private Button leaveMatchButton;
        [SerializeField] private Button restartRoundButton;
        [SerializeField] private Button matchEndLobbyButton;

        [Header("HUD Readouts (TextMeshPro)")]
        [SerializeField] private TMP_Text weaponNameText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private TMP_Text trackingStatusText;
        [SerializeField] private TMP_Text networkStatusText;
        [SerializeField] private TMP_Text alivePlayersText;
        [SerializeField] private TMP_Text pausePlayersListText;
        [SerializeField] private GameObject pauseArActionsRow;
        [SerializeField] private GameObject pausePlayerRowsContainer;
        [SerializeField] private PausePlayerRowUI[] pausePlayerRows;
        [SerializeField] private TMP_Text calibrationToastText;
        [SerializeField] private TMP_Text targetStatusText;
        [SerializeField] private TMP_Text healthLabelText;
        [SerializeField] private TMP_Text eliminatedDetailsText;
        [SerializeField] private TMP_Text matchEndWinnerText;
        [SerializeField] private TMP_Text matchEndScoreboardText;
        [SerializeField] private TMP_Text restartRoundButtonText;
        [SerializeField] private TMP_Text duckScoreText;
        [SerializeField] private TMP_Text duckRadarHintText;
        [SerializeField] private TMP_Text errorMessageText;

        [Header("Health, Reload Bar, Crosshair & Combat VFX")]
        [SerializeField] private GameObject arStatusBadgeRoot;
        [SerializeField] private Slider healthSlider;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Image damageFlashOverlay;
        [SerializeField] private GameObject hitmarkerGroup;
        [SerializeField] private GameObject reloadProgressContainer;
        [SerializeField] private Slider reloadProgressSlider;
        [SerializeField] private RectTransform crosshairTransform;
        [SerializeField] private GameObject centerReticleLayer;
        [SerializeField] private Image trackingStatusDot;

        [Header("Visual Feedback Settings")]
        [SerializeField] private Color trackingActiveColor = new Color(0.18f, 0.88f, 0.45f, 1f);
        [SerializeField] private Color trackingWarningColor = new Color(1.0f, 0.72f, 0.15f, 1f);
        [SerializeField] private Color trackingErrorColor = new Color(0.95f, 0.25f, 0.25f, 1f);
        [SerializeField] private Color ammoNormalColor = Color.white;
        [SerializeField] private Color ammoLowColor = new Color(1.0f, 0.72f, 0.15f, 1f);
        [SerializeField] private Color ammoEmptyColor = new Color(1.0f, 0.28f, 0.28f, 1f);
        [SerializeField] private float crosshairPulseScale = 1.35f;
        [SerializeField] private float crosshairPulseDuration = 0.09f;

        public bool HasSplashVideo => splashVideoController != null && splashVideoController.HasSplashClip;

        public event Action OnSplashVideoCompleted;
        public event Action OnFirePressed;
        public event Action OnReloadPressed;
        public event Action OnPausePressed;
        public event Action OnCalibrateArPressed;
        public event Action OnResumePressed;
        public event Action OnResetARPressed;
        public event Action OnLeaveMatchPressed;
        public event Action OnRestartRoundPressed;
        public event Action OnSafetyAccepted;
        public event Action OnMainMenuBackPressed;
        public event Action OnQuitGameRequested;
        public event Action OnLobbyBackPressed;
        public event Action OnOpenMultiplayerLobbyRequested;
        public event Action<string> OnHostGameRequested;
        public event Action<string, string> OnJoinGameRequested; // (codeOrIp, playerName)
        public event Action<string> OnQuickJoinLanRequested;
        public event Action<string> OnSoloGameRequested;
        public event Action OnSoloGameBackPressed;
        public event Action<SoloGameType> OnSoloGameTypeSelected;
        public event Action OnMultiGameBackPressed;
        public event Action<MultiGameType> OnMultiGameTypeSelected;
        public event Action OnLobbyDuckAngleTogglePressed;
        public event Action OnLobbyDuckEnvCyclePressed;
        public event Action OnSoloAngleBackPressed;
        public event Action OnSoloMode360Selected;
        public event Action OnSoloMode180Selected;
        public event Action OnSoloEnvBackPressed;
        public event Action<DuckHuntEnvironment> OnSoloEnvironmentSelected;
        public event Action OnOpenSettingsPressed;
        public event Action OnCloseSettingsPressed;
        public event Action OnResetSettingsPressed;
        public event Action<float> OnMasterVolumeChanged;
        public event Action<float> OnAmbientVolumeChanged;
        public event Action<float> OnGyroSensitivityChanged;
        public event Action<float> OnTouchSensitivityChanged;
        public event Action OnHapticsTogglePressed;
        public event Action OnOpenLanguageMenuPressed;
        public event Action<AppLanguage> OnLanguageOptionTapped;
        public event Action OnConfirmLanguagePressed;
        public event Action<float> OnRangeDistanceSelected;
        public event Action OnRangeResetPressed;
        public event Action<bool> OnFireHoldChanged;
        public event Action OnFireModeTogglePressed;
        public event Action OnVersionBadgePressed;
        public event Action OnUpdateInstallPressed;
        public event Action OnUpdateDismissPressed;
        public event Action OnUpdateBrowserPressed;

        private Coroutine _crosshairPulseRoutine;
        private Coroutine _emptyFlashRoutine;
        private Coroutine _toastRoutine;
        private Coroutine _damageFlashRoutine;
        private Coroutine _hitmarkerRoutine;
        private Coroutine _versionFlashRoutine;
        private string _versionBadgeBaseText = "";
        private Color _versionBadgeBaseColor = new Color(0.14f, 0.20f, 0.30f, 0.90f);
        private bool _isAmmoEmpty;
        private Image _reloadButtonImage;
        private Image[] _crosshairImages;
        private Color _reloadButtonBaseColor = new Color(0.12f, 0.58f, 0.86f, 0.92f);

        private void Awake()
        {
            if (reloadButton != null)
            {
                _reloadButtonImage = reloadButton.GetComponent<Image>();
                if (_reloadButtonImage != null)
                {
                    _reloadButtonBaseColor = _reloadButtonImage.color;
                }
            }

            BindButtons();
            if (crosshairTransform != null)
            {
                _crosshairImages = crosshairTransform.GetComponentsInChildren<Image>(true);
            }
            InitializeHUD();
        }

        private void Update()
        {
            UpdateReloadButtonHighlight();
            if (centerReticleLayer != null && hudRoot != null)
            {
                bool overlayOpen =
                    (pausePanel != null && pausePanel.activeSelf) ||
                    (settingsPanel != null && settingsPanel.activeSelf) ||
                    (updateModalPanel != null && updateModalPanel.activeSelf) ||
                    (matchEndPanel != null && matchEndPanel.activeSelf) ||
                    (eliminatedBannerPanel != null && eliminatedBannerPanel.activeSelf);
                bool showReticle = hudRoot.activeSelf && !overlayOpen;
                if (centerReticleLayer.activeSelf != showReticle)
                {
                    centerReticleLayer.SetActive(showReticle);
                }
            }
        }

        private void OnDestroy()
        {
            UnbindButtons();
        }

        private const string SavedPlayerNamePrefsKey = "ARFPS_SavedPlayerName";

        public void SetDefaultPlayerName(string defaultName)
        {
            if (playerNameInput != null)
            {
                string saved = PlayerPrefs.GetString(SavedPlayerNamePrefsKey, "");
                string chosen = !string.IsNullOrWhiteSpace(saved) ? saved : defaultName;
                if (!string.IsNullOrWhiteSpace(chosen))
                {
                    playerNameInput.SetTextWithoutNotify(chosen);
                }
            }
        }

        public void PlayStartupSplash()
        {
            SetActiveSafe(persistentMenuBackdrop, true);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(safetyDisclaimerPanel, false);
            SetActiveSafe(mainMenuPanel, false);
            SetActiveSafe(soloGameSelectPanel, false);
            SetActiveSafe(multiGameSelectPanel, false);
            SetActiveSafe(soloAngleMenuPanel, false);
            SetActiveSafe(soloEnvMenuPanel, false);
            SetActiveSafe(lobbyPanel, false);
            SetActiveSafe(hudRoot, false);
            SetActiveSafe(pausePanel, false);
            SetActiveSafe(eliminatedBannerPanel, false);
            SetActiveSafe(matchEndPanel, false);
            SetActiveSafe(errorOverlayPanel, false);
            SetActiveSafe(updateModalPanel, false);

            if (splashVideoController != null)
            {
                splashVideoController.PlaySplash();
            }
            else
            {
                OnSplashVideoCompleted?.Invoke();
            }
        }

        public void ShowLanguageSelectPanel(bool show, AppLanguage selectedLanguage)
        {
            SetActiveSafe(persistentMenuBackdrop, show || !IsHudActive());
            SetActiveSafe(languageSelectPanel, show);
            if (show)
            {
                SetActiveSafe(safetyDisclaimerPanel, false);
                SetActiveSafe(mainMenuPanel, false);
                SetActiveSafe(soloAngleMenuPanel, false);
                SetActiveSafe(soloEnvMenuPanel, false);
                SetActiveSafe(lobbyPanel, false);
                SetActiveSafe(hudRoot, false);
                SetActiveSafe(pausePanel, false);
                SetActiveSafe(eliminatedBannerPanel, false);
                SetActiveSafe(matchEndPanel, false);
                SetActiveSafe(errorOverlayPanel, false);
                HighlightSelectedLanguage(selectedLanguage);
            }
        }

        public void HighlightSelectedLanguage(AppLanguage lang)
        {
            if (langEnglishFrame != null) langEnglishFrame.gameObject.SetActive(lang == AppLanguage.English);
            if (langFrenchFrame != null) langFrenchFrame.gameObject.SetActive(lang == AppLanguage.French);
            if (langGermanFrame != null) langGermanFrame.gameObject.SetActive(lang == AppLanguage.German);
            if (langItalianFrame != null) langItalianFrame.gameObject.SetActive(lang == AppLanguage.Italian);
            if (langSpanishFrame != null) langSpanishFrame.gameObject.SetActive(lang == AppLanguage.Spanish);
            if (langPortugueseFrame != null) langPortugueseFrame.gameObject.SetActive(lang == AppLanguage.Portuguese);
            UpdateMainLanguageCodeBadge(lang);
        }

        public void UpdateMainLanguageCodeBadge(AppLanguage lang)
        {
            if (openLanguageMainLabel != null)
            {
                openLanguageMainLabel.text = LocalizationManager.LanguageToCode(lang);
            }
        }

        private bool IsHudActive() => hudRoot != null && hudRoot.activeSelf;

        public void ShowSafetyDisclaimer(bool show)
        {
            SetActiveSafe(persistentMenuBackdrop, show);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(safetyDisclaimerPanel, show);
            SetActiveSafe(mainMenuPanel, false);
            SetActiveSafe(soloGameSelectPanel, false);
            SetActiveSafe(multiGameSelectPanel, false);
            SetActiveSafe(soloAngleMenuPanel, false);
            SetActiveSafe(soloEnvMenuPanel, false);
            SetActiveSafe(lobbyPanel, false);
            SetActiveSafe(hudRoot, false);
            SetActiveSafe(pausePanel, false);
            SetActiveSafe(eliminatedBannerPanel, false);
            SetActiveSafe(matchEndPanel, false);
            SetActiveSafe(errorOverlayPanel, false);
            SetActiveSafe(updateModalPanel, false);
        }

        public void ShowMainMenu(bool show, int savedDuckHighScore = 0)
        {
            SetActiveSafe(persistentMenuBackdrop, false);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(mainMenuPanel, show);
            if (show)
            {
                SetActiveSafe(safetyDisclaimerPanel, false);
                SetActiveSafe(soloGameSelectPanel, false);
                SetActiveSafe(multiGameSelectPanel, false);
                SetActiveSafe(soloAngleMenuPanel, false);
                SetActiveSafe(soloEnvMenuPanel, false);
                SetActiveSafe(lobbyPanel, false);
                SetActiveSafe(hudRoot, false);
                SetActiveSafe(pausePanel, false);
                SetActiveSafe(eliminatedBannerPanel, false);
                SetActiveSafe(matchEndPanel, false);
                SetActiveSafe(errorOverlayPanel, false);
                modeSelectMenu?.RefreshHighScore(savedDuckHighScore);
                UpdateMainLanguageCodeBadge(LocalizationManager.CurrentLanguage);
            }
        }

        public void ShowSoloGameSelectMenu(bool show)
        {
            SetActiveSafe(persistentMenuBackdrop, false);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(soloGameSelectPanel, show);
            if (show)
            {
                SetActiveSafe(mainMenuPanel, false);
                SetActiveSafe(multiGameSelectPanel, false);
                SetActiveSafe(soloAngleMenuPanel, false);
                SetActiveSafe(soloEnvMenuPanel, false);
                SetActiveSafe(lobbyPanel, false);
                SetActiveSafe(hudRoot, false);
                SetActiveSafe(safetyDisclaimerPanel, false);
                SetActiveSafe(pausePanel, false);
                SetActiveSafe(eliminatedBannerPanel, false);
                SetActiveSafe(matchEndPanel, false);
                SetActiveSafe(errorOverlayPanel, false);

                SetRecordBadge(recordBadgeDuckGameText, DuckHuntManager.GetGlobalBestHighScore());
                SetRecordBadge(recordBadgeBallTrapGameText, BallTrapManager.GetGlobalBestHighScore());
            }
        }

        public void ShowMultiGameSelectMenu(bool show)
        {
            SetActiveSafe(persistentMenuBackdrop, false);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(multiGameSelectPanel, show);
            if (show)
            {
                SetActiveSafe(mainMenuPanel, false);
                SetActiveSafe(soloGameSelectPanel, false);
                SetActiveSafe(soloAngleMenuPanel, false);
                SetActiveSafe(soloEnvMenuPanel, false);
                SetActiveSafe(lobbyPanel, false);
                SetActiveSafe(hudRoot, false);
                SetActiveSafe(safetyDisclaimerPanel, false);
                SetActiveSafe(pausePanel, false);
                SetActiveSafe(eliminatedBannerPanel, false);
                SetActiveSafe(matchEndPanel, false);
                SetActiveSafe(errorOverlayPanel, false);
            }
        }

        public void ConfigureLobbyForMultiMode(bool isDuckHuntMulti, DuckHuntAngleMode hostAngle, DuckHuntEnvironment hostEnv)
        {
            SetActiveSafe(lobbyMultiDuckOptionsRoot, isDuckHuntMulti);
            if (lobbyHeaderTitleText != null)
            {
                lobbyHeaderTitleText.text = LocalizationManager.Get(isDuckHuntMulti ? "mduck_lobby_hdr" : "lobby_header");
            }
            UpdateLobbyMultiDuckHostOptions(hostAngle, hostEnv);
        }

        public void UpdateLobbyMultiDuckHostOptions(DuckHuntAngleMode hostAngle, DuckHuntEnvironment hostEnv)
        {
            if (lobbyDuckAngleToggleLabel != null)
            {
                lobbyDuckAngleToggleLabel.text = hostAngle == DuckHuntAngleMode.Mode360 ? "MODE 360°" : "MODE 180°";
            }
            if (lobbyDuckEnvCycleLabel != null)
            {
                lobbyDuckEnvCycleLabel.text = DuckHuntModeLabels.GetEnvName(hostEnv);
            }
        }

        public void ShowSoloAngleMenu(bool show, SoloGameType gameType = SoloGameType.DuckHunt)
        {
            SetActiveSafe(persistentMenuBackdrop, false);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(soloAngleMenuPanel, show);
            if (show)
            {
                SetActiveSafe(mainMenuPanel, false);
                SetActiveSafe(soloGameSelectPanel, false);
                SetActiveSafe(multiGameSelectPanel, false);
                SetActiveSafe(soloEnvMenuPanel, false);
                SetActiveSafe(lobbyPanel, false);
                SetActiveSafe(hudRoot, false);
                SetActiveSafe(safetyDisclaimerPanel, false);
                SetActiveSafe(pausePanel, false);
                SetActiveSafe(eliminatedBannerPanel, false);
                SetActiveSafe(matchEndPanel, false);
                SetActiveSafe(errorOverlayPanel, false);
                RefreshSoloAngleRecordBadges(gameType);
            }
        }

        public void ShowSoloEnvMenu(bool show, DuckHuntAngleMode chosenAngle = DuckHuntAngleMode.Mode180, SoloGameType gameType = SoloGameType.DuckHunt)
        {
            SetActiveSafe(persistentMenuBackdrop, false);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(soloEnvMenuPanel, show);
            if (show)
            {
                SetActiveSafe(mainMenuPanel, false);
                SetActiveSafe(soloGameSelectPanel, false);
                SetActiveSafe(multiGameSelectPanel, false);
                SetActiveSafe(soloAngleMenuPanel, false);
                SetActiveSafe(lobbyPanel, false);
                SetActiveSafe(hudRoot, false);
                SetActiveSafe(safetyDisclaimerPanel, false);
                SetActiveSafe(pausePanel, false);
                SetActiveSafe(eliminatedBannerPanel, false);
                SetActiveSafe(matchEndPanel, false);
                SetActiveSafe(errorOverlayPanel, false);
                RefreshSoloEnvRecordBadges(chosenAngle, gameType);
            }
        }

        public void RefreshSoloEnvRecordBadges(DuckHuntAngleMode angleMode, SoloGameType gameType = SoloGameType.DuckHunt)
        {
            int lake, fields, forest;
            if (gameType == SoloGameType.BallTrap)
            {
                lake = BallTrapManager.GetSavedHighScore(DuckHuntEnvironment.Lake);
                fields = BallTrapManager.GetSavedHighScore(DuckHuntEnvironment.Fields);
                forest = BallTrapManager.GetSavedHighScore(DuckHuntEnvironment.Forest);
            }
            else
            {
                lake = DuckHuntManager.GetSavedHighScore(angleMode, DuckHuntEnvironment.Lake);
                fields = DuckHuntManager.GetSavedHighScore(angleMode, DuckHuntEnvironment.Fields);
                forest = DuckHuntManager.GetSavedHighScore(angleMode, DuckHuntEnvironment.Forest);
            }
            SetRecordBadge(recordBadgeLakeText, lake);
            SetRecordBadge(recordBadgeFieldsText, fields);
            SetRecordBadge(recordBadgeForestText, forest);
        }

        public void RefreshSoloAngleRecordBadges(SoloGameType gameType = SoloGameType.DuckHunt)
        {
            int rec180 = DuckHuntManager.GetBestHighScoreForAngle(DuckHuntAngleMode.Mode180);
            int rec360 = DuckHuntManager.GetBestHighScoreForAngle(DuckHuntAngleMode.Mode360);
            SetRecordBadge(recordBadge180Text, rec180);
            SetRecordBadge(recordBadge360Text, rec360);
        }

        private static void SetRecordBadge(TMP_Text badgeText, int score)
        {
            if (badgeText == null) return;
            GameObject badgeRoot = badgeText.transform.parent != null ? badgeText.transform.parent.gameObject : badgeText.gameObject;
            bool show = score > 0;
            badgeRoot.SetActive(show);
            if (show)
            {
                badgeText.text = LocalizationManager.Format("record_badge", score);
            }
        }

        public void ShowSettingsPanel(bool show)
        {
            SetActiveSafe(settingsPanel, show);
        }

        public void SyncSettingsUI(float masterVol, float ambientVol, float gyroSens, float touchSens, bool hapticsOn)
        {
            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(masterVol);
            if (masterVolumeValueText != null) masterVolumeValueText.text = $"{Mathf.RoundToInt(masterVol * 100f)}%";

            if (ambientVolumeSlider != null) ambientVolumeSlider.SetValueWithoutNotify(ambientVol);
            if (ambientVolumeValueText != null) ambientVolumeValueText.text = $"{Mathf.RoundToInt(ambientVol * 100f)}%";

            if (gyroSensitivitySlider != null) gyroSensitivitySlider.SetValueWithoutNotify(gyroSens);
            if (gyroSensitivityValueText != null) gyroSensitivityValueText.text = $"{Mathf.RoundToInt((gyroSens / 1.25f) * 100f)}%";

            if (touchSensitivitySlider != null) touchSensitivitySlider.SetValueWithoutNotify(touchSens);
            if (touchSensitivityValueText != null) touchSensitivityValueText.text = $"{Mathf.RoundToInt((touchSens / 0.14f) * 100f)}%";

            if (hapticsToggleText != null) hapticsToggleText.text = LocalizationManager.Get(hapticsOn ? "set_haptics_on" : "set_haptics_off");
            if (hapticsToggleImage != null) hapticsToggleImage.color = hapticsOn
                ? new Color(0.10f, 0.74f, 0.44f, 1f)
                : new Color(0.28f, 0.34f, 0.46f, 1f);
        }

        public void ShowLobby(bool show)
        {
            SetActiveSafe(persistentMenuBackdrop, false);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(lobbyPanel, show);
            SetActiveSafe(mainMenuPanel, false);
            SetActiveSafe(soloGameSelectPanel, false);
            SetActiveSafe(multiGameSelectPanel, false);
            SetActiveSafe(soloAngleMenuPanel, false);
            SetActiveSafe(soloEnvMenuPanel, false);
            SetActiveSafe(hudRoot, !show);
            SetActiveSafe(safetyDisclaimerPanel, false);
            SetActiveSafe(pausePanel, false);
            SetActiveSafe(eliminatedBannerPanel, false);
            SetActiveSafe(matchEndPanel, false);
            SetActiveSafe(errorOverlayPanel, false);
            SetActiveSafe(updateModalPanel, false);
        }

        public void ShowGameplayHud()
        {
            SetActiveSafe(persistentMenuBackdrop, false);
            SetActiveSafe(languageSelectPanel, false);
            SetActiveSafe(hudRoot, true);
            SetActiveSafe(mainMenuPanel, false);
            SetActiveSafe(soloGameSelectPanel, false);
            SetActiveSafe(multiGameSelectPanel, false);
            SetActiveSafe(soloAngleMenuPanel, false);
            SetActiveSafe(soloEnvMenuPanel, false);
            SetActiveSafe(lobbyPanel, false);
            SetActiveSafe(safetyDisclaimerPanel, false);
            SetActiveSafe(pausePanel, false);
            SetActiveSafe(errorOverlayPanel, false);
        }

        public void ShowEliminatedState(bool eliminated, string killerName = "")
        {
            SetActiveSafe(eliminatedBannerPanel, eliminated);
            SetGameplayButtonsInteractable(!eliminated);

            if (eliminated && eliminatedDetailsText != null)
            {
                eliminatedDetailsText.text = string.IsNullOrEmpty(killerName)
                    ? "VOUS AVEZ ÉTÉ ÉLIMINÉ\nEn attente de la fin de manche..."
                    : $"ÉLIMINÉ PAR {killerName.ToUpperInvariant()}\nEn attente de la fin de manche...";
            }
        }

        public void ShowMatchEnd(bool show, string winnerName = "", string scoreboard = "", bool canRestartRound = false, string restartLabel = "NOUVELLE MANCHE", bool rawTitle = false)
        {
            SetActiveSafe(matchEndPanel, show);
            if (show)
            {
                SetActiveSafe(pausePanel, false);
                SetActiveSafe(eliminatedBannerPanel, false);
                SetGameplayButtonsInteractable(false);

                if (matchEndWinnerText != null)
                {
                    matchEndWinnerText.text = rawTitle ? winnerName : $"VICTOIRE : {winnerName.ToUpperInvariant()} !";
                }

                if (matchEndScoreboardText != null)
                {
                    matchEndScoreboardText.text = scoreboard;
                }

                if (restartRoundButton != null)
                {
                    restartRoundButton.gameObject.SetActive(canRestartRound);
                }

                if (restartRoundButtonText != null)
                {
                    restartRoundButtonText.text = restartLabel;
                }
            }
        }

        public void SetDuckHuntHudMode(bool isDuckHunt)
        {
            if (healthSlider != null) healthSlider.gameObject.SetActive(!isDuckHunt);
            if (duckScoreText != null) duckScoreText.gameObject.SetActive(isDuckHunt);
            if (alivePlayersText != null) alivePlayersText.gameObject.SetActive(isDuckHunt);
            if (calibrateArButton != null) calibrateArButton.gameObject.SetActive(!isDuckHunt);
            // Hide HUD crosshair in Duck Hunt — the shotgun barrel & glowing fiber-optic bead IS the aim sight!
            if (crosshairTransform != null) crosshairTransform.gameObject.SetActive(!isDuckHunt);
            if (!isDuckHunt && duckRadarHintText != null) duckRadarHintText.gameObject.SetActive(false);
        }

        public void SetArBadgeVisible(bool visible)
        {
            if (arStatusBadgeRoot != null)
            {
                arStatusBadgeRoot.SetActive(visible);
            }

            if (duckScoreText != null)
            {
                Vector2 pos = duckScoreText.rectTransform.anchoredPosition;
                pos.x = visible ? 120f : 28f;
                pos.y = -20f;
                duckScoreText.rectTransform.anchoredPosition = pos;
            }
        }

        public void SetCustomHudTopCenterText(string text, Color color)
        {
            if (alivePlayersText != null)
            {
                alivePlayersText.gameObject.SetActive(true);
                alivePlayersText.text = text;
                alivePlayersText.color = color;
            }
        }

        public void SetCustomHudTopLeftLine(string formattedLine)
        {
            if (duckScoreText != null)
            {
                duckScoreText.gameObject.SetActive(true);
                duckScoreText.text = formattedLine;
            }
        }

        public void SetCrosshairVisible(bool visible)
        {
            if (crosshairTransform != null) crosshairTransform.gameObject.SetActive(visible);
        }

        public void SetShootingRangeHudVisible(bool visible)
        {
            SetActiveSafe(shootingRangeHudBar, visible);
        }

        public void UpdateRangeDistanceHighlight(float activeMeters)
        {
            int d = Mathf.RoundToInt(activeMeters);
            SetRangeDistTint(rangeBtnClose, activeMeters < 3.0f);
            SetRangeDistTint(rangeBtn5m, d == 5);
            SetRangeDistTint(rangeBtn10m, d == 10);
            SetRangeDistTint(rangeBtn25m, d == 25);
            SetRangeDistTint(rangeBtn50m, d == 50);
        }

        public void SetFireModeIndicator(bool visible, bool isAutomatic)
        {
            SetActiveSafe(fireModeButton != null ? fireModeButton.gameObject : null, visible);
            if (!visible) return;

            if (fireModeButtonText != null)
            {
                fireModeButtonText.text = LocalizationManager.Get(isAutomatic ? "fire_mode_auto" : "fire_mode_semi");
            }
            if (fireModeButton != null)
            {
                Image img = fireModeButton.GetComponent<Image>();
                if (img != null)
                {
                    img.color = isAutomatic
                        ? new Color(0.95f, 0.60f, 0.12f, 0.96f)
                        : new Color(0.24f, 0.36f, 0.52f, 0.95f);
                }
            }
        }

        private static void SetRangeDistTint(Button btn, bool active)
        {
            if (btn == null) return;
            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.color = active
                    ? new Color(1.0f, 0.72f, 0.14f, 0.98f)
                    : new Color(0.16f, 0.24f, 0.36f, 0.94f);
            }
        }

        public void UpdateDuckHuntScore(int score, int highScore, int combo, int ducksShot)
        {
            if (duckScoreText != null)
            {
                string comboStr = combo > 1 ? $"  •  COMBO x{combo}!" : "";
                duckScoreText.text = LocalizationManager.Format("hud_score_line", score, comboStr, highScore, ducksShot);
            }
        }

        public void UpdateDuckHuntTimer(float remainingSeconds, int wave, string modeTag = "DUCK HUNT AR")
        {
            int totalSec = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
            int mins = totalSec / 60;
            int secs = totalSec % 60;

            if (networkStatusText != null)
            {
                networkStatusText.text = $"{modeTag}  •  VAGUE {wave}";
            }

            if (alivePlayersText != null)
            {
                alivePlayersText.text = $"{mins:00}:{secs:00}";
                alivePlayersText.color = totalSec <= 10 ? new Color(1f, 0.30f, 0.22f, 1f) : Color.white;
            }
        }

        public void UpdateDuckDirectionalHint(string hintText)
        {
            if (duckRadarHintText == null) return;
            bool show = !string.IsNullOrEmpty(hintText);
            duckRadarHintText.gameObject.SetActive(show);
            if (show)
            {
                duckRadarHintText.text = hintText;
            }
        }

        public void TriggerDamageFlash(bool heavy = false)
        {
            if (damageFlashOverlay == null)
            {
                return;
            }

            if (_damageFlashRoutine != null)
            {
                StopCoroutine(_damageFlashRoutine);
            }

            _damageFlashRoutine = StartCoroutine(DamageFlashRoutine(heavy ? 0.65f : 0.45f, heavy ? 0.55f : 0.36f));
        }

        public void TriggerHitmarker(bool isKill)
        {
            if (hitmarkerGroup == null)
            {
                return;
            }

            if (_hitmarkerRoutine != null)
            {
                StopCoroutine(_hitmarkerRoutine);
            }

            _hitmarkerRoutine = StartCoroutine(HitmarkerRoutine(isKill));
        }

        public void ShowPauseMenu(bool show, bool showResetArButton = true, bool showCalibrateArButton = false)
        {
            SetActiveSafe(pausePanel, show);
            SetGameplayButtonsInteractable(!show);
            if (show)
            {
                bool showArRow = showResetArButton || showCalibrateArButton;
                SetActiveSafe(pauseArActionsRow, showArRow);
                if (resetARButton != null) resetARButton.gameObject.SetActive(showResetArButton);
                if (calibrateArButton != null) calibrateArButton.gameObject.SetActive(showCalibrateArButton);
            }
        }

        public void ShowErrorOverlay(string message)
        {
            SetActiveSafe(errorOverlayPanel, true);
            SetActiveSafe(hudRoot, false);
            SetActiveSafe(mainMenuPanel, false);
            SetActiveSafe(lobbyPanel, false);
            if (errorMessageText != null)
            {
                errorMessageText.text = message;
            }
        }

        public void SetGameplayButtonsInteractable(bool interactable)
        {
            if (fireButton != null) fireButton.interactable = interactable;
            if (reloadButton != null) reloadButton.interactable = interactable;
        }

        public void UpdateLobbyStatus(string statusMessage)
        {
            if (lobbyStatusText != null)
            {
                lobbyStatusText.text = statusMessage;
            }
        }

        public void UpdateDiscoveredLanSessions(string summaryText, bool hasQuickJoin, string quickJoinLabel)
        {
            if (lobbyDiscoveredSessionsText != null)
            {
                lobbyDiscoveredSessionsText.text = summaryText;
            }

            if (quickJoinLanButton != null)
            {
                quickJoinLanButton.gameObject.SetActive(hasQuickJoin);
            }

            if (quickJoinLanButtonText != null && hasQuickJoin)
            {
                quickJoinLanButtonText.text = quickJoinLabel;
            }
        }

        public void UpdateNetworkBadge(string badgeText)
        {
            if (networkStatusText != null)
            {
                networkStatusText.text = badgeText;
            }
        }

        public void UpdatePlayersInfo(int aliveCount, int totalCount, string formattedList)
        {
            SetActiveSafe(pausePlayerRowsContainer, false);
            if (pausePlayersListText != null)
            {
                pausePlayersListText.gameObject.SetActive(true);
                pausePlayersListText.text = formattedList;
            }
        }

        public void UpdateStructuredPlayersList(IReadOnlyList<PlayerListRowData> rows)
        {
            if (pausePlayerRowsContainer == null || pausePlayerRows == null || pausePlayerRows.Length == 0)
            {
                return;
            }

            if (pausePlayersListText != null) pausePlayersListText.gameObject.SetActive(false);
            pausePlayerRowsContainer.SetActive(true);

            int count = rows != null ? rows.Count : 0;
            for (int i = 0; i < pausePlayerRows.Length; i++)
            {
                PausePlayerRowUI ui = pausePlayerRows[i];
                if (ui == null) continue;
                bool active = i < count;
                ui.gameObject.SetActive(active);
                if (active)
                {
                    ui.Bind(rows[i]);
                }
            }
        }

        public void ShowToastMessage(string message, float durationSeconds = 2.6f)
        {
            if (calibrationToastText == null)
            {
                return;
            }

            if (_toastRoutine != null)
            {
                StopCoroutine(_toastRoutine);
            }

            _toastRoutine = StartCoroutine(ToastRoutine(message, durationSeconds));
        }

        public void UpdateTargetLockVisual(AimLockState state, string label)
        {
            if (targetStatusText != null)
            {
                bool hasLabel = !string.IsNullOrEmpty(label);
                targetStatusText.gameObject.SetActive(hasLabel);
                if (hasLabel)
                {
                    targetStatusText.text = label;
                    targetStatusText.color = state switch
                    {
                        AimLockState.OpponentTorsoLocked => new Color(1.0f, 0.26f, 0.22f, 1f),
                        AimLockState.OpponentHiddenBehindCover => new Color(1.0f, 0.80f, 0.25f, 1f),
                        AimLockState.PasserbyIgnored => new Color(0.75f, 0.80f, 0.86f, 0.9f),
                        _ => Color.white
                    };
                }
            }

            if (crosshairTransform != null)
            {
                Color crossColor = state switch
                {
                    AimLockState.OpponentTorsoLocked => new Color(1.0f, 0.22f, 0.18f, 1f),
                    AimLockState.OpponentHiddenBehindCover => new Color(1.0f, 0.82f, 0.20f, 0.85f),
                    AimLockState.PasserbyIgnored => new Color(0.60f, 0.65f, 0.72f, 0.75f),
                    _ => Color.white
                };

                if (_crosshairImages == null)
                {
                    _crosshairImages = crosshairTransform.GetComponentsInChildren<Image>(true);
                }
                for (int i = 0; i < _crosshairImages.Length; i++)
                {
                    Image img = _crosshairImages[i];
                    if (img == null) continue;
                    if (img.gameObject.name == "Dot")
                    {
                        img.color = state == AimLockState.None ? new Color(0f, 0.92f, 1f, 0.95f) : crossColor;
                    }
                    else
                    {
                        img.color = crossColor;
                    }
                }
            }
        }

        public void UpdateWeaponName(string displayName)
        {
            if (weaponNameText != null)
            {
                weaponNameText.text = string.IsNullOrEmpty(displayName)
                    ? "PISTOLET 9MM AR"
                    : displayName.ToUpperInvariant();
            }
        }

        public void UpdateAmmoDisplay(int currentAmmo, int maxAmmo, bool isReloading = false)
        {
            _isAmmoEmpty = !isReloading && currentAmmo <= 0;

            if (ammoText != null)
            {
                if (isReloading)
                {
                    ammoText.text = $"{currentAmmo} / {maxAmmo}";
                    ammoText.color = new Color(0.35f, 0.90f, 1.0f, 1f);
                }
                else if (currentAmmo <= 0)
                {
                    ammoText.text = $"0 / {maxAmmo}";
                    ammoText.color = ammoEmptyColor;
                }
                else
                {
                    ammoText.text = $"{currentAmmo} / {maxAmmo}";
                    ammoText.color = currentAmmo <= Mathf.Max(2, maxAmmo / 4) ? ammoLowColor : ammoNormalColor;
                }
            }

            if (!isReloading)
            {
                SetActiveSafe(reloadProgressContainer, false);
            }
        }

        public void UpdateReloadProgress(float normalizedProgress, bool isReloading)
        {
            SetActiveSafe(reloadProgressContainer, isReloading);
            if (reloadProgressSlider != null)
            {
                reloadProgressSlider.minValue = 0f;
                reloadProgressSlider.maxValue = 1f;
                reloadProgressSlider.value = Mathf.Clamp01(normalizedProgress);
            }
        }

        public void TriggerEmptyAmmoFlash()
        {
            if (ammoText == null) return;
            if (_emptyFlashRoutine != null) StopCoroutine(_emptyFlashRoutine);
            _emptyFlashRoutine = StartCoroutine(EmptyAmmoFlashRoutine());
        }

        public void UpdateHealthDisplay(int currentHealth, int maxHealth)
        {
            int clamped = Mathf.Clamp(currentHealth, 0, Mathf.Max(1, maxHealth));
            if (healthSlider != null)
            {
                healthSlider.maxValue = Mathf.Max(1, maxHealth);
                healthSlider.value = clamped;
            }

            if (healthLabelText != null)
            {
                healthLabelText.text = $"{clamped} / {maxHealth}";
            }

            if (healthFillImage != null)
            {
                float pct = (float)clamped / Mathf.Max(1, maxHealth);
                if (pct > 0.5f) healthFillImage.color = new Color(0.18f, 0.85f, 0.45f, 1f);
                else if (pct > 0.25f) healthFillImage.color = new Color(1.0f, 0.65f, 0.10f, 1f);
                else healthFillImage.color = new Color(0.95f, 0.20f, 0.18f, 1f);
            }
        }

        public void UpdateTrackingStatus(string statusText, bool isTracking, bool isError = false)
        {
            if (trackingStatusText != null)
            {
                trackingStatusText.text = statusText;
            }

            if (trackingStatusDot != null)
            {
                trackingStatusDot.color = isError
                    ? trackingErrorColor
                    : (isTracking ? trackingActiveColor : trackingWarningColor);
            }
        }

        public void PulseCrosshair()
        {
            if (crosshairTransform == null || !crosshairTransform.gameObject.activeInHierarchy) return;
            if (_crosshairPulseRoutine != null) StopCoroutine(_crosshairPulseRoutine);
            _crosshairPulseRoutine = StartCoroutine(CrosshairPulseRoutine());
        }

        private void UpdateReloadButtonHighlight()
        {
            if (_reloadButtonImage == null) return;

            if (_isAmmoEmpty)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                _reloadButtonImage.color = Color.Lerp(_reloadButtonBaseColor, new Color(1f, 0.58f, 0.08f, 1f), pulse);
            }
            else
            {
                _reloadButtonImage.color = _reloadButtonBaseColor;
            }
        }

        private IEnumerator CrosshairPulseRoutine()
        {
            Vector3 expanded = Vector3.one * crosshairPulseScale;
            crosshairTransform.localScale = expanded;

            float elapsed = 0f;
            while (elapsed < crosshairPulseDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / crosshairPulseDuration);
                crosshairTransform.localScale = Vector3.Lerp(expanded, Vector3.one, t);
                yield return null;
            }

            crosshairTransform.localScale = Vector3.one;
            _crosshairPulseRoutine = null;
        }

        private IEnumerator EmptyAmmoFlashRoutine()
        {
            RectTransform rt = ammoText.rectTransform;
            rt.localScale = Vector3.one * 1.18f;
            yield return new WaitForSeconds(0.12f);
            rt.localScale = Vector3.one;
            _emptyFlashRoutine = null;
        }

        private IEnumerator ToastRoutine(string message, float duration)
        {
            calibrationToastText.gameObject.SetActive(true);
            calibrationToastText.text = message;
            yield return new WaitForSeconds(duration);
            calibrationToastText.gameObject.SetActive(false);
            _toastRoutine = null;
        }

        private IEnumerator DamageFlashRoutine(float startAlpha, float duration)
        {
            damageFlashOverlay.gameObject.SetActive(true);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float a = Mathf.Lerp(startAlpha, 0f, t);
                damageFlashOverlay.color = new Color(0.90f, 0.06f, 0.06f, a);
                yield return null;
            }

            damageFlashOverlay.color = new Color(0.90f, 0.06f, 0.06f, 0f);
            damageFlashOverlay.gameObject.SetActive(false);
            _damageFlashRoutine = null;
        }

        private IEnumerator HitmarkerRoutine(bool isKill)
        {
            hitmarkerGroup.SetActive(true);
            Color c = isKill ? new Color(1f, 0.20f, 0.15f, 1f) : Color.white;
            foreach (Image img in hitmarkerGroup.GetComponentsInChildren<Image>(true))
            {
                img.color = c;
            }

            yield return new WaitForSeconds(isKill ? 0.22f : 0.13f);
            hitmarkerGroup.SetActive(false);
            _hitmarkerRoutine = null;
        }

        private void InitializeHUD()
        {
            UpdateHealthDisplay(100, 100);
            SetActiveSafe(reloadProgressContainer, false);
            SetActiveSafe(eliminatedBannerPanel, false);
            SetActiveSafe(matchEndPanel, false);
            if (damageFlashOverlay != null) damageFlashOverlay.gameObject.SetActive(false);
            if (hitmarkerGroup != null) hitmarkerGroup.SetActive(false);
            if (calibrationToastText != null) calibrationToastText.gameObject.SetActive(false);
            if (targetStatusText != null) targetStatusText.gameObject.SetActive(false);
            if (duckScoreText != null) duckScoreText.gameObject.SetActive(false);
            if (duckRadarHintText != null) duckRadarHintText.gameObject.SetActive(false);
            if (shootingRangeHudBar != null) shootingRangeHudBar.SetActive(false);
            if (quickJoinLanButton != null) quickJoinLanButton.gameObject.SetActive(false);
            SetActiveSafe(updateModalPanel, false);
            SetActiveSafe(updateProgressContainer, false);
        }

        public void SetAppVersionBadge(string currentVersion, bool hasUpdate, string remoteVersion = null)
        {
            if (_versionFlashRoutine != null)
            {
                StopCoroutine(_versionFlashRoutine);
                _versionFlashRoutine = null;
            }

            if (hasUpdate && !string.IsNullOrEmpty(remoteVersion))
            {
                _versionBadgeBaseText = LocalizationManager.Format("upd_badge_new", remoteVersion);
                _versionBadgeBaseColor = new Color(0.96f, 0.62f, 0.10f, 0.96f);
            }
            else
            {
                _versionBadgeBaseText = $"v{currentVersion}";
                _versionBadgeBaseColor = new Color(0.14f, 0.20f, 0.30f, 0.90f);
            }

            if (versionUpdateLabel != null) versionUpdateLabel.text = _versionBadgeBaseText;
            if (versionUpdateImage != null) versionUpdateImage.color = _versionBadgeBaseColor;
        }

        public void FlashVersionBadgeMessage(string message, float durationSeconds = 2.8f)
        {
            if (versionUpdateLabel == null || string.IsNullOrEmpty(message))
            {
                return;
            }

            if (_versionFlashRoutine != null)
            {
                StopCoroutine(_versionFlashRoutine);
            }
            _versionFlashRoutine = StartCoroutine(FlashVersionBadgeRoutine(message, durationSeconds));
        }

        private IEnumerator FlashVersionBadgeRoutine(string message, float durationSeconds)
        {
            versionUpdateLabel.text = message;
            yield return new WaitForSecondsRealtime(durationSeconds);
            if (versionUpdateLabel != null && !string.IsNullOrEmpty(_versionBadgeBaseText))
            {
                versionUpdateLabel.text = _versionBadgeBaseText;
            }
            _versionFlashRoutine = null;
        }

        public void ShowUpdateModal(GitHubReleaseInfo info, string currentVersion)
        {
            if (updateVersionText != null)
            {
                string sizeTag = info.ApkSizeBytes > 0L
                    ? $"  •  {(info.ApkSizeBytes / (1024f * 1024f)):F1} MB"
                    : "";
                updateVersionText.text = $"v{currentVersion}  →  v{info.VersionString}{sizeTag}";
            }

            if (updateNotesText != null)
            {
                updateNotesText.text = !string.IsNullOrWhiteSpace(info.ReleaseNotes)
                    ? info.ReleaseNotes
                    : info.ReleaseTitle;
            }

            if (updateStatusText != null)
            {
                updateStatusText.text = "";
            }

            SetActiveSafe(updateProgressContainer, false);
            if (updateProgressSlider != null) updateProgressSlider.value = 0f;
            SetUpdateDownloadingState(false);
            SetActiveSafe(updateModalPanel, true);
        }

        public void HideUpdateModal()
        {
            SetActiveSafe(updateModalPanel, false);
        }

        public void SetUpdateDownloadingState(bool isDownloading)
        {
            if (updateInstallButton != null) updateInstallButton.interactable = !isDownloading;
            if (updateInstallLabel != null)
            {
                updateInstallLabel.text = LocalizationManager.Get("upd_btn_install");
            }
            if (updateDismissLabel != null)
            {
                updateDismissLabel.text = LocalizationManager.Get(isDownloading ? "upd_btn_cancel" : "upd_btn_later");
            }
            if (isDownloading)
            {
                SetActiveSafe(updateProgressContainer, true);
            }
        }

        public void UpdateDownloadProgress(float progress01, long downloadedBytes, long totalBytes)
        {
            SetActiveSafe(updateProgressContainer, true);
            if (updateProgressSlider != null)
            {
                updateProgressSlider.value = Mathf.Clamp01(progress01);
            }
        }

        public void SetUpdateStatus(string message, bool isError)
        {
            if (updateStatusText != null)
            {
                updateStatusText.text = message ?? "";
                updateStatusText.color = isError
                    ? new Color(1.0f, 0.36f, 0.32f, 1f)
                    : new Color(0.36f, 0.90f, 1.0f, 1f);
            }

            if (isError && updateInstallLabel != null)
            {
                updateInstallLabel.text = LocalizationManager.Get("upd_btn_retry");
            }
        }

        private string ReadPlayerName()
        {
            return playerNameInput != null ? playerNameInput.text : "";
        }

        private void BindButtons()
        {
            if (fireHoldButton != null)
            {
                fireHoldButton.OnPressedDown += HandleFireClick;
                fireHoldButton.OnHoldChanged += HandleFireHoldStateChanged;
            }
            else if (fireButton != null)
            {
                fireButton.onClick.AddListener(HandleFireClick);
            }
            if (fireModeButton != null) fireModeButton.onClick.AddListener(HandleFireModeClick);
            if (reloadButton != null) reloadButton.onClick.AddListener(HandleReloadClick);
            if (pauseButton != null) pauseButton.onClick.AddListener(HandlePauseClick);
            if (calibrateArButton != null) calibrateArButton.onClick.AddListener(HandleCalibrateArClick);
            if (acceptSafetyButton != null) acceptSafetyButton.onClick.AddListener(HandleSafetyAcceptClick);
            if (resumeButton != null) resumeButton.onClick.AddListener(HandleResumeClick);
            if (resetARButton != null) resetARButton.onClick.AddListener(HandleResetARClick);
            if (leaveMatchButton != null) leaveMatchButton.onClick.AddListener(HandleLeaveMatchClick);
            if (restartRoundButton != null) restartRoundButton.onClick.AddListener(HandleRestartRoundClick);
            if (matchEndLobbyButton != null) matchEndLobbyButton.onClick.AddListener(HandleLeaveMatchClick);
            if (lobbyBackButton != null) lobbyBackButton.onClick.AddListener(HandleLobbyBackClick);
            if (hostGameButton != null) hostGameButton.onClick.AddListener(HandleHostClick);
            if (joinGameButton != null) joinGameButton.onClick.AddListener(HandleJoinClick);
            if (soloGameButton != null) soloGameButton.onClick.AddListener(HandleSoloClick);
            if (quickJoinLanButton != null) quickJoinLanButton.onClick.AddListener(HandleQuickJoinClick);
            if (soloGameBackButton != null) soloGameBackButton.onClick.AddListener(HandleSoloGameBackClick);
            if (soloGameDuckButton != null) soloGameDuckButton.onClick.AddListener(HandleSoloGameDuckClick);
            if (soloGameBallTrapButton != null) soloGameBallTrapButton.onClick.AddListener(HandleSoloGameBallTrapClick);
            if (soloGameRangeButton != null) soloGameRangeButton.onClick.AddListener(HandleSoloGameRangeClick);
            if (rangeBtnClose != null) rangeBtnClose.onClick.AddListener(HandleRangeCloseClick);
            if (rangeBtn5m != null) rangeBtn5m.onClick.AddListener(HandleRange5mClick);
            if (rangeBtn10m != null) rangeBtn10m.onClick.AddListener(HandleRange10mClick);
            if (rangeBtn25m != null) rangeBtn25m.onClick.AddListener(HandleRange25mClick);
            if (rangeBtn50m != null) rangeBtn50m.onClick.AddListener(HandleRange50mClick);
            if (rangeBtnReset != null) rangeBtnReset.onClick.AddListener(HandleRangeResetClick);
            if (multiGameBackButton != null) multiGameBackButton.onClick.AddListener(HandleMultiGameBackClick);
            if (multiGameLaserTagButton != null) multiGameLaserTagButton.onClick.AddListener(HandleMultiGameLaserTagClick);
            if (multiGameDuckHuntButton != null) multiGameDuckHuntButton.onClick.AddListener(HandleMultiGameDuckHuntClick);
            if (lobbyDuckAngleToggleButton != null) lobbyDuckAngleToggleButton.onClick.AddListener(HandleLobbyDuckAngleToggleClick);
            if (lobbyDuckEnvCycleButton != null) lobbyDuckEnvCycleButton.onClick.AddListener(HandleLobbyDuckEnvCycleClick);
            if (soloAngleBackButton != null) soloAngleBackButton.onClick.AddListener(HandleSoloAngleBackClick);
            if (soloMode360Button != null) soloMode360Button.onClick.AddListener(HandleSoloMode360Click);
            if (soloMode180Button != null) soloMode180Button.onClick.AddListener(HandleSoloMode180Click);
            if (soloEnvBackButton != null) soloEnvBackButton.onClick.AddListener(HandleSoloEnvBackClick);
            if (soloEnvLakeButton != null) soloEnvLakeButton.onClick.AddListener(HandleSoloEnvLakeClick);
            if (soloEnvFieldsButton != null) soloEnvFieldsButton.onClick.AddListener(HandleSoloEnvFieldsClick);
            if (soloEnvForestButton != null) soloEnvForestButton.onClick.AddListener(HandleSoloEnvForestClick);
            if (playerNameInput != null) playerNameInput.onEndEdit.AddListener(HandlePlayerNameEdited);
            if (openLanguageMainButton != null) openLanguageMainButton.onClick.AddListener(HandleOpenLanguageClick);
            if (langEnglishButton != null) langEnglishButton.onClick.AddListener(HandleLangEnClick);
            if (langFrenchButton != null) langFrenchButton.onClick.AddListener(HandleLangFrClick);
            if (langGermanButton != null) langGermanButton.onClick.AddListener(HandleLangDeClick);
            if (langItalianButton != null) langItalianButton.onClick.AddListener(HandleLangItClick);
            if (langSpanishButton != null) langSpanishButton.onClick.AddListener(HandleLangEsClick);
            if (langPortugueseButton != null) langPortugueseButton.onClick.AddListener(HandleLangPtClick);
            if (confirmLanguageButton != null) confirmLanguageButton.onClick.AddListener(HandleConfirmLanguageClick);
            if (openSettingsMainButton != null) openSettingsMainButton.onClick.AddListener(HandleOpenSettingsClick);
            if (quitGameMainButton != null) quitGameMainButton.onClick.AddListener(HandleQuitGameClick);
            if (openSettingsPauseButton != null) openSettingsPauseButton.onClick.AddListener(HandleOpenSettingsClick);
            if (closeSettingsButton != null) closeSettingsButton.onClick.AddListener(HandleCloseSettingsClick);
            if (resetSettingsButton != null) resetSettingsButton.onClick.AddListener(HandleResetSettingsClick);
            if (hapticsToggleButton != null) hapticsToggleButton.onClick.AddListener(HandleHapticsToggleClick);
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(HandleMasterVolChanged);
            if (ambientVolumeSlider != null) ambientVolumeSlider.onValueChanged.AddListener(HandleAmbientVolChanged);
            if (gyroSensitivitySlider != null) gyroSensitivitySlider.onValueChanged.AddListener(HandleGyroSensChanged);
            if (touchSensitivitySlider != null) touchSensitivitySlider.onValueChanged.AddListener(HandleTouchSensChanged);
            if (versionUpdateButton != null) versionUpdateButton.onClick.AddListener(HandleVersionBadgeClick);
            if (updateInstallButton != null) updateInstallButton.onClick.AddListener(HandleUpdateInstallClick);
            if (updateDismissButton != null) updateDismissButton.onClick.AddListener(HandleUpdateDismissClick);
            if (updateBrowserButton != null) updateBrowserButton.onClick.AddListener(HandleUpdateBrowserClick);

            if (modeSelectMenu != null)
            {
                modeSelectMenu.OnBackPressed += HandleMainMenuBackClick;
                modeSelectMenu.OnSoloModeConfirmed += HandleSoloClick;
                modeSelectMenu.OnMultiplayerModeConfirmed += HandleOpenMultiplayerLobbyClick;
            }

            if (splashVideoController != null)
            {
                splashVideoController.OnSplashFinished += HandleSplashFinished;
            }
        }

        private void UnbindButtons()
        {
            if (fireHoldButton != null)
            {
                fireHoldButton.OnPressedDown -= HandleFireClick;
                fireHoldButton.OnHoldChanged -= HandleFireHoldStateChanged;
            }
            else if (fireButton != null)
            {
                fireButton.onClick.RemoveListener(HandleFireClick);
            }
            if (fireModeButton != null) fireModeButton.onClick.RemoveListener(HandleFireModeClick);
            if (reloadButton != null) reloadButton.onClick.RemoveListener(HandleReloadClick);
            if (pauseButton != null) pauseButton.onClick.RemoveListener(HandlePauseClick);
            if (calibrateArButton != null) calibrateArButton.onClick.RemoveListener(HandleCalibrateArClick);
            if (acceptSafetyButton != null) acceptSafetyButton.onClick.RemoveListener(HandleSafetyAcceptClick);
            if (resumeButton != null) resumeButton.onClick.RemoveListener(HandleResumeClick);
            if (resetARButton != null) resetARButton.onClick.RemoveListener(HandleResetARClick);
            if (leaveMatchButton != null) leaveMatchButton.onClick.RemoveListener(HandleLeaveMatchClick);
            if (restartRoundButton != null) restartRoundButton.onClick.RemoveListener(HandleRestartRoundClick);
            if (matchEndLobbyButton != null) matchEndLobbyButton.onClick.RemoveListener(HandleLeaveMatchClick);
            if (lobbyBackButton != null) lobbyBackButton.onClick.RemoveListener(HandleLobbyBackClick);
            if (hostGameButton != null) hostGameButton.onClick.RemoveListener(HandleHostClick);
            if (joinGameButton != null) joinGameButton.onClick.RemoveListener(HandleJoinClick);
            if (soloGameButton != null) soloGameButton.onClick.RemoveListener(HandleSoloClick);
            if (quickJoinLanButton != null) quickJoinLanButton.onClick.RemoveListener(HandleQuickJoinClick);
            if (soloGameBackButton != null) soloGameBackButton.onClick.RemoveListener(HandleSoloGameBackClick);
            if (soloGameDuckButton != null) soloGameDuckButton.onClick.RemoveListener(HandleSoloGameDuckClick);
            if (soloGameBallTrapButton != null) soloGameBallTrapButton.onClick.RemoveListener(HandleSoloGameBallTrapClick);
            if (soloGameRangeButton != null) soloGameRangeButton.onClick.RemoveListener(HandleSoloGameRangeClick);
            if (rangeBtnClose != null) rangeBtnClose.onClick.RemoveListener(HandleRangeCloseClick);
            if (rangeBtn5m != null) rangeBtn5m.onClick.RemoveListener(HandleRange5mClick);
            if (rangeBtn10m != null) rangeBtn10m.onClick.RemoveListener(HandleRange10mClick);
            if (rangeBtn25m != null) rangeBtn25m.onClick.RemoveListener(HandleRange25mClick);
            if (rangeBtn50m != null) rangeBtn50m.onClick.RemoveListener(HandleRange50mClick);
            if (rangeBtnReset != null) rangeBtnReset.onClick.RemoveListener(HandleRangeResetClick);
            if (multiGameBackButton != null) multiGameBackButton.onClick.RemoveListener(HandleMultiGameBackClick);
            if (multiGameLaserTagButton != null) multiGameLaserTagButton.onClick.RemoveListener(HandleMultiGameLaserTagClick);
            if (multiGameDuckHuntButton != null) multiGameDuckHuntButton.onClick.RemoveListener(HandleMultiGameDuckHuntClick);
            if (lobbyDuckAngleToggleButton != null) lobbyDuckAngleToggleButton.onClick.RemoveListener(HandleLobbyDuckAngleToggleClick);
            if (lobbyDuckEnvCycleButton != null) lobbyDuckEnvCycleButton.onClick.RemoveListener(HandleLobbyDuckEnvCycleClick);
            if (soloAngleBackButton != null) soloAngleBackButton.onClick.RemoveListener(HandleSoloAngleBackClick);
            if (soloMode360Button != null) soloMode360Button.onClick.RemoveListener(HandleSoloMode360Click);
            if (soloMode180Button != null) soloMode180Button.onClick.RemoveListener(HandleSoloMode180Click);
            if (soloEnvBackButton != null) soloEnvBackButton.onClick.RemoveListener(HandleSoloEnvBackClick);
            if (soloEnvLakeButton != null) soloEnvLakeButton.onClick.RemoveListener(HandleSoloEnvLakeClick);
            if (soloEnvFieldsButton != null) soloEnvFieldsButton.onClick.RemoveListener(HandleSoloEnvFieldsClick);
            if (soloEnvForestButton != null) soloEnvForestButton.onClick.RemoveListener(HandleSoloEnvForestClick);
            if (playerNameInput != null) playerNameInput.onEndEdit.RemoveListener(HandlePlayerNameEdited);
            if (openLanguageMainButton != null) openLanguageMainButton.onClick.RemoveListener(HandleOpenLanguageClick);
            if (langEnglishButton != null) langEnglishButton.onClick.RemoveListener(HandleLangEnClick);
            if (langFrenchButton != null) langFrenchButton.onClick.RemoveListener(HandleLangFrClick);
            if (langGermanButton != null) langGermanButton.onClick.RemoveListener(HandleLangDeClick);
            if (langItalianButton != null) langItalianButton.onClick.RemoveListener(HandleLangItClick);
            if (langSpanishButton != null) langSpanishButton.onClick.RemoveListener(HandleLangEsClick);
            if (langPortugueseButton != null) langPortugueseButton.onClick.RemoveListener(HandleLangPtClick);
            if (confirmLanguageButton != null) confirmLanguageButton.onClick.RemoveListener(HandleConfirmLanguageClick);
            if (openSettingsMainButton != null) openSettingsMainButton.onClick.RemoveListener(HandleOpenSettingsClick);
            if (quitGameMainButton != null) quitGameMainButton.onClick.RemoveListener(HandleQuitGameClick);
            if (openSettingsPauseButton != null) openSettingsPauseButton.onClick.RemoveListener(HandleOpenSettingsClick);
            if (closeSettingsButton != null) closeSettingsButton.onClick.RemoveListener(HandleCloseSettingsClick);
            if (resetSettingsButton != null) resetSettingsButton.onClick.RemoveListener(HandleResetSettingsClick);
            if (hapticsToggleButton != null) hapticsToggleButton.onClick.RemoveListener(HandleHapticsToggleClick);
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.RemoveListener(HandleMasterVolChanged);
            if (ambientVolumeSlider != null) ambientVolumeSlider.onValueChanged.RemoveListener(HandleAmbientVolChanged);
            if (gyroSensitivitySlider != null) gyroSensitivitySlider.onValueChanged.RemoveListener(HandleGyroSensChanged);
            if (touchSensitivitySlider != null) touchSensitivitySlider.onValueChanged.RemoveListener(HandleTouchSensChanged);
            if (versionUpdateButton != null) versionUpdateButton.onClick.RemoveListener(HandleVersionBadgeClick);
            if (updateInstallButton != null) updateInstallButton.onClick.RemoveListener(HandleUpdateInstallClick);
            if (updateDismissButton != null) updateDismissButton.onClick.RemoveListener(HandleUpdateDismissClick);
            if (updateBrowserButton != null) updateBrowserButton.onClick.RemoveListener(HandleUpdateBrowserClick);

            if (modeSelectMenu != null)
            {
                modeSelectMenu.OnBackPressed -= HandleMainMenuBackClick;
                modeSelectMenu.OnSoloModeConfirmed -= HandleSoloClick;
                modeSelectMenu.OnMultiplayerModeConfirmed -= HandleOpenMultiplayerLobbyClick;
            }

            if (splashVideoController != null)
            {
                splashVideoController.OnSplashFinished -= HandleSplashFinished;
            }
        }

        private void HandleSplashFinished() => OnSplashVideoCompleted?.Invoke();

        private void HandleFireClick() => OnFirePressed?.Invoke();
        private void HandleReloadClick() => OnReloadPressed?.Invoke();
        private void HandlePauseClick() => OnPausePressed?.Invoke();
        private void HandleCalibrateArClick() => OnCalibrateArPressed?.Invoke();
        private void HandleSafetyAcceptClick() => OnSafetyAccepted?.Invoke();
        private void HandleMainMenuBackClick() => OnMainMenuBackPressed?.Invoke();
        private void HandleQuitGameClick() => OnQuitGameRequested?.Invoke();
        private void HandleLobbyBackClick() => OnLobbyBackPressed?.Invoke();
        private void HandleOpenMultiplayerLobbyClick() => OnOpenMultiplayerLobbyRequested?.Invoke();
        private void HandleResumeClick() => OnResumePressed?.Invoke();
        private void HandleResetARClick() => OnResetARPressed?.Invoke();
        private void HandleLeaveMatchClick() => OnLeaveMatchPressed?.Invoke();
        private void HandleRestartRoundClick() => OnRestartRoundPressed?.Invoke();
        private void HandleHostClick() => OnHostGameRequested?.Invoke(ReadPlayerName());
        private void HandleSoloClick() => OnSoloGameRequested?.Invoke(ReadPlayerName());
        private void HandleQuickJoinClick() => OnQuickJoinLanRequested?.Invoke(ReadPlayerName());
        private void HandleJoinClick() => OnJoinGameRequested?.Invoke(sessionCodeInput != null ? sessionCodeInput.text : "", ReadPlayerName());
        private void HandleSoloGameBackClick() => OnSoloGameBackPressed?.Invoke();
        private void HandleSoloGameDuckClick() => OnSoloGameTypeSelected?.Invoke(SoloGameType.DuckHunt);
        private void HandleSoloGameBallTrapClick() => OnSoloGameTypeSelected?.Invoke(SoloGameType.BallTrap);
        private void HandleSoloGameRangeClick() => OnSoloGameTypeSelected?.Invoke(SoloGameType.ShootingRange);
        private void HandleRangeCloseClick() => OnRangeDistanceSelected?.Invoke(ShootingRangeBuilder.CloseInspectDistanceMeters);
        private void HandleRange5mClick() => OnRangeDistanceSelected?.Invoke(5f);
        private void HandleRange10mClick() => OnRangeDistanceSelected?.Invoke(10f);
        private void HandleRange25mClick() => OnRangeDistanceSelected?.Invoke(25f);
        private void HandleRange50mClick() => OnRangeDistanceSelected?.Invoke(50f);
        private void HandleRangeResetClick() => OnRangeResetPressed?.Invoke();
        private void HandleFireHoldStateChanged(bool held) => OnFireHoldChanged?.Invoke(held);
        private void HandleFireModeClick() => OnFireModeTogglePressed?.Invoke();
        private void HandleMultiGameBackClick() => OnMultiGameBackPressed?.Invoke();
        private void HandleMultiGameLaserTagClick() => OnMultiGameTypeSelected?.Invoke(MultiGameType.LaserTagAR);
        private void HandleMultiGameDuckHuntClick() => OnMultiGameTypeSelected?.Invoke(MultiGameType.DuckHunt3D);
        private void HandleLobbyDuckAngleToggleClick() => OnLobbyDuckAngleTogglePressed?.Invoke();
        private void HandleLobbyDuckEnvCycleClick() => OnLobbyDuckEnvCyclePressed?.Invoke();
        private void HandleSoloAngleBackClick() => OnSoloAngleBackPressed?.Invoke();
        private void HandleSoloMode360Click() => OnSoloMode360Selected?.Invoke();
        private void HandleSoloMode180Click() => OnSoloMode180Selected?.Invoke();
        private void HandleSoloEnvBackClick() => OnSoloEnvBackPressed?.Invoke();
        private void HandleSoloEnvLakeClick() => OnSoloEnvironmentSelected?.Invoke(DuckHuntEnvironment.Lake);
        private void HandleSoloEnvFieldsClick() => OnSoloEnvironmentSelected?.Invoke(DuckHuntEnvironment.Fields);
        private void HandleSoloEnvForestClick() => OnSoloEnvironmentSelected?.Invoke(DuckHuntEnvironment.Forest);
        private void HandleOpenLanguageClick() => OnOpenLanguageMenuPressed?.Invoke();
        private void HandleLangEnClick() => OnLanguageOptionTapped?.Invoke(AppLanguage.English);
        private void HandleLangFrClick() => OnLanguageOptionTapped?.Invoke(AppLanguage.French);
        private void HandleLangDeClick() => OnLanguageOptionTapped?.Invoke(AppLanguage.German);
        private void HandleLangItClick() => OnLanguageOptionTapped?.Invoke(AppLanguage.Italian);
        private void HandleLangEsClick() => OnLanguageOptionTapped?.Invoke(AppLanguage.Spanish);
        private void HandleLangPtClick() => OnLanguageOptionTapped?.Invoke(AppLanguage.Portuguese);
        private void HandleConfirmLanguageClick() => OnConfirmLanguagePressed?.Invoke();
        private void HandleOpenSettingsClick() => OnOpenSettingsPressed?.Invoke();
        private void HandleCloseSettingsClick() => OnCloseSettingsPressed?.Invoke();
        private void HandleResetSettingsClick() => OnResetSettingsPressed?.Invoke();
        private void HandleHapticsToggleClick() => OnHapticsTogglePressed?.Invoke();
        private void HandleMasterVolChanged(float v) => OnMasterVolumeChanged?.Invoke(v);
        private void HandleAmbientVolChanged(float v) => OnAmbientVolumeChanged?.Invoke(v);
        private void HandleGyroSensChanged(float v) => OnGyroSensitivityChanged?.Invoke(v);
        private void HandleTouchSensChanged(float v) => OnTouchSensitivityChanged?.Invoke(v);
        private void HandleVersionBadgeClick() => OnVersionBadgePressed?.Invoke();
        private void HandleUpdateInstallClick() => OnUpdateInstallPressed?.Invoke();
        private void HandleUpdateDismissClick() => OnUpdateDismissPressed?.Invoke();
        private void HandleUpdateBrowserClick() => OnUpdateBrowserPressed?.Invoke();
        private void HandlePlayerNameEdited(string newName)
        {
            if (!string.IsNullOrWhiteSpace(newName))
            {
                string trimmed = newName.Trim();
                if (trimmed.Length > 18) trimmed = trimmed.Substring(0, 18);
                PlayerPrefs.SetString(SavedPlayerNamePrefsKey, trimmed);
                PlayerPrefs.Save();
            }
        }

        private static void SetActiveSafe(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}
