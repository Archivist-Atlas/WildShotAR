using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ARLaserTag.DuckHunt;
using ARLaserTag.ShootingRange;
using ARLaserTag.UI;
using ARLaserTag.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

namespace ARLaserTag.Editor
{
    public static class ReadmeScreenshotCapture
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1_ARPrototype.unity";
        private const int Width = 1280;
        private const int Height = 720;

        [MenuItem("WildShot AR/Capture README Screenshots")]
        public static void CaptureAll()
        {
            string outDir = Path.GetFullPath("docs/screenshots");
            Directory.CreateDirectory(outDir);

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Camera cam = FindMainCamera();
            if (cam == null)
            {
                Debug.LogError("[ReadmeScreenshotCapture] Main camera not found.");
                return;
            }

            ARCameraBackground arBg = cam.GetComponent<ARCameraBackground>();
            if (arBg != null) arBg.enabled = false;
            TrackedPoseDriver tpd = cam.GetComponent<TrackedPoseDriver>();
            if (tpd != null) tpd.enabled = false;

            UIManager uiManager = UnityEngine.Object.FindAnyObjectByType<UIManager>();
            DuckHuntEnvironmentController envCtrl = UnityEngine.Object.FindAnyObjectByType<DuckHuntEnvironmentController>();
            DuckHuntManager duckMgr = UnityEngine.Object.FindAnyObjectByType<DuckHuntManager>();
            ShootingRangeManager rangeMgr = UnityEngine.Object.FindAnyObjectByType<ShootingRangeManager>();
            FirstPersonWeaponRig weaponRig = UnityEngine.Object.FindAnyObjectByType<FirstPersonWeaponRig>();
            Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            Light sunLight = FindDirectionalLight();

            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }

            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 460f;

            // Hide weapon rig during UI menu captures
            SetWeaponVisibleImmediate(weaponRig, false, showShotgun: false);

            // 1. Main Menu UI (Solo / Multiplayer)
            if (uiManager != null && canvas != null)
            {
                canvas.gameObject.SetActive(true);
                HideAllUiPanels(uiManager);
                SetObjFieldActive(uiManager, "persistentMenuBackdrop", true);
                SetObjFieldActive(uiManager, "mainMenuPanel", true);
                Canvas.ForceUpdateCanvases();
                RenderCameraToPng(cam, Path.Combine(outDir, "menu_main.png"));

                // 2. Solo Game Select Menu (Duck Hunt / Ball-Trap / Shooting Range)
                HideAllUiPanels(uiManager);
                SetObjFieldActive(uiManager, "persistentMenuBackdrop", true);
                SetObjFieldActive(uiManager, "soloGameSelectPanel", true);
                Canvas.ForceUpdateCanvases();
                RenderCameraToPng(cam, Path.Combine(outDir, "menu_solo.png"));

                canvas.gameObject.SetActive(false);
            }

            // Capture 3D environments with crisp sky, ducks & first-person shotgun
            List<Transform> dummySway = new List<Transform>();

            // 3. Realistic 3D Forest
            if (envCtrl != null)
            {
                RealisticForestAssetPack forestPack = GetPrivateFieldValue<RealisticForestAssetPack>(envCtrl, "realisticForestAssets");
                if (forestPack.skyDomeMaterial != null)
                {
                    ApplyOutdoorLighting(sunLight, isFields: false);
                    GameObject world = new GameObject("Capture_Forest");
                    RealisticForestBuilder.BuildFull3DForest(world.transform, forestPack, dummySway, out Transform skyDome);
                    dummySway.Clear();

                    float eyeY = RealisticForestBuilder.SampleTerrainHeight(0f, 0f) + 1.65f;
                    cam.transform.position = new Vector3(0f, eyeY, 0f);
                    cam.transform.rotation = Quaternion.Euler(-8f, 10f, 0f);
                    if (skyDome != null) skyDome.position = cam.transform.position;

                    SpawnSampleDucks(world.transform, duckMgr, new[]
                    {
                        new Vector3(-1.8f, eyeY + 2.8f, 11.5f),
                        new Vector3(3.0f, eyeY + 4.1f, 14.5f),
                        new Vector3(0.4f, eyeY + 5.2f, 18.0f)
                    }, cam.transform.position);

                    SetWeaponVisibleImmediate(weaponRig, false, showShotgun: false);
                    RenderCameraToPng(cam, Path.Combine(outDir, "env_forest.png"));
                    UnityEngine.Object.DestroyImmediate(world);
                }

                // 4. Realistic 3D Fields
                RealisticFieldsAssetPack fieldsPack = GetPrivateFieldValue<RealisticFieldsAssetPack>(envCtrl, "realisticFieldsAssets");
                if (fieldsPack.skyDomeMaterial != null)
                {
                    ApplyOutdoorLighting(sunLight, isFields: true);
                    GameObject world = new GameObject("Capture_Fields");
                    RealisticFieldsBuilder.BuildFull3DFields(world.transform, fieldsPack, dummySway, out Transform skyDome);
                    dummySway.Clear();

                    float eyeY = RealisticFieldsBuilder.SampleTerrainHeight(0f, 0f) + 1.65f;
                    cam.transform.position = new Vector3(0f, eyeY, 0f);
                    cam.transform.rotation = Quaternion.Euler(-3f, 8f, 0f);
                    if (skyDome != null) skyDome.position = cam.transform.position;

                    SpawnSampleDucks(world.transform, duckMgr, new[]
                    {
                        new Vector3(-2.4f, eyeY + 3.1f, 13.0f),
                        new Vector3(3.6f, eyeY + 4.5f, 16.5f)
                    }, cam.transform.position);

                    SetWeaponVisibleImmediate(weaponRig, false, showShotgun: false);
                    RenderCameraToPng(cam, Path.Combine(outDir, "env_fields.png"));
                    UnityEngine.Object.DestroyImmediate(world);
                }

                // 5. Realistic 3D Lake
                RealisticLakeAssetPack lakePack = GetPrivateFieldValue<RealisticLakeAssetPack>(envCtrl, "realisticLakeAssets");
                if (lakePack.skyDomeMaterial != null)
                {
                    ApplyOutdoorLighting(sunLight, isFields: true);
                    GameObject world = new GameObject("Capture_Lake");
                    RealisticLakeBuilder.BuildFull3DLake(world.transform, lakePack, dummySway, out Transform skyDome);
                    dummySway.Clear();

                    float eyeY = RealisticLakeBuilder.PlayerEyeHeightY;
                    cam.transform.position = new Vector3(0f, eyeY, 0f);
                    cam.transform.rotation = Quaternion.Euler(4f, 0f, 0f);
                    if (skyDome != null) skyDome.position = cam.transform.position;

                    SpawnSampleDucks(world.transform, duckMgr, new[]
                    {
                        new Vector3(-2.2f, eyeY + 2.5f, 13.0f),
                        new Vector3(3.0f, eyeY + 3.6f, 16.5f)
                    }, cam.transform.position);

                    SetWeaponVisibleImmediate(weaponRig, false, showShotgun: false);
                    RenderCameraToPng(cam, Path.Combine(outDir, "env_lake.png"));
                    UnityEngine.Object.DestroyImmediate(world);
                }
            }

            // 6. Indoor Tactical Shooting Range (Counter + 4 Weapons + Textured Ammo Boxes + Target)
            {
                ApplyShootingRangeLighting(sunLight);
                GameObject world = new GameObject("Capture_ShootingRange");
                ShootingRangeBuilder.BuildShootingRange(world.transform, out _);

                if (rangeMgr != null)
                {
                    TryPopulateShootingRangeProps(rangeMgr, world.transform);
                }

                cam.transform.position = new Vector3(0f, 1.56f, -0.45f);
                cam.transform.rotation = Quaternion.Euler(9.5f, 0f, 0f);
                SetWeaponVisibleImmediate(weaponRig, false, showShotgun: false);
                RenderCameraToPng(cam, Path.Combine(outDir, "shooting_range.png"));
                UnityEngine.Object.DestroyImmediate(world);
            }

            Debug.Log($"[ReadmeScreenshotCapture] DONE -> {outDir}");
        }

        private static void TryPopulateShootingRangeProps(ShootingRangeManager rangeMgr, Transform worldRoot)
        {
            Type t = typeof(ShootingRangeManager);
            FieldInfo distField = t.GetField("_targetDistanceMeters", BindingFlags.NonPublic | BindingFlags.Instance);
            FieldInfo wmField = t.GetField("weaponManager", BindingFlags.NonPublic | BindingFlags.Instance);
            FieldInfo envField = t.GetField("environmentController", BindingFlags.NonPublic | BindingFlags.Instance);

            if (distField != null) distField.SetValue(rangeMgr, 10f);
            if (wmField != null && wmField.GetValue(rangeMgr) == null)
            {
                wmField.SetValue(rangeMgr, UnityEngine.Object.FindAnyObjectByType<WeaponManager>());
            }

            // Set environmentController._scenicWorldRoot so BuildCounterWeaponRack/BuildTargetTrolleyAssembly parent cleanly under worldRoot!
            object envCtrl = envField != null ? envField.GetValue(rangeMgr) : UnityEngine.Object.FindAnyObjectByType<DuckHuntEnvironmentController>();
            FieldInfo scenicRootField = envCtrl?.GetType().GetField("_scenicWorldRoot", BindingFlags.NonPublic | BindingFlags.Instance);
            if (scenicRootField != null) scenicRootField.SetValue(envCtrl, worldRoot.gameObject);

            MethodInfo buildRack = t.GetMethod("BuildCounterWeaponRack", BindingFlags.NonPublic | BindingFlags.Instance);
            MethodInfo buildTarget = t.GetMethod("BuildTargetTrolleyAssembly", BindingFlags.NonPublic | BindingFlags.Instance);

            try { buildRack?.Invoke(rangeMgr, null); } catch (Exception ex) { Debug.LogWarning($"[ReadmeScreenshotCapture] BuildCounterWeaponRack: {ex.Message}"); }
            try { buildTarget?.Invoke(rangeMgr, null); } catch (Exception ex) { Debug.LogWarning($"[ReadmeScreenshotCapture] BuildTargetTrolleyAssembly: {ex.Message}"); }

            // Show ALL 4 weapons on the counter pads for the showcase screenshot!
            FieldInfo slotsField = t.GetField("_counterSlots", BindingFlags.NonPublic | BindingFlags.Instance);
            if (slotsField?.GetValue(rangeMgr) is System.Collections.IList slots)
            {
                foreach (object slot in slots)
                {
                    if (slot == null) continue;
                    FieldInfo dmFi = slot.GetType().GetField("DisplayModel");
                    if (dmFi?.GetValue(slot) is GameObject dm) dm.SetActive(true);
                }
            }

            // Place target trolley cleanly at 10m
            FieldInfo trolleyField = t.GetField("_targetTrolley", BindingFlags.NonPublic | BindingFlags.Instance);
            if (trolleyField != null)
            {
                Transform trolley = trolleyField.GetValue(rangeMgr) as Transform;
                if (trolley != null) trolley.localPosition = new Vector3(0f, 0f, 10f);
            }

            // Fix any pink/unlit stripe materials in Edit Mode batch render (ensure yellow safety stripes look crisp yellow!)
            foreach (Renderer r in worldRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name.Contains("SafetyStripe") && r.sharedMaterial != null)
                {
                    Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                    Color c = new Color(0.95f, 0.74f, 0.14f, 1f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                    else m.color = c;
                    r.sharedMaterial = m;
                }
                else if (r.gameObject.name.Contains("FiringLineRed") && r.sharedMaterial != null)
                {
                    Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                    Color c = new Color(0.92f, 0.18f, 0.14f, 1f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                    else m.color = c;
                    r.sharedMaterial = m;
                }
                else if ((r.gameObject.name.Contains("LaneBorder") || r.gameObject.name.Contains("DistLine")) && r.sharedMaterial != null)
                {
                    Material m = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
                    Color c = new Color(0.92f, 0.94f, 0.96f, 1f);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                    else m.color = c;
                    r.sharedMaterial = m;
                }
            }
        }

        private static void SpawnSampleDucks(Transform parent, DuckHuntManager duckMgr, Vector3[] positions, Vector3 camPos)
        {
            if (duckMgr == null) return;
            GameObject duckPrefab = GetSerializedObjectRef<GameObject>(duckMgr, "duckModelAsset");
            if (duckPrefab == null) return;

            Material bodyBrown = GetSerializedObjectRef<Material>(duckMgr, "matBodyBrown");
            Material headGreen = GetSerializedObjectRef<Material>(duckMgr, "matHeadGreen");
            Material wingBrown = GetSerializedObjectRef<Material>(duckMgr, "matWingBrown");
            Material bodyWhite = GetSerializedObjectRef<Material>(duckMgr, "matWhite");
            Material beakOrange = GetSerializedObjectRef<Material>(duckMgr, "matBeakOrange");
            Material eyeDark = GetSerializedObjectRef<Material>(duckMgr, "matEyeDark");
            Material crimson = GetSerializedObjectRef<Material>(duckMgr, "matCrimson");

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject inst = UnityEngine.Object.Instantiate(duckPrefab, parent);
                inst.name = $"SampleDuck_{i}";
                inst.transform.position = positions[i];
                inst.transform.localScale = Vector3.one * 2.25f;

                Vector3 flyDir = (i % 2 == 0) ? new Vector3(1f, 0.14f, 0.12f) : new Vector3(-1f, 0.10f, 0.15f);
                inst.transform.rotation = Quaternion.LookRotation(flyDir.normalized, Vector3.up);

                bool isRed = (i == 2);
                foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = mr.gameObject.name;
                    if (n.Contains("Head")) mr.sharedMaterial = isRed ? crimson : headGreen;
                    else if (n.Contains("Body")) mr.sharedMaterial = isRed ? crimson : bodyBrown;
                    else if (n.Contains("Wing")) mr.sharedMaterial = isRed ? crimson : wingBrown;
                    else if (n.Contains("Collar") || n.Contains("Tail")) mr.sharedMaterial = bodyWhite;
                    else if (n.Contains("Beak") || n.Contains("Feet")) mr.sharedMaterial = beakOrange;
                    else if (n.Contains("Eye")) mr.sharedMaterial = eyeDark;
                }
            }
        }

        private static void SetWeaponVisibleImmediate(FirstPersonWeaponRig rig, bool visible, bool showShotgun)
        {
            if (rig == null) return;
            GameObject pistolRoot = GetSerializedObjectRef<GameObject>(rig, "pistolModelRoot");
            GameObject shotgunRoot = GetSerializedObjectRef<GameObject>(rig, "shotgunModelRoot");
            Transform pivot = GetSerializedObjectRef<Transform>(rig, "weaponPivot");

            if (pistolRoot != null) pistolRoot.SetActive(visible && !showShotgun);
            if (shotgunRoot != null) shotgunRoot.SetActive(visible && showShotgun);

            if (visible && pivot != null && showShotgun)
            {
                pivot.localPosition = new Vector3(0.088f, -0.114f, 0.045f);
                pivot.localRotation = Quaternion.Euler(-4.1f, -9.1f, 0f);
            }
        }

        private static void HideAllUiPanels(UIManager ui)
        {
            string[] panels =
            {
                "splashVideoController",
                "languageSelectPanel",
                "hudRoot",
                "safetyDisclaimerPanel",
                "mainMenuPanel",
                "soloGameSelectPanel",
                "multiGameSelectPanel",
                "soloAngleMenuPanel",
                "soloEnvMenuPanel",
                "settingsPanel",
                "lobbyPanel",
                "pausePanel",
                "errorOverlayPanel",
                "eliminatedBannerPanel",
                "matchEndPanel"
            };

            foreach (string field in panels)
            {
                SetObjFieldActive(ui, field, false);
            }
        }

        private static void SetObjFieldActive(UnityEngine.Object target, string fieldName, bool active)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null || prop.objectReferenceValue == null) return;

            if (prop.objectReferenceValue is GameObject go)
            {
                go.SetActive(active);
            }
            else if (prop.objectReferenceValue is Component comp)
            {
                comp.gameObject.SetActive(active);
            }
        }

        private static T GetPrivateFieldValue<T>(object target, string fieldName)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            return fi != null ? (T)fi.GetValue(target) : default;
        }

        private static T GetSerializedObjectRef<T>(UnityEngine.Object target, string fieldName) where T : UnityEngine.Object
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            return prop != null ? prop.objectReferenceValue as T : null;
        }

        private static void ApplyOutdoorLighting(Light sunLight, bool isFields)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = isFields
                ? new Color(0.72f, 0.82f, 0.90f, 1f)
                : new Color(0.68f, 0.79f, 0.88f, 1f);
            RenderSettings.fogDensity = isFields ? 0.0068f : 0.0082f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.64f, 0.84f, 1f);
            RenderSettings.ambientEquatorColor = isFields
                ? new Color(0.48f, 0.46f, 0.34f, 1f)
                : new Color(0.36f, 0.43f, 0.35f, 1f);
            RenderSettings.ambientGroundColor = isFields
                ? new Color(0.24f, 0.22f, 0.14f, 1f)
                : new Color(0.16f, 0.19f, 0.13f, 1f);

            if (sunLight != null)
            {
                Vector3 sunDir = new Vector3(0.45f, 0.54f, 0.71f).normalized;
                sunLight.transform.rotation = Quaternion.LookRotation(-sunDir, Vector3.up);
                sunLight.color = isFields ? new Color(1.0f, 0.96f, 0.84f, 1f) : new Color(1.0f, 0.95f, 0.85f, 1f);
                sunLight.intensity = isFields ? 1.55f : 1.45f;
            }
        }

        private static void ApplyShootingRangeLighting(Light sunLight)
        {
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.72f, 0.76f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.58f, 0.62f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.30f, 0.32f, 1f);

            if (sunLight != null)
            {
                Vector3 dir = new Vector3(0.18f, 0.85f, -0.45f).normalized;
                sunLight.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                sunLight.color = new Color(0.98f, 0.99f, 1.0f, 1f);
                sunLight.intensity = 1.15f;
            }
        }

        private static void RenderCameraToPng(Camera cam, string outputPath)
        {
            RenderTexture rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            rt.Create();

            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;

            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply(false);

            File.WriteAllBytes(outputPath, tex.EncodeToPNG());
            Debug.Log($"[ReadmeScreenshotCapture] Saved {outputPath} ({new FileInfo(outputPath).Length / 1024} KB)");

            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(tex);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static Camera FindMainCamera()
        {
            if (Camera.main != null) return Camera.main;
            return UnityEngine.Object.FindAnyObjectByType<Camera>();
        }

        private static Light FindDirectionalLight()
        {
            foreach (Light l in UnityEngine.Object.FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional) return l;
            }
            return null;
        }
    }
}
