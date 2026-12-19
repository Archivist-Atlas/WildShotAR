using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ARLaserTag.AR;
using ARLaserTag.Audio;
using ARLaserTag.BallTrap;
using ARLaserTag.Combat;
using ARLaserTag.Core;
using ARLaserTag.DuckHunt;
using ARLaserTag.Haptics;
using ARLaserTag.Network;
using ARLaserTag.Player;
using ARLaserTag.ShootingRange;
using ARLaserTag.UI;
using ARLaserTag.Vision;
using ARLaserTag.VR;
using ARLaserTag.Weapons;
using TMPro;
using Unity.InferenceEngine;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.ARSubsystems;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace ARLaserTag.Editor
{
    /// <summary>
    /// End-to-end automated setup and Android APK builder for Phase 1.
    /// Can be invoked from the Unity menu ("AR Laser Tag/...") or in -batchmode via -executeMethod.
    /// </summary>
    public static class Phase1AutoBuilder
    {
        private const string SceneFolder = "Assets/_Project/Scenes";
        private const string ScenePath = "Assets/_Project/Scenes/Phase1_ARPrototype.unity";
        private const string WeaponConfigFolder = "Assets/_Project/Config/Weapons";
        private const string WeaponConfigPath = "Assets/_Project/Config/Weapons/Weapon_LaserPistol.asset";
        private const string ShotgunConfigPath = "Assets/_Project/Config/Weapons/Weapon_HuntingShotgun.asset";
        private const string RifleConfigPath = "Assets/_Project/Config/Weapons/Weapon_PulseRifle.asset";
        private const string PistolObjPath = "Assets/_Project/Art/Models/FPS_Pistol.obj";
        private const string ShotgunObjPath = "Assets/_Project/Art/Models/FPS_Shotgun.obj";
        private const string DuckObjPath = "Assets/_Project/Art/Models/AR_Duck.obj";
        private const string MaterialsFolder = "Assets/_Project/Art/Materials";
        private const string AudioWeaponsFolder = "Assets/_Project/Audio/Weapons";
        private const string AudioDucksFolder = "Assets/_Project/Audio/Ducks";
        private const string AudioAmbientFolder = "Assets/_Project/Audio/Ambient";
        private const string EnvArtFolder = "Assets/_Project/Art/Environments";
        private const string Forest3DModelsFolder = "Assets/_Project/Art/Forest3D/Models";
        private const string Forest3DTexturesFolder = "Assets/_Project/Art/Forest3D/Textures";
        private const string Fields3DModelsFolder = "Assets/_Project/Art/Fields3D/Models";
        private const string Fields3DTexturesFolder = "Assets/_Project/Art/Fields3D/Textures";
        private const string Lake3DModelsFolder = "Assets/_Project/Art/Lake3D/Models";
        private const string Lake3DTexturesFolder = "Assets/_Project/Art/Lake3D/Textures";
        private const string NetworkPrefabsFolder = "Assets/_Project/Prefabs/Network";
        private const string PlayerAvatarPrefabPath = "Assets/_Project/Prefabs/Network/NetworkPlayerAvatar.prefab";
        private const string NetworkPrefabsListPath = "Assets/_Project/Prefabs/Network/DefaultNetworkPrefabs.asset";
        private const string MarkerImagePath = "Assets/_Project/Art/UI/AR_Origin_Marker.png";
        private const string MarkerLibraryPath = "Assets/_Project/Config/AR_CalibrationLibrary.asset";
        private const string PersonOnnxPath = "Assets/_Project/ML/yolov8n_person.onnx";
        private const string AppIconPath = "Assets/_Project/Art/UI/AppIcon_ARFPS.png";
        private const string SplashVideoPath = "Assets/_Project/Video/HackOeil.mp4";
        private const string ApkOutputPath = "Builds/WildShotAR_v106.apk";

        [MenuItem("WildShot AR/1. Setup Project & Scene")]
        public static void SetupProjectAndScene()
        {
            Debug.Log("[Phase1AutoBuilder] === Starting Phase 5 Project & Scene Setup ===");

            EnsureFolders();
            ImportTMPEssentialsIfNeeded();
            ConfigureWeaponAudioImporters();
            WeaponConfigSO pistolConfig = CreateOrLoadPistolConfig();
            WeaponConfigSO shotgunConfig = CreateOrLoadShotgunConfig();
            WeaponConfigSO rifleConfig = CreateOrLoadRifleConfig();
            WeaponConfigSO ak47Config = CreateOrLoadAK47Config();
            GameObject playerAvatarPrefab = CreateOrLoadPlayerAvatarPrefab();
            NetworkPrefabsList networkPrefabsList = CreateOrUpdateNetworkPrefabsList(playerAvatarPrefab);
            XRReferenceImageLibrary markerLibrary = CreateOrUpdateCalibrationMarkerLibrary();
            ModelAsset personModel = AssetDatabase.LoadAssetAtPath<ModelAsset>(PersonOnnxPath);
            ConfigureURPRenderersForAR();
            ConfigureAndroidExternalToolsIfNeeded();
            ConfigureAndroidPlayerSettings();
            ConfigureARCoreXRManagement();
            BuildPhase1Scene(pistolConfig, shotgunConfig, rifleConfig, ak47Config, playerAvatarPrefab, networkPrefabsList, markerLibrary, personModel);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Phase1AutoBuilder] === Phase 4 Project & Scene Setup COMPLETE ===");
        }

        [MenuItem("WildShot AR/2. Build Android APK")]
        public static void BuildAndroidAPK()
        {
            SetupProjectAndScene();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                Debug.Log("[Phase1AutoBuilder] Switching Active Build Target to Android...");
                bool switched = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                if (!switched)
                {
                    throw new Exception("Failed to switch build target to Android. Verify Android Build Support is installed.");
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ApkOutputPath) ?? "Builds");

            var buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = ApkOutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };

            Debug.Log($"[Phase1AutoBuilder] Building Android APK -> {Path.GetFullPath(ApkOutputPath)}");
            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Phase1AutoBuilder] BUILD SUCCEEDED! Size: {summary.totalSize / (1024f * 1024f):F2} MB, Time: {summary.totalTime.TotalSeconds:F1}s, Path: {summary.outputPath}");
            }
            else
            {
                string errorSummary = $"BUILD FAILED: {summary.result} (Errors: {summary.totalErrors}, Warnings: {summary.totalWarnings})";
                Debug.LogError($"[Phase1AutoBuilder] {errorSummary}");
                foreach (BuildStep step in report.steps)
                {
                    foreach (BuildStepMessage msg in step.messages)
                    {
                        if (msg.type == LogType.Error || msg.type == LogType.Exception)
                        {
                            Debug.LogError($"[BuildStep: {step.name}] {msg.content}");
                        }
                    }
                }

                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void EnsureFolders()
        {
            CreateFolderRecursive("Assets/_Project");
            CreateFolderRecursive(SceneFolder);
            CreateFolderRecursive("Assets/_Project/Config");
            CreateFolderRecursive(WeaponConfigFolder);
            CreateFolderRecursive("Assets/_Project/Art");
            CreateFolderRecursive(MaterialsFolder);
            CreateFolderRecursive("Assets/_Project/Prefabs");
            CreateFolderRecursive(NetworkPrefabsFolder);
            CreateFolderRecursive("Assets/XR");
        }

        private static GameObject CreateOrLoadPlayerAvatarPrefab()
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerAvatarPrefabPath);
            if (existing != null &&
                existing.GetComponent<NetworkObject>() != null &&
                existing.GetComponent<NetworkPlayerAvatar>() != null)
            {
                return existing;
            }

            GameObject temp = new GameObject("NetworkPlayerAvatar");
            temp.AddComponent<NetworkObject>();
            temp.AddComponent<NetworkPlayerAvatar>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, PlayerAvatarPrefabPath);
            UnityEngine.Object.DestroyImmediate(temp);
            Debug.Log($"[Phase1AutoBuilder] Created NetworkPlayerAvatar prefab at {PlayerAvatarPrefabPath}");
            return prefab;
        }

        private static NetworkPrefabsList CreateOrUpdateNetworkPrefabsList(GameObject playerAvatarPrefab)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsListPath);
            }

            if (playerAvatarPrefab != null && !list.Contains(playerAvatarPrefab))
            {
                list.Add(new NetworkPrefab { Prefab = playerAvatarPrefab });
            }

            EditorUtility.SetDirty(list);
            Debug.Log($"[Phase1AutoBuilder] NetworkPrefabsList ready at {NetworkPrefabsListPath} (Count={list.PrefabList.Count})");
            return list;
        }

        private static XRReferenceImageLibrary CreateOrUpdateCalibrationMarkerLibrary()
        {
            TextureImporter texImp = AssetImporter.GetAtPath(MarkerImagePath) as TextureImporter;
            if (texImp != null)
            {
                texImp.isReadable = true;
                texImp.textureCompression = TextureImporterCompression.Uncompressed;
                texImp.npotScale = TextureImporterNPOTScale.None;
                texImp.SaveAndReimport();
            }

            Texture2D markerTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MarkerImagePath);
            if (markerTex == null)
            {
                Debug.LogWarning($"[Phase1AutoBuilder] Calibration marker image not found at {MarkerImagePath}");
                return null;
            }

            XRReferenceImageLibrary lib = AssetDatabase.LoadAssetAtPath<XRReferenceImageLibrary>(MarkerLibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<XRReferenceImageLibrary>();
                AssetDatabase.CreateAsset(lib, MarkerLibraryPath);
            }

            if (lib.count == 0)
            {
                XRReferenceImageLibraryExtensions.Add(lib);
            }

            XRReferenceImageLibraryExtensions.SetName(lib, 0, "AR_Origin_Marker");
            XRReferenceImageLibraryExtensions.SetTexture(lib, 0, markerTex, false);
            XRReferenceImageLibraryExtensions.SetSpecifySize(lib, 0, true);
            XRReferenceImageLibraryExtensions.SetSize(lib, 0, new Vector2(0.20f, 0.20f));

            EditorUtility.SetDirty(lib);
            Debug.Log($"[Phase1AutoBuilder] Configured XRReferenceImageLibrary at {MarkerLibraryPath} with AR_Origin_Marker (20cm x 20cm).");
            return lib;
        }

        private static void ConfigureWeaponAudioImporters()
        {
            List<string> folders = new List<string> { AudioWeaponsFolder };
            if (AssetDatabase.IsValidFolder(AudioDucksFolder))
            {
                folders.Add(AudioDucksFolder);
            }

            string[] audioGuids = AssetDatabase.FindAssets("t:AudioClip", folders.ToArray());
            foreach (string guid in audioGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = path.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase)
                    ? AudioCompressionFormat.Vorbis
                    : AudioCompressionFormat.PCM;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = true;
                importer.SaveAndReimport();
            }

            Debug.Log($"[Phase1AutoBuilder] Configured {audioGuids.Length} firearm & duck AudioClips for low-latency DecompressOnLoad.");

            // Configure outdoor nature ambient loops (Streaming Vorbis = tiny APK, zero RAM!) & crisp UI click SFX
            if (AssetDatabase.IsValidFolder(AudioAmbientFolder))
            {
                string[] ambGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { AudioAmbientFolder });
                foreach (string guid in ambGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    AudioImporter imp = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (imp == null) continue;

                    bool isLoop = Path.GetFileName(path).StartsWith("AMB_", StringComparison.OrdinalIgnoreCase);
                    AudioImporterSampleSettings st = imp.defaultSampleSettings;
                    st.loadType = isLoop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                    st.compressionFormat = isLoop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
                    st.quality = 0.65f;
                    imp.defaultSampleSettings = st;
                    imp.forceToMono = !isLoop;
                    imp.SaveAndReimport();
                }
                Debug.Log($"[Phase1AutoBuilder] Configured {ambGuids.Length} ambient & UI AudioClips.");
            }
        }

        private static void CreateFolderRecursive(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                CreateFolderRecursive(parent);
            }

            AssetDatabase.CreateFolder(parent, leaf);
        }

        private static void ImportTMPEssentialsIfNeeded()
        {
            if (AssetDatabase.FindAssets("LiberationSans SDF t:TMP_FontAsset").Length > 0)
            {
                Debug.Log("[Phase1AutoBuilder] TMP Essential Resources already present.");
                return;
            }

            var uguiInfo = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
            if (uguiInfo != null)
            {
                string pkgPath = Path.Combine(uguiInfo.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
                if (File.Exists(pkgPath))
                {
                    Debug.Log($"[Phase1AutoBuilder] Importing TMP Essential Resources from: {pkgPath}");
                    AssetDatabase.ImportPackage(pkgPath, false);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return;
                }
            }

            Debug.LogWarning("[Phase1AutoBuilder] TMP Essential Resources package not found.");
        }

        private static WeaponConfigSO CreateOrLoadPistolConfig()
        {
            WeaponConfigSO config = AssetDatabase.LoadAssetAtPath<WeaponConfigSO>(WeaponConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<WeaponConfigSO>();
                AssetDatabase.CreateAsset(config, WeaponConfigPath);
            }

            config.weaponId = "tactical_pistol_9mm";
            config.displayName = "Pistolet 9mm AR";
            config.magazineSize = 12;
            config.shotsPerSecond = 4.2f;
            config.reloadDurationSeconds = 1.65f;
            config.damagePerShot = 20;
            config.maxRangeMeters = 25f;
            config.recoilKickback = 0.042f;
            config.recoilPitchDegrees = 9.5f;
            config.recoilRecoverySpeed = 14f;
            config.slideBlowbackDistance = 0.036f;
            config.muzzleFlashDuration = 0.055f;
            config.swayPositionAmount = 0.012f;
            config.swaySmoothSpeed = 8f;
            config.beamColor = new Color(1.0f, 0.78f, 0.35f, 1f);
            config.beamWidth = 0.007f;
            config.beamDuration = 0.045f;
            config.audioVolume = 0.92f;
            config.pitchVariance = 0.05f;

            // Assign newly mastered punchy firearm WAV clips (heavy .45 mastered shot has rich punch on phone speakers)
            config.fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_Fire_Heavy.wav");
            config.dryFireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_DryFire.wav");
            config.reloadStartClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_MagOut.wav");
            config.reloadMagInClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_MagIn.wav");
            config.reloadCompleteClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_SlideRack.wav");

            EditorUtility.SetDirty(config);
            Debug.Log($"[Phase1AutoBuilder] Configured WeaponConfigSO '{config.displayName}' with CC0 firearm WAVs (fire={config.fireClip != null}, magOut={config.reloadStartClip != null}, magIn={config.reloadMagInClip != null}, rack={config.reloadCompleteClip != null}).");
            return config;
        }

        private static WeaponConfigSO CreateOrLoadShotgunConfig()
        {
            WeaponConfigSO config = AssetDatabase.LoadAssetAtPath<WeaponConfigSO>(ShotgunConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<WeaponConfigSO>();
                AssetDatabase.CreateAsset(config, ShotgunConfigPath);
            }

            config.weaponId = "hunting_shotgun_12g";
            config.displayName = "Fusil de Chasse (2 Coups)";
            config.isBreakActionShotgun = true;
            config.magazineSize = 2;
            config.pelletCount = 5;
            config.shotsPerSecond = 2.6f;
            config.reloadDurationSeconds = 1.75f;
            config.damagePerShot = 50;
            config.maxRangeMeters = 45f;
            config.recoilKickback = 0.065f;
            config.recoilPitchDegrees = 14.5f;
            config.recoilRecoverySpeed = 10f;
            config.slideBlowbackDistance = 0f;
            config.muzzleFlashDuration = 0.075f;
            config.swayPositionAmount = 0.014f;
            config.swaySmoothSpeed = 7f;
            config.beamColor = new Color(1.0f, 0.72f, 0.25f, 1f);
            config.beamWidth = 0.012f;
            config.beamDuration = 0.055f;
            config.audioVolume = 0.98f;
            config.pitchVariance = 0.04f;

            // Real CC0 Winchester Model 12 12-gauge shotgun WAVs
            config.fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Shotgun_Fire.wav");
            config.dryFireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Shotgun_DryFire.wav");
            config.reloadStartClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Shotgun_Open.wav");
            config.reloadMagInClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Shotgun_LoadShells.wav");
            config.reloadCompleteClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Shotgun_Close.wav");

            EditorUtility.SetDirty(config);
            Debug.Log($"[Phase1AutoBuilder] Configured Hunting Shotgun '{config.displayName}' (2 shots, fire={config.fireClip != null}, open={config.reloadStartClip != null}, load={config.reloadMagInClip != null}, close={config.reloadCompleteClip != null}).");
            return config;
        }

        private static WeaponConfigSO CreateOrLoadRifleConfig()
        {
            WeaponConfigSO config = AssetDatabase.LoadAssetAtPath<WeaponConfigSO>(RifleConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<WeaponConfigSO>();
                AssetDatabase.CreateAsset(config, RifleConfigPath);
            }

            config.weaponId = "uzi_smg_9mm";
            config.displayName = "UZI 9mm";
            config.isBreakActionShotgun = false;
            config.supportsFireModeSwitch = true;
            config.defaultAutomatic = true;
            config.magazineSize = 32;
            config.shotsPerSecond = 11.0f;
            config.reloadDurationSeconds = 1.45f;
            config.damagePerShot = 26;
            config.maxRangeMeters = 60f;
            config.recoilKickback = 0.024f;
            config.recoilPitchDegrees = 4.2f;
            config.recoilRecoverySpeed = 20f;
            config.slideBlowbackDistance = 0.022f;
            config.muzzleFlashDuration = 0.040f;
            config.swayPositionAmount = 0.011f;
            config.swaySmoothSpeed = 9f;
            config.beamColor = new Color(1.0f, 0.84f, 0.36f, 1f);
            config.beamWidth = 0.007f;
            config.beamDuration = 0.038f;
            config.audioVolume = 0.90f;
            config.pitchVariance = 0.06f;
            config.basePitch = 1.0f;
            config.fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Uzi_Fire.wav");
            config.dryFireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_DryFire.wav");
            config.reloadStartClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_MagOut.wav");
            config.reloadMagInClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_MagIn.wav");
            config.reloadCompleteClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_SlideRack.wav");

            EditorUtility.SetDirty(config);
            Debug.Log($"[Phase1AutoBuilder] Configured UZI 9mm (fire={config.fireClip != null}).");
            return config;
        }

        private static WeaponConfigSO CreateOrLoadAK47Config()
        {
            const string akPath = "Assets/_Project/Config/Weapons/Weapon_AK47.asset";
            WeaponConfigSO config = AssetDatabase.LoadAssetAtPath<WeaponConfigSO>(akPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<WeaponConfigSO>();
                AssetDatabase.CreateAsset(config, akPath);
            }

            config.weaponId = "ak47_rifle_762";
            config.displayName = "AK-47";
            config.isBreakActionShotgun = false;
            config.supportsFireModeSwitch = true;
            config.defaultAutomatic = true;
            config.magazineSize = 30;
            config.shotsPerSecond = 8.2f;
            config.reloadDurationSeconds = 1.70f;
            config.damagePerShot = 48;
            config.maxRangeMeters = 85f;
            config.recoilKickback = 0.044f;
            config.recoilPitchDegrees = 7.2f;
            config.recoilRecoverySpeed = 15f;
            config.slideBlowbackDistance = 0.036f;
            config.muzzleFlashDuration = 0.052f;
            config.swayPositionAmount = 0.010f;
            config.swaySmoothSpeed = 8f;
            config.beamColor = new Color(1.0f, 0.56f, 0.14f, 1f);
            config.beamWidth = 0.009f;
            config.beamDuration = 0.048f;
            config.audioVolume = 0.98f;
            config.pitchVariance = 0.05f;
            config.basePitch = 1.0f;
            config.fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_AK47_Fire.wav");
            config.dryFireClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_DryFire.wav");
            config.reloadStartClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_MagOut.wav");
            config.reloadMagInClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_MagIn.wav");
            config.reloadCompleteClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioWeaponsFolder}/SFX_Pistol_SlideRack.wav");

            EditorUtility.SetDirty(config);
            Debug.Log($"[Phase1AutoBuilder] Configured AK-47 (fire={config.fireClip != null}).");
            return config;
        }

        private static void ConfigureURPRenderersForAR()
        {
            string[] rendererGuids = AssetDatabase.FindAssets("t:UniversalRendererData");
            foreach (string guid in rendererGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (rendererData == null)
                {
                    continue;
                }

                // Disable Depth Priming for mobile AR reliability
                SerializedObject so = new SerializedObject(rendererData);
                SerializedProperty depthPrimingProp = so.FindProperty("m_DepthPrimingMode");
                if (depthPrimingProp != null)
                {
                    depthPrimingProp.intValue = (int)DepthPrimingMode.Disabled;
                }

                bool hasARFeature = rendererData.rendererFeatures.Any(f => f is ARBackgroundRendererFeature);
                if (!hasARFeature)
                {
                    ARBackgroundRendererFeature feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                    feature.name = "ARBackgroundRendererFeature";
                    AssetDatabase.AddObjectToAsset(feature, rendererData);

                    SerializedProperty featuresProp = so.FindProperty("m_RendererFeatures");
                    SerializedProperty featureMapProp = so.FindProperty("m_RendererFeatureMap");
                    if (featuresProp != null)
                    {
                        int idx = featuresProp.arraySize;
                        featuresProp.InsertArrayElementAtIndex(idx);
                        featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = feature;

                        if (featureMapProp != null)
                        {
                            featureMapProp.InsertArrayElementAtIndex(idx);
                            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId))
                            {
                                featureMapProp.GetArrayElementAtIndex(idx).longValue = localId;
                            }
                        }
                    }

                    Debug.Log($"[Phase1AutoBuilder] Added ARBackgroundRendererFeature to {path}");
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                rendererData.SetDirty();
                EditorUtility.SetDirty(rendererData);
            }

            // Ensure Mobile URP asset is active on GraphicsSettings if present
            UniversalRenderPipelineAsset mobileRP = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (mobileRP != null)
            {
                GraphicsSettings.defaultRenderPipeline = mobileRP;
                Debug.Log("[Phase1AutoBuilder] Set GraphicsSettings.defaultRenderPipeline = Mobile_RPAsset");
            }
        }

        private static void ConfigureAndroidExternalToolsIfNeeded()
        {
            string embeddedAndroidDir = Path.Combine(
                Path.GetDirectoryName(EditorApplication.applicationPath) ?? "",
                "Data", "PlaybackEngines", "AndroidPlayer");

            string embeddedSdk = Path.Combine(embeddedAndroidDir, "SDK");
            string embeddedJdk = Path.Combine(embeddedAndroidDir, "OpenJDK");
            string embeddedNdk = Path.Combine(embeddedAndroidDir, "NDK");

            if (Directory.Exists(Path.Combine(embeddedSdk, "platforms")))
            {
                AndroidExternalToolsSettings.sdkRootPath = string.Empty;
            }
            else
            {
                string localSdk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Android", "Sdk");
                if (Directory.Exists(localSdk))
                {
                    AndroidExternalToolsSettings.sdkRootPath = localSdk;
                }
            }

            if (Directory.Exists(embeddedJdk))
            {
                AndroidExternalToolsSettings.jdkRootPath = string.Empty;
            }

            if (Directory.Exists(embeddedNdk))
            {
                AndroidExternalToolsSettings.ndkRootPath = string.Empty;
            }

            Debug.Log($"[Phase1AutoBuilder] Android External Tools -> SDK='{AndroidExternalToolsSettings.sdkRootPath}', NDK='{AndroidExternalToolsSettings.ndkRootPath}', JDK='{AndroidExternalToolsSettings.jdkRootPath}'");
        }

        private static void ConfigureAndroidPlayerSettings()
        {
            PlayerSettings.companyName = "HackOeil";
            PlayerSettings.productName = "WildShot AR";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.arlasertag.prototype");
            PlayerSettings.bundleVersion = "1.0.6";
            PlayerSettings.Android.bundleVersionCode = 39;

            // Android API 26 (Android 8.0) supports ARCore + native VibrationEffect
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

            // IL2CPP + ARM64 (required by ARCore & Google Play)
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // OpenGLES3 is universally compatible with ARCore across Android devices
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });

            // Landscape orientation for mobile FPS controls
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            // Keep Unity serialization text-based for version control & future Fusion 2 compatibility
            EditorSettings.serializationMode = SerializationMode.ForceText;

            ConfigureAndroidAppIcons();

            Debug.Log("[Phase1AutoBuilder] Configured Android Player Settings (IL2CPP, ARM64, OpenGLES3, API 26+, Landscape).");
        }

        private static void ConfigureAndroidAppIcons()
        {
            TextureImporter imp = AssetImporter.GetAtPath(AppIconPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Default;
                imp.npotScale = TextureImporterNPOTScale.None;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.isReadable = true;
                imp.maxTextureSize = 1024;
                imp.SaveAndReimport();
            }

            Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (iconTex == null)
            {
                Debug.LogWarning($"[Phase1AutoBuilder] App icon not found at {AppIconPath}");
                return;
            }

            // Set Default Application Icon
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Application);

            // Set Android Adaptive Icon (API 26+): full-bleed background + transparent foreground (prevents parallax double-vision)
            const string fgPath = "Assets/_Project/Art/UI/AppIcon_TransparentFg.png";
            TextureImporter fgImp = AssetImporter.GetAtPath(fgPath) as TextureImporter;
            if (fgImp != null)
            {
                fgImp.textureType = TextureImporterType.Default;
                fgImp.mipmapEnabled = false;
                fgImp.alphaIsTransparency = true;
                fgImp.isReadable = true;
                fgImp.SaveAndReimport();
            }
            Texture2D transparentFg = AssetDatabase.LoadAssetAtPath<Texture2D>(fgPath);

            PlatformIcon[] adaptiveSlots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            if (adaptiveSlots != null && adaptiveSlots.Length > 0)
            {
                for (int i = 0; i < adaptiveSlots.Length; i++)
                {
                    adaptiveSlots[i].SetTextures(new[] { iconTex, transparentFg != null ? transparentFg : iconTex });
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive, adaptiveSlots);
            }

            Debug.Log($"[Phase1AutoBuilder] Configured Android Default, Round & Adaptive App Icons from {AppIconPath}.");
        }

        private static void ConfigureARCoreXRManagement()
        {
            BuildTargetGroup targetGroup = BuildTargetGroup.Android;

            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget buildTargetSettings)
                || buildTargetSettings == null)
            {
                const string settingsAssetPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";
                buildTargetSettings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(settingsAssetPath);
                if (buildTargetSettings == null)
                {
                    buildTargetSettings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(buildTargetSettings, settingsAssetPath);
                }

                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, buildTargetSettings, true);
            }

            XRGeneralSettings androidSettings = buildTargetSettings.SettingsForBuildTarget(targetGroup);
            if (androidSettings == null)
            {
                androidSettings = ScriptableObject.CreateInstance<XRGeneralSettings>();
                androidSettings.name = "Android XR General Settings";
                AssetDatabase.AddObjectToAsset(androidSettings, buildTargetSettings);
                buildTargetSettings.SetSettingsForBuildTarget(targetGroup, androidSettings);
            }

            if (androidSettings.Manager == null)
            {
                XRManagerSettings managerSettings = ScriptableObject.CreateInstance<XRManagerSettings>();
                managerSettings.name = "Android XR Manager Settings";
                AssetDatabase.AddObjectToAsset(managerSettings, androidSettings);
                androidSettings.Manager = managerSettings;
            }

            androidSettings.InitManagerOnStart = true;

            const string arCoreLoaderType = "UnityEngine.XR.ARCore.ARCoreLoader";
            bool alreadyAssigned = androidSettings.Manager.activeLoaders.Any(l => l != null && l.GetType().FullName == arCoreLoaderType);
            if (!alreadyAssigned)
            {
                bool assigned = XRPackageMetadataStore.AssignLoader(androidSettings.Manager, arCoreLoaderType, targetGroup);
                if (!assigned)
                {
                    Debug.LogError("[Phase1AutoBuilder] Failed to assign ARCoreLoader via XRPackageMetadataStore!");
                }
                else
                {
                    Debug.Log("[Phase1AutoBuilder] Successfully assigned ARCoreLoader to Android XR Management.");
                }
            }
            else
            {
                Debug.Log("[Phase1AutoBuilder] ARCoreLoader already assigned for Android.");
            }

            EditorUtility.SetDirty(androidSettings.Manager);
            EditorUtility.SetDirty(androidSettings);
            EditorUtility.SetDirty(buildTargetSettings);

            // Set ARCore Depth API to Optional so all ARCore phones (even without Depth API) can install the APK
            if (ARCoreSettings.currentSettings != null)
            {
                ARCoreSettings.currentSettings.requirement = ARCoreSettings.Requirement.Required;
                ARCoreSettings.currentSettings.depth = ARCoreSettings.Requirement.Optional;
                EditorUtility.SetDirty(ARCoreSettings.currentSettings);
                Debug.Log("[Phase1AutoBuilder] ARCoreSettings configured: ARCore=Required, Depth=Optional.");
            }
        }

        private static void BuildPhase1Scene(
            WeaponConfigSO pistolConfig,
            WeaponConfigSO shotgunConfig,
            WeaponConfigSO rifleConfig,
            WeaponConfigSO ak47Config,
            GameObject playerAvatarPrefab,
            NetworkPrefabsList networkPrefabsList,
            XRReferenceImageLibrary markerLibrary,
            ModelAsset personModel)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Directional Light for stylized 3D blaster visibility
            GameObject lightGo = new GameObject("Directional Light");
            Light dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1f, 0.98f, 0.95f);
            dirLight.intensity = 1.25f;
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

            // 2. AR Session (starts disabled; ARManager activates it after safety disclaimer + permission)
            GameObject arSessionGo = new GameObject("AR Session");
            ARSession arSession = arSessionGo.AddComponent<ARSession>();
            arSessionGo.AddComponent<ARInputManager>();
            arSession.enabled = false;

            // 3. XR Origin (Mobile AR) + Main Camera + ARTrackedImageManager
            // Rear camera components start disabled so launch, menus & Solo 3D NEVER trigger Android Camera permission!
            GameObject xrOriginGo = CreateMobileXROrigin(markerLibrary, out XROrigin xrOrigin, out Camera arCamera,
                out ARCameraManager arCameraManager, out ARCameraBackground arCameraBackground, out ARTrackedImageManager trackedImageManager);
            if (arCameraManager != null) arCameraManager.enabled = false;
            if (arCameraBackground != null) arCameraBackground.enabled = false;

            // 4. First-person 3D Pistol Rig child of AR Main Camera + Camera-locked Fill Light
            GameObject fillLightGo = new GameObject("WeaponFillLight");
            fillLightGo.transform.SetParent(arCamera.transform, false);
            fillLightGo.transform.localPosition = new Vector3(-0.18f, 0.25f, 0.10f);
            Light fillLight = fillLightGo.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.color = new Color(0.95f, 0.97f, 1.0f);
            fillLight.intensity = 1.15f;
            fillLight.range = 1.6f;

            GameObject weaponRigGo = new GameObject("WeaponRig");
            weaponRigGo.transform.SetParent(arCamera.transform, false);
            FirstPersonWeaponRig weaponRig = weaponRigGo.AddComponent<FirstPersonWeaponRig>();
            SetupFirstPersonPistolModel(weaponRigGo, weaponRig);
            SetupFirstPersonShotgunModel(weaponRigGo, weaponRig);

            // 5. Core Managers Hierarchy
            GameObject managersRoot = new GameObject("--- MANAGERS ---");

            GameObject gameManagerGo = new GameObject("GameManager");
            gameManagerGo.transform.SetParent(managersRoot.transform, false);
            GameManager gameManager = gameManagerGo.AddComponent<GameManager>();

            GameObject arManagerGo = new GameObject("ARManager");
            arManagerGo.transform.SetParent(managersRoot.transform, false);
            ARManager arManager = arManagerGo.AddComponent<ARManager>();

            GameObject sharedSpaceGo = new GameObject("SharedSpaceManager");
            sharedSpaceGo.transform.SetParent(managersRoot.transform, false);
            SharedSpaceManager sharedSpaceManager = sharedSpaceGo.AddComponent<SharedSpaceManager>();

            // NetworkManager must live at scene root for DontDestroyOnLoad in Netcode for GameObjects 2.x
            GameObject networkRootGo = new GameObject("NetworkManager");
            NetworkManager unityNetManager = networkRootGo.AddComponent<NetworkManager>();
            UnityTransport unityTransport = networkRootGo.AddComponent<UnityTransport>();
            LanSessionDiscovery lanDiscovery = networkRootGo.AddComponent<LanSessionDiscovery>();
            ARNetworkManager arNetworkManager = networkRootGo.AddComponent<ARNetworkManager>();

            unityNetManager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = unityTransport,
                PlayerPrefab = playerAvatarPrefab,
                EnableSceneManagement = false
            };
            if (networkPrefabsList != null)
            {
                unityNetManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(networkPrefabsList);
            }

            GameObject playerManagerGo = new GameObject("PlayerManager");
            playerManagerGo.transform.SetParent(managersRoot.transform, false);
            PlayerManager playerManager = playerManagerGo.AddComponent<PlayerManager>();

            GameObject detectionManagerGo = new GameObject("PlayerDetectionManager");
            detectionManagerGo.transform.SetParent(managersRoot.transform, false);
            PlayerDetectionManager detectionManager = detectionManagerGo.AddComponent<PlayerDetectionManager>();

            GameObject healthManagerGo = new GameObject("HealthManager");
            healthManagerGo.transform.SetParent(managersRoot.transform, false);
            HealthManager healthManager = healthManagerGo.AddComponent<HealthManager>();
            CombatAudioController combatAudio = healthManagerGo.AddComponent<CombatAudioController>();

            GameObject duckHuntGo = new GameObject("DuckHuntManager");
            duckHuntGo.transform.SetParent(managersRoot.transform, false);
            DuckHuntManager duckHuntManager = duckHuntGo.AddComponent<DuckHuntManager>();
            DuckHuntAudioController duckHuntAudio = duckHuntGo.AddComponent<DuckHuntAudioController>();
            DuckHuntEnvironmentController duckHuntEnvController = duckHuntGo.AddComponent<DuckHuntEnvironmentController>();

            GameObject ballTrapGo = new GameObject("BallTrapManager");
            ballTrapGo.transform.SetParent(managersRoot.transform, false);
            BallTrapManager ballTrapManager = ballTrapGo.AddComponent<BallTrapManager>();

            GameObject shootingRangeGo = new GameObject("ShootingRangeManager");
            shootingRangeGo.transform.SetParent(managersRoot.transform, false);
            ShootingRangeManager shootingRangeManager = shootingRangeGo.AddComponent<ShootingRangeManager>();

            GameObject weaponManagerGo = new GameObject("WeaponManager");
            weaponManagerGo.transform.SetParent(managersRoot.transform, false);
            WeaponManager weaponManager = weaponManagerGo.AddComponent<WeaponManager>();
            WeaponAudioController weaponAudio = weaponManagerGo.AddComponent<WeaponAudioController>();
            LaserBeamVFX laserBeamVfx = weaponManagerGo.AddComponent<LaserBeamVFX>();

            GameObject shootingManagerGo = new GameObject("ShootingManager");
            shootingManagerGo.transform.SetParent(managersRoot.transform, false);
            ShootingManager shootingManager = shootingManagerGo.AddComponent<ShootingManager>();

            GameObject hapticManagerGo = new GameObject("HapticManager");
            hapticManagerGo.transform.SetParent(managersRoot.transform, false);
            HapticManager hapticManager = hapticManagerGo.AddComponent<HapticManager>();

            GameObject uiManagerGo = new GameObject("UIManager");
            uiManagerGo.transform.SetParent(managersRoot.transform, false);
            UIManager uiManager = uiManagerGo.AddComponent<UIManager>();

            GameObject ambientAudioGo = new GameObject("AmbientAudioManager");
            ambientAudioGo.transform.SetParent(managersRoot.transform, false);
            AmbientAudioManager ambientAudio = ambientAudioGo.AddComponent<AmbientAudioManager>();

            GameObject settingsManagerGo = new GameObject("SettingsManager");
            settingsManagerGo.transform.SetParent(managersRoot.transform, false);
            SettingsManager settingsManager = settingsManagerGo.AddComponent<SettingsManager>();

            GameObject cardboardVrGo = new GameObject("CardboardVRManager");
            cardboardVrGo.transform.SetParent(managersRoot.transform, false);
            CardboardVRRig cardboardVRRig = cardboardVrGo.AddComponent<CardboardVRRig>();
            CardboardMagnetInput cardboardMagnetInput = cardboardVrGo.AddComponent<CardboardMagnetInput>();

            // 6. Wire Manager SerializedFields
            WireSerializedFields(arManager, new Dictionary<string, UnityEngine.Object>
            {
                { "arSession", arSession },
                { "xrOrigin", xrOrigin },
                { "arCameraManager", arCameraManager },
                { "arCameraBackground", arCameraBackground }
            });

            WireSerializedFields(weaponManager, new Dictionary<string, UnityEngine.Object>
            {
                { "defaultWeaponConfig", pistolConfig },
                { "soloShotgunConfig", shotgunConfig },
                { "pulseRifleConfig", rifleConfig },
                { "ak47RifleConfig", ak47Config },
                { "weaponRig", weaponRig },
                { "audioController", weaponAudio },
                { "laserBeamVfx", laserBeamVfx }
            });

            WireSerializedFields(arNetworkManager, new Dictionary<string, UnityEngine.Object>
            {
                { "unityNetworkManager", unityNetManager },
                { "unityTransport", unityTransport },
                { "lanDiscovery", lanDiscovery }
            });

            WireSerializedFields(sharedSpaceManager, new Dictionary<string, UnityEngine.Object>
            {
                { "trackedImageManager", trackedImageManager }
            });

            ConfigureDuckHuntManagerAssets(duckHuntManager, arManager, hapticManager, duckHuntAudio, duckHuntEnvController);

            WireSerializedFields(ballTrapManager, new Dictionary<string, UnityEngine.Object>
            {
                { "arManager", arManager },
                { "hapticManager", hapticManager },
                { "environmentController", duckHuntEnvController }
            });

            WireSerializedFields(shootingRangeManager, new Dictionary<string, UnityEngine.Object>
            {
                { "arManager", arManager },
                { "hapticManager", hapticManager },
                { "weaponManager", weaponManager },
                { "environmentController", duckHuntEnvController }
            });

            WireSerializedFields(detectionManager, new Dictionary<string, UnityEngine.Object>
            {
                { "arManager", arManager },
                { "sharedSpaceManager", sharedSpaceManager },
                { "playerManager", playerManager },
                { "personDetectionModel", personModel }
            });

            WireSerializedFields(shootingManager, new Dictionary<string, UnityEngine.Object>
            {
                { "arManager", arManager },
                { "sharedSpaceManager", sharedSpaceManager },
                { "weaponManager", weaponManager },
                { "detectionManager", detectionManager },
                { "duckHuntManager", duckHuntManager },
                { "ballTrapManager", ballTrapManager },
                { "shootingRangeManager", shootingRangeManager }
            });

            WireSerializedFields(ambientAudio, new Dictionary<string, UnityEngine.Object>
            {
                { "menuThemeClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioAmbientFolder}/AMB_MenuTheme.wav") },
                { "forestAmbientClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioAmbientFolder}/AMB_Forest.mp3") },
                { "fieldsAmbientClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioAmbientFolder}/AMB_Fields.mp3") },
                { "lakeAmbientClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioAmbientFolder}/AMB_Lake.mp3") },
                { "uiClickClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioAmbientFolder}/SFX_UI_Click.wav") },
                { "uiConfirmClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioAmbientFolder}/SFX_UI_Confirm.wav") },
                { "uiBackClip", AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioAmbientFolder}/SFX_UI_Back.wav") }
            });

            WireSerializedFields(settingsManager, new Dictionary<string, UnityEngine.Object>
            {
                { "ambientAudio", ambientAudio },
                { "envController", duckHuntEnvController },
                { "hapticManager", hapticManager }
            });

            WireSerializedFields(gameManager, new Dictionary<string, UnityEngine.Object>
            {
                { "arManager", arManager },
                { "sharedSpaceManager", sharedSpaceManager },
                { "networkManager", arNetworkManager },
                { "lanDiscovery", lanDiscovery },
                { "playerManager", playerManager },
                { "detectionManager", detectionManager },
                { "healthManager", healthManager },
                { "combatAudio", combatAudio },
                { "duckHuntManager", duckHuntManager },
                { "duckHuntEnvironmentController", duckHuntEnvController },
                { "ballTrapManager", ballTrapManager },
                { "shootingRangeManager", shootingRangeManager },
                { "weaponManager", weaponManager },
                { "shootingManager", shootingManager },
                { "uiManager", uiManager },
                { "hapticManager", hapticManager },
                { "ambientAudio", ambientAudio },
                { "settingsManager", settingsManager },
                { "cardboardVRRig", cardboardVRRig },
                { "cardboardMagnetInput", cardboardMagnetInput }
            });

            // 7. Build Harmonized AAA Main Menu + Lobby + Mobile FPS HUD + Publisher Intro Video Splash (HackOeil.mp4)
            VideoClip splashClip = LoadSplashVideoClip();
            Phase1UiThemeBuilder.BuildHarmonizedMobileUI(uiManager, detectionManager, FindDefaultTMPFont(), splashClip);
            Debug.Log($"[Phase1AutoBuilder] Splash Video wired: {SplashVideoPath} (loaded={splashClip != null}).");

            // 8. Save scene & update Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log($"[Phase1AutoBuilder] Saved scene to {ScenePath} and registered in Build Settings.");
        }

        private static void ConfigureDuckHuntManagerAssets(
            DuckHuntManager duckHuntManager,
            ARManager arManager,
            HapticManager hapticManager,
            DuckHuntAudioController duckAudio,
            DuckHuntEnvironmentController envController)
        {
            GameObject duckObj = AssetDatabase.LoadAssetAtPath<GameObject>(DuckObjPath);

            // Wire authentic CC0 duck quack MP3 onto DuckHuntAudioController
            AudioClip realQuack = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDucksFolder}/SFX_Duck_Quack_1.mp3");
            WireSerializedFields(duckAudio, new Dictionary<string, UnityEngine.Object>
            {
                { "realQuackClip", realQuack }
            });

            WireSerializedFields(envController, new Dictionary<string, UnityEngine.Object>
            {
                { "arManager", arManager }
            });

            // Build & wire 100% 3D Realistic Forest Asset Pack (360° Sky + Slow Clouds + Poly Haven CC0 Vegetation & Conifers!)
            WireRealisticForestAssetPack(envController);

            Material matBodyBrown = CreateOrUpdatePbrMaterial("Mat_DuckBodyBrown", new Color(0.54f, 0.37f, 0.23f, 1f), 0.05f, 0.35f, false);
            Material matHeadGreen = CreateOrUpdatePbrMaterial("Mat_DuckHeadGreen", new Color(0.06f, 0.56f, 0.30f, 1f), 0.25f, 0.65f, false);
            Material matHeadBlue = CreateOrUpdatePbrMaterial("Mat_DuckHeadBlue", new Color(0.10f, 0.45f, 0.92f, 1f), 0.28f, 0.68f, false);
            Material matGolden = CreateOrUpdatePbrMaterial("Mat_DuckGolden", new Color(1.0f, 0.80f, 0.14f, 1f), 0.85f, 0.78f, true, 0.55f);
            Material matWhite = CreateOrUpdatePbrMaterial("Mat_DuckWhite", new Color(0.95f, 0.95f, 0.96f, 1f), 0.02f, 0.30f, false);
            Material matBeakOrange = CreateOrUpdatePbrMaterial("Mat_DuckBeakOrange", new Color(1.0f, 0.54f, 0.08f, 1f), 0.05f, 0.45f, false);
            Material matEyeDark = CreateOrUpdatePbrMaterial("Mat_DuckEyeDark", new Color(0.04f, 0.04f, 0.05f, 1f), 0.10f, 0.85f, false);
            Material matWingBrown = CreateOrUpdatePbrMaterial("Mat_DuckWingBrown", new Color(0.42f, 0.28f, 0.18f, 1f), 0.05f, 0.32f, false);
            Material matWingBlue = CreateOrUpdatePbrMaterial("Mat_DuckWingBlue", new Color(0.15f, 0.56f, 0.95f, 1f), 0.18f, 0.55f, false);
            Material matCrimson = CreateOrUpdatePbrMaterial("Mat_DuckCrimson", new Color(0.88f, 0.12f, 0.18f, 1f), 0.22f, 0.62f, true, 0.22f);
            Material matRavenDark = CreateOrUpdatePbrMaterial("Mat_DuckRavenDark", new Color(0.08f, 0.07f, 0.12f, 1f), 0.35f, 0.55f, false);
            Material matEyeRedGlow = CreateOrUpdatePbrMaterial("Mat_DuckEyeRedGlow", new Color(1.0f, 0.14f, 0.10f, 1f), 0.0f, 0.6f, true, 2.8f);

            WireSerializedFields(duckHuntManager, new Dictionary<string, UnityEngine.Object>
            {
                { "arManager", arManager },
                { "hapticManager", hapticManager },
                { "audioController", duckAudio },
                { "environmentController", envController },
                { "duckModelAsset", duckObj },
                { "matBodyBrown", matBodyBrown },
                { "matHeadGreen", matHeadGreen },
                { "matHeadBlue", matHeadBlue },
                { "matGolden", matGolden },
                { "matWhite", matWhite },
                { "matBeakOrange", matBeakOrange },
                { "matEyeDark", matEyeDark },
                { "matWingBrown", matWingBrown },
                { "matWingBlue", matWingBlue },
                { "matCrimson", matCrimson },
                { "matRavenDark", matRavenDark },
                { "matEyeRedGlow", matEyeRedGlow }
            });

            Debug.Log($"[Phase1AutoBuilder] Configured DuckHuntManager (duck={duckObj != null}, realQuack={realQuack != null}).");
        }

        private static Texture2D LoadScenicTexture(string assetPath)
        {
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                bool changed = false;
                if (imp.wrapMode != TextureWrapMode.Clamp) { imp.wrapMode = TextureWrapMode.Clamp; changed = true; }
                if (imp.maxTextureSize < 2048) { imp.maxTextureSize = 2048; changed = true; }
                if (changed) imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static VideoClip LoadSplashVideoClip()
        {
            VideoClipImporter vImp = AssetImporter.GetAtPath(SplashVideoPath) as VideoClipImporter;
            if (vImp != null)
            {
                bool changed = false;
                if (vImp.keepAlpha) { vImp.keepAlpha = false; changed = true; }
                VideoImporterTargetSettings androidSettings = vImp.GetTargetSettings("Android");
                if (androidSettings != null && androidSettings.enableTranscoding)
                {
                    androidSettings.enableTranscoding = false;
                    vImp.SetTargetSettings("Android", androidSettings);
                    changed = true;
                }
                if (changed) vImp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<VideoClip>(SplashVideoPath);
        }

        private static Texture2D ImportForestTexture(string fileName, bool isNormalMap, bool hasAlpha, bool repeatWrap = true)
        {
            string path = $"{Forest3DTexturesFolder}/{fileName}";
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool changed = false;
                TextureImporterType desiredType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != desiredType) { imp.textureType = desiredType; changed = true; }
                if (!isNormalMap && imp.alphaIsTransparency != hasAlpha) { imp.alphaIsTransparency = hasAlpha; changed = true; }
                TextureWrapMode wrap = repeatWrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (imp.wrapMode != wrap) { imp.wrapMode = wrap; changed = true; }
                if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; changed = true; }
                if (imp.maxTextureSize > 1024) { imp.maxTextureSize = 1024; changed = true; }
                if (changed) imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material CreateOrUpdateUrpTexturedMaterial(
            string matName,
            Texture2D albedo,
            Texture2D normalMap,
            Color tint,
            float smoothness,
            bool alphaClip,
            float alphaCutoff = 0.35f,
            bool doubleSided = false)
        {
            string path = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", alphaClip ? 0f : 1f);

            if (normalMap != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normalMap);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.9f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.DisableKeyword("_NORMALMAP");
            }

            if (alphaClip)
            {
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", alphaCutoff);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)RenderQueue.Geometry;
            }

            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", doubleSided ? 0f : 2f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void WireRealisticForestAssetPack(DuckHuntEnvironmentController envController)
        {
            // 1. Custom 360° Atmospheric Sky + Ultra-Slow Clouds Material
            string skyMatPath = $"{MaterialsFolder}/Mat_ForestSky360.mat";
            Shader skyShader = Shader.Find("ARFPS/RealisticForestSky");
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyMatPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, skyMatPath);
            }
            else if (skyShader != null)
            {
                skyMat.shader = skyShader;
            }
            EditorUtility.SetDirty(skyMat);

            // 2. Custom Dual-Blended Poly Haven 3D Forest Terrain Material (Grass Clearing + Mossy Forest Floor)
            Texture2D grassGroundDiff = ImportForestTexture("grass_ground_diff.jpg", false, false, true);
            Texture2D grassGroundNor = ImportForestTexture("grass_ground_nor_gl.jpg", true, false, true);
            Texture2D forestFloorDiff = ImportForestTexture("forrest_ground_01_diff.jpg", false, false, true);
            Texture2D forestFloorNor = ImportForestTexture("forrest_ground_01_nor_gl.jpg", true, false, true);

            string groundMatPath = $"{MaterialsFolder}/Mat_ForestGround3D.mat";
            Shader groundShader = Shader.Find("ARFPS/RealisticForestGround");
            Material groundMat = AssetDatabase.LoadAssetAtPath<Material>(groundMatPath);
            if (groundMat == null)
            {
                groundMat = new Material(groundShader);
                AssetDatabase.CreateAsset(groundMat, groundMatPath);
            }
            else if (groundShader != null)
            {
                groundMat.shader = groundShader;
            }
            groundMat.SetTexture("_GrassMap", grassGroundDiff);
            groundMat.SetTexture("_GrassNormal", grassGroundNor);
            groundMat.SetTexture("_ForestMap", forestFloorDiff);
            groundMat.SetTexture("_ForestNormal", forestFloorNor);
            groundMat.SetFloat("_TileScale", 28f);
            EditorUtility.SetDirty(groundMat);

            // 3. Real Poly Haven Scanned Bark & Foliage Materials (GPU Instanced, Alpha-Clipped, Double-Sided!)
            Material firBarkMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_FirBark",
                ImportForestTexture("fir_tree_01_bark_diff.jpg", false, false, true),
                ImportForestTexture("fir_tree_01_bark_nor_gl.jpg", true, false, true),
                new Color(0.95f, 0.92f, 0.88f, 1f), 0.14f, alphaClip: false);

            Material firFoliageMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_FirFoliage",
                ImportForestTexture("FirBough_Card_RGBA.png", false, true, false),
                null,
                new Color(0.92f, 0.98f, 0.88f, 1f), 0.12f, alphaClip: true, alphaCutoff: 0.34f, doubleSided: true);

            Material pineBarkMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_PineBark",
                ImportForestTexture("pine_tree_01_bark_diff.jpg", false, false, true),
                ImportForestTexture("pine_tree_01_bark_nor_gl.jpg", true, false, true),
                new Color(0.96f, 0.90f, 0.84f, 1f), 0.14f, alphaClip: false);

            Material pineFoliageMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_PineFoliage",
                ImportForestTexture("PineBough_Card_RGBA.png", false, true, false),
                null,
                new Color(0.94f, 0.98f, 0.90f, 1f), 0.12f, alphaClip: true, alphaCutoff: 0.34f, doubleSided: true);

            Material fernMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_Fern",
                ImportForestTexture("fern_02_albedo_rgba.png", false, true, false),
                ImportForestTexture("fern_02_nor_gl.jpg", true, false, false),
                new Color(0.94f, 1.0f, 0.90f, 1f), 0.16f, alphaClip: true, alphaCutoff: 0.35f, doubleSided: true);

            Material grassMedMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_GrassMed",
                ImportForestTexture("grass_medium_02_albedo_rgba.png", false, true, false),
                ImportForestTexture("grass_medium_02_nor_gl.jpg", true, false, false),
                new Color(0.95f, 1.0f, 0.90f, 1f), 0.14f, alphaClip: true, alphaCutoff: 0.32f, doubleSided: true);

            Material grassBermMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_GrassBermuda",
                ImportForestTexture("grass_bermuda_01_albedo_rgba.png", false, true, false),
                ImportForestTexture("grass_bermuda_01_nor_gl.jpg", true, false, false),
                new Color(0.92f, 0.98f, 0.88f, 1f), 0.14f, alphaClip: true, alphaCutoff: 0.32f, doubleSided: true);

            Material shrubMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_Shrub",
                ImportForestTexture("shrub_03_albedo_rgba.png", false, true, false),
                ImportForestTexture("shrub_03_nor_gl.jpg", true, false, false),
                new Color(0.92f, 0.98f, 0.88f, 1f), 0.15f, alphaClip: true, alphaCutoff: 0.35f, doubleSided: true);

            Material rockMossMat = CreateOrUpdateUrpTexturedMaterial("Mat_Forest_RockMoss",
                ImportForestTexture("rock_moss_set_01_diff.jpg", false, false, true),
                ImportForestTexture("rock_moss_set_01_nor_gl.jpg", true, false, true),
                Color.white, 0.22f, alphaClip: false);

            // 4. Load 3D Tree OBJs & Poly Haven CC0 FBX Foliage Models
            GameObject treeFirTall = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/Tree_AlpineFir_Tall.obj");
            GameObject treeSpruceDense = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/Tree_Spruce_Dense.obj");
            GameObject treeScotsPine = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/Tree_ScotsPine.obj");
            GameObject fernFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/fern_02.fbx");
            GameObject grassMedFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/grass_medium_02.fbx");
            GameObject grassBermFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/grass_bermuda_01.fbx");
            GameObject shrubFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/shrub_03.fbx");
            GameObject rockFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Forest3DModelsFolder}/rock_moss_set_01.fbx");

            // Wire struct fields cleanly via SerializedObject
            SerializedObject so = new SerializedObject(envController);
            SerializedProperty pack = so.FindProperty("realisticForestAssets");
            if (pack != null)
            {
                SetSubProp(pack, "skyDomeMaterial", skyMat);
                SetSubProp(pack, "groundMaterial", groundMat);
                SetSubProp(pack, "firBarkMaterial", firBarkMat);
                SetSubProp(pack, "firFoliageMaterial", firFoliageMat);
                SetSubProp(pack, "pineBarkMaterial", pineBarkMat);
                SetSubProp(pack, "pineFoliageMaterial", pineFoliageMat);
                SetSubProp(pack, "fernMaterial", fernMat);
                SetSubProp(pack, "grassMediumMaterial", grassMedMat);
                SetSubProp(pack, "grassBermudaMaterial", grassBermMat);
                SetSubProp(pack, "shrubMaterial", shrubMat);
                SetSubProp(pack, "rockMossMaterial", rockMossMat);
                SetSubProp(pack, "treeAlpineFirTall", treeFirTall);
                SetSubProp(pack, "treeSpruceDense", treeSpruceDense);
                SetSubProp(pack, "treeScotsPine", treeScotsPine);
                SetSubProp(pack, "fernFbx", fernFbx);
                SetSubProp(pack, "grassMediumFbx", grassMedFbx);
                SetSubProp(pack, "grassBermudaFbx", grassBermFbx);
                SetSubProp(pack, "shrubFbx", shrubFbx);
                SetSubProp(pack, "rockMossFbx", rockFbx);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(envController);
            }

            Debug.Log($"[Phase1AutoBuilder] Wired Full 3D Forest Pack (sky={skyShader != null}, ground={groundShader != null}, fir={treeFirTall != null}, spruce={treeSpruceDense != null}, pine={treeScotsPine != null}, fern={fernFbx != null}, grass={grassMedFbx != null}, shrub={shrubFbx != null}, rocks={rockFbx != null}).");

            // 5. Wire 100% 3D Realistic Fields Asset Pack (reusing exact Sky Dome + Grass/Shrubs + New Barn/Oaks/Wheat/Wildflowers!)
            WireRealisticFieldsAssetPack(envController, skyMat, grassGroundDiff, grassGroundNor, grassMedMat, grassBermMat, shrubMat,
                firBarkMat, firFoliageMat, fernMat, rockMossMat,
                grassMedFbx, grassBermFbx, shrubFbx, treeFirTall, treeSpruceDense, fernFbx, rockFbx);
        }

        private static Texture2D ImportFolderTexture(string folder, string fileName, bool isNormalMap, bool hasAlpha, bool repeatWrap = true)
        {
            string path = $"{folder}/{fileName}";
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                bool changed = false;
                TextureImporterType desiredType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != desiredType) { imp.textureType = desiredType; changed = true; }
                if (!isNormalMap && imp.alphaIsTransparency != hasAlpha) { imp.alphaIsTransparency = hasAlpha; changed = true; }
                TextureWrapMode wrap = repeatWrap ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (imp.wrapMode != wrap) { imp.wrapMode = wrap; changed = true; }
                if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; changed = true; }
                if (imp.maxTextureSize > 1024) { imp.maxTextureSize = 1024; changed = true; }
                if (changed) imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void WireRealisticFieldsAssetPack(
            DuckHuntEnvironmentController envController,
            Material sharedSkyMat,
            Texture2D sharedGrassGroundDiff,
            Texture2D sharedGrassGroundNor,
            Material sharedGrassMedMat,
            Material sharedGrassBermMat,
            Material sharedShrubMat,
            Material sharedFirBarkMat,
            Material sharedFirFoliageMat,
            Material sharedFernMat,
            Material sharedRockMossMat,
            GameObject sharedGrassMedFbx,
            GameObject sharedGrassBermFbx,
            GameObject sharedShrubFbx,
            GameObject sharedFirTallObj,
            GameObject sharedSpruceDenseObj,
            GameObject sharedFernFbx,
            GameObject sharedRockMossFbx)
        {
            // 1. Custom 3-Texture Countryside Terrain Material (Sunlit Meadow + Golden Wheat Ground + Dirt Country Lane)
            Texture2D wheatGroundDiff = ImportFolderTexture(Fields3DTexturesFolder, "withered_grass_diff.jpg", false, false, true);
            Texture2D wheatGroundNor = ImportFolderTexture(Fields3DTexturesFolder, "withered_grass_nor_gl.jpg", true, false, true);
            Texture2D dirtRoadDiff = ImportFolderTexture(Fields3DTexturesFolder, "brown_mud_dry_diff.jpg", false, false, true);
            Texture2D dirtRoadNor = ImportFolderTexture(Fields3DTexturesFolder, "brown_mud_dry_nor_gl.jpg", true, false, true);

            string fieldsGroundMatPath = $"{MaterialsFolder}/Mat_FieldsGround3D.mat";
            Shader fieldsGroundShader = Shader.Find("ARFPS/RealisticFieldsGround");
            Material fieldsGroundMat = AssetDatabase.LoadAssetAtPath<Material>(fieldsGroundMatPath);
            if (fieldsGroundMat == null)
            {
                fieldsGroundMat = new Material(fieldsGroundShader);
                AssetDatabase.CreateAsset(fieldsGroundMat, fieldsGroundMatPath);
            }
            else if (fieldsGroundShader != null)
            {
                fieldsGroundMat.shader = fieldsGroundShader;
            }
            fieldsGroundMat.SetTexture("_GrassMap", sharedGrassGroundDiff);
            fieldsGroundMat.SetTexture("_GrassNormal", sharedGrassGroundNor);
            fieldsGroundMat.SetTexture("_WheatGroundMap", wheatGroundDiff);
            fieldsGroundMat.SetTexture("_WheatGroundNormal", wheatGroundNor);
            fieldsGroundMat.SetTexture("_DirtRoadMap", dirtRoadDiff);
            fieldsGroundMat.SetTexture("_DirtRoadNormal", dirtRoadNor);
            fieldsGroundMat.SetFloat("_TileScale", 30f);
            EditorUtility.SetDirty(fieldsGroundMat);

            // 2. Red Wooden Barn, Corrugated Metal Roof & Weathered Split-Rail Fence Materials
            Texture2D planksDiff = ImportFolderTexture(Fields3DTexturesFolder, "brown_planks_05_diff.jpg", false, false, true);
            Texture2D planksNor = ImportFolderTexture(Fields3DTexturesFolder, "brown_planks_05_nor_gl.jpg", true, false, true);

            Material barnRedWoodMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_BarnRedWood",
                planksDiff, planksNor, new Color(0.86f, 0.24f, 0.18f, 1f), 0.18f, alphaClip: false);
            Material barnRoofMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_BarnRoof",
                ImportFolderTexture(Fields3DTexturesFolder, "corrugated_iron_02_diff.jpg", false, false, true),
                ImportFolderTexture(Fields3DTexturesFolder, "corrugated_iron_02_nor_gl.jpg", true, false, true),
                new Color(0.92f, 0.88f, 0.84f, 1f), 0.42f, alphaClip: false);
            Material barnTrimMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_BarnTrimWood",
                planksDiff, planksNor, new Color(0.55f, 0.36f, 0.24f, 1f), 0.16f, alphaClip: false);
            Material barnInteriorMat = CreateOrUpdatePbrMaterial("Mat_Fields_BarnInterior",
                new Color(0.06f, 0.05f, 0.04f, 1f), 0f, 0.05f, false);
            Material fenceWoodMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_FenceWood",
                planksDiff, planksNor, new Color(0.76f, 0.64f, 0.50f, 1f), 0.14f, alphaClip: false);

            // 3. Deciduous Countryside Oak / Poplar Bark & Broadleaf Foliage + Golden Wheat + Roadside Wildflowers
            Material oakBarkMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_OakBark",
                ImportFolderTexture(Fields3DTexturesFolder, "jolcham_oak_bark_01_diff.jpg", false, false, true),
                ImportFolderTexture(Fields3DTexturesFolder, "jolcham_oak_bark_01_nor_gl.jpg", true, false, true),
                new Color(0.92f, 0.88f, 0.82f, 1f), 0.14f, alphaClip: false);
            Material oakFoliageMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_OakFoliage",
                ImportFolderTexture(Fields3DTexturesFolder, "OakLeaf_Card_RGBA.png", false, true, false),
                null, new Color(0.96f, 1.0f, 0.86f, 1f), 0.14f, alphaClip: true, alphaCutoff: 0.34f, doubleSided: true);
            Material wheatMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_GoldenWheat",
                ImportFolderTexture(Fields3DTexturesFolder, "WheatStalk_Card_RGBA.png", false, true, false),
                null, new Color(1.0f, 0.96f, 0.84f, 1f), 0.10f, alphaClip: true, alphaCutoff: 0.32f, doubleSided: true);

            Material flowerYellowMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_FlowerYellow",
                ImportFolderTexture(Fields3DTexturesFolder, "flower_ursinia_albedo_rgba.png", false, true, false),
                ImportFolderTexture(Fields3DTexturesFolder, "flower_ursinia_nor_gl.jpg", true, false, false),
                Color.white, 0.18f, alphaClip: true, alphaCutoff: 0.32f, doubleSided: true);
            Material flowerOrangeMat = CreateOrUpdateUrpTexturedMaterial("Mat_Fields_FlowerOrange",
                ImportFolderTexture(Fields3DTexturesFolder, "flower_gazania_albedo_rgba.png", false, true, false),
                ImportFolderTexture(Fields3DTexturesFolder, "flower_gazania_nor_gl.jpg", true, false, false),
                Color.white, 0.18f, alphaClip: true, alphaCutoff: 0.32f, doubleSided: true);

            // 4. Load Countryside 3D OBJs & Poly Haven Wildflower FBXs
            GameObject redBarnObj = AssetDatabase.LoadAssetAtPath<GameObject>($"{Fields3DModelsFolder}/Farm_RedBarn.obj");
            GameObject oakTreeObj = AssetDatabase.LoadAssetAtPath<GameObject>($"{Fields3DModelsFolder}/Tree_CountrysideOak.obj");
            GameObject poplarTreeObj = AssetDatabase.LoadAssetAtPath<GameObject>($"{Fields3DModelsFolder}/Tree_PoplarSlim.obj");
            GameObject wheatPatchObj = AssetDatabase.LoadAssetAtPath<GameObject>($"{Fields3DModelsFolder}/WheatPatch_3D.obj");
            GameObject flowerYellowFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Fields3DModelsFolder}/flower_ursinia.fbx");
            GameObject flowerOrangeFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Fields3DModelsFolder}/flower_gazania.fbx");

            SerializedObject so = new SerializedObject(envController);
            SerializedProperty pack = so.FindProperty("realisticFieldsAssets");
            if (pack != null)
            {
                SetSubProp(pack, "skyDomeMaterial", sharedSkyMat);
                SetSubProp(pack, "fieldsGroundMaterial", fieldsGroundMat);
                SetSubProp(pack, "barnRedWoodMaterial", barnRedWoodMat);
                SetSubProp(pack, "barnCorrugatedRoofMaterial", barnRoofMat);
                SetSubProp(pack, "barnTrimWoodMaterial", barnTrimMat);
                SetSubProp(pack, "barnDarkInteriorMaterial", barnInteriorMat);
                SetSubProp(pack, "fenceWoodMaterial", fenceWoodMat);
                SetSubProp(pack, "oakBarkMaterial", oakBarkMat);
                SetSubProp(pack, "oakFoliageMaterial", oakFoliageMat);
                SetSubProp(pack, "wheatMaterial", wheatMat);
                SetSubProp(pack, "grassMediumMaterial", sharedGrassMedMat);
                SetSubProp(pack, "grassBermudaMaterial", sharedGrassBermMat);
                SetSubProp(pack, "shrubMaterial", sharedShrubMat);
                SetSubProp(pack, "flowerYellowMaterial", flowerYellowMat);
                SetSubProp(pack, "flowerOrangeMaterial", flowerOrangeMat);
                SetSubProp(pack, "redBarnObj", redBarnObj);
                SetSubProp(pack, "oakTreeObj", oakTreeObj);
                SetSubProp(pack, "poplarTreeObj", poplarTreeObj);
                SetSubProp(pack, "wheatPatchObj", wheatPatchObj);
                SetSubProp(pack, "grassMediumFbx", sharedGrassMedFbx);
                SetSubProp(pack, "grassBermudaFbx", sharedGrassBermFbx);
                SetSubProp(pack, "shrubFbx", sharedShrubFbx);
                SetSubProp(pack, "flowerYellowFbx", flowerYellowFbx);
                SetSubProp(pack, "flowerOrangeFbx", flowerOrangeFbx);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(envController);
            }

            Debug.Log($"[Phase1AutoBuilder] Wired Full 3D Fields Pack (ground={fieldsGroundShader != null}, barn={redBarnObj != null}, oak={oakTreeObj != null}, poplar={poplarTreeObj != null}, wheat={wheatPatchObj != null}, flowers={flowerYellowFbx != null && flowerOrangeFbx != null}).");

            // 6. Wire 100% 3D Realistic Lake (Étang) Pack (Animated Fresnel Water + Dock + Reeds/Cattails + Lily Pads + Mixed 360° Woodland!)
            WireRealisticLakeAssetPack(
                envController, sharedSkyMat, fieldsGroundMat, fenceWoodMat,
                oakBarkMat, oakFoliageMat, sharedFirBarkMat, sharedFirFoliageMat,
                sharedGrassMedMat, sharedFernMat, sharedShrubMat, sharedRockMossMat, flowerYellowMat,
                oakTreeObj, poplarTreeObj, sharedFirTallObj, sharedSpruceDenseObj,
                sharedGrassMedFbx, sharedFernFbx, sharedShrubFbx, sharedRockMossFbx, flowerYellowFbx);
        }

        private static void WireRealisticLakeAssetPack(
            DuckHuntEnvironmentController envController,
            Material sharedSkyMat,
            Material sharedLakeGroundMat,
            Material sharedDockWoodMat,
            Material sharedOakBarkMat,
            Material sharedOakFoliageMat,
            Material sharedFirBarkMat,
            Material sharedFirFoliageMat,
            Material sharedGrassMedMat,
            Material sharedFernMat,
            Material sharedShrubMat,
            Material sharedRockMossMat,
            Material sharedFlowerYellowMat,
            GameObject sharedOakTreeObj,
            GameObject sharedPoplarTreeObj,
            GameObject sharedFirTallObj,
            GameObject sharedSpruceDenseObj,
            GameObject sharedGrassMedFbx,
            GameObject sharedFernFbx,
            GameObject sharedShrubFbx,
            GameObject sharedRockMossFbx,
            GameObject sharedFlowerYellowFbx)
        {
            // 1. Custom Photorealistic Animated 3D Lake Water Material (ARFPS/RealisticLakeWater)
            string waterMatPath = $"{MaterialsFolder}/Mat_LakeWater3D.mat";
            Shader waterShader = Shader.Find("ARFPS/RealisticLakeWater");
            Material waterMat = AssetDatabase.LoadAssetAtPath<Material>(waterMatPath);
            if (waterMat == null)
            {
                waterMat = new Material(waterShader);
                AssetDatabase.CreateAsset(waterMat, waterMatPath);
            }
            else if (waterShader != null)
            {
                waterMat.shader = waterShader;
            }
            EditorUtility.SetDirty(waterMat);

            // 2. Marsh Reeds & Cattails + Floating Water Lily Pads Materials
            Material reedsMat = CreateOrUpdateUrpTexturedMaterial("Mat_Lake_ReedsCattails",
                ImportFolderTexture(Lake3DTexturesFolder, "ReedsCattails_Card_RGBA.png", false, true, false),
                null, new Color(0.98f, 0.98f, 0.92f, 1f), 0.14f, alphaClip: true, alphaCutoff: 0.34f, doubleSided: true);

            Material lilyPadMat = CreateOrUpdateUrpTexturedMaterial("Mat_Lake_LilyPads",
                ImportFolderTexture(Lake3DTexturesFolder, "LilyPad_Card_RGBA.png", false, true, false),
                null, new Color(0.94f, 0.98f, 0.88f, 1f), 0.35f, alphaClip: true, alphaCutoff: 0.35f, doubleSided: false);

            // 3. Load Lake 3D OBJs
            GameObject dockObj = AssetDatabase.LoadAssetAtPath<GameObject>($"{Lake3DModelsFolder}/Lake_WoodenDock.obj");
            GameObject reedsObj = AssetDatabase.LoadAssetAtPath<GameObject>($"{Lake3DModelsFolder}/ReedsCattails_Cluster.obj");
            GameObject lilyObj = AssetDatabase.LoadAssetAtPath<GameObject>($"{Lake3DModelsFolder}/LilyPad_Cluster.obj");

            SerializedObject so = new SerializedObject(envController);
            SerializedProperty pack = so.FindProperty("realisticLakeAssets");
            if (pack != null)
            {
                SetSubProp(pack, "skyDomeMaterial", sharedSkyMat);
                SetSubProp(pack, "lakeWaterMaterial", waterMat);
                SetSubProp(pack, "lakeGroundMaterial", sharedLakeGroundMat);
                SetSubProp(pack, "dockWoodMaterial", sharedDockWoodMat);
                SetSubProp(pack, "reedsCattailsMaterial", reedsMat);
                SetSubProp(pack, "lilyPadMaterial", lilyPadMat);
                SetSubProp(pack, "oakBarkMaterial", sharedOakBarkMat);
                SetSubProp(pack, "oakFoliageMaterial", sharedOakFoliageMat);
                SetSubProp(pack, "firBarkMaterial", sharedFirBarkMat);
                SetSubProp(pack, "firFoliageMaterial", sharedFirFoliageMat);
                SetSubProp(pack, "grassMediumMaterial", sharedGrassMedMat);
                SetSubProp(pack, "fernMaterial", sharedFernMat);
                SetSubProp(pack, "shrubMaterial", sharedShrubMat);
                SetSubProp(pack, "rockMossMaterial", sharedRockMossMat);
                SetSubProp(pack, "flowerYellowMaterial", sharedFlowerYellowMat);
                SetSubProp(pack, "woodenDockObj", dockObj);
                SetSubProp(pack, "reedsClusterObj", reedsObj);
                SetSubProp(pack, "lilyPadClusterObj", lilyObj);
                SetSubProp(pack, "oakTreeObj", sharedOakTreeObj);
                SetSubProp(pack, "poplarTreeObj", sharedPoplarTreeObj);
                SetSubProp(pack, "firTallObj", sharedFirTallObj);
                SetSubProp(pack, "spruceDenseObj", sharedSpruceDenseObj);
                SetSubProp(pack, "grassMediumFbx", sharedGrassMedFbx);
                SetSubProp(pack, "fernFbx", sharedFernFbx);
                SetSubProp(pack, "shrubFbx", sharedShrubFbx);
                SetSubProp(pack, "rockMossFbx", sharedRockMossFbx);
                SetSubProp(pack, "flowerYellowFbx", sharedFlowerYellowFbx);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(envController);
            }

            Debug.Log($"[Phase1AutoBuilder] Wired Full 3D Lake Pack (waterShader={waterShader != null}, dock={dockObj != null}, reeds={reedsObj != null}, lilyPads={lilyObj != null}).");
        }

        private static void SetSubProp(SerializedProperty parent, string childName, UnityEngine.Object value)
        {
            SerializedProperty p = parent.FindPropertyRelative(childName);
            if (p != null) p.objectReferenceValue = value;
            else Debug.LogWarning($"[Phase1AutoBuilder] Missing sub-property '{childName}' on RealisticForestAssetPack!");
        }

        private static void SetupFirstPersonPistolModel(GameObject weaponRigGo, FirstPersonWeaponRig weaponRig)
        {
            GameObject pistolAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PistolObjPath);
            if (pistolAsset == null)
            {
                Debug.LogWarning($"[Phase1AutoBuilder] {PistolObjPath} not found!");
                return;
            }

            // Build persistent URP PBR materials for the 3D pistol
            Material matPolymer = CreateOrUpdatePbrMaterial("Mat_PolymerDark", new Color(0.13f, 0.14f, 0.16f, 1f), 0.10f, 0.36f, false);
            Material matGrip = CreateOrUpdatePbrMaterial("Mat_GripRubber", new Color(0.08f, 0.09f, 0.11f, 1f), 0.02f, 0.20f, false);
            Material matSlide = CreateOrUpdatePbrMaterial("Mat_SlideMetal", new Color(0.32f, 0.35f, 0.40f, 1f), 0.78f, 0.62f, false);
            Material matBarrel = CreateOrUpdatePbrMaterial("Mat_BarrelSteel", new Color(0.68f, 0.71f, 0.75f, 1f), 0.88f, 0.76f, false);
            Material matMag = CreateOrUpdatePbrMaterial("Mat_MagazineMetal", new Color(0.20f, 0.22f, 0.26f, 1f), 0.68f, 0.50f, false);
            Material matSafetyOrange = CreateOrUpdatePbrMaterial("Mat_SafetyOrange", new Color(1.0f, 0.40f, 0.05f, 1f), 0.08f, 0.48f, false);
            Material matTritium = CreateOrUpdatePbrMaterial("Mat_TritiumGreen", new Color(0.20f, 1.0f, 0.35f, 1f), 0.0f, 0.5f, true, 2.5f);
            Material matStatusLed = CreateOrUpdatePbrMaterial("Mat_StatusLed", new Color(0.18f, 0.95f, 0.45f, 1f), 0.0f, 0.5f, true, 2.0f);
            Material matMuzzleFlash = CreateOrUpdateUnlitMaterial("Mat_MuzzleFlashWarm", new Color(1.0f, 0.78f, 0.22f, 1f));
            Material matMuzzleCore = CreateOrUpdateUnlitMaterial("Mat_MuzzleFlashCore", new Color(1.0f, 0.96f, 0.82f, 1f));

            GameObject modelInstance = UnityEngine.Object.Instantiate(pistolAsset, weaponRigGo.transform, false);
            modelInstance.name = "FPS_Pistol_Model";
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one * 1.28f;

            // Remove any colliders and apply PBR materials per sub-mesh
            Transform slideTr = null;
            Transform magTr = null;
            Transform sightsTr = null;
            Transform ledTr = null;
            Renderer statusLedRenderer = null;

            foreach (MeshRenderer mr in modelInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                string partName = mr.gameObject.name;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                if (partName.Contains("Frame")) mr.sharedMaterial = matPolymer;
                else if (partName.Contains("GripPanels")) mr.sharedMaterial = matGrip;
                else if (partName.Contains("Slide")) { mr.sharedMaterial = matSlide; slideTr = mr.transform; }
                else if (partName.Contains("SightsGlow")) { mr.sharedMaterial = matTritium; sightsTr = mr.transform; }
                else if (partName.Contains("StatusLed")) { mr.sharedMaterial = matStatusLed; ledTr = mr.transform; statusLedRenderer = mr; }
                else if (partName.Contains("Barrel") || partName.Contains("Trigger")) mr.sharedMaterial = matBarrel;
                else if (partName.Contains("SafetyTip")) mr.sharedMaterial = matSafetyOrange;
                else if (partName.Contains("Magazine")) { mr.sharedMaterial = matMag; magTr = mr.transform; }
                else mr.sharedMaterial = matPolymer;
            }

            // Reparent iron sight dots & status LED under Slide so they recoil cleanly with blowback
            if (slideTr != null)
            {
                if (sightsTr != null) sightsTr.SetParent(slideTr, true);
                if (ledTr != null) ledTr.SetParent(slideTr, true);
            }

            // Muzzle point + realistic warm firearm muzzle flash + light + powder sparks
            GameObject muzzlePointGo = new GameObject("MuzzlePoint");
            muzzlePointGo.transform.SetParent(modelInstance.transform, false);
            muzzlePointGo.transform.localPosition = new Vector3(0f, 0.021f, 0.148f);

            GameObject flashGroup = new GameObject("MuzzleFlashGroup");
            flashGroup.transform.SetParent(muzzlePointGo.transform, false);
            CreateUnlitFlashMesh("FlashCore", PrimitiveType.Sphere, flashGroup.transform,
                new Vector3(0f, 0f, 0.022f), Vector3.zero, new Vector3(0.032f, 0.032f, 0.068f), matMuzzleCore);
            CreateUnlitFlashMesh("FlashStarH", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.016f), Vector3.zero, new Vector3(0.115f, 0.014f, 0.012f), matMuzzleFlash);
            CreateUnlitFlashMesh("FlashStarV", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.016f), Vector3.zero, new Vector3(0.014f, 0.115f, 0.012f), matMuzzleFlash);
            CreateUnlitFlashMesh("FlashStarD1", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.014f), new Vector3(0f, 0f, 45f), new Vector3(0.082f, 0.012f, 0.010f), matMuzzleFlash);
            CreateUnlitFlashMesh("FlashStarD2", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.014f), new Vector3(0f, 0f, -45f), new Vector3(0.082f, 0.012f, 0.010f), matMuzzleFlash);
            flashGroup.SetActive(false);

            GameObject lightGo = new GameObject("MuzzleLight");
            lightGo.transform.SetParent(muzzlePointGo.transform, false);
            Light muzzleLight = lightGo.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(1.0f, 0.68f, 0.22f);
            muzzleLight.intensity = 3.2f;
            muzzleLight.range = 2.2f;
            muzzleLight.enabled = false;

            // Warm powder spark ParticleSystem
            GameObject psGo = new GameObject("MuzzleSparks");
            psGo.transform.SetParent(muzzlePointGo.transform, false);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.20f, 1f), new Color(1f, 0.95f, 0.75f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 26f;
            shape.radius = 0.008f;

            ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = matMuzzleFlash;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            WireSerializedFields(weaponRig, new Dictionary<string, UnityEngine.Object>
            {
                { "pistolModelRoot", modelInstance },
                { "muzzlePoint", muzzlePointGo.transform },
                { "muzzleFlashVisual", flashGroup },
                { "muzzleLight", muzzleLight },
                { "muzzleParticles", ps },
                { "slideTransform", slideTr },
                { "magazineTransform", magTr },
                { "statusLedRenderer", statusLedRenderer }
            });

            Debug.Log($"[Phase1AutoBuilder] Mounted 3D FPS Pistol model '{PistolObjPath}' (slide={slideTr != null}, mag={magTr != null}, led={statusLedRenderer != null}).");
        }

        private static void SetupFirstPersonShotgunModel(GameObject weaponRigGo, FirstPersonWeaponRig weaponRig)
        {
            GameObject shotgunAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ShotgunObjPath);
            if (shotgunAsset == null)
            {
                Debug.LogWarning($"[Phase1AutoBuilder] {ShotgunObjPath} not found!");
                return;
            }

            Material matWood = CreateOrUpdatePbrMaterial("Mat_ShotgunWood", new Color(0.46f, 0.21f, 0.08f, 1f), 0.06f, 0.58f, false);
            Material matWoodDark = CreateOrUpdatePbrMaterial("Mat_ShotgunWoodDark", new Color(0.24f, 0.10f, 0.04f, 1f), 0.04f, 0.28f, false);
            Material matReceiver = CreateOrUpdatePbrMaterial("Mat_ShotgunReceiver", new Color(0.54f, 0.57f, 0.62f, 1f), 0.86f, 0.72f, false);
            Material matSilver = CreateOrUpdatePbrMaterial("Mat_ShotgunSilver", new Color(0.76f, 0.79f, 0.84f, 1f), 0.92f, 0.84f, false);
            Material matBarrels = CreateOrUpdatePbrMaterial("Mat_ShotgunMetalDark", new Color(0.11f, 0.14f, 0.20f, 1f), 0.90f, 0.76f, false);
            Material matBrass = CreateOrUpdatePbrMaterial("Mat_ShotgunBrass", new Color(0.95f, 0.76f, 0.24f, 1f), 0.92f, 0.82f, false);
            Material matFiberSight = CreateOrUpdatePbrMaterial("Mat_ShotgunFiberSight", new Color(1.0f, 1.0f, 1.0f, 1f), 0.0f, 0.72f, true, 2.6f);
            Material matShellRed = CreateOrUpdatePbrMaterial("Mat_ShellRed", new Color(0.88f, 0.12f, 0.10f, 1f), 0.08f, 0.52f, false);
            Material matSafetyOrange = CreateOrUpdatePbrMaterial("Mat_SafetyOrange", new Color(1.0f, 0.40f, 0.05f, 1f), 0.08f, 0.48f, false);
            Material matMuzzleFlash = CreateOrUpdateUnlitMaterial("Mat_MuzzleFlashWarm", new Color(1.0f, 0.78f, 0.22f, 1f));
            Material matMuzzleCore = CreateOrUpdateUnlitMaterial("Mat_MuzzleFlashCore", new Color(1.0f, 0.96f, 0.82f, 1f));

            GameObject modelInstance = UnityEngine.Object.Instantiate(shotgunAsset, weaponRigGo.transform, false);
            modelInstance.name = "FPS_Shotgun_Model";
            modelInstance.transform.localPosition = Vector3.zero;
            modelInstance.transform.localRotation = Quaternion.identity;
            modelInstance.transform.localScale = Vector3.one;

            // Create hinge pivot at exact break-action pin location (0, -0.008, 0.060)
            GameObject breakPivotGo = new GameObject("BreakBarrelPivot");
            breakPivotGo.transform.SetParent(modelInstance.transform, false);
            breakPivotGo.transform.localPosition = new Vector3(0f, -0.008f, 0.060f);

            GameObject shellsGroupGo = new GameObject("ShellsGroup");
            shellsGroupGo.transform.SetParent(breakPivotGo.transform, false);
            shellsGroupGo.transform.localPosition = Vector3.zero;

            List<Transform> barrelParts = new List<Transform>();
            List<Transform> shellParts = new List<Transform>();
            MeshRenderer sightBeadRenderer = null;

            foreach (MeshRenderer mr in modelInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                string partName = mr.gameObject.name;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                if (partName.Contains("StockWood")) mr.sharedMaterial = matWood;
                else if (partName.Contains("ButtPad")) mr.sharedMaterial = matBarrels;
                else if (partName.Contains("ForendCheckering")) { mr.sharedMaterial = matWoodDark; barrelParts.Add(mr.transform); }
                else if (partName.Contains("ForendIron")) { mr.sharedMaterial = matSilver; barrelParts.Add(mr.transform); }
                else if (partName.Contains("ForendWood")) { mr.sharedMaterial = matWood; barrelParts.Add(mr.transform); }
                else if (partName.Contains("ReceiverEngraving")) mr.sharedMaterial = matSilver;
                else if (partName.Contains("Receiver")) mr.sharedMaterial = matReceiver;
                else if (partName.Contains("BreakLever")) mr.sharedMaterial = matBarrels;
                else if (partName.Contains("Triggers")) mr.sharedMaterial = matBrass;
                else if (partName.Contains("Barrels")) { mr.sharedMaterial = matBarrels; barrelParts.Add(mr.transform); }
                else if (partName.Contains("BrassBead")) { mr.sharedMaterial = matBrass; barrelParts.Add(mr.transform); }
                else if (partName.Contains("SightBeadGlow")) { mr.sharedMaterial = matFiberSight; sightBeadRenderer = mr; barrelParts.Add(mr.transform); }
                else if (partName.Contains("SafetyTips")) { mr.sharedMaterial = matSafetyOrange; barrelParts.Add(mr.transform); }
                else if (partName.Contains("ShellsRed")) { mr.sharedMaterial = matShellRed; shellParts.Add(mr.transform); }
                else if (partName.Contains("ShellsBrass")) { mr.sharedMaterial = matBrass; shellParts.Add(mr.transform); }
                else mr.sharedMaterial = matReceiver;
            }

            // Reparent barrel & forend under BreakBarrelPivot (preserving exact mesh positions!)
            foreach (Transform t in barrelParts) t.SetParent(breakPivotGo.transform, true);
            foreach (Transform t in shellParts) t.SetParent(shellsGroupGo.transform, true);

            // Twin-barrel muzzle point & wide booming shotgun muzzle flash (Z=0.560 relative to model -> 0.500 from hinge)
            GameObject muzzlePointGo = new GameObject("ShotgunMuzzlePoint");
            muzzlePointGo.transform.SetParent(breakPivotGo.transform, false);
            muzzlePointGo.transform.localPosition = new Vector3(0f, 0.0265f, 0.502f);

            GameObject flashGroup = new GameObject("ShotgunMuzzleFlash");
            flashGroup.transform.SetParent(muzzlePointGo.transform, false);
            CreateUnlitFlashMesh("FlashCore", PrimitiveType.Sphere, flashGroup.transform,
                new Vector3(0f, 0f, 0.032f), Vector3.zero, new Vector3(0.068f, 0.055f, 0.115f), matMuzzleCore);
            CreateUnlitFlashMesh("FlashStarH", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.022f), Vector3.zero, new Vector3(0.18f, 0.020f, 0.016f), matMuzzleFlash);
            CreateUnlitFlashMesh("FlashStarV", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.022f), Vector3.zero, new Vector3(0.020f, 0.16f, 0.016f), matMuzzleFlash);
            CreateUnlitFlashMesh("FlashStarD1", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.020f), new Vector3(0f, 0f, 45f), new Vector3(0.14f, 0.018f, 0.014f), matMuzzleFlash);
            CreateUnlitFlashMesh("FlashStarD2", PrimitiveType.Cube, flashGroup.transform,
                new Vector3(0f, 0f, 0.020f), new Vector3(0f, 0f, -45f), new Vector3(0.14f, 0.018f, 0.014f), matMuzzleFlash);
            flashGroup.SetActive(false);

            GameObject lightGo = new GameObject("ShotgunMuzzleLight");
            lightGo.transform.SetParent(muzzlePointGo.transform, false);
            Light muzzleLight = lightGo.AddComponent<Light>();
            muzzleLight.type = LightType.Point;
            muzzleLight.color = new Color(1.0f, 0.65f, 0.18f);
            muzzleLight.intensity = 4.2f;
            muzzleLight.range = 2.8f;
            muzzleLight.enabled = false;

            GameObject psGo = new GameObject("ShotgunMuzzleSparks");
            psGo.transform.SetParent(muzzlePointGo.transform, false);
            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.16f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.018f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.70f, 0.18f, 1f), new Color(1f, 0.96f, 0.78f, 1f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 34f;
            shape.radius = 0.018f;

            ParticleSystemRenderer psr = ps.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.sharedMaterial = matMuzzleFlash;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            // Compute exact resting local offset of the white front sight bead relative to model root
            if (sightBeadRenderer != null)
            {
                Vector3 exactLocalBead = modelInstance.transform.InverseTransformPoint(sightBeadRenderer.bounds.center);
                SerializedObject rigSo = new SerializedObject(weaponRig);
                SerializedProperty offsetProp = rigSo.FindProperty("shotgunLocalBeadOffset");
                if (offsetProp != null) offsetProp.vector3Value = exactLocalBead;
                rigSo.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log($"[Phase1AutoBuilder] Exact shotgun white sight bead calibrated: localOffset={exactLocalBead:F4}");
            }

            modelInstance.SetActive(false);

            WireSerializedFields(weaponRig, new Dictionary<string, UnityEngine.Object>
            {
                { "shotgunModelRoot", modelInstance },
                { "shotgunMuzzlePoint", muzzlePointGo.transform },
                { "shotgunMuzzleFlashVisual", flashGroup },
                { "shotgunMuzzleLight", muzzleLight },
                { "shotgunMuzzleParticles", ps },
                { "shotgunBreakBarrelPivot", breakPivotGo.transform },
                { "shotgunShellsTransform", shellsGroupGo.transform },
                { "shotgunSightBeadRenderer", sightBeadRenderer }
            });

            Debug.Log($"[Phase1AutoBuilder] Mounted 3D Double-Barrel Shotgun '{ShotgunObjPath}' (barrels={barrelParts.Count}, shells={shellParts.Count}).");
        }

        private static void CreateUnlitFlashMesh(
            string name, PrimitiveType type, Transform parent,
            Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static Material CreateOrUpdatePbrMaterial(
            string name, Color baseColor, float metallic, float smoothness, bool emissive, float emissionIntensity = 2.0f)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", baseColor * emissionIntensity);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateUnlitMaterial(string name, Color baseColor)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateMobileXROrigin(
            XRReferenceImageLibrary markerLibrary,
            out XROrigin xrOrigin,
            out Camera arCamera,
            out ARCameraManager arCameraManager,
            out ARCameraBackground arCameraBackground,
            out ARTrackedImageManager trackedImageManager)
        {
            GameObject xrOriginGo = new GameObject("XR Origin (Mobile AR)");
            xrOrigin = xrOriginGo.AddComponent<XROrigin>();
            xrOriginGo.AddComponent<ARAnchorManager>();

            trackedImageManager = xrOriginGo.AddComponent<ARTrackedImageManager>();
            if (markerLibrary != null)
            {
                trackedImageManager.referenceLibrary = markerLibrary;
            }
            trackedImageManager.requestedMaxNumberOfMovingImages = 1;

            GameObject cameraOffsetGo = new GameObject("Camera Offset");
            cameraOffsetGo.transform.SetParent(xrOriginGo.transform, false);

            GameObject mainCamGo = new GameObject("Main Camera");
            mainCamGo.tag = "MainCamera";
            mainCamGo.transform.SetParent(cameraOffsetGo.transform, false);

            arCamera = mainCamGo.AddComponent<Camera>();
            arCamera.clearFlags = CameraClearFlags.SolidColor;
            arCamera.backgroundColor = Color.black;
            arCamera.nearClipPlane = 0.05f;
            arCamera.farClipPlane = 100f;
            arCamera.fieldOfView = 60f;

            mainCamGo.AddComponent<AudioListener>();
            arCameraManager = mainCamGo.AddComponent<ARCameraManager>();
            arCameraManager.requestedFacingDirection = CameraFacingDirection.World;
            arCameraManager.autoFocusRequested = true;

            arCameraBackground = mainCamGo.AddComponent<ARCameraBackground>();

            TrackedPoseDriver tpd = mainCamGo.AddComponent<TrackedPoseDriver>();
            tpd.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            tpd.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

            InputAction posAction = new InputAction("Position", InputActionType.Value, expectedControlType: "Vector3");
            posAction.AddBinding("<XRHMD>/centerEyePosition");
            posAction.AddBinding("<HandheldARInputDevice>/devicePosition");
            tpd.positionInput = new InputActionProperty(posAction);

            InputAction rotAction = new InputAction("Rotation", InputActionType.Value, expectedControlType: "Quaternion");
            rotAction.AddBinding("<XRHMD>/centerEyeRotation");
            rotAction.AddBinding("<HandheldARInputDevice>/deviceRotation");
            tpd.rotationInput = new InputActionProperty(rotAction);

            InputAction stateAction = new InputAction("Tracking State", InputActionType.Value, expectedControlType: "Integer");
            stateAction.AddBinding("<XRHMD>/trackingState");
            stateAction.AddBinding("<HandheldARInputDevice>/trackingState");
            tpd.trackingStateInput = new InputActionProperty(stateAction);

            UniversalAdditionalCameraData urpCamData = mainCamGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = false;

            xrOrigin.Origin = xrOriginGo;
            xrOrigin.CameraFloorOffsetObject = cameraOffsetGo;
            xrOrigin.Camera = arCamera;
            xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;

            return xrOriginGo;
        }

        private static TMP_FontAsset FindDefaultTMPFont()
        {
            string[] guids = AssetDatabase.FindAssets("LiberationSans SDF t:TMP_FontAsset");
            if (guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            return TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;
        }

        private static void WireSerializedFields(UnityEngine.Object target, Dictionary<string, UnityEngine.Object> fields)
        {
            SerializedObject so = new SerializedObject(target);
            foreach (KeyValuePair<string, UnityEngine.Object> kvp in fields)
            {
                SerializedProperty prop = so.FindProperty(kvp.Key);
                if (prop != null)
                {
                    prop.objectReferenceValue = kvp.Value;
                }
                else
                {
                    Debug.LogWarning($"[Phase1AutoBuilder] Property '{kvp.Key}' not found on {target.GetType().Name}");
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
