using System.Text;
using ARLaserTag.AR;
using ARLaserTag.Audio;
using ARLaserTag.BallTrap;
using ARLaserTag.Combat;
using ARLaserTag.DuckHunt;
using ARLaserTag.Haptics;
using ARLaserTag.Network;
using ARLaserTag.Player;
using ARLaserTag.ShootingRange;
using ARLaserTag.UI;
using ARLaserTag.Vision;
using ARLaserTag.VR;
using ARLaserTag.Weapons;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ARLaserTag.Core
{
    /// <summary>
    /// Top-level coordinator (Phase 3 — Multiplayer + Shared AR Space).
    /// Connects ARManager, SharedSpaceManager, ARNetworkManager, PlayerManager,
    /// WeaponManager, UIManager, and HapticManager via decoupled events.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("Core Managers")]
        [SerializeField] private ARManager arManager;
        [SerializeField] private SharedSpaceManager sharedSpaceManager;
        [SerializeField] private ARNetworkManager networkManager;
        [SerializeField] private LanSessionDiscovery lanDiscovery;
        [SerializeField] private PlayerManager playerManager;
        [SerializeField] private PlayerDetectionManager detectionManager;
        [SerializeField] private HealthManager healthManager;
        [SerializeField] private CombatAudioController combatAudio;
        [SerializeField] private DuckHuntManager duckHuntManager;
        [SerializeField] private DuckHuntEnvironmentController duckHuntEnvironmentController;
        [SerializeField] private BallTrapManager ballTrapManager;
        [SerializeField] private ShootingRangeManager shootingRangeManager;
        [SerializeField] private WeaponManager weaponManager;
        [SerializeField] private ShootingManager shootingManager;
        [SerializeField] private UIManager uiManager;
        [SerializeField] private HapticManager hapticManager;
        [SerializeField] private AmbientAudioManager ambientAudio;
        [SerializeField] private SettingsManager settingsManager;
        [SerializeField] private CardboardVRRig cardboardVRRig;
        [SerializeField] private CardboardMagnetInput cardboardMagnetInput;

        [Header("Safety Settings")]
        [SerializeField] private bool requireSafetyDisclaimerOnLaunch = true;

        public AppSessionState CurrentState { get; private set; } = AppSessionState.SafetyDisclaimer;

        private string _pendingSoloPlayerName = "";
        private SoloGameType _selectedSoloGameType = SoloGameType.DuckHunt;
        private MultiGameType _selectedMultiGameType = MultiGameType.LaserTagAR;
        private DuckHuntAngleMode _selectedSoloAngleMode = DuckHuntAngleMode.Mode180;
        private DuckHuntEnvironment _selectedSoloEnvironment = DuckHuntEnvironment.Forest;
        private DuckHuntAngleMode _multiDuckHostAngle = DuckHuntAngleMode.Mode180;
        private DuckHuntEnvironment _multiDuckHostEnv = DuckHuntEnvironment.Lake;
        private bool _languagePickerOpenedFromMainMenu;
        private AppLanguage _pendingLanguage = AppLanguage.French;
        private bool _isFireHeld;

        private void Awake()
        {
            LocalizationManager.Initialize();
            _pendingLanguage = LocalizationManager.CurrentLanguage;
            ResolveManagers();
        }

        private void Update()
        {
            if (CurrentState == AppSessionState.Playing &&
                UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                HandlePausePressed();
                return;
            }

            if (_isFireHeld && CurrentState == AppSessionState.Playing &&
                weaponManager != null && weaponManager.IsAutomaticMode && weaponManager.CanFire &&
                (healthManager == null || healthManager.IsAlive))
            {
                weaponManager.TryFire();
            }

            if (cardboardVRRig != null && cardboardVRRig.IsVRActive)
            {
                string ammoStr = weaponManager != null
                    ? (weaponManager.IsReloading
                        ? LocalizationManager.Get("hud_reloading")
                        : $"{weaponManager.CurrentAmmo} / {weaponManager.MagazineSize}")
                    : "";
                string modeStr = "";
                if (duckHuntManager != null && duckHuntManager.IsRunning)
                    modeStr = $"SCORE {duckHuntManager.Score}  •  VAGUE {duckHuntManager.CurrentWave}";
                else if (ballTrapManager != null && ballTrapManager.IsRunning)
                    modeStr = $"BALL-TRAP  •  {ballTrapManager.Score} PTS";
                else if (shootingRangeManager != null && shootingRangeManager.IsRunning)
                    modeStr = $"{shootingRangeManager.CurrentDistanceMeters:F0}M";
                else if (healthManager != null)
                    modeStr = $"PV {healthManager.CurrentHealth}";

                string statusStr = weaponManager != null && weaponManager.SupportsFireModeSwitch
                    ? (weaponManager.IsAutomaticMode ? "AUTO" : "SEMI")
                    : (weaponManager != null ? weaponManager.ActiveWeaponName : "");
                bool isShotgun = weaponManager != null && weaponManager.ActiveConfig != null &&
                                 weaponManager.ActiveConfig.weaponId.ToLowerInvariant().Contains("shotgun");
                cardboardVRRig.UpdateVrHud(ammoStr, modeStr, statusStr, showReticle: !isShotgun);
            }
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void Start()
        {
            // Keep first-person 3D weapons hidden during Splash, Language Select, Safety & Menus (zero flash!)
            weaponManager?.SetWeaponVisible(false);

            if (arManager != null && weaponManager != null)
            {
                weaponManager.SetAimCamera(arManager.ARCamera);
            }

            if (weaponManager != null && uiManager != null)
            {
                uiManager.UpdateWeaponName(weaponManager.ActiveWeaponName);
            }

            if (networkManager != null && uiManager != null)
            {
                uiManager.SetDefaultPlayerName(networkManager.LocalPlayerName);
            }

            if (uiManager != null && uiManager.HasSplashVideo)
            {
                SetState(AppSessionState.SafetyDisclaimer);
                uiManager.PlayStartupSplash();
                return;
            }

            ProceedAfterSplash();
        }

        private void HandleSplashVideoCompleted()
        {
            ProceedAfterSplash();
        }

        private void ProceedAfterSplash()
        {
            // First launch ever: ask the user to choose their language (pre-selected from device OS language!)
            if (!LocalizationManager.HasUserChosenLanguage && uiManager != null)
            {
                _languagePickerOpenedFromMainMenu = false;
                _pendingLanguage = LocalizationManager.DetectDeviceLanguage();
                LocalizationManager.SetLanguage(_pendingLanguage, persist: false);
                SetState(AppSessionState.LanguageSelect);
                uiManager.ShowLanguageSelectPanel(true, _pendingLanguage);
                return;
            }

            ProceedToSafetyOrMainMenu();
        }

        private void ProceedToSafetyOrMainMenu()
        {
            if (requireSafetyDisclaimerOnLaunch && uiManager != null)
            {
                SetState(AppSessionState.SafetyDisclaimer);
                uiManager.ShowSafetyDisclaimer(true);
            }
            else
            {
                BeginMainMenu();
            }
        }

        private void BeginMainMenu()
        {
            // Do NOT activate rear camera / ARCore here! AR is ONLY needed in Multiplayer!
            weaponManager?.SetWeaponVisible(false);
            SetState(AppSessionState.MainMenu);
            detectionManager?.SetDetectionEnabled(false);
            ambientAudio?.PlaySoundscape(AmbientSoundscape.MenuTheme);

            if (uiManager != null)
            {
                int highScore = DuckHuntManager.GetGlobalBestHighScore();
                uiManager.ShowMainMenu(true, highScore);
            }
        }

        private void OpenMultiplayerLobby()
        {
            bool isDuckMulti = _selectedMultiGameType == MultiGameType.DuckHunt3D;
            if (networkManager != null)
            {
                networkManager.IsMultiDuckHuntMode = isDuckMulti;
                networkManager.HostDuckAngleMode = _multiDuckHostAngle;
                networkManager.HostDuckEnvironment = _multiDuckHostEnv;
            }

            // Activate rear camera & ARCore ONLY for Laser Tag AR — NEVER for Duck Hunt Multi 3D!
            if (isDuckMulti) arManager?.ShutdownARCamera();
            else arManager?.InitializeAR();

            weaponManager?.SetWeaponVisible(false);
            SetState(AppSessionState.Lobby);
            networkManager?.BeginLobbyDiscovery();
            ambientAudio?.PlaySoundscape(AmbientSoundscape.MenuTheme);

            if (uiManager != null)
            {
                uiManager.ShowLobby(true);
                uiManager.ConfigureLobbyForMultiMode(isDuckMulti, _multiDuckHostAngle, _multiDuckHostEnv);
                string ip = networkManager != null ? networkManager.LocalIpAddress : "inconnu";
                uiManager.UpdateLobbyStatus($"Wi-Fi : {ip} — {LocalizationManager.Get("lobby_status_default")}");
                RefreshDiscoveredSessionsUI();
            }
        }

        private void HandleSafetyAccepted()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            BeginMainMenu();
        }

        private void HandleOpenLanguageMenuPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiClick();
            _languagePickerOpenedFromMainMenu = true;
            _pendingLanguage = LocalizationManager.CurrentLanguage;
            SetState(AppSessionState.LanguageSelect);
            uiManager?.ShowLanguageSelectPanel(true, _pendingLanguage);
        }

        private void HandleLanguageOptionTapped(AppLanguage lang)
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiClick();
            _pendingLanguage = lang;
            // Live-preview the chosen language immediately!
            LocalizationManager.SetLanguage(lang, persist: false);
            uiManager?.HighlightSelectedLanguage(lang);
        }

        private void HandleConfirmLanguagePressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            LocalizationManager.SetLanguage(_pendingLanguage, persist: true);

            if (_languagePickerOpenedFromMainMenu)
            {
                BeginMainMenu();
            }
            else
            {
                ProceedToSafetyOrMainMenu();
            }
        }

        private void HandleMainMenuBackPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            SetState(AppSessionState.SafetyDisclaimer);
            uiManager?.ShowSafetyDisclaimer(true);
        }

        private void HandleQuitGameRequested()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            networkManager?.ShutdownCurrentSession();
            arManager?.ShutdownARCamera();
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void HandleLobbyBackPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            networkManager?.ShutdownCurrentSession();
            arManager?.ShutdownARCamera();
            SetState(AppSessionState.MultiGameSelect);
            uiManager?.ShowMultiGameSelectMenu(true);
        }

        private void HandleOpenMultiplayerLobbyRequested()
        {
            // Step 1 of Multiplayer -> Choose LASER TAG AR vs DUCK HUNT MULTI 3D!
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            SetState(AppSessionState.MultiGameSelect);
            uiManager?.ShowMultiGameSelectMenu(true);
        }

        private void HandleMultiGameBackPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            SetState(AppSessionState.MainMenu);
            uiManager?.ShowMainMenu(true, DuckHuntManager.GetGlobalBestHighScore());
        }

        private void HandleMultiGameTypeSelected(MultiGameType multiType)
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            _selectedMultiGameType = multiType;
            OpenMultiplayerLobby();
        }

        private void HandleLobbyDuckAngleTogglePressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiClick();
            _multiDuckHostAngle = _multiDuckHostAngle == DuckHuntAngleMode.Mode180
                ? DuckHuntAngleMode.Mode360
                : DuckHuntAngleMode.Mode180;
            if (networkManager != null) networkManager.HostDuckAngleMode = _multiDuckHostAngle;
            uiManager?.UpdateLobbyMultiDuckHostOptions(_multiDuckHostAngle, _multiDuckHostEnv);
        }

        private void HandleLobbyDuckEnvCyclePressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiClick();
            _multiDuckHostEnv = _multiDuckHostEnv switch
            {
                DuckHuntEnvironment.Lake => DuckHuntEnvironment.Fields,
                DuckHuntEnvironment.Fields => DuckHuntEnvironment.Forest,
                _ => DuckHuntEnvironment.Lake
            };
            if (networkManager != null) networkManager.HostDuckEnvironment = _multiDuckHostEnv;
            uiManager?.UpdateLobbyMultiDuckHostOptions(_multiDuckHostAngle, _multiDuckHostEnv);
        }

        private void HandleHostGameRequested(string playerName)
        {
            hapticManager?.TriggerLightTap();
            networkManager?.StartHostSession(playerName);
        }

        private void HandleJoinGameRequested(string codeOrIp, string playerName)
        {
            hapticManager?.TriggerLightTap();
            networkManager?.JoinByCodeOrIp(codeOrIp, playerName);
        }

        private void HandleQuickJoinLanRequested(string playerName)
        {
            hapticManager?.TriggerLightTap();
            if (lanDiscovery != null && lanDiscovery.DiscoveredSessions.Count > 0)
            {
                networkManager?.JoinDiscoveredSession(lanDiscovery.DiscoveredSessions[0], playerName);
            }
        }

        private void HandleSoloGameRequested(string playerName)
        {
            // SOLO Step 1 -> Choose Solo Game (Duck Hunt / Ball-Trap / Tower Defense Zombies)!
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            _pendingSoloPlayerName = playerName;
            SetState(AppSessionState.SoloGameSelect);
            uiManager?.ShowSoloGameSelectMenu(true);
        }

        private void HandleSoloGameBackPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            SetState(AppSessionState.MainMenu);
            uiManager?.ShowMainMenu(true, DuckHuntManager.GetGlobalBestHighScore());
        }

        private void HandleSoloGameTypeSelected(SoloGameType gameType)
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            _selectedSoloGameType = gameType;

            if (gameType == SoloGameType.BallTrap)
            {
                // Ball-Trap is strictly 180° forward trap range -> go directly to 3D Environment selection!
                _selectedSoloAngleMode = DuckHuntAngleMode.Mode180;
                SetState(AppSessionState.SoloEnvSelect);
                uiManager?.ShowSoloEnvMenu(true, _selectedSoloAngleMode, _selectedSoloGameType);
            }
            else if (gameType == SoloGameType.ShootingRange)
            {
                // Shooting Range launches DIRECTLY into the 3D Indoor Range (180°, rear camera OFF)!
                _selectedSoloAngleMode = DuckHuntAngleMode.Mode180;
                _selectedSoloEnvironment = DuckHuntEnvironment.ShootingRange;
                networkManager?.StartSoloSession(_pendingSoloPlayerName);
            }
            else
            {
                // Duck Hunt -> choose 180°/360° FIRST, then 3D Environment with per-mode records!
                SetState(AppSessionState.SoloAngleSelect);
                uiManager?.ShowSoloAngleMenu(true, _selectedSoloGameType);
            }
        }

        private void HandleSoloAngleBackPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            SetState(AppSessionState.SoloGameSelect);
            uiManager?.ShowSoloGameSelectMenu(true);
        }

        private void HandleSoloMode180Selected()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            _selectedSoloAngleMode = DuckHuntAngleMode.Mode180;
            SetState(AppSessionState.SoloEnvSelect);
            uiManager?.ShowSoloEnvMenu(true, _selectedSoloAngleMode, _selectedSoloGameType);
        }

        private void HandleSoloMode360Selected()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            _selectedSoloAngleMode = DuckHuntAngleMode.Mode360;
            SetState(AppSessionState.SoloEnvSelect);
            uiManager?.ShowSoloEnvMenu(true, _selectedSoloAngleMode, _selectedSoloGameType);
        }

        private void HandleSoloEnvBackPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            if (_selectedSoloGameType == SoloGameType.BallTrap)
            {
                SetState(AppSessionState.SoloGameSelect);
                uiManager?.ShowSoloGameSelectMenu(true);
            }
            else
            {
                SetState(AppSessionState.SoloAngleSelect);
                uiManager?.ShowSoloAngleMenu(true, _selectedSoloGameType);
            }
        }

        private void HandleSoloEnvironmentSelected(DuckHuntEnvironment env)
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiConfirm();
            _selectedSoloEnvironment = env;
            networkManager?.StartSoloSession(_pendingSoloPlayerName);
        }

        private void HandleSessionJoined()
        {
            Time.timeScale = 1f;
            SetState(AppSessionState.Playing);
            healthManager?.ResetToFullHealth();
            bool isSoloMode = networkManager != null && networkManager.IsSoloMode;
            bool isMultiDuckHunt = !isSoloMode && networkManager != null && networkManager.IsMultiDuckHuntMode;
            bool isNonAr3DMode = isSoloMode || isMultiDuckHunt;

            // Stop any previously active minigames cleanly
            duckHuntManager?.StopSession();
            ballTrapManager?.StopSession();
            shootingRangeManager?.StopSession();

            // Disable YOLOv8n person detection in all 3D Non-AR modes for locked 60 FPS!
            detectionManager?.SetDetectionEnabled(!isNonAr3DMode);

            if (uiManager != null)
            {
                uiManager.ShowGameplayHud();
                uiManager.ShowMatchEnd(false);
                uiManager.ShowEliminatedState(false);
                uiManager.SetDuckHuntHudMode(isNonAr3DMode);
                uiManager.SetShootingRangeHudVisible(false);
                uiManager.SetGameplayButtonsInteractable(true);

                if (isSoloMode)
                {
                    // Mode 180° keeps rear camera completely OFF; Mode 360° starts silent ARCore 6DoF inside ActivateEnvironment!
                    if (_selectedSoloAngleMode == DuckHuntAngleMode.Mode180)
                    {
                        arManager?.ShutdownARCamera();
                    }
                    uiManager.SetArBadgeVisible(false);
                    ambientAudio?.PlayForDuckEnvironment(_selectedSoloEnvironment);

                    if (_selectedSoloGameType == SoloGameType.BallTrap)
                    {
                        weaponManager?.EquipSoloShotgun();
                        weaponManager?.SetWeaponVisible(true);
                        uiManager.SetCrosshairVisible(false);
                        ballTrapManager?.StartSession(_selectedSoloEnvironment);
                        uiManager.ShowToastMessage(LocalizationManager.Get("bt_pull"), 3.2f);
                    }
                    else if (_selectedSoloGameType == SoloGameType.ShootingRange)
                    {
                        arManager?.ShutdownARCamera();
                        ambientAudio?.PlaySoundscape(AmbientSoundscape.None);
                        uiManager.SetShootingRangeHudVisible(true);
                        uiManager.SetCrosshairVisible(true);
                        shootingRangeManager?.StartSession();
                        uiManager.ShowToastMessage(LocalizationManager.Get("range_start_toast"), 3.6f);
                    }
                    else
                    {
                        weaponManager?.EquipSoloShotgun();
                        weaponManager?.SetWeaponVisible(true);
                        uiManager.SetCrosshairVisible(false);
                        duckHuntManager?.StartSession(_selectedSoloAngleMode, _selectedSoloEnvironment);
                        uiManager.ShowToastMessage(
                            DuckHuntModeLabels.GetStartToast(_selectedSoloAngleMode, _selectedSoloEnvironment),
                            3.6f);
                    }
                }
                else if (isMultiDuckHunt)
                {
                    bool isHost = networkManager.IsHost;
                    DuckHuntAngleMode angle = networkManager.HostDuckAngleMode;
                    DuckHuntEnvironment env = networkManager.HostDuckEnvironment;
                    if (angle == DuckHuntAngleMode.Mode180)
                    {
                        arManager?.ShutdownARCamera();
                    }
                    weaponManager?.EquipSoloShotgun();
                    weaponManager?.SetWeaponVisible(true);
                    uiManager.SetArBadgeVisible(false);
                    uiManager.SetCrosshairVisible(false);
                    ambientAudio?.PlayForDuckEnvironment(env);
                    duckHuntManager?.StartMultiplayerSession(angle, env, isHost);
                    uiManager.ShowToastMessage(DuckHuntModeLabels.GetStartToast(angle, env), 3.6f);
                }
                else
                {
                    arManager?.InitializeAR();
                    weaponManager?.EquipMultiplayerPistol();
                    weaponManager?.SetWeaponVisible(true);
                    ambientAudio?.PlaySoundscape(AmbientSoundscape.None);
                    uiManager.SetArBadgeVisible(true);
                    uiManager.SetCrosshairVisible(true);
                    if (arManager != null)
                    {
                        uiManager.UpdateTrackingStatus(arManager.GetTrackingStatusLabel(), arManager.IsTracking, false);
                    }

                    uiManager.UpdateNetworkBadge(networkManager != null ? networkManager.GetHudNetworkBadge() : "EN LIGNE");
                    uiManager.ShowToastMessage(
                        "Calibrage : visez le Marqueur AR OU ouvrez le MENU (haut droite) > CALIBRER AR",
                        4.5f);
                }
            }

            if (!isSoloMode)
            {
                RefreshPlayersUI();
            }
        }

        private void HandleSessionDisconnected(string reason)
        {
            hapticManager?.TriggerDryFireFeedback();
            weaponManager?.SetWeaponVisible(false);
            sharedSpaceManager?.ResetCalibration();
            SetState(AppSessionState.Lobby);
            networkManager?.BeginLobbyDiscovery();

            if (uiManager != null)
            {
                uiManager.ShowLobby(true);
                uiManager.UpdateLobbyStatus($"Déconnecté : {reason}");
            }
        }

        private void HandleNetworkStatusMessage(string msg)
        {
            uiManager?.UpdateLobbyStatus(msg);
        }

        private void HandleLeaveMatchPressed()
        {
            Time.timeScale = 1f;
            hapticManager?.TriggerLightTap();
            weaponManager?.SetWeaponVisible(false);
            duckHuntManager?.StopSession();
            ballTrapManager?.StopSession();
            shootingRangeManager?.StopSession();
            detectionManager?.SetDetectionEnabled(false);
            networkManager?.ShutdownCurrentSession();
            sharedSpaceManager?.ResetCalibration();
            arManager?.ShutdownARCamera();

            SetState(AppSessionState.MainMenu);
            ambientAudio?.PlaySoundscape(AmbientSoundscape.MenuTheme);
            ambientAudio?.PlayUiBack();

            if (uiManager != null)
            {
                uiManager.ShowPauseMenu(false);
                uiManager.ShowSettingsPanel(false);
                uiManager.ShowMatchEnd(false);
                uiManager.SetDuckHuntHudMode(false);
                uiManager.SetShootingRangeHudVisible(false);
                uiManager.SetFireModeIndicator(false, false);
                _isFireHeld = false;
                int highScore = DuckHuntManager.GetGlobalBestHighScore();
                uiManager.ShowMainMenu(true, highScore);
            }
        }

        private void HandleCalibrateArPressed()
        {
            hapticManager?.TriggerLightTap();
            Time.timeScale = 1f;
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            bool isHostOrSolo = networkManager == null || networkManager.IsHost || networkManager.IsSoloMode;
            sharedSpaceManager?.CalibrateFaceToFace(cam, isHostOrSolo);
            if (CurrentState == AppSessionState.Paused)
            {
                uiManager?.ShowPauseMenu(false);
                SetState(AppSessionState.Playing);
            }
            RefreshPlayersUI();
        }

        private void HandleCalibrationFeedback(string feedback)
        {
            uiManager?.ShowToastMessage(feedback, 3.6f);
            RefreshPlayersUI();
        }

        private void HandleAimTargetChanged(AimTargetInfo info)
        {
            uiManager?.UpdateTargetLockVisual(info.State, info.DisplayLabel);
        }

        private void HandleLocalHitCandidateFired(AimTargetInfo hitInfo, Ray aimRay)
        {
            // Shot request has been sent to the authoritative Server by ShootingManager.
            // Wait for HandleAuthoritativeHitConfirmed before playing hitmarker / damage feedback!
        }

        private void HandleAuthoritativeHitConfirmed(ConfirmedHitEvent hit)
        {
            ulong localId = playerManager != null && playerManager.LocalPlayer != null
                ? playerManager.LocalPlayer.OwnerClientId
                : ulong.MaxValue;

            if (hit.VictimClientId == localId)
            {
                // We were hit! Trigger red damage flash, strong Android vibration, impact sound & health bar update
                healthManager?.ApplyAuthoritativeDamageFeedback(hit.Damage, hit.RemainingHealth, hit.VictimEliminated, hit.ShooterName);
                uiManager?.TriggerDamageFlash(heavy: hit.VictimEliminated);

                if (hit.VictimEliminated)
                {
                    hapticManager?.TriggerEliminatedFeedback();
                    combatAudio?.PlayLocalEliminated();
                    uiManager?.ShowEliminatedState(true, hit.ShooterName);
                }
                else
                {
                    hapticManager?.TriggerHitReceivedFeedback();
                    combatAudio?.PlayDamageTaken();
                    uiManager?.ShowToastMessage($"TOUCHÉ PAR {hit.ShooterName} (-{hit.Damage} PV)", 1.6f);
                }
            }
            else if (hit.ShooterClientId == localId)
            {
                // Our shot was validated by the Server! Play FPS hitmarker + confirmation SFX
                hapticManager?.TriggerHitConfirmedFeedback();
                uiManager?.TriggerHitmarker(hit.VictimEliminated);

                if (hit.VictimEliminated)
                {
                    combatAudio?.PlayKillConfirm();
                    uiManager?.ShowToastMessage($"ÉLIMINATION : {hit.VictimName} !", 2.2f);
                }
                else
                {
                    combatAudio?.PlayHitConfirm();
                    uiManager?.ShowToastMessage($"TOUCHÉ : {hit.VictimName} (-{hit.Damage} PV)", 1.4f);
                }
            }
        }

        private void HandleMatchEnded(string winnerName, ulong winnerClientId, string scoreboard)
        {
            bool isHost = networkManager != null && networkManager.IsHost;
            ulong localId = playerManager != null && playerManager.LocalPlayer != null
                ? playerManager.LocalPlayer.OwnerClientId
                : ulong.MaxValue;

            if (winnerClientId == localId)
            {
                combatAudio?.PlayVictory();
                hapticManager?.TriggerHitConfirmedFeedback();
            }

            uiManager?.ShowMatchEnd(true, winnerName, scoreboard, canRestartRound: isHost);
        }

        private void HandleRestartRoundPressed()
        {
            Time.timeScale = 1f;
            hapticManager?.TriggerLightTap();

            if (networkManager != null && networkManager.IsSoloMode)
            {
                uiManager?.ShowMatchEnd(false);
                uiManager?.SetGameplayButtonsInteractable(true);
                SetState(AppSessionState.Playing);

                if (_selectedSoloGameType == SoloGameType.BallTrap)
                {
                    weaponManager?.EquipSoloShotgun();
                    weaponManager?.SetWeaponVisible(true);
                    ballTrapManager?.StartSession(_selectedSoloEnvironment);
                }
                else if (_selectedSoloGameType == SoloGameType.ShootingRange)
                {
                    shootingRangeManager?.StartSession();
                }
                else
                {
                    weaponManager?.EquipSoloShotgun();
                    weaponManager?.SetWeaponVisible(true);
                    duckHuntManager?.StartSession(_selectedSoloAngleMode, _selectedSoloEnvironment);
                }
                return;
            }

            if (duckHuntManager != null && duckHuntManager.IsMultiplayerMode && playerManager?.LocalPlayer != null)
            {
                uiManager?.ShowMatchEnd(false);
                uiManager?.SetGameplayButtonsInteractable(true);
                playerManager.LocalPlayer.RequestRestartMultiDuckRoundServerRpc();
                return;
            }

            if (playerManager != null && playerManager.LocalPlayer != null)
            {
                playerManager.LocalPlayer.RequestRestartRoundServerRpc();
            }
        }

        private void HandleMultiDuckScoreboardUpdated(string formattedScoreboard)
        {
            uiManager?.SetCustomHudTopLeftLine(formattedScoreboard);
        }

        private void HandleMultiDuckMatchEnded(string winnerTitle, string scoreboard, bool canHostRestart)
        {
            combatAudio?.PlayVictory();
            uiManager?.ShowMatchEnd(true, winnerTitle, scoreboard, canRestartRound: canHostRestart, restartLabel: LocalizationManager.Get("btn_replay"), rawTitle: true);
        }

        private void HandleBallTrapStatsChanged(int score, int highScore, int combo, int smashed)
        {
            string comboStr = combo > 1 ? $"  •  COMBO x{combo}!" : "";
            uiManager?.SetCustomHudTopLeftLine(LocalizationManager.Format("bt_hud_line", score, comboStr, highScore, smashed));
        }

        private void HandleBallTrapTimerUpdated(float rem, int wave)
        {
            uiManager?.UpdateDuckHuntTimer(rem, wave, LocalizationManager.Get("solo_balltrap"));
        }

        private void HandleBallTrapAnnouncement(string msg) => uiManager?.ShowToastMessage(msg, 2.2f);

        private void HandleBallTrapEnded(BallTrapSummary s)
        {
            combatAudio?.PlayVictory();
            string title = s.IsNewHighScore
                ? LocalizationManager.Format("end_new_record", s.FinalScore)
                : LocalizationManager.Get("end_title");
            string board = LocalizationManager.Format("bt_end_board", s.RankMedalLabel, s.ModeLabel, s.FinalScore, s.HighScore, s.ClaysSmashed, s.AccuracyPercent);
            uiManager?.ShowMatchEnd(true, title, board, canRestartRound: true, restartLabel: LocalizationManager.Get("btn_replay"), rawTitle: true);
        }

        private void HandleRangeHudUpdated(string topLeft, string lastShot, Color lastColor)
        {
            uiManager?.SetCustomHudTopLeftLine(topLeft);
            uiManager?.SetCustomHudTopCenterText(lastShot, lastColor);
        }

        private void HandleRangeDistanceChanged(float meters) => uiManager?.UpdateRangeDistanceHighlight(meters);

        private void HandleRangeWeaponChanged(int tier, string weaponName, bool isShotgun)
        {
            uiManager?.SetCrosshairVisible(!isShotgun);
        }

        private void HandleRangeDistanceSelected(float meters) => shootingRangeManager?.SetDistanceMeters(meters);
        private void HandleRangeResetPressed() => shootingRangeManager?.ClearTargetHoles();
        private void HandleFireHoldChanged(bool held) => _isFireHeld = held;
        private void HandleFireModeTogglePressed()
        {
            weaponManager?.ToggleFireMode();
            hapticManager?.TriggerLightTap();
        }
        private void HandleWeaponFireModeChanged(bool supportsSwitch, bool isAuto)
        {
            uiManager?.SetFireModeIndicator(supportsSwitch, isAuto);
        }

        private void HandleDuckHudStatsChanged(int score, int highScore, int combo, int ducksShot)
        {
            uiManager?.UpdateDuckHuntScore(score, highScore, combo, ducksShot);
        }

        private void HandleDuckTimerUpdated(float remainingSeconds, int wave)
        {
            string tag = DuckHuntModeLabels.GetHudTag(_selectedSoloAngleMode, _selectedSoloEnvironment);
            uiManager?.UpdateDuckHuntTimer(remainingSeconds, wave, tag);
        }

        private void HandleDuckDirectionalHint(string hint)
        {
            uiManager?.UpdateDuckDirectionalHint(hint);
        }

        private void HandleDuckHitConfirmed(DuckTarget duck, int points, int combo)
        {
            bool isGolden = duck != null && duck.Variant == DuckVariant.GoldenBonus;
            uiManager?.TriggerHitmarker(isKill: isGolden);
        }

        private void HandleDuckWaveAdvanced(int wave, string bannerText)
        {
            uiManager?.ShowToastMessage(bannerText, 3.0f);
        }

        private void HandleDuckHuntEnded(DuckHuntSummary summary)
        {
            string title = summary.IsNewHighScore
                ? LocalizationManager.Format("end_new_record", summary.FinalScore)
                : LocalizationManager.Get("end_title");

            string board = LocalizationManager.Format("end_board",
                summary.RankMedalLabel, summary.ModeLabel,
                summary.FinalScore, summary.HighScore,
                summary.DucksShot, summary.AccuracyPercent, Mathf.Max(1, summary.MaxCombo));

            uiManager?.ShowMatchEnd(
                show: true,
                winnerName: title,
                scoreboard: board,
                canRestartRound: true,
                restartLabel: LocalizationManager.Get("btn_replay"),
                rawTitle: true);
        }

        private void HandleOpenSettingsPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiClick();
            SyncSettingsToUI();
            uiManager?.ShowSettingsPanel(true);
        }

        private void HandleCloseSettingsPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiBack();
            settingsManager?.Save();
            uiManager?.ShowSettingsPanel(false);
        }

        private void HandleResetSettingsPressed()
        {
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiClick();
            settingsManager?.ResetToDefaults();
            SyncSettingsToUI();
        }

        private void HandleMasterVolumeChanged(float v)
        {
            settingsManager?.SetMasterVolume(v);
            SyncSettingsToUI();
        }

        private void HandleAmbientVolumeChanged(float v)
        {
            settingsManager?.SetAmbientVolume(v);
            SyncSettingsToUI();
        }

        private void HandleGyroSensitivityChanged(float v)
        {
            settingsManager?.SetGyroSensitivity(v);
            SyncSettingsToUI();
        }

        private void HandleTouchSensitivityChanged(float v)
        {
            settingsManager?.SetTouchSensitivity(v);
            SyncSettingsToUI();
        }

        private void HandleHapticsTogglePressed()
        {
            if (settingsManager != null)
            {
                settingsManager.SetHapticsEnabled(!settingsManager.HapticsEnabled);
                if (settingsManager.HapticsEnabled) hapticManager?.TriggerLightTap();
            }
            ambientAudio?.PlayUiClick();
            SyncSettingsToUI();
        }

        private void HandleCardboardVRTogglePressed()
        {
            if (settingsManager != null)
            {
                settingsManager.SetCardboardVREnabled(!settingsManager.CardboardVREnabled);
                settingsManager.Save();
            }
            hapticManager?.TriggerLightTap();
            ambientAudio?.PlayUiClick();
            SyncSettingsToUI();
            RefreshCardboardVRState();
        }

        private void HandleCalibrateMagnetPressed()
        {
            if (cardboardMagnetInput == null) return;
            hapticManager?.TriggerLightTap();
            cardboardMagnetInput.StartCalibration(
                status =>
                {
                    uiManager?.UpdateCalibrateMagnetLabel(status);
                    uiManager?.ShowToastMessage(status, 2.5f);
                },
                _ =>
                {
                    uiManager?.UpdateCalibrateMagnetLabel(LocalizationManager.Get("set_vr_cal_btn"));
                });
        }

        private void HandleVRTriggerPressed()
        {
            if (CurrentState != AppSessionState.Playing) return;

            if (shootingRangeManager != null && shootingRangeManager.IsRunning)
            {
                Camera cam = arManager != null && arManager.ARCamera != null ? arManager.ARCamera : Camera.main;
                if (cam != null)
                {
                    Ray centerRay = new Ray(cam.transform.position, cam.transform.forward);
                    if (shootingRangeManager.TryInteractWithCounterOrControls(centerRay))
                    {
                        return;
                    }
                }
            }

            if (weaponManager != null && !weaponManager.IsReloading && weaponManager.CurrentAmmo <= 0)
            {
                HandleReloadPressed();
                return;
            }

            HandleFirePressed();
        }

        private void RefreshCardboardVRState()
        {
            bool vrOn = CurrentState == AppSessionState.Playing &&
                        settingsManager != null &&
                        settingsManager.CardboardVREnabled;

            bool isNonArScenic = duckHuntEnvironmentController != null && duckHuntEnvironmentController.IsScenicNonArActive;
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;

            if (vrOn)
            {
                cardboardVRRig?.ActivateVR(cam, arPassthroughActive: !isNonArScenic);
                cardboardMagnetInput?.SetActive(true);
                duckHuntEnvironmentController?.SetCardboardVRActive(true);
                uiManager?.SetHudVisibleForVR(true);
            }
            else
            {
                cardboardVRRig?.DeactivateVR();
                cardboardMagnetInput?.SetActive(false);
                duckHuntEnvironmentController?.SetCardboardVRActive(false);
                if (CurrentState == AppSessionState.Playing)
                {
                    uiManager?.SetHudVisibleForVR(false);
                }
            }
        }

        private void SyncSettingsToUI()
        {
            if (uiManager == null || settingsManager == null) return;
            uiManager.SyncSettingsUI(
                settingsManager.MasterVolume,
                settingsManager.AmbientVolume,
                settingsManager.GyroSensitivity,
                settingsManager.TouchSensitivity,
                settingsManager.HapticsEnabled,
                settingsManager.CardboardVREnabled);
        }

        private void HandleRoundRestarted()
        {
            healthManager?.ResetToFullHealth();
            weaponManager?.EquipMultiplayerPistol();

            uiManager?.ShowMatchEnd(false);
            uiManager?.ShowEliminatedState(false);
            uiManager?.SetGameplayButtonsInteractable(true);
            uiManager?.ShowToastMessage("NOUVELLE MANCHE — C'EST PARTI !", 2.4f);
            SetState(AppSessionState.Playing);
            RefreshPlayersUI();
        }

        private void HandleLocalHealthChanged(int current, int max)
        {
            uiManager?.UpdateHealthDisplay(current, max);
        }

        private void HandleCameraPermissionResolved(bool granted, bool permanentlyDenied)
        {
            if (granted)
            {
                return;
            }

            SetState(AppSessionState.ARUnsupported);
            string msg = permanentlyDenied
                ? "Permission caméra bloquée.\nActivez l'accès Caméra dans les paramètres Android de l'application."
                : "L'accès à la caméra arrière est indispensable pour jouer en réalité augmentée.";
            uiManager?.ShowErrorOverlay(msg);
        }

        private void HandleARStateChanged(ARSessionState arState)
        {
            if (arManager == null || uiManager == null)
            {
                return;
            }

            // Do not overwrite the scenic 3D badge while playing Non-AR Scenic mode
            if (duckHuntEnvironmentController != null && duckHuntEnvironmentController.IsScenicNonArActive)
            {
                return;
            }

            bool isError = arState == ARSessionState.Unsupported;
            bool isTracking = arState == ARSessionState.SessionTracking;
            uiManager.UpdateTrackingStatus(arManager.GetTrackingStatusLabel(), isTracking, isError);

            if (isError)
            {
                SetState(AppSessionState.ARUnsupported);
                uiManager.ShowErrorOverlay(
                    "Google ARCore n'est pas supporté sur cet appareil Android.\n" +
                    "Vérifiez que « Services Google Play pour la RA » est installé.");
            }
        }

        private void HandleFirePressed()
        {
            if (CurrentState != AppSessionState.Playing)
            {
                return;
            }

            if (healthManager != null && !healthManager.IsAlive)
            {
                return;
            }

            weaponManager?.TryFire();
        }

        private void HandleReloadPressed()
        {
            if (CurrentState != AppSessionState.Playing)
            {
                return;
            }

            if (healthManager != null && !healthManager.IsAlive)
            {
                return;
            }

            weaponManager?.TryReload();
        }

        private void HandleWeaponFired(Ray aimRay)
        {
            if (weaponManager != null && weaponManager.IsShotgunEquipped)
            {
                hapticManager?.TriggerShotgunFeedback();
            }
            else
            {
                hapticManager?.TriggerShotFeedback();
            }
            uiManager?.PulseCrosshair();
        }

        private void HandleDryFireAttempted()
        {
            _isFireHeld = false;
            hapticManager?.TriggerDryFireFeedback();
            uiManager?.TriggerEmptyAmmoFlash();
        }

        private void HandleReloadStarted()
        {
            hapticManager?.TriggerLightTap();
            if (weaponManager != null)
            {
                uiManager?.UpdateAmmoDisplay(weaponManager.CurrentAmmo, weaponManager.MagazineSize, true);
                uiManager?.UpdateReloadProgress(0f, true);
            }
        }

        private void HandleReloadProgressChanged(float progress)
        {
            bool reloading = weaponManager != null && weaponManager.IsReloading;
            uiManager?.UpdateReloadProgress(progress, reloading);
        }

        private void HandleReloadCompleted()
        {
            hapticManager?.TriggerLightTap();
            if (weaponManager != null)
            {
                uiManager?.UpdateReloadProgress(1f, false);
                uiManager?.UpdateAmmoDisplay(weaponManager.CurrentAmmo, weaponManager.MagazineSize, false);
            }
        }

        private void HandleAmmoChanged(int current, int max)
        {
            bool reloading = weaponManager != null && weaponManager.IsReloading;
            uiManager?.UpdateAmmoDisplay(current, max, reloading);
        }

        private void HandleWeaponEquipped(WeaponConfigSO config)
        {
            if (config != null)
            {
                uiManager?.UpdateWeaponName(config.displayName);
                // Shotgun uses its glowing white front sight bead as the exact reticle; all other weapons use center Crosshair!
                uiManager?.SetCrosshairVisible(!config.isBreakActionShotgun);
            }
        }

        private void HandlePausePressed()
        {
            if (CurrentState != AppSessionState.Playing)
            {
                return;
            }

            hapticManager?.TriggerLightTap();
            _isFireHeld = false;
            bool isSolo = networkManager != null && networkManager.IsSoloMode;
            if (isSolo)
            {
                Time.timeScale = 0f;
            }

            SetState(AppSessionState.Paused);
            RefreshPlayersUI();

            // Hide "RÉINITIALISER AR" on Non-AR 3D Decors, and show "CALIBRER AR" only in Multiplayer AR!
            bool isScenicNonAr = isSolo && duckHuntEnvironmentController != null && duckHuntEnvironmentController.IsScenicNonArActive;
            uiManager?.ShowPauseMenu(true, showResetArButton: !isScenicNonAr, showCalibrateArButton: !isSolo);
        }

        private void HandleResumePressed()
        {
            hapticManager?.TriggerLightTap();
            Time.timeScale = 1f;
            uiManager?.ShowPauseMenu(false);
            SetState(AppSessionState.Playing);
        }

        private void HandleResetARPressed()
        {
            hapticManager?.TriggerLightTap();
            Time.timeScale = 1f;
            if (duckHuntEnvironmentController != null && duckHuntEnvironmentController.IsScenicNonArActive)
            {
                duckHuntEnvironmentController.RecenterScenicView();
                uiManager?.ShowPauseMenu(false);
                SetState(AppSessionState.Playing);
                uiManager?.ShowToastMessage("Vue 3D recentrée !", 2.0f);
                return;
            }

            arManager?.ResetARSession();
            sharedSpaceManager?.ResetCalibration();
            uiManager?.ShowPauseMenu(false);
            SetState(AppSessionState.Playing);
            uiManager?.ShowToastMessage("Tracking AR réinitialisé. Appuyez sur CALIBRER AR.", 2.5f);
        }

        private void RefreshDiscoveredSessionsUI()
        {
            if (uiManager == null) return;

            if (lanDiscovery == null || lanDiscovery.DiscoveredSessions.Count == 0)
            {
                uiManager.UpdateDiscoveredLanSessions(
                    LocalizationManager.Get("lobby_no_lan"),
                    false,
                    "");
                return;
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lanDiscovery.DiscoveredSessions.Count; i++)
            {
                DiscoveredSession s = lanDiscovery.DiscoveredSessions[i];
                sb.AppendLine($"• Code {s.SessionCode} — {s.HostName} ({s.PlayerCount}) [{s.HostIp}]");
            }

            DiscoveredSession first = lanDiscovery.DiscoveredSessions[0];
            uiManager.UpdateDiscoveredLanSessions(
                sb.ToString().TrimEnd(),
                true,
                LocalizationManager.Format("lobby_quick_join", first.SessionCode, first.HostName));
        }

        private void RefreshPlayersUI()
        {
            if (uiManager == null) return;

            if (networkManager != null && networkManager.IsSoloMode)
            {
                string modeLabel = DuckHuntModeLabels.GetHudTag(_selectedSoloAngleMode, _selectedSoloEnvironment);
                int sc = duckHuntManager != null ? duckHuntManager.Score : 0;
                int hs = duckHuntManager != null ? duckHuntManager.HighScore : 0;
                int dk = duckHuntManager != null ? duckHuntManager.DucksShot : 0;
                int wv = duckHuntManager != null ? duckHuntManager.CurrentWave : 1;
                string soloSummary =
                    $"<color=#5CE6FF>{modeLabel}</color>\n\n" +
                    $"<color=#FFD84D>SCORE : {sc} PTS</color>\n" +
                    $"RECORD : {hs} PTS\n" +
                    $"CANARDS : {dk}\n" +
                    $"VAGUE : {wv}";
                uiManager.UpdatePlayersInfo(1, 1, soloSummary);
                return;
            }

            if (playerManager != null)
            {
                System.Collections.Generic.List<PlayerListRowData> rows = playerManager.BuildPlayerRowList();
                uiManager.UpdateStructuredPlayersList(rows);
            }
        }

        private void SetState(AppSessionState newState)
        {
            CurrentState = newState;
            RefreshCardboardVRState();
            Debug.Log($"[GameManager] State -> {CurrentState}");
        }

        private void ResolveManagers()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            if (sharedSpaceManager == null) sharedSpaceManager = FindAnyObjectByType<SharedSpaceManager>();
            if (networkManager == null) networkManager = FindAnyObjectByType<ARNetworkManager>();
            if (lanDiscovery == null) lanDiscovery = FindAnyObjectByType<LanSessionDiscovery>();
            if (playerManager == null) playerManager = FindAnyObjectByType<PlayerManager>();
            if (detectionManager == null) detectionManager = FindAnyObjectByType<PlayerDetectionManager>();
            if (healthManager == null) healthManager = FindAnyObjectByType<HealthManager>();
            if (combatAudio == null) combatAudio = FindAnyObjectByType<CombatAudioController>();
            if (duckHuntManager == null) duckHuntManager = FindAnyObjectByType<DuckHuntManager>();
            if (duckHuntEnvironmentController == null) duckHuntEnvironmentController = FindAnyObjectByType<DuckHuntEnvironmentController>();
            if (ballTrapManager == null) ballTrapManager = FindAnyObjectByType<BallTrapManager>();
            if (shootingRangeManager == null) shootingRangeManager = FindAnyObjectByType<ShootingRangeManager>();
            if (weaponManager == null) weaponManager = FindAnyObjectByType<WeaponManager>();
            if (shootingManager == null) shootingManager = FindAnyObjectByType<ShootingManager>();
            if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>();
            if (hapticManager == null) hapticManager = FindAnyObjectByType<HapticManager>();
            if (ambientAudio == null) ambientAudio = FindAnyObjectByType<AmbientAudioManager>();
            if (settingsManager == null) settingsManager = FindAnyObjectByType<SettingsManager>();
            if (cardboardVRRig == null) cardboardVRRig = FindAnyObjectByType<CardboardVRRig>();
            if (cardboardMagnetInput == null) cardboardMagnetInput = FindAnyObjectByType<CardboardMagnetInput>();
        }

        private void SubscribeEvents()
        {
            if (arManager != null)
            {
                arManager.OnARStateChanged += HandleARStateChanged;
                arManager.OnCameraPermissionResolved += HandleCameraPermissionResolved;
            }

            if (sharedSpaceManager != null)
            {
                sharedSpaceManager.OnCalibrationFeedback += HandleCalibrationFeedback;
            }

            if (shootingManager != null)
            {
                shootingManager.OnAimTargetChanged += HandleAimTargetChanged;
                shootingManager.OnLocalHitCandidateFired += HandleLocalHitCandidateFired;
            }

            if (networkManager != null)
            {
                networkManager.OnStatusMessage += HandleNetworkStatusMessage;
                networkManager.OnSessionJoined += HandleSessionJoined;
                networkManager.OnSessionDisconnected += HandleSessionDisconnected;
            }

            if (lanDiscovery != null)
            {
                lanDiscovery.OnSessionsUpdated += RefreshDiscoveredSessionsUI;
            }

            if (playerManager != null)
            {
                playerManager.OnPlayersChanged += RefreshPlayersUI;
                playerManager.OnAuthoritativeHitConfirmed += HandleAuthoritativeHitConfirmed;
                playerManager.OnMatchEnded += HandleMatchEnded;
                playerManager.OnRoundRestarted += HandleRoundRestarted;
            }

            if (healthManager != null)
            {
                healthManager.OnHealthChanged += HandleLocalHealthChanged;
            }

            if (duckHuntManager != null)
            {
                duckHuntManager.OnHudStatsChanged += HandleDuckHudStatsChanged;
                duckHuntManager.OnTimerUpdated += HandleDuckTimerUpdated;
                duckHuntManager.OnWaveAdvanced += HandleDuckWaveAdvanced;
                duckHuntManager.OnDirectionalHintChanged += HandleDuckDirectionalHint;
                duckHuntManager.OnDuckHitConfirmed += HandleDuckHitConfirmed;
                duckHuntManager.OnSessionEnded += HandleDuckHuntEnded;
                duckHuntManager.OnMultiplayerScoreboardUpdated += HandleMultiDuckScoreboardUpdated;
                duckHuntManager.OnMultiplayerMatchEnded += HandleMultiDuckMatchEnded;
            }

            if (ballTrapManager != null)
            {
                ballTrapManager.OnHudStatsChanged += HandleBallTrapStatsChanged;
                ballTrapManager.OnTimerUpdated += HandleBallTrapTimerUpdated;
                ballTrapManager.OnAnnouncement += HandleBallTrapAnnouncement;
                ballTrapManager.OnSessionEnded += HandleBallTrapEnded;
            }

            if (shootingRangeManager != null)
            {
                shootingRangeManager.OnRangeHudUpdated += HandleRangeHudUpdated;
                shootingRangeManager.OnDistanceChanged += HandleRangeDistanceChanged;
                shootingRangeManager.OnWeaponChanged += HandleRangeWeaponChanged;
            }

            if (weaponManager != null)
            {
                weaponManager.OnWeaponFired += HandleWeaponFired;
                weaponManager.OnDryFireAttempted += HandleDryFireAttempted;
                weaponManager.OnReloadStarted += HandleReloadStarted;
                weaponManager.OnReloadProgressChanged += HandleReloadProgressChanged;
                weaponManager.OnReloadCompleted += HandleReloadCompleted;
                weaponManager.OnAmmoChanged += HandleAmmoChanged;
                weaponManager.OnWeaponEquipped += HandleWeaponEquipped;
                weaponManager.OnFireModeChanged += HandleWeaponFireModeChanged;
            }

            if (uiManager != null)
            {
                uiManager.OnSplashVideoCompleted += HandleSplashVideoCompleted;
                uiManager.OnFirePressed += HandleFirePressed;
                uiManager.OnReloadPressed += HandleReloadPressed;
                uiManager.OnPausePressed += HandlePausePressed;
                uiManager.OnCalibrateArPressed += HandleCalibrateArPressed;
                uiManager.OnResumePressed += HandleResumePressed;
                uiManager.OnResetARPressed += HandleResetARPressed;
                uiManager.OnLeaveMatchPressed += HandleLeaveMatchPressed;
                uiManager.OnRestartRoundPressed += HandleRestartRoundPressed;
                uiManager.OnSafetyAccepted += HandleSafetyAccepted;
                uiManager.OnMainMenuBackPressed += HandleMainMenuBackPressed;
                uiManager.OnQuitGameRequested += HandleQuitGameRequested;
                uiManager.OnLobbyBackPressed += HandleLobbyBackPressed;
                uiManager.OnOpenMultiplayerLobbyRequested += HandleOpenMultiplayerLobbyRequested;
                uiManager.OnHostGameRequested += HandleHostGameRequested;
                uiManager.OnJoinGameRequested += HandleJoinGameRequested;
                uiManager.OnQuickJoinLanRequested += HandleQuickJoinLanRequested;
                uiManager.OnSoloGameRequested += HandleSoloGameRequested;
                uiManager.OnSoloGameBackPressed += HandleSoloGameBackPressed;
                uiManager.OnSoloGameTypeSelected += HandleSoloGameTypeSelected;
                uiManager.OnMultiGameBackPressed += HandleMultiGameBackPressed;
                uiManager.OnMultiGameTypeSelected += HandleMultiGameTypeSelected;
                uiManager.OnLobbyDuckAngleTogglePressed += HandleLobbyDuckAngleTogglePressed;
                uiManager.OnLobbyDuckEnvCyclePressed += HandleLobbyDuckEnvCyclePressed;
                uiManager.OnSoloAngleBackPressed += HandleSoloAngleBackPressed;
                uiManager.OnSoloMode360Selected += HandleSoloMode360Selected;
                uiManager.OnSoloMode180Selected += HandleSoloMode180Selected;
                uiManager.OnSoloEnvBackPressed += HandleSoloEnvBackPressed;
                uiManager.OnSoloEnvironmentSelected += HandleSoloEnvironmentSelected;
                uiManager.OnOpenSettingsPressed += HandleOpenSettingsPressed;
                uiManager.OnCloseSettingsPressed += HandleCloseSettingsPressed;
                uiManager.OnResetSettingsPressed += HandleResetSettingsPressed;
                uiManager.OnMasterVolumeChanged += HandleMasterVolumeChanged;
                uiManager.OnAmbientVolumeChanged += HandleAmbientVolumeChanged;
                uiManager.OnGyroSensitivityChanged += HandleGyroSensitivityChanged;
                uiManager.OnTouchSensitivityChanged += HandleTouchSensitivityChanged;
                uiManager.OnHapticsTogglePressed += HandleHapticsTogglePressed;
                uiManager.OnCardboardVRTogglePressed += HandleCardboardVRTogglePressed;
                uiManager.OnCalibrateMagnetPressed += HandleCalibrateMagnetPressed;
                uiManager.OnOpenLanguageMenuPressed += HandleOpenLanguageMenuPressed;
                uiManager.OnLanguageOptionTapped += HandleLanguageOptionTapped;
                uiManager.OnConfirmLanguagePressed += HandleConfirmLanguagePressed;
                uiManager.OnRangeDistanceSelected += HandleRangeDistanceSelected;
                uiManager.OnRangeResetPressed += HandleRangeResetPressed;
                uiManager.OnFireHoldChanged += HandleFireHoldChanged;
                uiManager.OnFireModeTogglePressed += HandleFireModeTogglePressed;
            }

            if (cardboardMagnetInput != null)
            {
                cardboardMagnetInput.OnTriggerPressed += HandleVRTriggerPressed;
                cardboardMagnetInput.OnTriggerHeldChanged += HandleFireHoldChanged;
                cardboardMagnetInput.OnReloadTriggered += HandleReloadPressed;
            }

            if (duckHuntEnvironmentController != null)
            {
                duckHuntEnvironmentController.OnVRLookDownReloadGesture += HandleReloadPressed;
            }
        }

        private void UnsubscribeEvents()
        {
            if (arManager != null)
            {
                arManager.OnARStateChanged -= HandleARStateChanged;
                arManager.OnCameraPermissionResolved -= HandleCameraPermissionResolved;
            }

            if (sharedSpaceManager != null)
            {
                sharedSpaceManager.OnCalibrationFeedback -= HandleCalibrationFeedback;
            }

            if (shootingManager != null)
            {
                shootingManager.OnAimTargetChanged -= HandleAimTargetChanged;
                shootingManager.OnLocalHitCandidateFired -= HandleLocalHitCandidateFired;
            }

            if (networkManager != null)
            {
                networkManager.OnStatusMessage -= HandleNetworkStatusMessage;
                networkManager.OnSessionJoined -= HandleSessionJoined;
                networkManager.OnSessionDisconnected -= HandleSessionDisconnected;
            }

            if (lanDiscovery != null)
            {
                lanDiscovery.OnSessionsUpdated -= RefreshDiscoveredSessionsUI;
            }

            if (playerManager != null)
            {
                playerManager.OnPlayersChanged -= RefreshPlayersUI;
                playerManager.OnAuthoritativeHitConfirmed -= HandleAuthoritativeHitConfirmed;
                playerManager.OnMatchEnded -= HandleMatchEnded;
                playerManager.OnRoundRestarted -= HandleRoundRestarted;
            }

            if (healthManager != null)
            {
                healthManager.OnHealthChanged -= HandleLocalHealthChanged;
            }

            if (duckHuntManager != null)
            {
                duckHuntManager.OnHudStatsChanged -= HandleDuckHudStatsChanged;
                duckHuntManager.OnTimerUpdated -= HandleDuckTimerUpdated;
                duckHuntManager.OnWaveAdvanced -= HandleDuckWaveAdvanced;
                duckHuntManager.OnDirectionalHintChanged -= HandleDuckDirectionalHint;
                duckHuntManager.OnDuckHitConfirmed -= HandleDuckHitConfirmed;
                duckHuntManager.OnSessionEnded -= HandleDuckHuntEnded;
                duckHuntManager.OnMultiplayerScoreboardUpdated -= HandleMultiDuckScoreboardUpdated;
                duckHuntManager.OnMultiplayerMatchEnded -= HandleMultiDuckMatchEnded;
            }

            if (ballTrapManager != null)
            {
                ballTrapManager.OnHudStatsChanged -= HandleBallTrapStatsChanged;
                ballTrapManager.OnTimerUpdated -= HandleBallTrapTimerUpdated;
                ballTrapManager.OnAnnouncement -= HandleBallTrapAnnouncement;
                ballTrapManager.OnSessionEnded -= HandleBallTrapEnded;
            }

            if (shootingRangeManager != null)
            {
                shootingRangeManager.OnRangeHudUpdated -= HandleRangeHudUpdated;
                shootingRangeManager.OnDistanceChanged -= HandleRangeDistanceChanged;
                shootingRangeManager.OnWeaponChanged -= HandleRangeWeaponChanged;
            }

            if (weaponManager != null)
            {
                weaponManager.OnWeaponFired -= HandleWeaponFired;
                weaponManager.OnDryFireAttempted -= HandleDryFireAttempted;
                weaponManager.OnReloadStarted -= HandleReloadStarted;
                weaponManager.OnReloadProgressChanged -= HandleReloadProgressChanged;
                weaponManager.OnReloadCompleted -= HandleReloadCompleted;
                weaponManager.OnAmmoChanged -= HandleAmmoChanged;
                weaponManager.OnWeaponEquipped -= HandleWeaponEquipped;
                weaponManager.OnFireModeChanged -= HandleWeaponFireModeChanged;
            }

            if (uiManager != null)
            {
                uiManager.OnSplashVideoCompleted -= HandleSplashVideoCompleted;
                uiManager.OnFirePressed -= HandleFirePressed;
                uiManager.OnReloadPressed -= HandleReloadPressed;
                uiManager.OnPausePressed -= HandlePausePressed;
                uiManager.OnCalibrateArPressed -= HandleCalibrateArPressed;
                uiManager.OnResumePressed -= HandleResumePressed;
                uiManager.OnResetARPressed -= HandleResetARPressed;
                uiManager.OnLeaveMatchPressed -= HandleLeaveMatchPressed;
                uiManager.OnRestartRoundPressed -= HandleRestartRoundPressed;
                uiManager.OnSafetyAccepted -= HandleSafetyAccepted;
                uiManager.OnMainMenuBackPressed -= HandleMainMenuBackPressed;
                uiManager.OnQuitGameRequested -= HandleQuitGameRequested;
                uiManager.OnLobbyBackPressed -= HandleLobbyBackPressed;
                uiManager.OnOpenMultiplayerLobbyRequested -= HandleOpenMultiplayerLobbyRequested;
                uiManager.OnHostGameRequested -= HandleHostGameRequested;
                uiManager.OnJoinGameRequested -= HandleJoinGameRequested;
                uiManager.OnQuickJoinLanRequested -= HandleQuickJoinLanRequested;
                uiManager.OnSoloGameRequested -= HandleSoloGameRequested;
                uiManager.OnSoloGameBackPressed -= HandleSoloGameBackPressed;
                uiManager.OnSoloGameTypeSelected -= HandleSoloGameTypeSelected;
                uiManager.OnMultiGameBackPressed -= HandleMultiGameBackPressed;
                uiManager.OnMultiGameTypeSelected -= HandleMultiGameTypeSelected;
                uiManager.OnLobbyDuckAngleTogglePressed -= HandleLobbyDuckAngleTogglePressed;
                uiManager.OnLobbyDuckEnvCyclePressed -= HandleLobbyDuckEnvCyclePressed;
                uiManager.OnSoloAngleBackPressed -= HandleSoloAngleBackPressed;
                uiManager.OnSoloMode360Selected -= HandleSoloMode360Selected;
                uiManager.OnSoloMode180Selected -= HandleSoloMode180Selected;
                uiManager.OnSoloEnvBackPressed -= HandleSoloEnvBackPressed;
                uiManager.OnSoloEnvironmentSelected -= HandleSoloEnvironmentSelected;
                uiManager.OnOpenSettingsPressed -= HandleOpenSettingsPressed;
                uiManager.OnCloseSettingsPressed -= HandleCloseSettingsPressed;
                uiManager.OnResetSettingsPressed -= HandleResetSettingsPressed;
                uiManager.OnMasterVolumeChanged -= HandleMasterVolumeChanged;
                uiManager.OnAmbientVolumeChanged -= HandleAmbientVolumeChanged;
                uiManager.OnGyroSensitivityChanged -= HandleGyroSensitivityChanged;
                uiManager.OnTouchSensitivityChanged -= HandleTouchSensitivityChanged;
                uiManager.OnHapticsTogglePressed -= HandleHapticsTogglePressed;
                uiManager.OnCardboardVRTogglePressed -= HandleCardboardVRTogglePressed;
                uiManager.OnCalibrateMagnetPressed -= HandleCalibrateMagnetPressed;
                uiManager.OnOpenLanguageMenuPressed -= HandleOpenLanguageMenuPressed;
                uiManager.OnLanguageOptionTapped -= HandleLanguageOptionTapped;
                uiManager.OnConfirmLanguagePressed -= HandleConfirmLanguagePressed;
                uiManager.OnRangeDistanceSelected -= HandleRangeDistanceSelected;
                uiManager.OnRangeResetPressed -= HandleRangeResetPressed;
                uiManager.OnFireHoldChanged -= HandleFireHoldChanged;
                uiManager.OnFireModeTogglePressed -= HandleFireModeTogglePressed;
            }

            if (cardboardMagnetInput != null)
            {
                cardboardMagnetInput.OnTriggerPressed -= HandleVRTriggerPressed;
                cardboardMagnetInput.OnTriggerHeldChanged -= HandleFireHoldChanged;
                cardboardMagnetInput.OnReloadTriggered -= HandleReloadPressed;
            }

            if (duckHuntEnvironmentController != null)
            {
                duckHuntEnvironmentController.OnVRLookDownReloadGesture -= HandleReloadPressed;
            }
        }
    }
}
