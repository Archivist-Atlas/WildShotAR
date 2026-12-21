using System.Collections.Generic;
using ARLaserTag.UI;
using ARLaserTag.Vision;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ARLaserTag.Editor
{
    /// <summary>
    /// Builds the complete harmonized AAA UI for AR Laser Tag & Duck Hunt AR:
    /// - Imports all 9-slice chamfered UI frames, icons, and painted menu illustrations as Sprites.
    /// - Builds the animated 'CHOISIR UN MODE' Main Menu (Solo Duck Hunt vs Multiplayer AR).
    /// - Harmonizes Safety Screen, Multiplayer Lobby, In-Game HUD, Pause, Eliminated, and Match End screens.
    /// </summary>
    public static class Phase1UiThemeBuilder
    {
        private const string UiArtFolder = "Assets/_Project/Art/UI";
        private const string EnvArtFolder = "Assets/_Project/Art/Environments";

        private struct UiSprites
        {
            public Sprite BgSolo;
            public Sprite BgMulti;
            public Sprite CardSoloDuck;
            public Sprite CardSolo360;
            public Sprite CardMultiArena;
            public Sprite CardBallTrap;
            public Sprite CardShootingRange;
            public Sprite CardMultiDuckHunt;
            public Sprite EnvLake;
            public Sprite EnvFields;
            public Sprite EnvForest;
            public Sprite ChamferedPanel;
            public Sprite ChamferedButton;
            public Sprite ChamferedMask;
            public Sprite FrameCyan;
            public Sprite FrameGold;
            public Sprite FrameNeutral;
            public Sprite HeaderGlowLine;
            public Sprite CardBottomGradient;
            public Sprite TrophyIcon;
            public Sprite MultiGlobeIcon;
            public Sprite ServerIcon;
            public Sprite FireCircleBtn;
        }

        public static void BuildHarmonizedMobileUI(UIManager uiManager, PlayerDetectionManager detectionManager, TMP_FontAsset font, VideoClip splashVideoClip = null)
        {
            UiSprites s = LoadAndConfigureSprites();

            // EventSystem (InputSystemUIInputModule)
            GameObject eventSystemGo = new GameObject("EventSystem");
            eventSystemGo.AddComponent<EventSystem>();
            eventSystemGo.AddComponent<InputSystemUIInputModule>();

            // Root Canvas
            GameObject canvasGo = new GameObject("HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // 0. PERSISTENT OPAQUE BACKDROP (identical to Safety/Language backdrop so fading out HackOeil.mp4 NEVER reveals 1-2 frames of 3D camera or pistol!)
            Image persistentBackdropImg = CreateFullBgImage("PersistentMenuBackdrop", canvasGo.transform,
                s.BgMulti, new Color(0.28f, 0.34f, 0.44f, 1f));
            GameObject persistentMenuBackdrop = persistentBackdropImg.gameObject;

            // Full-screen root (for edge-to-edge painted menu backgrounds) + SafeArea child for interactive UI
            GameObject safeAreaGo = CreateUIObject("SafeAreaContainer", canvasGo.transform);
            StretchFull(safeAreaGo.GetComponent<RectTransform>());
            safeAreaGo.AddComponent<SafeAreaFitter>();

            // Fullscreen non-SafeArea reticle layer so Crosshair (0.5, 0.5) matches Camera.ViewportPointToRay(0.5, 0.5)
            // EXACTLY even on notched / punch-hole Android phones!
            GameObject centerReticleLayer = CreateUIObject("CenterReticleLayer", canvasGo.transform);
            StretchFull(centerReticleLayer.GetComponent<RectTransform>());
            centerReticleLayer.SetActive(false);

            // =====================================================================
            // 1. IN-GAME HUD_Root (Harmonized Chamfered Navy/Cyan Tactical Style)
            // =====================================================================
            GameObject hudRoot = CreateUIObject("HUD_Root", safeAreaGo.transform);
            StretchFull(hudRoot.GetComponent<RectTransform>());
            hudRoot.SetActive(false);

            // Full-screen Computer Vision Detection Overlay (behind controls)
            GameObject detectionOverlayGo = CreateUIObject("DetectionOverlayHUD", hudRoot.transform);
            StretchFull(detectionOverlayGo.GetComponent<RectTransform>());
            DetectionOverlayHUD detectionOverlay = detectionOverlayGo.AddComponent<DetectionOverlayHUD>();
            WireFields(detectionOverlay, new Dictionary<string, Object>
            {
                { "detectionManager", detectionManager },
                { "overlayContainer", detectionOverlayGo.GetComponent<RectTransform>() },
                { "labelFont", font }
            });

            // Red Damage Flash Overlay
            GameObject damageFlashGo = CreateRawPanel("DamageFlashOverlay", hudRoot.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.90f, 0.06f, 0.06f, 0f));
            StretchFull(damageFlashGo.GetComponent<RectTransform>());
            Image damageFlashImg = damageFlashGo.GetComponent<Image>();
            damageFlashImg.raycastTarget = false;
            damageFlashGo.SetActive(false);

            // Target Lock Status text above crosshair
            TMP_Text targetStatusText = CreateTMP("TargetStatusText", hudRoot.transform, "", 24,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            targetStatusText.rectTransform.anchorMin = new Vector2(0.24f, 0.56f);
            targetStatusText.rectTransform.anchorMax = new Vector2(0.76f, 0.64f);
            ZeroOffsets(targetStatusText.rectTransform);
            targetStatusText.raycastTarget = false;
            targetStatusText.gameObject.SetActive(false);

            // Center Crosshair (parented to fullscreen non-SafeArea CenterReticleLayer for pixel-exact screen center!)
            GameObject crosshairGo = CreateUIObject("Crosshair", centerReticleLayer.transform);
            RectTransform crosshairRect = crosshairGo.GetComponent<RectTransform>();
            crosshairRect.anchorMin = new Vector2(0.5f, 0.5f);
            crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
            crosshairRect.sizeDelta = new Vector2(64f, 64f);
            CreateCrosshairPiece("Dot", crosshairGo.transform, Vector2.zero, new Vector2(8f, 8f), new Color(0.15f, 0.94f, 1f, 0.96f));
            CreateCrosshairPiece("Top", crosshairGo.transform, new Vector2(0f, 18f), new Vector2(4f, 14f), Color.white);
            CreateCrosshairPiece("Bottom", crosshairGo.transform, new Vector2(0f, -18f), new Vector2(4f, 14f), Color.white);
            CreateCrosshairPiece("Left", crosshairGo.transform, new Vector2(-18f, 0f), new Vector2(14f, 4f), Color.white);
            CreateCrosshairPiece("Right", crosshairGo.transform, new Vector2(18f, 0f), new Vector2(14f, 4f), Color.white);

            // Hitmarker X around crosshair (also pixel-exact on CenterReticleLayer!)
            GameObject hitmarkerGroup = CreateUIObject("HitmarkerGroup", centerReticleLayer.transform);
            RectTransform hmRect = hitmarkerGroup.GetComponent<RectTransform>();
            hmRect.anchorMin = new Vector2(0.5f, 0.5f);
            hmRect.anchorMax = new Vector2(0.5f, 0.5f);
            hmRect.sizeDelta = new Vector2(76f, 76f);
            CreateRotatedPiece("HM_TL", hitmarkerGroup.transform, new Vector2(-16f, 16f), new Vector2(20f, 5f), -45f, Color.white);
            CreateRotatedPiece("HM_TR", hitmarkerGroup.transform, new Vector2(16f, 16f), new Vector2(20f, 5f), 45f, Color.white);
            CreateRotatedPiece("HM_BL", hitmarkerGroup.transform, new Vector2(-16f, -16f), new Vector2(20f, 5f), 45f, Color.white);
            CreateRotatedPiece("HM_BR", hitmarkerGroup.transform, new Vector2(16f, -16f), new Vector2(20f, 5f), -45f, Color.white);
            hitmarkerGroup.SetActive(false);

            // Reload progress bar under crosshair
            GameObject reloadBarContainer = CreateChamferedPanel("ReloadProgressContainer", hudRoot.transform,
                s.ChamferedPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -68f), new Vector2(280f, 42f), Color.white);
            Slider reloadProgressSlider = CreateReloadProgressSlider(reloadBarContainer.transform, font);
            reloadBarContainer.SetActive(false);

            // =====================================================================
            // TOP-LEFT HUD (Minimalist Frameless): Compact AR Color Badge + Borderless Health Bar
            // =====================================================================
            // Compact "AR" status pill (turns Orange when scanning, Green when AR tracking active — NO verbose text!)
            GameObject arBadgeGo = CreateChamferedPanel("ARStatusBadge", hudRoot.transform, s.ChamferedButton,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(28f, -24f), new Vector2(80f, 48f), new Color(1.0f, 0.66f, 0.12f, 0.96f));
            Image trackingDotImg = arBadgeGo.GetComponent<Image>();
            TMP_Text arBadgeLabel = CreateTMP("ARBadgeLabel", arBadgeGo.transform, "AR", 24,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            StretchFull(arBadgeLabel.rectTransform);
            arBadgeLabel.raycastTarget = false;

            // Frameless sleek Health Bar right beside the AR badge (NO outer panel box!)
            Slider healthSlider = CreateFramelessHealthSlider(hudRoot.transform, new Vector2(120f, -24f), new Vector2(360f, 48f),
                font, out TMP_Text healthLabelText, out Image healthFillImage);

            // Solo Duck Hunt Score readout (frameless, top-left when Health Bar is hidden)
            TMP_Text duckScoreText = CreateTMP("DuckScoreText", hudRoot.transform, "SCORE : 0\nRECORD : 0  •  CANARDS : 0", 24,
                TextAlignmentOptions.Left, new Color(1.0f, 0.90f, 0.35f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            duckScoreText.rectTransform.anchorMin = new Vector2(0f, 1f);
            duckScoreText.rectTransform.anchorMax = new Vector2(0f, 1f);
            duckScoreText.rectTransform.pivot = new Vector2(0f, 1f);
            duckScoreText.rectTransform.anchoredPosition = new Vector2(120f, -20f);
            duckScoreText.rectTransform.sizeDelta = new Vector2(560f, 76f);
            duckScoreText.raycastTarget = false;
            duckScoreText.gameObject.SetActive(false);

            // Solo Duck Hunt Countdown Timer (frameless top-center; hidden in Multiplayer!)
            TMP_Text aliveText = CreateTMP("DuckTimerText", hudRoot.transform, "", 42,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            aliveText.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            aliveText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            aliveText.rectTransform.pivot = new Vector2(0.5f, 1f);
            aliveText.rectTransform.anchoredPosition = new Vector2(0f, -20f);
            aliveText.rectTransform.sizeDelta = new Vector2(380f, 58f);
            aliveText.raycastTarget = false;
            aliveText.gameObject.SetActive(false);

            // =====================================================================
            // TOP-RIGHT HUD (Minimalist): ONLY ONE sleek Menu button (NO bulky info panel!)
            // =====================================================================
            Button pauseButton = CreateHamburgerMenuButton("PauseButton", hudRoot.transform, s.ChamferedPanel,
                new Vector2(-28f, -24f), new Vector2(92f, 92f));

            // Top-Center Banners (Toast & Duck Directional Radar)
            // Shooting Range Live Controls Bar (shown ONLY in Stand de Tir! Weapons sit on the physical counter!)
            GameObject shootingRangeHudBar = CreateChamferedPanel("ShootingRangeHudBar", hudRoot.transform, s.ChamferedPanel,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -96f), new Vector2(890f, 78f), new Color(0.06f, 0.10f, 0.18f, 0.88f));
            Button rangeBtnClose = CreateChamferedButton("RangeBtn_Close", shootingRangeHudBar.transform, s.ChamferedButton,
                "PRÈS", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(18f, 0f), new Vector2(146f, 58f), new Color(0.16f, 0.24f, 0.36f, 0.94f), 24, font);
            AttachLoc(rangeBtnClose.GetComponentInChildren<TMP_Text>(), "range_close");
            Button rangeBtn5m = CreateChamferedButton("RangeBtn_5M", shootingRangeHudBar.transform, s.ChamferedButton,
                "5M", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(174f, 0f), new Vector2(112f, 58f), new Color(0.16f, 0.24f, 0.36f, 0.94f), 26, font);
            Button rangeBtn10m = CreateChamferedButton("RangeBtn_10M", shootingRangeHudBar.transform, s.ChamferedButton,
                "10M", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(296f, 0f), new Vector2(112f, 58f), new Color(1.0f, 0.72f, 0.14f, 0.98f), 26, font);
            Button rangeBtn25m = CreateChamferedButton("RangeBtn_25M", shootingRangeHudBar.transform, s.ChamferedButton,
                "25M", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(418f, 0f), new Vector2(112f, 58f), new Color(0.16f, 0.24f, 0.36f, 0.94f), 26, font);
            Button rangeBtn50m = CreateChamferedButton("RangeBtn_50M", shootingRangeHudBar.transform, s.ChamferedButton,
                "50M", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(540f, 0f), new Vector2(112f, 58f), new Color(0.16f, 0.24f, 0.36f, 0.94f), 26, font);
            Button rangeBtnReset = CreateChamferedButton("RangeBtn_Reset", shootingRangeHudBar.transform, s.ChamferedButton,
                "RESET", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-18f, 0f), new Vector2(158f, 58f), new Color(0.76f, 0.22f, 0.20f, 0.95f), 24, font);
            shootingRangeHudBar.SetActive(false);

            TMP_Text calibrationToastText = CreateTMP("CalibrationToastText", hudRoot.transform, "", 24,
                TextAlignmentOptions.Center, new Color(1.0f, 0.92f, 0.42f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            calibrationToastText.rectTransform.anchorMin = new Vector2(0.20f, 0.72f);
            calibrationToastText.rectTransform.anchorMax = new Vector2(0.80f, 0.83f);
            ZeroOffsets(calibrationToastText.rectTransform);
            calibrationToastText.raycastTarget = false;
            calibrationToastText.gameObject.SetActive(false);

            TMP_Text duckRadarHintText = CreateTMP("DuckRadarHintText", hudRoot.transform, "", 30,
                TextAlignmentOptions.Center, new Color(1.0f, 0.78f, 0.16f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            duckRadarHintText.rectTransform.anchorMin = new Vector2(0.22f, 0.83f);
            duckRadarHintText.rectTransform.anchorMax = new Vector2(0.78f, 0.94f);
            ZeroOffsets(duckRadarHintText.rectTransform);
            duckRadarHintText.raycastTarget = false;
            duckRadarHintText.gameObject.SetActive(false);

            // Bottom-Right Touch Controls: Glowing Circular Tactical FIRE (with hold-to-fire) + RELOAD + AUTO/SEMI + Ammo Widget
            Button fireButton = CreateCircleFireButton("FireButton", hudRoot.transform, s.FireCircleBtn,
                new Vector2(-36f, 34f), new Vector2(224f, 224f), font);
            HoldPointerButton fireHoldButton = fireButton.gameObject.AddComponent<HoldPointerButton>();
            AttachLoc(fireButton.GetComponentInChildren<TMP_Text>(), "btn_fire");

            Button reloadButton = CreateChamferedButton("ReloadButton", hudRoot.transform, s.ChamferedButton,
                "RELOAD", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-286f, 44f), new Vector2(188f, 94f),
                new Color(0.10f, 0.62f, 0.92f, 0.94f), 26, font);
            AttachLoc(reloadButton.GetComponentInChildren<TMP_Text>(), "btn_reload");

            Button fireModeButton = CreateChamferedButton("FireModeButton", hudRoot.transform, s.ChamferedButton,
                "AUTO", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-494f, 44f), new Vector2(146f, 64f),
                new Color(0.95f, 0.60f, 0.12f, 0.95f), 24, font);
            TMP_Text fireModeButtonText = fireModeButton.GetComponentInChildren<TMP_Text>();
            fireModeButton.gameObject.SetActive(false);

            GameObject ammoPanel = CreateChamferedPanel("AmmoPanel", hudRoot.transform, s.ChamferedPanel,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-286f, 154f), new Vector2(276f, 114f), Color.white);

            TMP_Text weaponNameText = CreateTMP("WeaponNameText", ammoPanel.transform, "PISTOLET 9MM AR", 18,
                TextAlignmentOptions.Center, new Color(0.32f, 0.92f, 1f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            weaponNameText.rectTransform.anchorMin = new Vector2(0.06f, 0.58f);
            weaponNameText.rectTransform.anchorMax = new Vector2(0.94f, 0.90f);
            ZeroOffsets(weaponNameText.rectTransform);

            TMP_Text ammoText = CreateTMP("AmmoText", ammoPanel.transform, "12 / 12", 34,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            ammoText.rectTransform.anchorMin = new Vector2(0.06f, 0.08f);
            ammoText.rectTransform.anchorMax = new Vector2(0.94f, 0.60f);
            ZeroOffsets(ammoText.rectTransform);

            // =====================================================================
            // 2. MAIN MENU — 'CHOISIR UN MODE' (Exact AAA Art Direction!)
            // =====================================================================
            GameObject mainMenuPanel = CreateUIObject("MainMenuPanel", canvasGo.transform);
            StretchFull(mainMenuPanel.GetComponent<RectTransform>());
            ModeSelectMenuController modeMenuCtrl = mainMenuPanel.AddComponent<ModeSelectMenuController>();

            // Edge-to-edge painted full-screen backgrounds (crossfading Solo <-> Multi)
            Image bgSoloImg = CreateFullBgImage("BG_Menu_Solo", mainMenuPanel.transform, s.BgSolo, Color.white);
            Image bgMultiImg = CreateFullBgImage("BG_Menu_Multi", mainMenuPanel.transform, s.BgMulti, new Color(1f, 1f, 1f, 0f));

            // Subtle dark gradient scrim at top & bottom so header & trophy bar pop cleanly
            GameObject menuScrim = CreateRawPanel("MenuScrim", mainMenuPanel.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.06f, 0.14f, 0.24f));
            StretchFull(menuScrim.GetComponent<RectTransform>());
            menuScrim.GetComponent<Image>().raycastTarget = false;

            // Safe-area content inside MainMenuPanel
            GameObject menuSafe = CreateUIObject("MenuSafeContent", mainMenuPanel.transform);
            StretchFull(menuSafe.GetComponent<RectTransform>());
            menuSafe.AddComponent<SafeAreaFitter>();

            // Top-left chamfered Back button '<', Top-right Language picker button ('FR') & Settings button ('OPT')
            Button menuBackBtn = CreateChamferedButton("MenuBackButton", menuSafe.transform, s.ChamferedPanel,
                "<", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -28f), new Vector2(92f, 92f), Color.white, 42, font);

            Button openLanguageMainBtn = CreateChamferedButton("OpenLanguageMainButton", menuSafe.transform, s.ChamferedButton,
                "FR", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-174f, -28f), new Vector2(114f, 92f), new Color(0.10f, 0.66f, 0.94f, 0.96f), 30, font);
            TMP_Text openLanguageMainLabel = openLanguageMainBtn.GetComponentInChildren<TMP_Text>();

            Button openSettingsMainBtn = CreateChamferedButton("OpenSettingsMainButton", menuSafe.transform, s.ChamferedPanel,
                "OPT", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -28f), new Vector2(124f, 92f), Color.white, 28, font);

            // Top-center italic header with glowing cyan streaks
            TMP_Text mainHeaderTxt = CreateStyledHeaderBar("MenuHeader", menuSafe.transform, "CHOISIR UN MODE", s.HeaderGlowLine, font, -30f);
            AttachLoc(mainHeaderTxt, "main_header");

            // Mode Cards Container (centered cleanly in landscape)
            GameObject cardsRow = CreateUIObject("ModeCardsRow", menuSafe.transform);
            RectTransform cardsRowRt = cardsRow.GetComponent<RectTransform>();
            cardsRowRt.anchorMin = new Vector2(0.5f, 0.52f);
            cardsRowRt.anchorMax = new Vector2(0.5f, 0.52f);
            cardsRowRt.sizeDelta = new Vector2(1140f, 610f);

            // LEFT CARD: SOLO (Duck Hunt 3D)
            BuildModeCard(
                "SoloModeCard", cardsRow.transform, new Vector2(-285f, 0f), new Vector2(510f, 590f),
                s.CardSoloDuck, null, s.ChamferedMask, s.CardBottomGradient,
                s.FrameCyan, s.FrameNeutral,
                "SOLO", "Tirez sur les canards\net faites le meilleur score !",
                font,
                out Button soloCardBtn, out RectTransform soloCardRt, out Image soloArtImg,
                out Image soloGlowImg, out Image soloNeutralImg);
            AttachCardLoc(soloCardBtn.transform, "mode_solo", "mode_solo_sub");

            // RIGHT CARD: MULTIJOUEUR (AR Laser Tag)
            BuildModeCard(
                "MultiModeCard", cardsRow.transform, new Vector2(285f, 0f), new Vector2(510f, 590f),
                s.CardMultiArena, s.MultiGlobeIcon, s.ChamferedMask, s.CardBottomGradient,
                s.FrameGold, s.FrameNeutral,
                "MULTIJOUEUR", "Affrontez d'autres joueurs\nen temps réel !",
                font,
                out Button multiCardBtn, out RectTransform multiCardRt, out Image multiArtImg,
                out Image multiGlowImg, out Image multiNeutralImg);
            AttachCardLoc(multiCardBtn.transform, "mode_multi", "mode_multi_sub");

            // Bottom Bar: Centered Dynamic Launch Button (no cluttered detail pill!)
            Button playSelectedBtn = CreateChamferedButton("PlaySelectedModeButton", menuSafe.transform, s.ChamferedButton,
                "JOUER EN SOLO", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(480f, 96f), new Color(0.10f, 0.72f, 0.96f, 1f), 32, font);
            Image playBtnImg = playSelectedBtn.GetComponent<Image>();
            TMP_Text playBtnTxt = playSelectedBtn.GetComponentInChildren<TMP_Text>();

            Button quitGameMainBtn = CreateChamferedButton("QuitGameMainButton", menuSafe.transform, s.ChamferedButton,
                "QUITTER", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-36f, 30f), new Vector2(240f, 86f), new Color(0.82f, 0.18f, 0.18f, 0.96f), 28, font);
            AttachLoc(quitGameMainBtn.GetComponentInChildren<TMP_Text>(), "btn_quit");

            Button versionUpdateBtn = CreateChamferedButton("VersionUpdateButton", menuSafe.transform, s.ChamferedButton,
                "v" + UnityEditor.PlayerSettings.bundleVersion, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(36f, 30f), new Vector2(250f, 72f), new Color(0.14f, 0.20f, 0.30f, 0.90f), 24, font);
            TMP_Text versionUpdateLabel = versionUpdateBtn.GetComponentInChildren<TMP_Text>();
            Image versionUpdateImage = versionUpdateBtn.GetComponent<Image>();

            WireFields(modeMenuCtrl, new Dictionary<string, Object>
            {
                { "bgSoloImage", bgSoloImg },
                { "bgMultiImage", bgMultiImg },
                { "soloCardButton", soloCardBtn },
                { "soloCardRect", soloCardRt },
                { "soloCardArtwork", soloArtImg },
                { "soloCardGlowFrame", soloGlowImg },
                { "soloCardNeutralFrame", soloNeutralImg },
                { "multiCardButton", multiCardBtn },
                { "multiCardRect", multiCardRt },
                { "multiCardArtwork", multiArtImg },
                { "multiCardGlowFrame", multiGlowImg },
                { "multiCardNeutralFrame", multiNeutralImg },
                { "backButton", menuBackBtn },
                { "playSelectedModeButton", playSelectedBtn },
                { "playButtonImage", playBtnImg },
                { "playButtonText", playBtnTxt }
            });
            mainMenuPanel.SetActive(false);

            // =====================================================================
            // 2A-SOLO. SOLO GAME SELECTOR (DUCK HUNT / BALL-TRAP / TOWER DEFENSE)
            // =====================================================================
            GameObject soloGameSelectPanel = CreateUIObject("SoloGameSelectPanel", canvasGo.transform);
            StretchFull(soloGameSelectPanel.GetComponent<RectTransform>());
            CreateFullBgImage("SoloGameSelectBg", soloGameSelectPanel.transform, s.BgSolo, new Color(0.68f, 0.72f, 0.78f, 1f));

            GameObject sgScrim = CreateRawPanel("SoloGameScrim", soloGameSelectPanel.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.06f, 0.14f, 0.34f));
            StretchFull(sgScrim.GetComponent<RectTransform>());
            sgScrim.GetComponent<Image>().raycastTarget = false;

            GameObject sgSafe = CreateUIObject("SoloGameSafe", soloGameSelectPanel.transform);
            StretchFull(sgSafe.GetComponent<RectTransform>());
            sgSafe.AddComponent<SafeAreaFitter>();

            Button soloGameBackBtn = CreateChamferedButton("SoloGameBackButton", sgSafe.transform, s.ChamferedPanel,
                "<", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -28f), new Vector2(92f, 92f), Color.white, 42, font);

            TMP_Text sgHeaderTxt = CreateStyledHeaderBar("SoloGameHeader", sgSafe.transform, "MODE SOLO", s.HeaderGlowLine, font, -30f, 46f);
            AttachLoc(sgHeaderTxt, "solo_header");

            GameObject sgRow = CreateUIObject("SoloGamesRow", sgSafe.transform);
            RectTransform sgRowRt = sgRow.GetComponent<RectTransform>();
            sgRowRt.anchorMin = new Vector2(0.5f, 0.47f);
            sgRowRt.anchorMax = new Vector2(0.5f, 0.47f);
            sgRowRt.sizeDelta = new Vector2(1580f, 600f);

            BuildCompactEnvCard("GameCard_DuckHunt", sgRow.transform, new Vector2(-520f, 0f), new Vector2(480f, 580f),
                s.CardSoloDuck, s.ChamferedMask, s.CardBottomGradient, s.FrameCyan,
                "DUCK HUNT", "Chassez les canards\nen mode 180° ou 360° !", font, out Button soloGameDuckBtn);
            AttachCardLoc(soloGameDuckBtn.transform, "solo_duck", "solo_duck_sub");
            TMP_Text recordBadgeDuckGameTxt = AttachCardRecordBadge(soloGameDuckBtn.transform, s.ChamferedPanel, font);

            BuildCompactEnvCard("GameCard_BallTrap", sgRow.transform, new Vector2(0f, 0f), new Vector2(480f, 580f),
                s.CardBallTrap != null ? s.CardBallTrap : s.EnvFields, s.ChamferedMask, s.CardBottomGradient, s.FrameGold,
                "BALL-TRAP  180°", "Mode 180° • Éclatez\nles plateaux au fusil !", font, out Button soloGameBallTrapBtn);
            AttachCardLoc(soloGameBallTrapBtn.transform, "solo_balltrap", "solo_balltrap_sub");
            TMP_Text recordBadgeBallTrapGameTxt = AttachCardRecordBadge(soloGameBallTrapBtn.transform, s.ChamferedPanel, font);

            BuildCompactEnvCard("GameCard_ShootingRange", sgRow.transform, new Vector2(520f, 0f), new Vector2(480f, 580f),
                s.CardShootingRange != null ? s.CardShootingRange : s.EnvLake, s.ChamferedMask, s.CardBottomGradient, s.FrameCyan,
                "STAND DE TIR", "Testez chaque arme\nà 5m, 10m, 25m et 50m", font, out Button soloGameRangeBtn);
            AttachCardLoc(soloGameRangeBtn.transform, "solo_range", "solo_range_sub");

            soloGameSelectPanel.SetActive(false);

            // =====================================================================
            // 2A-MULTI. MULTIPLAYER GAME SELECTOR (LASER TAG AR vs DUCK HUNT 3D)
            // =====================================================================
            GameObject multiGameSelectPanel = CreateUIObject("MultiGameSelectPanel", canvasGo.transform);
            StretchFull(multiGameSelectPanel.GetComponent<RectTransform>());
            CreateFullBgImage("MultiGameSelectBg", multiGameSelectPanel.transform, s.BgMulti, new Color(0.70f, 0.74f, 0.80f, 1f));

            GameObject mgScrim = CreateRawPanel("MultiGameScrim", multiGameSelectPanel.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.06f, 0.14f, 0.34f));
            StretchFull(mgScrim.GetComponent<RectTransform>());
            mgScrim.GetComponent<Image>().raycastTarget = false;

            GameObject mgSafe = CreateUIObject("MultiGameSafe", multiGameSelectPanel.transform);
            StretchFull(mgSafe.GetComponent<RectTransform>());
            mgSafe.AddComponent<SafeAreaFitter>();

            Button multiGameBackBtn = CreateChamferedButton("MultiGameBackButton", mgSafe.transform, s.ChamferedPanel,
                "<", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -28f), new Vector2(92f, 92f), Color.white, 42, font);

            TMP_Text mgHeaderTxt = CreateStyledHeaderBar("MultiGameHeader", mgSafe.transform, "MODE MULTIJOUEUR", s.HeaderGlowLine, font, -30f, 46f);
            AttachLoc(mgHeaderTxt, "multi_select_hdr");

            GameObject mgRow = CreateUIObject("MultiGamesRow", mgSafe.transform);
            RectTransform mgRowRt = mgRow.GetComponent<RectTransform>();
            mgRowRt.anchorMin = new Vector2(0.5f, 0.47f);
            mgRowRt.anchorMax = new Vector2(0.5f, 0.47f);
            mgRowRt.sizeDelta = new Vector2(1140f, 610f);

            BuildModeCard(
                "MultiCard_LaserTag", mgRow.transform, new Vector2(-285f, 0f), new Vector2(510f, 590f),
                s.CardMultiArena, s.MultiGlobeIcon, s.ChamferedMask, s.CardBottomGradient,
                s.FrameGold, s.FrameNeutral,
                "LASER TAG AR", "Combat réel en AR\navec la caméra !",
                font, out Button multiGameLaserTagBtn, out _, out _, out Image mltGlow, out Image mltNeut);
            AttachCardLoc(multiGameLaserTagBtn.transform, "multi_lasertag", "multi_lasertag_sub");
            mltGlow.gameObject.SetActive(true);
            mltNeut.gameObject.SetActive(false);

            BuildModeCard(
                "MultiCard_DuckHunt3D", mgRow.transform, new Vector2(285f, 0f), new Vector2(510f, 590f),
                s.CardMultiDuckHunt != null ? s.CardMultiDuckHunt : s.CardSoloDuck, null, s.ChamferedMask, s.CardBottomGradient,
                s.FrameCyan, s.FrameNeutral,
                "DUCK HUNT 3D", "Mêmes canards en live\navec chasseur 3D !",
                font, out Button multiGameDuckHuntBtn, out _, out _, out Image mdhGlow, out Image mdhNeut);
            AttachCardLoc(multiGameDuckHuntBtn.transform, "multi_duck", "multi_duck_sub");
            mdhGlow.gameObject.SetActive(true);
            mdhNeut.gameObject.SetActive(false);

            multiGameSelectPanel.SetActive(false);

            // =====================================================================
            // 2B. SOLO SUB-MENU 2 — LEVEL SELECT FIRST (ÉTANG / CHAMPS / FORÊT — NO AR!)
            // =====================================================================
            GameObject soloEnvPanel = CreateUIObject("SoloEnvMenuPanel", canvasGo.transform);
            StretchFull(soloEnvPanel.GetComponent<RectTransform>());
            CreateFullBgImage("SoloEnvBg", soloEnvPanel.transform, s.EnvForest != null ? s.EnvForest : s.BgSolo, new Color(0.58f, 0.64f, 0.72f, 1f));

            GameObject envScrim = CreateRawPanel("EnvScrim", soloEnvPanel.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.06f, 0.14f, 0.36f));
            StretchFull(envScrim.GetComponent<RectTransform>());
            envScrim.GetComponent<Image>().raycastTarget = false;

            GameObject envSafe = CreateUIObject("SoloEnvSafe", soloEnvPanel.transform);
            StretchFull(envSafe.GetComponent<RectTransform>());
            envSafe.AddComponent<SafeAreaFitter>();

            Button soloEnvBackBtn = CreateChamferedButton("SoloEnvBackButton", envSafe.transform, s.ChamferedPanel,
                "<", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -28f), new Vector2(92f, 92f), Color.white, 42, font);

            TMP_Text soloEnvHeaderTxt = CreateStyledHeaderBar("SoloEnvHeader", envSafe.transform, "MODE SOLO", s.HeaderGlowLine, font, -30f, 46f);
            AttachLoc(soloEnvHeaderTxt, "solo_header");

            GameObject envCardsRow = CreateUIObject("EnvCardsRow", envSafe.transform);
            RectTransform envCardsRt = envCardsRow.GetComponent<RectTransform>();
            envCardsRt.anchorMin = new Vector2(0.5f, 0.47f);
            envCardsRt.anchorMax = new Vector2(0.5f, 0.47f);
            envCardsRt.sizeDelta = new Vector2(1580f, 600f);

            BuildCompactEnvCard("EnvCard_Lake", envCardsRow.transform, new Vector2(-520f, 0f), new Vector2(480f, 580f),
                s.EnvLake, s.ChamferedMask, s.CardBottomGradient, s.FrameGold,
                "ÉTANG", "Étang réaliste, roseaux\net ponton au soleil", font, out Button soloEnvLakeBtn);
            AttachCardLoc(soloEnvLakeBtn.transform, "env_lake", "env_lake_sub");
            TMP_Text recordBadgeLakeTxt = AttachCardRecordBadge(soloEnvLakeBtn.transform, s.ChamferedPanel, font);

            BuildCompactEnvCard("EnvCard_Fields", envCardsRow.transform, new Vector2(0f, 0f), new Vector2(480f, 580f),
                s.EnvFields, s.ChamferedMask, s.CardBottomGradient, s.FrameGold,
                "CHAMPS", "Blé doré, ferme rouge\net chemin de campagne", font, out Button soloEnvFieldsBtn);
            AttachCardLoc(soloEnvFieldsBtn.transform, "env_fields", "env_fields_sub");
            TMP_Text recordBadgeFieldsTxt = AttachCardRecordBadge(soloEnvFieldsBtn.transform, s.ChamferedPanel, font);

            BuildCompactEnvCard("EnvCard_Forest", envCardsRow.transform, new Vector2(520f, 0f), new Vector2(480f, 580f),
                s.EnvForest, s.ChamferedMask, s.CardBottomGradient, s.FrameGold,
                "FORÊT", "Sapins alpins, fougères\net clairière ensoleillée", font, out Button soloEnvForestBtn);
            AttachCardLoc(soloEnvForestBtn.transform, "env_forest", "env_forest_sub");
            TMP_Text recordBadgeForestTxt = AttachCardRecordBadge(soloEnvForestBtn.transform, s.ChamferedPanel, font);

            soloEnvPanel.SetActive(false);

            // =====================================================================
            // 2C. SOLO SUB-MENU 3 — ANGLE SELECT SECOND (MODE 180° LEFT vs MODE 360° RIGHT)
            // =====================================================================
            GameObject soloAnglePanel = CreateUIObject("SoloAngleMenuPanel", canvasGo.transform);
            StretchFull(soloAnglePanel.GetComponent<RectTransform>());
            CreateFullBgImage("SoloAngleBg", soloAnglePanel.transform, s.BgSolo, Color.white);

            GameObject angleScrim = CreateRawPanel("AngleScrim", soloAnglePanel.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.03f, 0.06f, 0.14f, 0.30f));
            StretchFull(angleScrim.GetComponent<RectTransform>());
            angleScrim.GetComponent<Image>().raycastTarget = false;

            GameObject angleSafe = CreateUIObject("SoloAngleSafe", soloAnglePanel.transform);
            StretchFull(angleSafe.GetComponent<RectTransform>());
            angleSafe.AddComponent<SafeAreaFitter>();

            Button soloAngleBackBtn = CreateChamferedButton("SoloAngleBackButton", angleSafe.transform, s.ChamferedPanel,
                "<", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -28f), new Vector2(92f, 92f), Color.white, 42, font);

            TMP_Text soloAngleHeaderTxt = CreateStyledHeaderBar("SoloAngleHeader", angleSafe.transform, "MODE SOLO", s.HeaderGlowLine, font, -30f, 46f);
            AttachLoc(soloAngleHeaderTxt, "solo_header");

            GameObject angleCardsRow = CreateUIObject("AngleCardsRow", angleSafe.transform);
            RectTransform angleCardsRt = angleCardsRow.GetComponent<RectTransform>();
            angleCardsRt.anchorMin = new Vector2(0.5f, 0.47f);
            angleCardsRt.anchorMax = new Vector2(0.5f, 0.47f);
            angleCardsRt.sizeDelta = new Vector2(1140f, 610f);

            // LEFT CARD: MODE 180°
            BuildModeCard(
                "Mode180Card", angleCardsRow.transform, new Vector2(-285f, 0f), new Vector2(510f, 590f),
                s.EnvLake != null ? s.EnvLake : s.CardSoloDuck, null, s.ChamferedMask, s.CardBottomGradient,
                s.FrameGold, s.FrameNeutral,
                "MODE 180°", "Les canards restent devant vous !\nIdéal pour jouer assis",
                font,
                out Button soloMode180Btn, out _, out _, out Image m180Glow, out Image m180Neutral);
            AttachCardLoc(soloMode180Btn.transform, "mode_180", "mode_180_sub");
            m180Glow.gameObject.SetActive(true);
            m180Neutral.gameObject.SetActive(false);
            TMP_Text recordBadge180Txt = AttachCardRecordBadge(soloMode180Btn.transform, s.ChamferedPanel, font);

            // RIGHT CARD: MODE 360° (Full 360° inside the chosen 3D world — NO camera!)
            BuildModeCard(
                "Mode360Card", angleCardsRow.transform, new Vector2(285f, 0f), new Vector2(510f, 590f),
                s.CardSolo360 != null ? s.CardSolo360 : s.CardSoloDuck, null, s.ChamferedMask, s.CardBottomGradient,
                s.FrameCyan, s.FrameNeutral,
                "MODE 360°", "Les canards volent à 360°\ntout autour de vous en 3D !",
                font,
                out Button soloMode360Btn, out _, out _, out Image m360Glow, out Image m360Neutral);
            AttachCardLoc(soloMode360Btn.transform, "mode_360", "mode_360_sub");
            m360Glow.gameObject.SetActive(true);
            m360Neutral.gameObject.SetActive(false);
            TMP_Text recordBadge360Txt = AttachCardRecordBadge(soloMode360Btn.transform, s.ChamferedPanel, font);

            soloAnglePanel.SetActive(false);

            // =====================================================================
            // 2D. LANGUAGE SELECTION PANEL (First Launch & Top-Right Main Menu Button)
            // =====================================================================
            GameObject languageSelectPanel = CreateUIObject("LanguageSelectPanel", canvasGo.transform);
            StretchFull(languageSelectPanel.GetComponent<RectTransform>());
            CreateFullBgImage("LanguageBgArt", languageSelectPanel.transform, s.BgMulti, new Color(0.28f, 0.34f, 0.44f, 1f));

            GameObject langSafe = CreateUIObject("LanguageSafe", languageSelectPanel.transform);
            StretchFull(langSafe.GetComponent<RectTransform>());
            langSafe.AddComponent<SafeAreaFitter>();

            GameObject langCard = CreateChamferedPanel("LanguageCard", langSafe.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1460f, 790f), Color.white);
            AttachNeonGlowFrame(langCard.transform, s.FrameCyan);

            TMP_Text langHeaderTxt = CreateStyledHeaderBar("LanguageHeader", langCard.transform, "CHOISIR LA LANGUE", s.HeaderGlowLine, font, -30f, 44f);
            AttachLoc(langHeaderTxt, "lang_header");

            GameObject langGrid = CreateUIObject("LanguageGrid", langCard.transform);
            RectTransform langGridRt = langGrid.GetComponent<RectTransform>();
            langGridRt.anchorMin = new Vector2(0.5f, 0.52f);
            langGridRt.anchorMax = new Vector2(0.5f, 0.52f);
            langGridRt.sizeDelta = new Vector2(1300f, 380f);

            CreateLanguageOptionCard("LangCard_EN", langGrid.transform, new Vector2(-430f, 96f), new Vector2(390f, 152f),
                s.ChamferedButton, s.FrameGold, "ENGLISH", "EN", font, out Button langEnglishBtn, out Image langEnglishFrame);
            CreateLanguageOptionCard("LangCard_FR", langGrid.transform, new Vector2(0f, 96f), new Vector2(390f, 152f),
                s.ChamferedButton, s.FrameGold, "FRANÇAIS", "FR", font, out Button langFrenchBtn, out Image langFrenchFrame);
            CreateLanguageOptionCard("LangCard_DE", langGrid.transform, new Vector2(430f, 96f), new Vector2(390f, 152f),
                s.ChamferedButton, s.FrameGold, "DEUTSCH", "DE", font, out Button langGermanBtn, out Image langGermanFrame);
            CreateLanguageOptionCard("LangCard_IT", langGrid.transform, new Vector2(-430f, -92f), new Vector2(390f, 152f),
                s.ChamferedButton, s.FrameGold, "ITALIANO", "IT", font, out Button langItalianBtn, out Image langItalianFrame);
            CreateLanguageOptionCard("LangCard_ES", langGrid.transform, new Vector2(0f, -92f), new Vector2(390f, 152f),
                s.ChamferedButton, s.FrameGold, "ESPAÑOL", "ES", font, out Button langSpanishBtn, out Image langSpanishFrame);
            CreateLanguageOptionCard("LangCard_PT", langGrid.transform, new Vector2(430f, -92f), new Vector2(390f, 152f),
                s.ChamferedButton, s.FrameGold, "PORTUGUÊS", "PT", font, out Button langPortugueseBtn, out Image langPortugueseFrame);

            Button confirmLanguageBtn = CreateChamferedButton("ConfirmLanguageButton", langCard.transform, s.ChamferedButton,
                "CONTINUER", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(480f, 98f), new Color(0.10f, 0.74f, 0.96f, 1f), 34, font);
            AttachLoc(confirmLanguageBtn.GetComponentInChildren<TMP_Text>(), "lang_confirm");

            languageSelectPanel.SetActive(false);

            // =====================================================================
            // 3. SAFETY DISCLAIMER PANEL (Enlarged Legible Text + Strictly "J'ai compris"!)
            // =====================================================================
            GameObject safetyPanel = CreateUIObject("SafetyDisclaimerPanel", canvasGo.transform);
            StretchFull(safetyPanel.GetComponent<RectTransform>());
            CreateFullBgImage("SafetyBgArt", safetyPanel.transform, s.BgMulti, new Color(0.28f, 0.34f, 0.44f, 1f));

            GameObject safetySafe = CreateUIObject("SafetySafe", safetyPanel.transform);
            StretchFull(safetySafe.GetComponent<RectTransform>());
            safetySafe.AddComponent<SafeAreaFitter>();

            GameObject safetyCard = CreateChamferedPanel("SafetyCard", safetySafe.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1520f, 790f), Color.white);
            AttachNeonGlowFrame(safetyCard.transform, s.FrameCyan);

            TMP_Text safetyHeaderTxt = CreateStyledHeaderBar("SafetyHeader", safetyCard.transform, "SÉCURITÉ & ZONE DE JEU", s.HeaderGlowLine, font, -30f, 44f);
            AttachLoc(safetyHeaderTxt, "safety_header");

            TMP_Text safetyBody = CreateTMP("Body", safetyCard.transform,
                "• Jouez uniquement dans un espace privé, dégagé et autorisé.\n" +
                "• Ne jouez jamais près d'une route, d'escaliers ou d'obstacles.\n" +
                "• Restez attentif autour de vous et mettez en pause à tout moment.",
                38, TextAlignmentOptions.Left, new Color(0.95f, 0.98f, 1f, 1f), font, FontStyles.Bold);
            safetyBody.rectTransform.anchorMin = new Vector2(0.06f, 0.24f);
            safetyBody.rectTransform.anchorMax = new Vector2(0.94f, 0.78f);
            ZeroOffsets(safetyBody.rectTransform);
            safetyBody.lineSpacing = 14f;
            AttachLoc(safetyBody, "safety_body");

            Button acceptSafetyButton = CreateChamferedButton("AcceptSafetyButton", safetyCard.transform, s.ChamferedButton,
                "J'ai compris", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 42f), new Vector2(460f, 100f), new Color(0.10f, 0.74f, 0.96f, 1f), 36, font);
            AttachLoc(acceptSafetyButton.GetComponentInChildren<TMP_Text>(), "safety_accept");
            safetyPanel.SetActive(false);

            // =====================================================================
            // 4. MULTIPLAYER LOBBY PANEL (Enlarged Legible Typography + Gold Glow Frame)
            // =====================================================================
            GameObject lobbyPanel = CreateUIObject("LobbyPanel", canvasGo.transform);
            StretchFull(lobbyPanel.GetComponent<RectTransform>());
            CreateFullBgImage("LobbyBgArt", lobbyPanel.transform, s.BgMulti, new Color(0.36f, 0.40f, 0.48f, 1f));

            GameObject lobbySafe = CreateUIObject("LobbySafe", lobbyPanel.transform);
            StretchFull(lobbySafe.GetComponent<RectTransform>());
            lobbySafe.AddComponent<SafeAreaFitter>();

            Button lobbyBackButton = CreateChamferedButton("LobbyBackButton", lobbySafe.transform, s.ChamferedPanel,
                "<", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -28f), new Vector2(96f, 96f), Color.white, 46, font);

            TMP_Text lobbyHeaderTxt = CreateStyledHeaderBar("LobbyHeader", lobbySafe.transform, "MULTIJOUEUR AR", s.HeaderGlowLine, font, -26f, 48f);
            AttachLoc(lobbyHeaderTxt, "lobby_header");

            GameObject lobbyCard = CreateChamferedPanel("LobbyCard", lobbySafe.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1580f, 760f), Color.white);
            AttachNeonGlowFrame(lobbyCard.transform, s.FrameGold);

            // Left column: Player Name (persisted!) + Big Host CTA (Solo shortcut removed — '<' returns to Main Menu)
            TMP_Text nameLbl = CreateTMP("NameLabel", lobbyCard.transform, "VOTRE PSEUDO", 28,
                TextAlignmentOptions.Left, new Color(0.35f, 0.92f, 1f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            nameLbl.rectTransform.anchorMin = new Vector2(0.04f, 0.80f);
            nameLbl.rectTransform.anchorMax = new Vector2(0.46f, 0.90f);
            ZeroOffsets(nameLbl.rectTransform);
            AttachLoc(nameLbl, "lobby_name_lbl");

            TMP_InputField playerNameInput = CreateChamferedInputField("PlayerNameInput", lobbyCard.transform, s.ChamferedPanel,
                "Votre pseudo...", new Vector2(0.04f, 0.63f), new Vector2(0.46f, 0.79f), font, 34f);
            AttachLoc(playerNameInput.placeholder as TMP_Text, "lobby_name_ph");

            // Host Match Options strip (visible ONLY for Duck Hunt Multi 3D: toggle 180°/360° & cycle Lake/Fields/Forest!)
            GameObject lobbyMultiDuckOptionsRoot = CreateUIObject("LobbyMultiDuckOptions", lobbyCard.transform);
            RectTransform lmdoRt = lobbyMultiDuckOptionsRoot.GetComponent<RectTransform>();
            lmdoRt.anchorMin = new Vector2(0.04f, 0.45f);
            lmdoRt.anchorMax = new Vector2(0.46f, 0.59f);
            ZeroOffsets(lmdoRt);

            Button lobbyDuckAngleToggleBtn = CreateChamferedButtonStretched("LobbyDuckAngleToggleButton", lobbyMultiDuckOptionsRoot.transform,
                s.ChamferedButton, "MODE 180°", new Vector2(0f, 0f), new Vector2(0.48f, 1f),
                new Color(0.10f, 0.66f, 0.94f, 1f), 26, font);
            TMP_Text lobbyDuckAngleToggleLabel = lobbyDuckAngleToggleBtn.GetComponentInChildren<TMP_Text>();

            Button lobbyDuckEnvCycleBtn = CreateChamferedButtonStretched("LobbyDuckEnvCycleButton", lobbyMultiDuckOptionsRoot.transform,
                s.ChamferedButton, "ÉTANG", new Vector2(0.52f, 0f), new Vector2(1f, 1f),
                new Color(0.16f, 0.72f, 0.44f, 1f), 26, font);
            TMP_Text lobbyDuckEnvCycleLabel = lobbyDuckEnvCycleBtn.GetComponentInChildren<TMP_Text>();
            lobbyMultiDuckOptionsRoot.SetActive(false);

            Button hostGameButton = CreateChamferedButtonStretched("HostGameButton", lobbyCard.transform, s.ChamferedButton,
                "CRÉER UNE PARTIE\n(HÔTE)", new Vector2(0.04f, 0.24f), new Vector2(0.46f, 0.48f),
                new Color(0.98f, 0.56f, 0.08f, 1f), 34, font);
            AttachLoc(hostGameButton.GetComponentInChildren<TMP_Text>(), "lobby_host_btn");

            // Right column: Join by Code/IP + Wi-Fi LAN Sessions (All enlarged for effortless phone reading!)
            TMP_Text codeLbl = CreateTMP("CodeLabel", lobbyCard.transform, "CODE SESSION OU IP HÔTE", 28,
                TextAlignmentOptions.Left, new Color(1.0f, 0.80f, 0.24f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            codeLbl.rectTransform.anchorMin = new Vector2(0.52f, 0.80f);
            codeLbl.rectTransform.anchorMax = new Vector2(0.96f, 0.90f);
            ZeroOffsets(codeLbl.rectTransform);
            AttachLoc(codeLbl, "lobby_code_lbl");

            TMP_InputField sessionCodeInput = CreateChamferedInputField("SessionCodeInput", lobbyCard.transform, s.ChamferedPanel,
                "Code (ex: K7M2)...", new Vector2(0.52f, 0.63f), new Vector2(0.75f, 0.79f), font, 32f);
            AttachLoc(sessionCodeInput.placeholder as TMP_Text, "lobby_code_ph");

            Button joinGameButton = CreateChamferedButtonStretched("JoinGameButton", lobbyCard.transform, s.ChamferedButton,
                "REJOINDRE", new Vector2(0.77f, 0.63f), new Vector2(0.96f, 0.79f),
                new Color(0.14f, 0.76f, 0.44f, 1f), 29, font);
            AttachLoc(joinGameButton.GetComponentInChildren<TMP_Text>(), "lobby_join_btn");

            GameObject lanBox = CreateChamferedPanel("DiscoveredLanBox", lobbyCard.transform, s.ChamferedPanel,
                new Vector2(0.52f, 0.24f), new Vector2(0.96f, 0.58f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.85f, 0.92f, 1f, 0.92f));
            ZeroOffsets(lanBox.GetComponent<RectTransform>());

            TMP_Text discoveredHeader = CreateTMP("DiscoveredHeader", lanBox.transform, "PARTIES DÉTECTÉES SUR LE WI-FI", 25,
                TextAlignmentOptions.Left, new Color(0.35f, 0.92f, 1f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            discoveredHeader.rectTransform.anchorMin = new Vector2(0.05f, 0.78f);
            discoveredHeader.rectTransform.anchorMax = new Vector2(0.95f, 0.94f);
            ZeroOffsets(discoveredHeader.rectTransform);
            AttachLoc(discoveredHeader, "lobby_wifi_hdr");

            TMP_Text lobbyDiscoveredSessionsText = CreateTMP("DiscoveredSessionsText", lanBox.transform,
                "Recherche sur le réseau Wi-Fi...", 26, TextAlignmentOptions.TopLeft, Color.white, font, FontStyles.Bold);
            lobbyDiscoveredSessionsText.rectTransform.anchorMin = new Vector2(0.05f, 0.34f);
            lobbyDiscoveredSessionsText.rectTransform.anchorMax = new Vector2(0.95f, 0.76f);
            ZeroOffsets(lobbyDiscoveredSessionsText.rectTransform);
            AttachLoc(lobbyDiscoveredSessionsText, "lobby_searching");

            Button quickJoinLanButton = CreateChamferedButtonStretched("QuickJoinLanButton", lanBox.transform, s.ChamferedButton,
                "REJOINDRE RAPIDE", new Vector2(0.05f, 0.08f), new Vector2(0.95f, 0.32f),
                new Color(0.98f, 0.56f, 0.08f, 1f), 28, font);
            TMP_Text quickJoinLanButtonText = quickJoinLanButton.GetComponentInChildren<TMP_Text>();
            quickJoinLanButton.gameObject.SetActive(false);

            TMP_Text lobbyStatusText = CreateTMP("LobbyStatusText", lobbyCard.transform,
                "Connectez les smartphones au même Wi-Fi (ou partage de connexion).", 27,
                TextAlignmentOptions.Center, new Color(1.0f, 0.88f, 0.42f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            lobbyStatusText.rectTransform.anchorMin = new Vector2(0.04f, 0.05f);
            lobbyStatusText.rectTransform.anchorMax = new Vector2(0.96f, 0.20f);
            ZeroOffsets(lobbyStatusText.rectTransform);
            AttachLoc(lobbyStatusText, "lobby_status_default");

            lobbyPanel.SetActive(false);

            // =====================================================================
            // 5. IN-GAME MENU / PAUSE PANEL (Cohesive AAA Theme + Session Info + Calibrer AR!)
            // =====================================================================
            GameObject pausePanel = CreateRawPanel("PausePanel", safeAreaGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.05f, 0.12f, 0.86f));
            StretchFull(pausePanel.GetComponent<RectTransform>());

            GameObject pauseCard = CreateChamferedPanel("PauseCard", pausePanel.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1300f, 690f), Color.white);
            AttachNeonGlowFrame(pauseCard.transform, s.FrameCyan);

            TMP_Text pauseHeaderTxt = CreateStyledHeaderBar("PauseHeader", pauseCard.transform, "MENU", s.HeaderGlowLine, font, -24f, 48f);
            AttachLoc(pauseHeaderTxt, "menu_header");

            GameObject playersBox = CreateChamferedPanel("PausePlayersBox", pauseCard.transform, s.ChamferedPanel,
                new Vector2(0.04f, 0.08f), new Vector2(0.53f, 0.80f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.84f, 0.92f, 1f, 0.92f));
            ZeroOffsets(playersBox.GetComponent<RectTransform>());

            // Session / Mode badge at top of info card (shows Code Session in Multi or Decor/Wave in Solo)
            TMP_Text networkText = CreateTMP("NetworkStatusText", playersBox.transform, "SESSION EN COURS", 25,
                TextAlignmentOptions.Left, new Color(1.0f, 0.84f, 0.24f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            networkText.rectTransform.anchorMin = new Vector2(0.06f, 0.82f);
            networkText.rectTransform.anchorMax = new Vector2(0.94f, 0.95f);
            ZeroOffsets(networkText.rectTransform);

            // Solo mode summary text (hidden when structured 2-line Multiplayer rows are displayed!)
            TMP_Text pausePlayersListText = CreateTMP("PausePlayersListText", playersBox.transform,
                "• Joueur 1", 28, TextAlignmentOptions.TopLeft, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            pausePlayersListText.rectTransform.anchorMin = new Vector2(0.06f, 0.06f);
            pausePlayersListText.rectTransform.anchorMax = new Vector2(0.94f, 0.79f);
            ZeroOffsets(pausePlayersListText.rectTransform);
            pausePlayersListText.lineSpacing = 12f;

            // Structured 2-line player rows with Host Server rack icon (NO "[HÔTE]" text!)
            GameObject rowsContainer = CreateUIObject("PausePlayerRowsContainer", playersBox.transform);
            RectTransform rowsRt = rowsContainer.GetComponent<RectTransform>();
            rowsRt.anchorMin = new Vector2(0.05f, 0.06f);
            rowsRt.anchorMax = new Vector2(0.95f, 0.79f);
            ZeroOffsets(rowsRt);
            VerticalLayoutGroup rowsVlg = rowsContainer.AddComponent<VerticalLayoutGroup>();
            rowsVlg.spacing = 10f;
            rowsVlg.childAlignment = TextAnchor.UpperCenter;
            rowsVlg.childControlWidth = true;
            rowsVlg.childControlHeight = false;
            rowsVlg.childForceExpandWidth = true;
            rowsVlg.childForceExpandHeight = false;

            PausePlayerRowUI[] pausePlayerRows = new PausePlayerRowUI[6];
            for (int ri = 0; ri < pausePlayerRows.Length; ri++)
            {
                GameObject rowGo = CreateChamferedPanel($"PausePlayerRow_{ri}", rowsContainer.transform, s.ChamferedButton,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                    new Color(0.09f, 0.14f, 0.24f, 0.94f));
                LayoutElement rle = rowGo.AddComponent<LayoutElement>();
                rle.minHeight = 76f;
                rle.preferredHeight = 76f;

                GameObject srvIconGo = CreateUIObject("HostServerIcon", rowGo.transform);
                RectTransform srvRt = srvIconGo.GetComponent<RectTransform>();
                srvRt.anchorMin = new Vector2(0f, 0.72f);
                srvRt.anchorMax = new Vector2(0f, 0.72f);
                srvRt.pivot = new Vector2(0f, 0.5f);
                srvRt.anchoredPosition = new Vector2(12f, 0f);
                srvRt.sizeDelta = new Vector2(30f, 30f);
                Image srvImg = srvIconGo.AddComponent<Image>();
                srvImg.sprite = s.ServerIcon;
                srvImg.preserveAspect = true;
                srvImg.raycastTarget = false;

                TMP_Text pNameTxt = CreateTMP("PlayerNameText", rowGo.transform, "Joueur", 24,
                    TextAlignmentOptions.MidlineLeft, Color.white, font, FontStyles.Bold | FontStyles.Italic);
                pNameTxt.rectTransform.anchorMin = new Vector2(0f, 0.50f);
                pNameTxt.rectTransform.anchorMax = new Vector2(1f, 0.95f);
                pNameTxt.rectTransform.offsetMin = new Vector2(50f, 0f);
                pNameTxt.rectTransform.offsetMax = new Vector2(-14f, 0f);
                pNameTxt.raycastTarget = false;

                TMP_Text pStatsTxt = CreateTMP("PlayerStatsText", rowGo.transform, "EN VIE • 100 PV • 0 élim.", 20,
                    TextAlignmentOptions.MidlineLeft, new Color(0.86f, 0.92f, 1f, 0.96f), font, FontStyles.Bold);
                pStatsTxt.rectTransform.anchorMin = new Vector2(0f, 0.06f);
                pStatsTxt.rectTransform.anchorMax = new Vector2(1f, 0.50f);
                pStatsTxt.rectTransform.offsetMin = new Vector2(14f, 0f);
                pStatsTxt.rectTransform.offsetMax = new Vector2(-14f, 0f);
                pStatsTxt.raycastTarget = false;

                PausePlayerRowUI rowUi = rowGo.AddComponent<PausePlayerRowUI>();
                WireFields(rowUi, new Dictionary<string, Object>
                {
                    { "hostServerIcon", srvImg },
                    { "playerNameText", pNameTxt },
                    { "playerStatsText", pStatsTxt }
                });
                rowGo.SetActive(false);
                pausePlayerRows[ri] = rowUi;
            }
            rowsContainer.SetActive(false);

            // Right column: Compact 3-row layout (ZERO overflow in any mode or language!)
            GameObject pauseBtnCol = CreateUIObject("PauseButtonsColumn", pauseCard.transform);
            RectTransform pbColRt = pauseBtnCol.GetComponent<RectTransform>();
            pbColRt.anchorMin = new Vector2(0.56f, 0.08f);
            pbColRt.anchorMax = new Vector2(0.96f, 0.80f);
            ZeroOffsets(pbColRt);
            VerticalLayoutGroup vlg = pauseBtnCol.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 18f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            Button resumeButton = CreateLayoutChamferedButton("ResumeButton", pauseBtnCol.transform, s.ChamferedButton,
                "REPRENDRE", new Color(0.10f, 0.76f, 0.46f, 1f), 32, font);
            resumeButton.GetComponent<LayoutElement>().minHeight = 96f;
            resumeButton.GetComponent<LayoutElement>().preferredHeight = 104f;
            AttachLoc(resumeButton.GetComponentInChildren<TMP_Text>(), "btn_resume");

            // Row 2: 2-column AR action buttons (hidden cleanly in Solo 3D modes!)
            GameObject pauseArActionsRow = CreateUIObject("PauseArActionsRow", pauseBtnCol.transform);
            LayoutElement arRowLe = pauseArActionsRow.AddComponent<LayoutElement>();
            arRowLe.minHeight = 88f;
            arRowLe.preferredHeight = 92f;
            HorizontalLayoutGroup arHlg = pauseArActionsRow.AddComponent<HorizontalLayoutGroup>();
            arHlg.spacing = 14f;
            arHlg.childControlWidth = true;
            arHlg.childControlHeight = true;
            arHlg.childForceExpandWidth = true;
            arHlg.childForceExpandHeight = true;

            Button calibrateArButton = CreateChamferedButton("CalibrateArButton", pauseArActionsRow.transform, s.ChamferedButton,
                "CALIBRER AR", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.98f, 0.58f, 0.08f, 1f), 23, font);
            AttachLoc(calibrateArButton.GetComponentInChildren<TMP_Text>(), "btn_calibrate");

            Button resetARButton = CreateChamferedButton("ResetARButton", pauseArActionsRow.transform, s.ChamferedButton,
                "RESET AR", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.10f, 0.66f, 0.94f, 1f), 23, font);
            AttachLoc(resetARButton.GetComponentInChildren<TMP_Text>(), "btn_reset_ar_short");

            // Row 3: 2-column bottom actions (RÉGLAGES | MENU)
            GameObject pauseBottomRow = CreateUIObject("PauseBottomActionsRow", pauseBtnCol.transform);
            LayoutElement botRowLe = pauseBottomRow.AddComponent<LayoutElement>();
            botRowLe.minHeight = 88f;
            botRowLe.preferredHeight = 92f;
            HorizontalLayoutGroup botHlg = pauseBottomRow.AddComponent<HorizontalLayoutGroup>();
            botHlg.spacing = 14f;
            botHlg.childControlWidth = true;
            botHlg.childControlHeight = true;
            botHlg.childForceExpandWidth = true;
            botHlg.childForceExpandHeight = true;

            Button openSettingsPauseBtn = CreateChamferedButton("OpenSettingsPauseButton", pauseBottomRow.transform, s.ChamferedButton,
                "RÉGLAGES", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.24f, 0.34f, 0.52f, 1f), 24, font);
            AttachLoc(openSettingsPauseBtn.GetComponentInChildren<TMP_Text>(), "btn_settings");

            Button leaveMatchButton = CreateChamferedButton("LeaveMatchButton", pauseBottomRow.transform, s.ChamferedButton,
                "MENU", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.88f, 0.24f, 0.22f, 1f), 24, font);
            AttachLoc(leaveMatchButton.GetComponentInChildren<TMP_Text>(), "btn_menu_short");

            pausePanel.SetActive(false);

            // =====================================================================
            // 6. ELIMINATED BANNER & MATCH END / VICTORY PANEL (AAA Gold Theme + Large Typography!)
            // =====================================================================
            GameObject eliminatedPanel = CreateChamferedPanel("EliminatedBannerPanel", safeAreaGo.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(920f, 220f), new Color(1.0f, 0.30f, 0.26f, 0.95f));
            TMP_Text eliminatedDetailsText = CreateTMP("EliminatedDetailsText", eliminatedPanel.transform,
                "VOUS AVEZ ÉTÉ ÉLIMINÉ", 36, TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            StretchFull(eliminatedDetailsText.rectTransform);
            eliminatedPanel.SetActive(false);

            GameObject matchEndPanel = CreateRawPanel("MatchEndPanel", safeAreaGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.05f, 0.12f, 0.88f));
            StretchFull(matchEndPanel.GetComponent<RectTransform>());

            GameObject matchCard = CreateChamferedPanel("MatchEndCard", matchEndPanel.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1280f, 750f), Color.white);
            AttachNeonGlowFrame(matchCard.transform, s.FrameGold);

            if (s.TrophyIcon != null)
            {
                GameObject winTrophy = CreateUIObject("VictoryTrophy", matchCard.transform);
                RectTransform wtRt = winTrophy.GetComponent<RectTransform>();
                wtRt.anchorMin = new Vector2(0.5f, 1f);
                wtRt.anchorMax = new Vector2(0.5f, 1f);
                wtRt.pivot = new Vector2(0.5f, 1f);
                wtRt.anchoredPosition = new Vector2(0f, -20f);
                wtRt.sizeDelta = new Vector2(84f, 84f);
                Image wtImg = winTrophy.AddComponent<Image>();
                wtImg.sprite = s.TrophyIcon;
                wtImg.preserveAspect = true;
            }

            if (s.HeaderGlowLine != null)
            {
                CreateHeaderLine("MatchGlowL", matchCard.transform, s.HeaderGlowLine, new Vector2(0.06f, 0.81f), new Vector2(0.24f, 0.81f));
                CreateHeaderLine("MatchGlowR", matchCard.transform, s.HeaderGlowLine, new Vector2(0.76f, 0.81f), new Vector2(0.94f, 0.81f));
            }

            TMP_Text matchEndWinnerText = CreateTMP("MatchEndWinnerText", matchCard.transform, "PARTIE TERMINÉE", 46,
                TextAlignmentOptions.Center, new Color(1.0f, 0.84f, 0.24f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            matchEndWinnerText.rectTransform.anchorMin = new Vector2(0.06f, 0.72f);
            matchEndWinnerText.rectTransform.anchorMax = new Vector2(0.94f, 0.87f);
            ZeroOffsets(matchEndWinnerText.rectTransform);

            GameObject scoreBox = CreateChamferedPanel("ScoreboardBox", matchCard.transform, s.ChamferedPanel,
                new Vector2(0.06f, 0.24f), new Vector2(0.94f, 0.70f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.84f, 0.92f, 1f, 0.94f));
            ZeroOffsets(scoreBox.GetComponent<RectTransform>());

            TMP_Text matchEndScoreboardText = CreateTMP("MatchEndScoreboardText", scoreBox.transform, "", 34,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            matchEndScoreboardText.rectTransform.anchorMin = new Vector2(0.06f, 0.06f);
            matchEndScoreboardText.rectTransform.anchorMax = new Vector2(0.94f, 0.94f);
            ZeroOffsets(matchEndScoreboardText.rectTransform);
            matchEndScoreboardText.lineSpacing = 14f;

            Button restartRoundButton = CreateChamferedButtonStretched("RestartRoundButton", matchCard.transform, s.ChamferedButton,
                "REJOUER", new Vector2(0.07f, 0.06f), new Vector2(0.48f, 0.20f),
                new Color(0.10f, 0.74f, 0.96f, 1f), 34, font);
            TMP_Text restartRoundButtonText = restartRoundButton.GetComponentInChildren<TMP_Text>();

            Button matchEndLobbyButton = CreateChamferedButtonStretched("MatchEndLobbyButton", matchCard.transform, s.ChamferedButton,
                "MENU PRINCIPAL", new Vector2(0.52f, 0.06f), new Vector2(0.93f, 0.20f),
                new Color(0.20f, 0.28f, 0.44f, 1f), 30, font);
            AttachLoc(matchEndLobbyButton.GetComponentInChildren<TMP_Text>(), "btn_main_menu");

            matchEndPanel.SetActive(false);

            // =====================================================================
            // 7. ERROR OVERLAY
            // =====================================================================
            GameObject errorPanel = CreateRawPanel("ErrorOverlayPanel", safeAreaGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.12f, 0.04f, 0.06f, 0.95f));
            StretchFull(errorPanel.GetComponent<RectTransform>());
            TMP_Text errorText = CreateTMP("ErrorMessageText", errorPanel.transform, "Erreur AR", 30,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold);
            errorText.rectTransform.anchorMin = new Vector2(0.1f, 0.25f);
            errorText.rectTransform.anchorMax = new Vector2(0.9f, 0.75f);
            ZeroOffsets(errorText.rectTransform);
            errorPanel.SetActive(false);

            // =====================================================================
            // 7B. SETTINGS MODAL PANEL (Volume, Ambient, Gyro, Touch, Vibrations)
            // =====================================================================
            GameObject settingsPanel = CreateRawPanel("SettingsPanel", canvasGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.10f, 0.88f));
            StretchFull(settingsPanel.GetComponent<RectTransform>());

            GameObject settingsSafe = CreateUIObject("SettingsSafe", settingsPanel.transform);
            StretchFull(settingsSafe.GetComponent<RectTransform>());
            settingsSafe.AddComponent<SafeAreaFitter>();

            GameObject settingsCard = CreateChamferedPanel("SettingsCard", settingsSafe.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1320f, 780f), Color.white);
            AttachNeonGlowFrame(settingsCard.transform, s.FrameCyan);

            TMP_Text settingsHeaderTxt = CreateStyledHeaderBar("SettingsHeader", settingsCard.transform, "RÉGLAGES", s.HeaderGlowLine, font, -24f, 46f);
            AttachLoc(settingsHeaderTxt, "btn_settings");

            Slider masterVolSlider = CreateSettingsSliderRow("MasterVolRow", settingsCard.transform, "VOLUME GÉNÉRAL",
                0f, 1f, 0.92f, new Vector2(0.06f, 0.71f), new Vector2(0.94f, 0.82f), font, out TMP_Text masterVolValTxt, "set_master");

            Slider ambientVolSlider = CreateSettingsSliderRow("AmbientVolRow", settingsCard.transform, "AMBIANCE & MUSIQUE",
                0f, 1f, 0.72f, new Vector2(0.06f, 0.57f), new Vector2(0.94f, 0.68f), font, out TMP_Text ambientVolValTxt, "set_ambient");

            Slider gyroSensSlider = CreateSettingsSliderRow("GyroSensRow", settingsCard.transform, "SENSIBILITÉ GYROSCOPE",
                0.35f, 2.60f, 1.25f, new Vector2(0.06f, 0.43f), new Vector2(0.94f, 0.54f), font, out TMP_Text gyroSensValTxt, "set_gyro");

            Slider touchSensSlider = CreateSettingsSliderRow("TouchSensRow", settingsCard.transform, "SENSIBILITÉ TACTILE",
                0.05f, 0.30f, 0.14f, new Vector2(0.06f, 0.29f), new Vector2(0.94f, 0.40f), font, out TMP_Text touchSensValTxt, "set_touch");

            Button hapticsToggleBtn = CreateChamferedButtonStretched("HapticsToggleButton", settingsCard.transform, s.ChamferedButton,
                "VIBRATIONS : ACTIVÉES", new Vector2(0.24f, 0.17f), new Vector2(0.76f, 0.27f),
                new Color(0.10f, 0.74f, 0.44f, 1f), 28, font);
            TMP_Text hapticsToggleTxt = hapticsToggleBtn.GetComponentInChildren<TMP_Text>();
            Image hapticsToggleImg = hapticsToggleBtn.GetComponent<Image>();

            Button resetSettingsBtn = CreateChamferedButtonStretched("ResetSettingsButton", settingsCard.transform, s.ChamferedButton,
                "PAR DÉFAUT", new Vector2(0.08f, 0.04f), new Vector2(0.46f, 0.14f),
                new Color(0.24f, 0.32f, 0.48f, 1f), 28, font);
            AttachLoc(resetSettingsBtn.GetComponentInChildren<TMP_Text>(), "btn_defaults");

            Button closeSettingsBtn = CreateChamferedButtonStretched("CloseSettingsButton", settingsCard.transform, s.ChamferedButton,
                "FERMER", new Vector2(0.54f, 0.04f), new Vector2(0.92f, 0.14f),
                new Color(0.10f, 0.72f, 0.96f, 1f), 30, font);
            AttachLoc(closeSettingsBtn.GetComponentInChildren<TMP_Text>(), "btn_close");

            settingsPanel.SetActive(false);

            // =====================================================================
            // 7C. AUTO-UPDATE MODAL PANEL (GitHub Releases)
            // =====================================================================
            GameObject updateModalPanel = CreateRawPanel("UpdateModalPanel", canvasGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.02f, 0.04f, 0.10f, 0.88f));
            StretchFull(updateModalPanel.GetComponent<RectTransform>());

            GameObject updateSafe = CreateUIObject("UpdateSafe", updateModalPanel.transform);
            StretchFull(updateSafe.GetComponent<RectTransform>());
            updateSafe.AddComponent<SafeAreaFitter>();

            GameObject updateCard = CreateChamferedPanel("UpdateCard", updateSafe.transform, s.ChamferedPanel,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1260f, 720f), Color.white);
            AttachNeonGlowFrame(updateCard.transform, s.FrameGold);

            TMP_Text updateHeaderTxt = CreateStyledHeaderBar("UpdateHeader", updateCard.transform, "MISE À JOUR DISPONIBLE", s.HeaderGlowLine, font, -22f, 44f);
            AttachLoc(updateHeaderTxt, "upd_header");

            TMP_Text updateVersionTxt = CreateTMP("UpdateVersionText", updateCard.transform,
                "v1.0.8  →  v1.0.9", 30, TextAlignmentOptions.Center, new Color(1.0f, 0.86f, 0.28f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            updateVersionTxt.rectTransform.anchorMin = new Vector2(0.06f, 0.73f);
            updateVersionTxt.rectTransform.anchorMax = new Vector2(0.94f, 0.82f);
            ZeroOffsets(updateVersionTxt.rectTransform);
            updateVersionTxt.raycastTarget = false;

            GameObject updateNotesBox = CreateChamferedPanel("UpdateNotesBox", updateCard.transform, s.ChamferedPanel,
                new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.72f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.06f, 0.10f, 0.18f, 0.92f));
            ZeroOffsets(updateNotesBox.GetComponent<RectTransform>());

            TMP_Text updateNotesTxt = CreateTMP("UpdateNotesText", updateNotesBox.transform,
                "", 23, TextAlignmentOptions.TopLeft, new Color(0.92f, 0.96f, 1f, 0.96f), font, FontStyles.Normal);
            updateNotesTxt.rectTransform.anchorMin = new Vector2(0.04f, 0.08f);
            updateNotesTxt.rectTransform.anchorMax = new Vector2(0.96f, 0.92f);
            ZeroOffsets(updateNotesTxt.rectTransform);
            updateNotesTxt.enableWordWrapping = true;
            updateNotesTxt.lineSpacing = 8f;
            updateNotesTxt.raycastTarget = false;

            GameObject updateProgressContainer = CreateChamferedPanel("UpdateProgressContainer", updateCard.transform, s.ChamferedPanel,
                new Vector2(0.06f, 0.27f), new Vector2(0.94f, 0.34f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.10f, 0.15f, 0.24f, 0.96f));
            ZeroOffsets(updateProgressContainer.GetComponent<RectTransform>());
            Slider updateProgressSlider = CreateReloadProgressSlider(updateProgressContainer.transform, font);
            updateProgressContainer.SetActive(false);

            TMP_Text updateStatusTxt = CreateTMP("UpdateStatusText", updateCard.transform,
                "", 23, TextAlignmentOptions.Center, new Color(0.36f, 0.90f, 1.0f, 1f), font, FontStyles.Bold);
            updateStatusTxt.rectTransform.anchorMin = new Vector2(0.06f, 0.19f);
            updateStatusTxt.rectTransform.anchorMax = new Vector2(0.94f, 0.27f);
            ZeroOffsets(updateStatusTxt.rectTransform);
            updateStatusTxt.raycastTarget = false;

            Button updateDismissBtn = CreateChamferedButtonStretched("UpdateDismissButton", updateCard.transform, s.ChamferedButton,
                "PLUS TARD", new Vector2(0.06f, 0.05f), new Vector2(0.34f, 0.16f),
                new Color(0.24f, 0.32f, 0.48f, 1f), 26, font);
            TMP_Text updateDismissLabel = updateDismissBtn.GetComponentInChildren<TMP_Text>();

            Button updateBrowserBtn = CreateChamferedButtonStretched("UpdateBrowserButton", updateCard.transform, s.ChamferedButton,
                "NAVIGATEUR", new Vector2(0.37f, 0.05f), new Vector2(0.63f, 0.16f),
                new Color(0.16f, 0.46f, 0.74f, 1f), 24, font);
            AttachLoc(updateBrowserBtn.GetComponentInChildren<TMP_Text>(), "upd_btn_browser");

            Button updateInstallBtn = CreateChamferedButtonStretched("UpdateInstallButton", updateCard.transform, s.ChamferedButton,
                "METTRE À JOUR", new Vector2(0.66f, 0.05f), new Vector2(0.94f, 0.16f),
                new Color(0.10f, 0.76f, 0.46f, 1f), 26, font);
            TMP_Text updateInstallLabel = updateInstallBtn.GetComponentInChildren<TMP_Text>();

            updateModalPanel.SetActive(false);

            // =====================================================================
            // 8. FULL-SCREEN PUBLISHER SPLASH VIDEO PANEL (HackOeil.mp4)
            // =====================================================================
            GameObject splashPanel = CreateRawPanel("SplashVideoPanel", canvasGo.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.black);
            StretchFull(splashPanel.GetComponent<RectTransform>());
            CanvasGroup splashGroup = splashPanel.AddComponent<CanvasGroup>();
            Button splashSkipBtn = splashPanel.AddComponent<Button>();
            splashSkipBtn.targetGraphic = splashPanel.GetComponent<Image>();
            splashSkipBtn.transition = Selectable.Transition.None;

            GameObject videoSurfaceGo = CreateUIObject("VideoSurface", splashPanel.transform);
            RectTransform vidRt = videoSurfaceGo.GetComponent<RectTransform>();
            StretchFull(vidRt);
            RawImage videoRawImg = videoSurfaceGo.AddComponent<RawImage>();
            videoRawImg.color = Color.black;
            videoRawImg.raycastTarget = false;
            AspectRatioFitter arf = videoSurfaceGo.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 16f / 9f;

            TMP_Text skipHintTxt = CreateTMP("SkipHintText", splashPanel.transform, "Toucher pour passer", 24,
                TextAlignmentOptions.Right, new Color(1f, 1f, 1f, 0.65f), font, FontStyles.Italic);
            skipHintTxt.rectTransform.anchorMin = new Vector2(1f, 0f);
            skipHintTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
            skipHintTxt.rectTransform.pivot = new Vector2(1f, 0f);
            skipHintTxt.rectTransform.anchoredPosition = new Vector2(-42f, 28f);
            skipHintTxt.rectTransform.sizeDelta = new Vector2(420f, 44f);
            skipHintTxt.raycastTarget = false;
            skipHintTxt.alpha = 0f;
            AttachLoc(skipHintTxt, "splash_skip");

            SplashVideoController splashCtrl = splashPanel.AddComponent<SplashVideoController>();
            WireFields(splashCtrl, new Dictionary<string, Object>
            {
                { "splashVideoClip", splashVideoClip },
                { "videoRawImage", videoRawImg },
                { "splashCanvasGroup", splashGroup },
                { "skipButton", splashSkipBtn },
                { "skipHintText", skipHintTxt }
            });
            splashPanel.SetActive(splashVideoClip != null);

            // =====================================================================
            // WIRE ALL REFERENCES ONTO UIManager
            // =====================================================================
            WireFields(uiManager, new Dictionary<string, Object>
            {
                { "splashVideoController", splashCtrl },
                { "persistentMenuBackdrop", persistentMenuBackdrop },
                { "languageSelectPanel", languageSelectPanel },
                { "hudRoot", hudRoot },
                { "safetyDisclaimerPanel", safetyPanel },
                { "mainMenuPanel", mainMenuPanel },
                { "modeSelectMenu", modeMenuCtrl },
                { "soloGameSelectPanel", soloGameSelectPanel },
                { "multiGameSelectPanel", multiGameSelectPanel },
                { "soloGameBackButton", soloGameBackBtn },
                { "soloGameDuckButton", soloGameDuckBtn },
                { "soloGameBallTrapButton", soloGameBallTrapBtn },
                { "soloGameRangeButton", soloGameRangeBtn },
                { "shootingRangeHudBar", shootingRangeHudBar },
                { "rangeBtnClose", rangeBtnClose },
                { "rangeBtn5m", rangeBtn5m },
                { "rangeBtn10m", rangeBtn10m },
                { "rangeBtn25m", rangeBtn25m },
                { "rangeBtn50m", rangeBtn50m },
                { "rangeBtnReset", rangeBtnReset },
                { "fireHoldButton", fireHoldButton },
                { "fireModeButton", fireModeButton },
                { "fireModeButtonText", fireModeButtonText },
                { "recordBadgeDuckGameText", recordBadgeDuckGameTxt },
                { "recordBadgeBallTrapGameText", recordBadgeBallTrapGameTxt },
                { "multiGameBackButton", multiGameBackBtn },
                { "multiGameLaserTagButton", multiGameLaserTagBtn },
                { "multiGameDuckHuntButton", multiGameDuckHuntBtn },
                { "lobbyMultiDuckOptionsRoot", lobbyMultiDuckOptionsRoot },
                { "lobbyDuckAngleToggleButton", lobbyDuckAngleToggleBtn },
                { "lobbyDuckAngleToggleLabel", lobbyDuckAngleToggleLabel },
                { "lobbyDuckEnvCycleButton", lobbyDuckEnvCycleBtn },
                { "lobbyDuckEnvCycleLabel", lobbyDuckEnvCycleLabel },
                { "lobbyHeaderTitleText", lobbyHeaderTxt },
                { "soloAngleMenuPanel", soloAnglePanel },
                { "soloEnvMenuPanel", soloEnvPanel },
                { "soloAngleBackButton", soloAngleBackBtn },
                { "soloMode360Button", soloMode360Btn },
                { "soloMode180Button", soloMode180Btn },
                { "soloEnvBackButton", soloEnvBackBtn },
                { "soloEnvLakeButton", soloEnvLakeBtn },
                { "soloEnvFieldsButton", soloEnvFieldsBtn },
                { "soloEnvForestButton", soloEnvForestBtn },
                { "recordBadge180Text", recordBadge180Txt },
                { "recordBadge360Text", recordBadge360Txt },
                { "recordBadgeLakeText", recordBadgeLakeTxt },
                { "recordBadgeFieldsText", recordBadgeFieldsTxt },
                { "recordBadgeForestText", recordBadgeForestTxt },
                { "openLanguageMainButton", openLanguageMainBtn },
                { "openLanguageMainLabel", openLanguageMainLabel },
                { "langEnglishButton", langEnglishBtn },
                { "langFrenchButton", langFrenchBtn },
                { "langGermanButton", langGermanBtn },
                { "langItalianButton", langItalianBtn },
                { "langSpanishButton", langSpanishBtn },
                { "langPortugueseButton", langPortugueseBtn },
                { "langEnglishFrame", langEnglishFrame },
                { "langFrenchFrame", langFrenchFrame },
                { "langGermanFrame", langGermanFrame },
                { "langItalianFrame", langItalianFrame },
                { "langSpanishFrame", langSpanishFrame },
                { "langPortugueseFrame", langPortugueseFrame },
                { "confirmLanguageButton", confirmLanguageBtn },
                { "settingsPanel", settingsPanel },
                { "openSettingsMainButton", openSettingsMainBtn },
                { "quitGameMainButton", quitGameMainBtn },
                { "openSettingsPauseButton", openSettingsPauseBtn },
                { "closeSettingsButton", closeSettingsBtn },
                { "resetSettingsButton", resetSettingsBtn },
                { "masterVolumeSlider", masterVolSlider },
                { "masterVolumeValueText", masterVolValTxt },
                { "ambientVolumeSlider", ambientVolSlider },
                { "ambientVolumeValueText", ambientVolValTxt },
                { "gyroSensitivitySlider", gyroSensSlider },
                { "gyroSensitivityValueText", gyroSensValTxt },
                { "touchSensitivitySlider", touchSensSlider },
                { "touchSensitivityValueText", touchSensValTxt },
                { "hapticsToggleButton", hapticsToggleBtn },
                { "hapticsToggleText", hapticsToggleTxt },
                { "hapticsToggleImage", hapticsToggleImg },
                { "versionUpdateButton", versionUpdateBtn },
                { "versionUpdateLabel", versionUpdateLabel },
                { "versionUpdateImage", versionUpdateImage },
                { "updateModalPanel", updateModalPanel },
                { "updateVersionText", updateVersionTxt },
                { "updateNotesText", updateNotesTxt },
                { "updateProgressContainer", updateProgressContainer },
                { "updateProgressSlider", updateProgressSlider },
                { "updateStatusText", updateStatusTxt },
                { "updateDismissButton", updateDismissBtn },
                { "updateDismissLabel", updateDismissLabel },
                { "updateBrowserButton", updateBrowserBtn },
                { "updateInstallButton", updateInstallBtn },
                { "updateInstallLabel", updateInstallLabel },
                { "lobbyPanel", lobbyPanel },
                { "pausePanel", pausePanel },
                { "errorOverlayPanel", errorPanel },
                { "eliminatedBannerPanel", eliminatedPanel },
                { "matchEndPanel", matchEndPanel },
                { "lobbyBackButton", lobbyBackButton },
                { "playerNameInput", playerNameInput },
                { "sessionCodeInput", sessionCodeInput },
                { "hostGameButton", hostGameButton },
                { "joinGameButton", joinGameButton },
                { "quickJoinLanButton", quickJoinLanButton },
                { "quickJoinLanButtonText", quickJoinLanButtonText },
                { "lobbyStatusText", lobbyStatusText },
                { "lobbyDiscoveredSessionsText", lobbyDiscoveredSessionsText },
                { "fireButton", fireButton },
                { "reloadButton", reloadButton },
                { "pauseButton", pauseButton },
                { "calibrateArButton", calibrateArButton },
                { "acceptSafetyButton", acceptSafetyButton },
                { "resumeButton", resumeButton },
                { "resetARButton", resetARButton },
                { "leaveMatchButton", leaveMatchButton },
                { "restartRoundButton", restartRoundButton },
                { "matchEndLobbyButton", matchEndLobbyButton },
                { "weaponNameText", weaponNameText },
                { "ammoText", ammoText },
                { "arStatusBadgeRoot", arBadgeGo },
                { "networkStatusText", networkText },
                { "alivePlayersText", aliveText },
                { "pausePlayersListText", pausePlayersListText },
                { "pauseArActionsRow", pauseArActionsRow },
                { "pausePlayerRowsContainer", rowsContainer },
                { "calibrationToastText", calibrationToastText },
                { "targetStatusText", targetStatusText },
                { "healthLabelText", healthLabelText },
                { "eliminatedDetailsText", eliminatedDetailsText },
                { "matchEndWinnerText", matchEndWinnerText },
                { "matchEndScoreboardText", matchEndScoreboardText },
                { "restartRoundButtonText", restartRoundButtonText },
                { "duckScoreText", duckScoreText },
                { "duckRadarHintText", duckRadarHintText },
                { "errorMessageText", errorText },
                { "healthSlider", healthSlider },
                { "healthFillImage", healthFillImage },
                { "damageFlashOverlay", damageFlashImg },
                { "hitmarkerGroup", hitmarkerGroup },
                { "reloadProgressContainer", reloadBarContainer },
                { "reloadProgressSlider", reloadProgressSlider },
                { "crosshairTransform", crosshairRect },
                { "centerReticleLayer", centerReticleLayer },
                { "trackingStatusDot", trackingDotImg }
            });

            // Wire PausePlayerRowUI[] array onto UIManager
            SerializedObject uiSo = new SerializedObject(uiManager);
            SerializedProperty rowsProp = uiSo.FindProperty("pausePlayerRows");
            if (rowsProp != null)
            {
                rowsProp.arraySize = pausePlayerRows.Length;
                for (int i = 0; i < pausePlayerRows.Length; i++)
                {
                    rowsProp.GetArrayElementAtIndex(i).objectReferenceValue = pausePlayerRows[i];
                }
                uiSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(uiManager);
            }

            Debug.Log("[Phase1UiThemeBuilder] Built harmonized AAA Main Menu ('CHOISIR UN MODE'), Lobby, HUD, Pause & Victory screens.");
        }

        private static void BuildModeCard(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size,
            Sprite artworkSprite, Sprite centerOverlayIcon, Sprite maskSprite, Sprite bottomGradSprite,
            Sprite glowFrameSprite, Sprite neutralFrameSprite,
            string title, string subtitle, TMP_FontAsset font,
            out Button cardButton, out RectTransform cardRect, out Image artworkImg,
            out Image glowFrameImg, out Image neutralFrameImg)
        {
            GameObject cardGo = CreateUIObject(name, parent);
            cardRect = cardGo.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = anchoredPos;
            cardRect.sizeDelta = size;

            // Invisible hit target covering the full card
            Image hitBg = cardGo.AddComponent<Image>();
            hitBg.color = new Color(0f, 0f, 0f, 0.01f);
            cardButton = cardGo.AddComponent<Button>();
            cardButton.targetGraphic = hitBg;
            cardButton.transition = Selectable.Transition.None;

            // Chamfered Mask clipping the card illustration to clean beveled corners
            GameObject maskGo = CreateUIObject("ArtworkMask", cardGo.transform);
            RectTransform maskRt = maskGo.GetComponent<RectTransform>();
            StretchFull(maskRt);
            Image maskImg = maskGo.AddComponent<Image>();
            maskImg.sprite = maskSprite;
            maskImg.type = Image.Type.Sliced;
            maskImg.raycastTarget = false;
            Mask mask = maskGo.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            // Painted Mode Artwork
            GameObject artGo = CreateUIObject("Artwork", maskGo.transform);
            StretchFull(artGo.GetComponent<RectTransform>());
            artworkImg = artGo.AddComponent<Image>();
            artworkImg.sprite = artworkSprite;
            artworkImg.color = Color.white;
            artworkImg.preserveAspect = false;
            artworkImg.raycastTarget = false;

            // Dark bottom gradient so white bold italic title & subtitle have AAA contrast
            GameObject gradGo = CreateUIObject("BottomGradient", maskGo.transform);
            StretchFull(gradGo.GetComponent<RectTransform>());
            Image gradImg = gradGo.AddComponent<Image>();
            gradImg.sprite = bottomGradSprite;
            gradImg.color = Color.white;
            gradImg.raycastTarget = false;

            // Optional centered white globe + players icon (for Multiplayer card)
            if (centerOverlayIcon != null)
            {
                GameObject iconGo = CreateUIObject("CenterEmblem", maskGo.transform);
                RectTransform iRt = iconGo.GetComponent<RectTransform>();
                iRt.anchorMin = new Vector2(0.5f, 0.53f);
                iRt.anchorMax = new Vector2(0.5f, 0.53f);
                iRt.sizeDelta = new Vector2(180f, 180f);
                Image iImg = iconGo.AddComponent<Image>();
                iImg.sprite = centerOverlayIcon;
                iImg.preserveAspect = true;
                iImg.raycastTarget = false;
            }

            // Card Title (bold italic uppercase)
            TMP_Text titleTxt = CreateTMP("Title", maskGo.transform, title, 50,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            titleTxt.rectTransform.anchorMin = new Vector2(0.06f, 0.21f);
            titleTxt.rectTransform.anchorMax = new Vector2(0.94f, 0.36f);
            ZeroOffsets(titleTxt.rectTransform);
            titleTxt.raycastTarget = false;

            // Card Subtitle
            TMP_Text subTxt = CreateTMP("Subtitle", maskGo.transform, subtitle, 21,
                TextAlignmentOptions.Center, new Color(0.92f, 0.96f, 1f, 0.95f), font, FontStyles.Bold);
            subTxt.rectTransform.anchorMin = new Vector2(0.08f, 0.06f);
            subTxt.rectTransform.anchorMax = new Vector2(0.92f, 0.22f);
            ZeroOffsets(subTxt.rectTransform);
            subTxt.raycastTarget = false;

            // Outer Glowing Neon Frame (Active when selected)
            GameObject glowGo = CreateUIObject("GlowFrame", cardGo.transform);
            RectTransform gRt = glowGo.GetComponent<RectTransform>();
            StretchFull(gRt);
            gRt.offsetMin = new Vector2(-10f, -10f);
            gRt.offsetMax = new Vector2(10f, 10f);
            glowFrameImg = glowGo.AddComponent<Image>();
            glowFrameImg.sprite = glowFrameSprite;
            glowFrameImg.type = Image.Type.Sliced;
            glowFrameImg.raycastTarget = false;

            // Outer Subtle Neutral Frame (Active when unselected)
            GameObject neutralGo = CreateUIObject("NeutralFrame", cardGo.transform);
            RectTransform nRt = neutralGo.GetComponent<RectTransform>();
            StretchFull(nRt);
            nRt.offsetMin = new Vector2(-6f, -6f);
            nRt.offsetMax = new Vector2(6f, 6f);
            neutralFrameImg = neutralGo.AddComponent<Image>();
            neutralFrameImg.sprite = neutralFrameSprite;
            neutralFrameImg.type = Image.Type.Sliced;
            neutralFrameImg.raycastTarget = false;
        }

        private static void BuildCompactEnvCard(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size,
            Sprite artworkSprite, Sprite maskSprite, Sprite bottomGradSprite, Sprite glowFrameSprite,
            string title, string subtitle, TMP_FontAsset font, out Button cardButton)
        {
            BuildModeCard(
                name, parent, anchoredPos, size,
                artworkSprite, null, maskSprite, bottomGradSprite,
                glowFrameSprite, glowFrameSprite,
                title, subtitle, font,
                out cardButton, out _, out _, out Image glowImg, out Image neutralImg);

            glowImg.gameObject.SetActive(true);
            neutralImg.gameObject.SetActive(false);

            // Auto-size title cleanly so explicit 180°/360° labels in all 6 languages NEVER clip or wrap awkwardly
            TMP_Text titleTxt = cardButton.transform.Find("ArtworkMask/Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                titleTxt.fontSize = 36;
                titleTxt.enableAutoSizing = true;
                titleTxt.fontSizeMin = 24;
                titleTxt.fontSizeMax = 38;
            }
            TMP_Text subTxt = cardButton.transform.Find("ArtworkMask/Subtitle")?.GetComponent<TMP_Text>();
            if (subTxt != null) subTxt.fontSize = 19;
        }

        private static TMP_Text CreateBottomTipBar(string name, Transform parent, Sprite panelSprite, Sprite trophySprite, string tipMessage, TMP_FontAsset font)
        {
            GameObject tipBar = CreateChamferedPanel(name, parent, panelSprite,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(1260f, 86f), Color.white);

            if (trophySprite != null)
            {
                GameObject trophyGo = CreateUIObject("TrophyIcon", tipBar.transform);
                RectTransform tRt = trophyGo.GetComponent<RectTransform>();
                tRt.anchorMin = new Vector2(0f, 0.5f);
                tRt.anchorMax = new Vector2(0f, 0.5f);
                tRt.pivot = new Vector2(0f, 0.5f);
                tRt.anchoredPosition = new Vector2(28f, 0f);
                tRt.sizeDelta = new Vector2(52f, 52f);
                Image tImg = trophyGo.AddComponent<Image>();
                tImg.sprite = trophySprite;
                tImg.preserveAspect = true;
                tImg.raycastTarget = false;
            }

            TMP_Text txt = CreateTMP("TipText", tipBar.transform, tipMessage, 23,
                TextAlignmentOptions.Left, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            txt.rectTransform.anchorMin = new Vector2(0f, 0f);
            txt.rectTransform.anchorMax = new Vector2(1f, 1f);
            txt.rectTransform.offsetMin = new Vector2(96f, 8f);
            txt.rectTransform.offsetMax = new Vector2(-24f, -8f);
            return txt;
        }

        private static TMP_Text CreateStyledHeaderBar(
            string name, Transform parent, string title, Sprite glowLineSprite, TMP_FontAsset font, float topOffsetY, float fontSize = 46f)
        {
            GameObject header = CreateUIObject(name, parent);
            RectTransform rt = header.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, topOffsetY);
            rt.sizeDelta = new Vector2(1200f, 76f);

            if (glowLineSprite != null)
            {
                CreateHeaderLine("GlowLeft", header.transform, glowLineSprite, new Vector2(0.02f, 0.5f), new Vector2(0.22f, 0.5f));
                CreateHeaderLine("GlowRight", header.transform, glowLineSprite, new Vector2(0.78f, 0.5f), new Vector2(0.98f, 0.5f));
            }

            TMP_Text txt = CreateTMP("HeaderTitle", header.transform, title, fontSize,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            txt.rectTransform.anchorMin = new Vector2(0.20f, 0f);
            txt.rectTransform.anchorMax = new Vector2(0.80f, 1f);
            ZeroOffsets(txt.rectTransform);
            txt.raycastTarget = false;
            return txt;
        }

        private static void CreateLanguageOptionCard(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size,
            Sprite buttonSprite, Sprite selectedFrameSprite,
            string languageName, string code, TMP_FontAsset font,
            out Button button, out Image selectedFrameImg)
        {
            GameObject go = CreateChamferedPanel(name, parent, buttonSprite,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                anchoredPos, size, new Color(0.14f, 0.22f, 0.36f, 0.96f));

            button = go.AddComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();

            TMP_Text codeTxt = CreateTMP("CodeBadge", go.transform, code, 22,
                TextAlignmentOptions.Center, new Color(0.35f, 0.92f, 1f, 0.95f), font, FontStyles.Bold | FontStyles.Italic);
            codeTxt.rectTransform.anchorMin = new Vector2(0.08f, 0.62f);
            codeTxt.rectTransform.anchorMax = new Vector2(0.92f, 0.90f);
            ZeroOffsets(codeTxt.rectTransform);
            codeTxt.raycastTarget = false;

            TMP_Text nameTxt = CreateTMP("LangName", go.transform, languageName, 36,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            nameTxt.rectTransform.anchorMin = new Vector2(0.06f, 0.14f);
            nameTxt.rectTransform.anchorMax = new Vector2(0.94f, 0.64f);
            ZeroOffsets(nameTxt.rectTransform);
            nameTxt.raycastTarget = false;

            GameObject frameGo = CreateUIObject("SelectedFrame", go.transform);
            RectTransform fRt = frameGo.GetComponent<RectTransform>();
            StretchFull(fRt);
            fRt.offsetMin = new Vector2(-10f, -10f);
            fRt.offsetMax = new Vector2(10f, 10f);
            selectedFrameImg = frameGo.AddComponent<Image>();
            selectedFrameImg.sprite = selectedFrameSprite;
            selectedFrameImg.type = Image.Type.Sliced;
            selectedFrameImg.raycastTarget = false;
            frameGo.SetActive(false);
        }

        private static void AttachCardLoc(Transform cardRoot, string titleKey, string subtitleKey)
        {
            if (cardRoot == null) return;
            TMP_Text titleTxt = cardRoot.Find("ArtworkMask/Title")?.GetComponent<TMP_Text>();
            TMP_Text subTxt = cardRoot.Find("ArtworkMask/Subtitle")?.GetComponent<TMP_Text>();
            AttachLoc(titleTxt, titleKey);
            AttachLoc(subTxt, subtitleKey);
        }

        private static void AttachLoc(TMP_Text txt, string key)
        {
            if (txt == null || string.IsNullOrEmpty(key)) return;
            LocalizedText loc = txt.gameObject.GetComponent<LocalizedText>();
            if (loc == null) loc = txt.gameObject.AddComponent<LocalizedText>();
            SerializedObject so = new SerializedObject(loc);
            SerializedProperty prop = so.FindProperty("localizationKey");
            if (prop != null) prop.stringValue = key;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(loc);
        }

        private static void CreateHeaderLine(string name, Transform parent, Sprite sprite, Vector2 min, Vector2 max)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.sizeDelta = new Vector2(0f, 22f);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
        }

        private static UiSprites LoadAndConfigureSprites()
        {
            return new UiSprites
            {
                BgSolo = ImportSprite($"{UiArtFolder}/BG_Menu_Solo.jpg", Vector4.zero),
                BgMulti = ImportSprite($"{UiArtFolder}/BG_Menu_Multi.jpg", Vector4.zero),
                CardSoloDuck = ImportSprite($"{UiArtFolder}/Card_Solo_Duck.jpg", Vector4.zero),
                CardSolo360 = ImportSprite($"{UiArtFolder}/Card_Solo_360.jpg", Vector4.zero),
                CardMultiArena = ImportSprite($"{UiArtFolder}/Card_Multi_Arena.jpg", Vector4.zero),
                CardBallTrap = ImportSprite($"{UiArtFolder}/Card_BallTrap.jpg", Vector4.zero),
                CardShootingRange = ImportSprite($"{UiArtFolder}/Card_ShootingRange.jpg", Vector4.zero),
                CardMultiDuckHunt = ImportSprite($"{UiArtFolder}/Card_MultiDuckHunt.jpg", Vector4.zero),
                EnvLake = ImportSprite($"{EnvArtFolder}/Env_Lake.jpg", Vector4.zero),
                EnvFields = ImportSprite($"{EnvArtFolder}/Env_Fields.jpg", Vector4.zero),
                EnvForest = ImportSprite($"{EnvArtFolder}/Env_Forest.jpg", Vector4.zero),
                ChamferedPanel = ImportSprite($"{UiArtFolder}/UI_ChamferedPanel.png", new Vector4(36, 36, 36, 36)),
                ChamferedButton = ImportSprite($"{UiArtFolder}/UI_ChamferedButton.png", new Vector4(32, 32, 32, 32)),
                ChamferedMask = ImportSprite($"{UiArtFolder}/UI_ChamferedMask.png", new Vector4(38, 38, 38, 38)),
                FrameCyan = ImportSprite($"{UiArtFolder}/UI_ChamferedFrame_Cyan.png", new Vector4(44, 44, 44, 44)),
                FrameGold = ImportSprite($"{UiArtFolder}/UI_ChamferedFrame_Gold.png", new Vector4(44, 44, 44, 44)),
                FrameNeutral = ImportSprite($"{UiArtFolder}/UI_ChamferedFrame_Neutral.png", new Vector4(44, 44, 44, 44)),
                HeaderGlowLine = ImportSprite($"{UiArtFolder}/UI_HeaderGlowLine.png", Vector4.zero),
                CardBottomGradient = ImportSprite($"{UiArtFolder}/UI_CardBottomGradient.png", Vector4.zero),
                TrophyIcon = ImportSprite($"{UiArtFolder}/UI_TrophyIcon.png", Vector4.zero),
                MultiGlobeIcon = ImportSprite($"{UiArtFolder}/UI_MultiGlobeIcon.png", Vector4.zero),
                ServerIcon = ImportSprite($"{UiArtFolder}/UI_ServerIcon.png", Vector4.zero),
                FireCircleBtn = ImportSprite($"{UiArtFolder}/UI_FireCircleBtn.png", Vector4.zero)
            };
        }

        private static Sprite ImportSprite(string assetPath, Vector4 sliceBorder)
        {
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                bool changed = false;
                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; changed = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (imp.spriteBorder != sliceBorder) { imp.spriteBorder = sliceBorder; changed = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
                if (changed) imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Image CreateFullBgImage(string name, Transform parent, Sprite sprite, Color tint)
        {
            GameObject go = CreateUIObject(name, parent);
            StretchFull(go.GetComponent<RectTransform>());
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.preserveAspect = false;
            img.raycastTarget = false;
            return img;
        }

        private static GameObject CreateChamferedPanel(
            string name, Transform parent, Sprite sprite,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color tint)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = tint;
            return go;
        }

        private static Button CreateChamferedButton(
            string name, Transform parent, Sprite sprite, string label,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color tint, float fontSize, TMP_FontAsset font)
        {
            GameObject go = CreateChamferedPanel(name, parent, sprite, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta, tint);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            TMP_Text txt = CreateTMP("Label", go.transform, label, fontSize, TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            StretchFull(txt.rectTransform);
            txt.raycastTarget = false;
            return btn;
        }

        private static Button CreateChamferedButtonStretched(
            string name, Transform parent, Sprite sprite, string label,
            Vector2 anchorMin, Vector2 anchorMax, Color tint, float fontSize, TMP_FontAsset font)
        {
            Button btn = CreateChamferedButton(name, parent, sprite, label, anchorMin, anchorMax, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, tint, fontSize, font);
            ZeroOffsets(btn.GetComponent<RectTransform>());
            return btn;
        }

        private static Button CreateCircleFireButton(string name, Transform parent, Sprite fireSprite, Vector2 anchoredPos, Vector2 size, TMP_FontAsset font)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.sprite = fireSprite;
            img.color = Color.white;
            img.preserveAspect = true;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            TMP_Text txt = CreateTMP("Label", go.transform, "FIRE", 40, TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            StretchFull(txt.rectTransform);
            txt.raycastTarget = false;
            return btn;
        }

        private static void AttachNeonGlowFrame(Transform parent, Sprite glowFrameSprite)
        {
            if (glowFrameSprite == null) return;
            GameObject glowGo = CreateUIObject("NeonOuterFrame", parent);
            RectTransform rt = glowGo.GetComponent<RectTransform>();
            StretchFull(rt);
            rt.offsetMin = new Vector2(-10f, -10f);
            rt.offsetMax = new Vector2(10f, 10f);
            Image img = glowGo.AddComponent<Image>();
            img.sprite = glowFrameSprite;
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
        }

        private static TMP_Text AttachCardRecordBadge(Transform cardRoot, Sprite panelSprite, TMP_FontAsset font)
        {
            GameObject badge = CreateChamferedPanel("RecordBadge", cardRoot, panelSprite,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(290f, 48f), new Color(0.10f, 0.14f, 0.24f, 0.92f));
            badge.GetComponent<Image>().raycastTarget = false;

            TMP_Text txt = CreateTMP("RecordText", badge.transform, "RECORD : 0 PTS", 20,
                TextAlignmentOptions.Center, new Color(1.0f, 0.86f, 0.24f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            StretchFull(txt.rectTransform);
            txt.raycastTarget = false;
            badge.SetActive(false);
            return txt;
        }

        private static Slider CreateSettingsSliderRow(
            string name, Transform parent, string label, float minVal, float maxVal, float defaultVal,
            Vector2 anchorMin, Vector2 anchorMax, TMP_FontAsset font, out TMP_Text valueText, string locKey = null)
        {
            GameObject row = CreateUIObject(name, parent);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = anchorMin;
            rowRt.anchorMax = anchorMax;
            ZeroOffsets(rowRt);

            TMP_Text lbl = CreateTMP("Label", row.transform, label, 26,
                TextAlignmentOptions.MidlineLeft, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.38f, 1f);
            ZeroOffsets(lbl.rectTransform);
            AttachLoc(lbl, locKey);

            // Finger-friendly slider track & glowing cyan handle
            GameObject sliderGo = CreateUIObject("Slider", row.transform);
            RectTransform sRt = sliderGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0.40f, 0.15f);
            sRt.anchorMax = new Vector2(0.84f, 0.85f);
            ZeroOffsets(sRt);

            GameObject bgGo = CreateUIObject("Background", sliderGo.transform);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.34f);
            bgRt.anchorMax = new Vector2(1f, 0.66f);
            ZeroOffsets(bgRt);
            bgGo.AddComponent<Image>().color = new Color(0.14f, 0.20f, 0.32f, 0.96f);

            GameObject fillArea = CreateUIObject("Fill Area", sliderGo.transform);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.34f);
            faRt.anchorMax = new Vector2(1f, 0.66f);
            ZeroOffsets(faRt);

            GameObject fillGo = CreateUIObject("Fill", fillArea.transform);
            StretchFull(fillGo.GetComponent<RectTransform>());
            fillGo.AddComponent<Image>().color = new Color(0.10f, 0.78f, 1.0f, 1f);

            GameObject handleArea = CreateUIObject("Handle Slide Area", sliderGo.transform);
            StretchFull(handleArea.GetComponent<RectTransform>());

            GameObject handleGo = CreateUIObject("Handle", handleArea.transform);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(44f, 44f);
            Image hImg = handleGo.AddComponent<Image>();
            hImg.color = Color.white;

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.minValue = minVal;
            slider.maxValue = maxVal;
            slider.value = defaultVal;

            valueText = CreateTMP("ValueText", row.transform, "100%", 28,
                TextAlignmentOptions.MidlineRight, new Color(0.35f, 0.92f, 1f, 1f), font, FontStyles.Bold | FontStyles.Italic);
            valueText.rectTransform.anchorMin = new Vector2(0.86f, 0f);
            valueText.rectTransform.anchorMax = new Vector2(1f, 1f);
            ZeroOffsets(valueText.rectTransform);

            return slider;
        }

        private static Button CreateLayoutChamferedButton(
            string name, Transform parent, Sprite sprite, string label, Color tint, float fontSize, TMP_FontAsset font)
        {
            Button btn = CreateChamferedButton(name, parent, sprite, label,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, tint, fontSize, font);
            LayoutElement le = btn.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 96f;
            le.preferredHeight = 128f;
            return btn;
        }

        private static TMP_InputField CreateChamferedInputField(
            string name, Transform parent, Sprite panelSprite, string placeholder,
            Vector2 anchorMin, Vector2 anchorMax, TMP_FontAsset font, float fontSize = 32f)
        {
            GameObject go = CreateChamferedPanel(name, parent, panelSprite, anchorMin, anchorMax, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.85f, 0.94f, 1f, 0.96f));
            ZeroOffsets(go.GetComponent<RectTransform>());

            GameObject textArea = CreateUIObject("Text Area", go.transform);
            RectTransform areaRt = textArea.GetComponent<RectTransform>();
            areaRt.anchorMin = Vector2.zero;
            areaRt.anchorMax = Vector2.one;
            areaRt.offsetMin = new Vector2(24f, 10f);
            areaRt.offsetMax = new Vector2(-24f, -10f);
            textArea.AddComponent<RectMask2D>();

            TMP_Text placeholderText = CreateTMP("Placeholder", textArea.transform, placeholder, fontSize,
                TextAlignmentOptions.MidlineLeft, new Color(0.55f, 0.65f, 0.78f, 0.85f), font, FontStyles.Italic);
            StretchFull(placeholderText.rectTransform);

            TMP_Text valueText = CreateTMP("Text", textArea.transform, "", fontSize,
                TextAlignmentOptions.MidlineLeft, Color.white, font, FontStyles.Bold);
            StretchFull(valueText.rectTransform);

            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.targetGraphic = go.GetComponent<Image>();
            input.textViewport = areaRt;
            input.textComponent = valueText;
            input.placeholder = placeholderText;
            input.fontAsset = font;
            input.pointSize = fontSize;
            input.caretColor = Color.white;
            return input;
        }

        private static Button CreateHamburgerMenuButton(string name, Transform parent, Sprite panelSprite, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = CreateChamferedPanel(name, parent, panelSprite,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                anchoredPos, size, Color.white);
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();

            // Crisp 3-bar white menu icon (no font glyph issues!)
            for (int i = -1; i <= 1; i++)
            {
                GameObject bar = CreateUIObject($"Bar_{i + 1}", go.transform);
                RectTransform bRt = bar.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0.5f, 0.5f);
                bRt.anchorMax = new Vector2(0.5f, 0.5f);
                bRt.anchoredPosition = new Vector2(0f, i * 16f);
                bRt.sizeDelta = new Vector2(44f, 6f);
                Image bImg = bar.AddComponent<Image>();
                bImg.color = Color.white;
                bImg.raycastTarget = false;
            }
            return btn;
        }

        private static Slider CreateFramelessHealthSlider(
            Transform parent, Vector2 anchoredPos, Vector2 size, TMP_FontAsset font,
            out TMP_Text hpLabel, out Image fillImg)
        {
            GameObject sliderGo = CreateUIObject("HealthSlider", parent);
            RectTransform rect = sliderGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = size;

            // Sleek frameless translucent track (NO chunky panel box around it!)
            GameObject bgGo = CreateUIObject("Background", sliderGo.transform);
            StretchFull(bgGo.GetComponent<RectTransform>());
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.10f, 0.16f, 0.72f);

            GameObject fillArea = CreateUIObject("Fill Area", sliderGo.transform);
            StretchFull(fillArea.GetComponent<RectTransform>());

            GameObject fillGo = CreateUIObject("Fill", fillArea.transform);
            StretchFull(fillGo.GetComponent<RectTransform>());
            fillImg = fillGo.AddComponent<Image>();
            fillImg.color = new Color(0.16f, 0.88f, 0.46f, 0.96f);

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.value = 100f;

            hpLabel = CreateTMP("HPLabel", sliderGo.transform, "100 / 100", 24,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            StretchFull(hpLabel.rectTransform);
            hpLabel.raycastTarget = false;
            return slider;
        }

        private static Slider CreateHealthSlider(Transform parent, TMP_FontAsset font, out TMP_Text hpLabel, out Image fillImg)
        {
            GameObject sliderGo = CreateUIObject("HealthSlider", parent);
            RectTransform rect = sliderGo.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -22f);
            rect.sizeDelta = new Vector2(-48f, 40f);

            GameObject bgGo = CreateUIObject("Background", sliderGo.transform);
            StretchFull(bgGo.GetComponent<RectTransform>());
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.14f, 0.19f, 0.28f, 0.95f);

            GameObject fillArea = CreateUIObject("Fill Area", sliderGo.transform);
            StretchFull(fillArea.GetComponent<RectTransform>());

            GameObject fillGo = CreateUIObject("Fill", fillArea.transform);
            StretchFull(fillGo.GetComponent<RectTransform>());
            fillImg = fillGo.AddComponent<Image>();
            fillImg.color = new Color(0.16f, 0.86f, 0.48f, 1f);

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.value = 100f;

            hpLabel = CreateTMP("HPLabel", sliderGo.transform, "PV 100 / 100", 22,
                TextAlignmentOptions.Center, Color.white, font, FontStyles.Bold | FontStyles.Italic);
            StretchFull(hpLabel.rectTransform);
            return slider;
        }

        private static Slider CreateReloadProgressSlider(Transform parent, TMP_FontAsset font)
        {
            GameObject sliderGo = CreateUIObject("ReloadProgressSlider", parent);
            RectTransform rect = sliderGo.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(12f, 10f);
            rect.offsetMax = new Vector2(-12f, -10f);

            GameObject bgGo = CreateUIObject("Background", sliderGo.transform);
            StretchFull(bgGo.GetComponent<RectTransform>());
            bgGo.AddComponent<Image>().color = new Color(0.12f, 0.18f, 0.28f, 0.95f);

            GameObject fillArea = CreateUIObject("Fill Area", sliderGo.transform);
            StretchFull(fillArea.GetComponent<RectTransform>());
            GameObject fillGo = CreateUIObject("Fill", fillArea.transform);
            StretchFull(fillGo.GetComponent<RectTransform>());
            fillGo.AddComponent<Image>().color = new Color(0.12f, 0.88f, 1.0f, 1f);

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.interactable = false;
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            return slider;
        }

        private static GameObject CreateRawPanel(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color color)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            go.AddComponent<Image>().color = color;
            return go;
        }

        private static void CreateCrosshairPiece(string name, Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            GameObject piece = CreateUIObject(name, parent);
            RectTransform rt = piece.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = piece.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static void CreateRotatedPiece(string name, Transform parent, Vector2 pos, Vector2 size, float angleZ, Color color)
        {
            GameObject piece = CreateUIObject(name, parent);
            RectTransform rt = piece.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localRotation = Quaternion.Euler(0f, 0f, angleZ);
            Image img = piece.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static TMP_Text CreateTMP(
            string name, Transform parent, string content, float fontSize,
            TextAlignmentOptions alignment, Color color, TMP_FontAsset font, FontStyles style)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ZeroOffsets(RectTransform rt)
        {
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void WireFields(Object target, Dictionary<string, Object> fields)
        {
            SerializedObject so = new SerializedObject(target);
            foreach (KeyValuePair<string, Object> kvp in fields)
            {
                SerializedProperty prop = so.FindProperty(kvp.Key);
                if (prop != null) prop.objectReferenceValue = kvp.Value;
                else Debug.LogWarning($"[Phase1UiThemeBuilder] Property '{kvp.Key}' not found on {target.GetType().Name}");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
