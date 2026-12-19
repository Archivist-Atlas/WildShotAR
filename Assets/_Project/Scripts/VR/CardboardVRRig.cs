using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

namespace ARLaserTag.VR
{
    /// <summary>
    /// Native URP Side-by-Side (SBS) Google Cardboard VR Stereo Rig — ZERO conflicts with ARCore!
    /// - Creates Left & Right eye URP cameras under ARCamera with configurable IPD.
    /// - Supports both 3D Non-AR worlds (direct dual-eye render) AND Laser Tag AR passthrough
    ///   (renders live ARCamera background to a shared RenderTexture quad behind both stereo eyes).
    /// - Provides a crisp World-Space VR HUD (ammo, score/HP, fire mode, reticle) visible in both eyes
    ///   plus a thin vertical black center divider to prevent cross-eye bleed.
    /// </summary>
    public class CardboardVRRig : MonoBehaviour
    {
        [Header("Stereo Optics")]
        [SerializeField] private float interpupillaryDistanceMeters = 0.064f;
        [SerializeField] private float stereoFovDegrees = 76f;

        public bool IsVRActive { get; private set; }

        private Camera _mainCam;
        private ARCameraBackground _arCamBg;
        private Camera _leftEyeCam;
        private Camera _rightEyeCam;
        private GameObject _eyeRigRoot;

        // AR Passthrough quad for Laser Tag AR stereo mode
        private RenderTexture _arPassthroughRT;
        private GameObject _arPassthroughQuad;
        private Material _arPassthroughMat;
        private Material _vrReticleDotMat;

        // World-space stereo HUD attached to ARCamera
        private GameObject _vrHudRoot;
        private GameObject _vrReticleDot;
        private TMP_Text _vrAmmoText;
        private TMP_Text _vrInfoText;
        private TMP_Text _vrStatusText;

        // Thin black vertical divider overlay between Left & Right eyes
        private GameObject _dividerCanvasGo;

        private bool _origMainCamEnabled = true;
        private RenderTexture _origMainCamTarget;
        private bool _usingArPassthrough;

        public void ActivateVR(Camera mainCam, bool arPassthroughActive)
        {
            if (mainCam == null) return;
            _mainCam = mainCam;
            _arCamBg = _mainCam.GetComponent<ARCameraBackground>();
            _usingArPassthrough = arPassthroughActive && _arCamBg != null && _arCamBg.enabled;

            EnsureStereoRig();
            SyncCameraProperties();

            if (!IsVRActive)
            {
                _origMainCamEnabled = _mainCam.enabled;
                _origMainCamTarget = _mainCam.targetTexture;
            }

            if (_usingArPassthrough)
            {
                EnsureArPassthroughQuad();
                _mainCam.targetTexture = _arPassthroughRT;
                _mainCam.enabled = true;
                _arPassthroughQuad.SetActive(true);
            }
            else
            {
                if (_arPassthroughQuad != null) _arPassthroughQuad.SetActive(false);
                _mainCam.targetTexture = null;
                _mainCam.enabled = false;
            }

            _eyeRigRoot.SetActive(true);
            _vrHudRoot.SetActive(true);
            _dividerCanvasGo.SetActive(true);
            IsVRActive = true;
        }

        public void DeactivateVR()
        {
            if (!IsVRActive) return;
            IsVRActive = false;

            if (_eyeRigRoot != null) _eyeRigRoot.SetActive(false);
            if (_vrHudRoot != null) _vrHudRoot.SetActive(false);
            if (_dividerCanvasGo != null) _dividerCanvasGo.SetActive(false);
            if (_arPassthroughQuad != null) _arPassthroughQuad.SetActive(false);

            if (_mainCam != null)
            {
                _mainCam.targetTexture = _origMainCamTarget;
                _mainCam.enabled = _origMainCamEnabled;
            }
        }

        public void UpdateVrHud(string ammoText, string infoText, string statusText, bool showReticle)
        {
            if (_vrAmmoText != null) _vrAmmoText.text = ammoText ?? "";
            if (_vrInfoText != null) _vrInfoText.text = infoText ?? "";
            if (_vrStatusText != null) _vrStatusText.text = statusText ?? "";
            if (_vrReticleDot != null) _vrReticleDot.SetActive(showReticle);
        }

        private void OnDestroy()
        {
            DeactivateVR();
            if (_arPassthroughRT != null)
            {
                _arPassthroughRT.Release();
                Destroy(_arPassthroughRT);
            }
            if (_arPassthroughMat != null) Destroy(_arPassthroughMat);
            if (_vrReticleDotMat != null) Destroy(_vrReticleDotMat);
            if (_eyeRigRoot != null) Destroy(_eyeRigRoot);
            if (_vrHudRoot != null) Destroy(_vrHudRoot);
            if (_dividerCanvasGo != null) Destroy(_dividerCanvasGo);
            if (_arPassthroughQuad != null) Destroy(_arPassthroughQuad);
        }

        private void EnsureStereoRig()
        {
            if (_eyeRigRoot != null) return;

            _eyeRigRoot = new GameObject("CardboardStereoEyes");
            _eyeRigRoot.transform.SetParent(_mainCam.transform, false);

            float halfIpd = interpupillaryDistanceMeters * 0.5f;
            _leftEyeCam = CreateEyeCamera("VR_LeftEyeCamera", new Vector3(-halfIpd, 0f, 0f), new Rect(0f, 0f, 0.5f, 1f));
            _rightEyeCam = CreateEyeCamera("VR_RightEyeCamera", new Vector3(halfIpd, 0f, 0f), new Rect(0.5f, 0f, 0.5f, 1f));

            BuildWorldSpaceVrHud();
            BuildCenterDividerCanvas();

            _eyeRigRoot.SetActive(false);
            _vrHudRoot.SetActive(false);
            _dividerCanvasGo.SetActive(false);
        }

        private Camera CreateEyeCamera(string name, Vector3 localPos, Rect viewportRect)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_eyeRigRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;

            Camera eye = go.AddComponent<Camera>();
            eye.rect = viewportRect;
            eye.fieldOfView = stereoFovDegrees;
            eye.depth = _mainCam.depth + 2f;

            var uac = go.AddComponent<UniversalAdditionalCameraData>();
            uac.renderPostProcessing = false;
            uac.requiresDepthTexture = false;
            uac.requiresColorTexture = false;
            return eye;
        }

        private void SyncCameraProperties()
        {
            if (_leftEyeCam == null || _rightEyeCam == null || _mainCam == null) return;
            foreach (Camera eye in new[] { _leftEyeCam, _rightEyeCam })
            {
                eye.clearFlags = _mainCam.clearFlags;
                eye.backgroundColor = _usingArPassthrough ? Color.black : _mainCam.backgroundColor;
                eye.nearClipPlane = Mathf.Max(0.03f, _mainCam.nearClipPlane);
                eye.farClipPlane = _mainCam.farClipPlane;
                eye.cullingMask = _mainCam.cullingMask;
                eye.fieldOfView = stereoFovDegrees;
            }
        }

        private void EnsureArPassthroughQuad()
        {
            if (_arPassthroughRT == null)
            {
                _arPassthroughRT = new RenderTexture(960, 540, 16, RenderTextureFormat.ARGB32);
                _arPassthroughRT.Create();
            }

            if (_arPassthroughQuad != null) return;

            _arPassthroughQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _arPassthroughQuad.name = "VR_ARPassthroughQuad";
            Destroy(_arPassthroughQuad.GetComponent<Collider>());
            _arPassthroughQuad.transform.SetParent(_mainCam.transform, false);
            const float dist = 42f;
            float h = 2f * dist * Mathf.Tan(stereoFovDegrees * 0.5f * Mathf.Deg2Rad) * 1.15f;
            float w = h * (16f / 9f);
            _arPassthroughQuad.transform.localPosition = new Vector3(0f, 0f, dist);
            _arPassthroughQuad.transform.localScale = new Vector3(w, h, 1f);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            _arPassthroughMat = new Material(unlit);
            if (_arPassthroughMat.HasProperty("_BaseMap")) _arPassthroughMat.SetTexture("_BaseMap", _arPassthroughRT);
            if (_arPassthroughMat.HasProperty("_MainTex")) _arPassthroughMat.SetTexture("_MainTex", _arPassthroughRT);
            MeshRenderer mr = _arPassthroughQuad.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _arPassthroughMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private void BuildWorldSpaceVrHud()
        {
            _vrHudRoot = new GameObject("CardboardVR_WorldHUD");
            _vrHudRoot.transform.SetParent(_mainCam.transform, false);
            _vrHudRoot.transform.localPosition = new Vector3(0f, 0f, 2.0f);
            _vrHudRoot.transform.localRotation = Quaternion.identity;

            // Crisp floating stereo reticle dot right at convergence center
            _vrReticleDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _vrReticleDot.name = "VR_ReticleDot";
            Destroy(_vrReticleDot.GetComponent<Collider>());
            _vrReticleDot.transform.SetParent(_vrHudRoot.transform, false);
            _vrReticleDot.transform.localPosition = Vector3.zero;
            _vrReticleDot.transform.localScale = Vector3.one * 0.022f;
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _vrReticleDotMat = new Material(unlit);
            Color dotCol = new Color(0.15f, 0.95f, 1.0f, 1f);
            if (_vrReticleDotMat.HasProperty("_BaseColor")) _vrReticleDotMat.SetColor("_BaseColor", dotCol);
            else _vrReticleDotMat.color = dotCol;
            MeshRenderer dmr = _vrReticleDot.GetComponent<MeshRenderer>();
            if (dmr != null)
            {
                dmr.sharedMaterial = _vrReticleDotMat;
                dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                dmr.receiveShadows = false;
            }

            // World-space Canvas below eye level for comfortable binocular reading
            GameObject canvasGo = new GameObject("VR_HudCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(_vrHudRoot.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, -0.34f, 0f);
            canvasGo.transform.localScale = Vector3.one * 0.00145f;

            Canvas c = canvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            RectTransform rt = canvasGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(540f, 160f);

            TMP_FontAsset font = TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;

            _vrInfoText = CreateWorldTmp("VR_InfoText", canvasGo.transform, "", new Vector2(0f, 44f), new Vector2(520f, 42f), 26, new Color(1f, 0.86f, 0.30f, 1f), font);
            _vrAmmoText = CreateWorldTmp("VR_AmmoText", canvasGo.transform, "12 / 12", new Vector2(0f, 0f), new Vector2(520f, 48f), 34, Color.white, font);
            _vrStatusText = CreateWorldTmp("VR_StatusText", canvasGo.transform, "", new Vector2(0f, -44f), new Vector2(520f, 38f), 22, new Color(0.42f, 0.94f, 1f, 1f), font);
        }

        private static TMP_Text CreateWorldTmp(string name, Transform parent, string text, Vector2 pos, Vector2 size, float fontSize, Color color, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private void BuildCenterDividerCanvas()
        {
            _dividerCanvasGo = new GameObject("CardboardVR_DividerCanvas", typeof(RectTransform), typeof(Canvas));
            Canvas c = _dividerCanvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 500;

            GameObject bar = new GameObject("DividerLine", typeof(RectTransform), typeof(Image));
            bar.transform.SetParent(_dividerCanvasGo.transform, false);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(-2f, 0f);
            rt.offsetMax = new Vector2(2f, 0f);
            Image img = bar.GetComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;
        }
    }
}
