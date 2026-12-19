using UnityEngine;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Controls the first-person 3D weapon rig attached to the AR Main Camera.
    /// Supports seamless switching between:
    /// 1) 9mm Tactical Pistol (blowback slide + detachable magazine reload) — Multiplayer AR.
    /// 2) 12-Gauge Double-Barrel Break-Action Hunting Shotgun (hinged barrels snap open + dual shells load + snap shut!) — Solo Duck Hunt AR.
    /// Automatically adapts framing to the live ARCore camera FOV/aspect ratio.
    /// </summary>
    public class FirstPersonWeaponRig : MonoBehaviour
    {
        [Header("Rig Pivot")]
        [SerializeField] private Transform weaponPivot;

        [Header("Pistol Visual Slot (Multiplayer)")]
        [SerializeField] private GameObject pistolModelRoot;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private GameObject muzzleFlashVisual;
        [SerializeField] private Light muzzleLight;
        [SerializeField] private ParticleSystem muzzleParticles;
        [SerializeField] private Transform slideTransform;
        [SerializeField] private Transform magazineTransform;
        [SerializeField] private Renderer statusLedRenderer;

        [Header("Shotgun Visual Slot (Solo Duck Hunt)")]
        [SerializeField] private GameObject shotgunModelRoot;
        [SerializeField] private Transform shotgunMuzzlePoint;
        [SerializeField] private GameObject shotgunMuzzleFlashVisual;
        [SerializeField] private Light shotgunMuzzleLight;
        [SerializeField] private ParticleSystem shotgunMuzzleParticles;
        [SerializeField] private Transform shotgunBreakBarrelPivot;
        [SerializeField] private Transform shotgunShellsTransform;
        [SerializeField] private Renderer shotgunSightBeadRenderer;

        [Header("ARCore FOV-Adaptive FPS Framing")]
        [SerializeField] private bool useViewportAdaptivePlacement = true;
        [SerializeField] private Vector2 pistolViewportAnchor = new Vector2(0.64f, 0.25f);
        [SerializeField] private float pistolDistanceFromCamera = 0.34f;
        [SerializeField] private Vector3 pistolRestLocalEuler = new Vector3(3.5f, -9.5f, 1.5f);

        [Header("Shotgun First-Person Shoulder Aiming (Barrel Tip Aligned to Crosshair)")]
        [SerializeField] private Vector3 shotgunShoulderLocalPos = new Vector3(0.088f, -0.114f, 0.045f);
        [SerializeField] private Vector2 shotgunTipCrosshairViewport = new Vector2(0.50f, 0.50f);
        [SerializeField] private Vector3 shotgunLocalBeadOffset = new Vector3(0f, 0.0392f, 0.548f);

        [SerializeField] private Vector3 fallbackRestLocalPosition = new Vector3(0.11f, -0.09f, 0.34f);

        [Header("Reload Animation Settings")]
        [SerializeField] private Vector3 reloadTiltPosition = new Vector3(-0.03f, -0.055f, -0.02f);
        [SerializeField] private Vector3 reloadTiltEuler = new Vector3(24f, 26f, -36f);
        [SerializeField] private Vector3 shotgunReloadTiltPosition = new Vector3(-0.025f, 0.022f, 0.215f);
        [SerializeField] private Vector3 shotgunReloadTiltEuler = new Vector3(14f, -16f, 18f);
        [SerializeField] private float magazineDropDistance = 0.13f;
        [SerializeField] private float breakBarrelOpenAngle = 42f;
        [SerializeField] private float shellLoadTravelDistance = 0.14f;

        [Header("Idle Breathing")]
        [SerializeField] private float idleBobAmplitude = 0.0022f;
        [SerializeField] private float idleBobFrequency = 1.8f;

        public Transform MuzzlePoint
        {
            get
            {
                if (_modelKind == ActiveModelKind.Shotgun && shotgunMuzzlePoint != null) return shotgunMuzzlePoint;
                if (_modelKind == ActiveModelKind.Uzi && _uziMuzzlePoint != null) return _uziMuzzlePoint;
                if (_modelKind == ActiveModelKind.AK47 && _ak47MuzzlePoint != null) return _ak47MuzzlePoint;
                return muzzlePoint != null ? muzzlePoint : weaponPivot;
            }
        }

        private enum ActiveModelKind { Pistol, Shotgun, Uzi, AK47 }

        private WeaponConfigSO _activeConfig;
        private ActiveModelKind _modelKind = ActiveModelKind.Pistol;
        private bool _isShotgunActive => _modelKind == ActiveModelKind.Shotgun;
        private bool _isWeaponVisible;

        private GameObject _uziModelRoot;
        private Transform _uziMuzzlePoint;
        private GameObject _uziMuzzleFlash;
        private Transform _uziBolt;
        private Transform _uziMag;
        private Vector3 _uziBoltRest;
        private Vector3 _uziMagRest;

        private GameObject _ak47ModelRoot;
        private Transform _ak47MuzzlePoint;
        private GameObject _ak47MuzzleFlash;
        private Transform _ak47Bolt;
        private Transform _ak47Mag;
        private Vector3 _ak47BoltRest;
        private Vector3 _ak47MagRest;

        private Camera _parentCamera;
        private Transform _cameraTransform;
        private Quaternion _previousCameraRotation;

        private Vector3 _slideRestLocalPos;
        private Vector3 _magRestLocalPos;
        private Vector3 _shellsRestLocalPos;
        private Quaternion _breakBarrelRestRot;
        private bool _hasSlideRest;
        private bool _hasMagRest;
        private bool _hasShellsRest;
        private bool _hasBreakBarrelRest;

        private Vector3 _currentRecoilPos;
        private Vector3 _currentRecoilEuler;
        private Vector3 _currentSwayPos;
        private float _slideBlowback;

        private bool _isReloading;
        private float _reloadProgress;
        private float _muzzleFlashTimer;
        private bool _isReloadLedMode;

        private void Awake()
        {
            if (weaponPivot == null) weaponPivot = transform;

            _cameraTransform = transform.parent;
            if (_cameraTransform != null)
            {
                _parentCamera = _cameraTransform.GetComponent<Camera>();
                _previousCameraRotation = _cameraTransform.rotation;
            }

            CacheArticulatedRestPoses();
            BuildProceduralUziAndAK47IfNeeded();
            ApplyActiveWeaponModelVisibility();
            ApplyRestPose();
            SetAllMuzzleFlashesActive(false);
        }

        private void LateUpdate()
        {
            UpdateSway();
            UpdateRecoilRecovery();
            UpdateMuzzleFlashTimer();
            UpdateArticulatedParts();
            UpdateReloadLedPulse();
            ApplyCombinedTransform();
        }

        public void Configure(WeaponConfigSO config)
        {
            _activeConfig = config;
            if (config != null && config.isBreakActionShotgun) _modelKind = ActiveModelKind.Shotgun;
            else if (config != null && !string.IsNullOrEmpty(config.weaponId) && config.weaponId.Contains("uzi")) _modelKind = ActiveModelKind.Uzi;
            else if (config != null && !string.IsNullOrEmpty(config.weaponId) && config.weaponId.Contains("ak47")) _modelKind = ActiveModelKind.AK47;
            else _modelKind = ActiveModelKind.Pistol;

            _isReloading = false;
            _reloadProgress = 0f;
            _currentRecoilPos = Vector3.zero;
            _currentRecoilEuler = Vector3.zero;
            _slideBlowback = 0f;

            ApplyActiveWeaponModelVisibility();
            SetAllMuzzleFlashesActive(false);
            ResetArticulatedPartsImmediate();
        }

        public void RegisterMuzzleFlashObjects(GameObject flashVisual, Light lightComponent)
        {
            muzzleFlashVisual = flashVisual;
            muzzleLight = lightComponent;
            SetAllMuzzleFlashesActive(false);
        }

        public void RegisterBlasterParts(
            Transform muzzle,
            GameObject flashVisual,
            Light lightComponent,
            ParticleSystem sparks,
            Transform slide,
            Transform magazine,
            Renderer statusLed)
        {
            muzzlePoint = muzzle;
            muzzleFlashVisual = flashVisual;
            muzzleLight = lightComponent;
            muzzleParticles = sparks;
            slideTransform = slide;
            magazineTransform = magazine;
            statusLedRenderer = statusLed;
            CacheArticulatedRestPoses();
            SetAllMuzzleFlashesActive(false);
        }

        public void TriggerFireFeedback()
        {
            float kickback = _activeConfig != null ? _activeConfig.recoilKickback : 0.042f;
            float pitch = _activeConfig != null ? _activeConfig.recoilPitchDegrees : 9.5f;
            float flashDuration = _activeConfig != null ? _activeConfig.muzzleFlashDuration : 0.055f;
            float blowback = _activeConfig != null ? _activeConfig.slideBlowbackDistance : 0.036f;

            _currentRecoilPos += new Vector3(0f, _isShotgunActive ? 0.014f : 0.008f, -kickback);
            _currentRecoilPos.z = Mathf.Clamp(_currentRecoilPos.z, -kickback * 1.8f, 0f);

            _currentRecoilEuler += new Vector3(-pitch, Random.Range(-1.8f, 1.8f), Random.Range(-2.2f, 2.2f));
            _currentRecoilEuler.x = Mathf.Clamp(_currentRecoilEuler.x, -pitch * 2.2f, 0f);

            if (!_isShotgunActive)
            {
                _slideBlowback = blowback;
            }

            _muzzleFlashTimer = flashDuration;
            SetActiveMuzzleFlash(true);

            GameObject activeFlash = _modelKind switch
            {
                ActiveModelKind.Shotgun => shotgunMuzzleFlashVisual,
                ActiveModelKind.Uzi => _uziMuzzleFlash,
                ActiveModelKind.AK47 => _ak47MuzzleFlash,
                _ => muzzleFlashVisual
            };
            if (activeFlash != null)
            {
                activeFlash.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            }

            ParticleSystem activePs = _isShotgunActive ? shotgunMuzzleParticles : muzzleParticles;
            if (activePs != null)
            {
                activePs.Emit(_isShotgunActive ? 22 : 12);
            }

            if (_modelKind == ActiveModelKind.Pistol || _modelKind == ActiveModelKind.Uzi || _modelKind == ActiveModelKind.AK47)
            {
                SpawnEjectedShellCasing();
            }
        }

        private Material _brassCasingMat;
        private Material _akCopperCasingMat;
        private readonly System.Collections.Generic.List<ShellCasingMotion> _casingPool = new System.Collections.Generic.List<ShellCasingMotion>(16);
        private int _nextCasingIdx;
        private const int CasingPoolSize = 16;

        private void OnDestroy()
        {
            if (_brassCasingMat != null) Destroy(_brassCasingMat);
            if (_akCopperCasingMat != null) Destroy(_akCopperCasingMat);
            for (int i = 0; i < _casingPool.Count; i++)
            {
                if (_casingPool[i] != null) Destroy(_casingPool[i].gameObject);
            }
            _casingPool.Clear();
        }

        private void SpawnEjectedShellCasing()
        {
            if (weaponPivot == null) return;

            if (_brassCasingMat == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _brassCasingMat = new Material(lit) { color = new Color(0.95f, 0.74f, 0.22f, 1f) };
                if (_brassCasingMat.HasProperty("_BaseColor")) _brassCasingMat.SetColor("_BaseColor", new Color(0.95f, 0.74f, 0.22f, 1f));
                if (_brassCasingMat.HasProperty("_Metallic")) _brassCasingMat.SetFloat("_Metallic", 0.94f);
                if (_brassCasingMat.HasProperty("_Smoothness")) _brassCasingMat.SetFloat("_Smoothness", 0.82f);

                _akCopperCasingMat = new Material(lit) { color = new Color(0.84f, 0.56f, 0.20f, 1f) };
                if (_akCopperCasingMat.HasProperty("_BaseColor")) _akCopperCasingMat.SetColor("_BaseColor", new Color(0.84f, 0.56f, 0.20f, 1f));
                if (_akCopperCasingMat.HasProperty("_Metallic")) _akCopperCasingMat.SetFloat("_Metallic", 0.92f);
                if (_akCopperCasingMat.HasProperty("_Smoothness")) _akCopperCasingMat.SetFloat("_Smoothness", 0.78f);
            }

            if (_casingPool.Count == 0)
            {
                for (int i = 0; i < CasingPoolSize; i++)
                {
                    GameObject pooled = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    pooled.name = $"PooledShellCasing_{i}";
                    Destroy(pooled.GetComponent<Collider>());
                    MeshRenderer pmr = pooled.GetComponent<MeshRenderer>();
                    if (pmr != null)
                    {
                        pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        pmr.receiveShadows = false;
                    }
                    pooled.SetActive(false);
                    _casingPool.Add(pooled.AddComponent<ShellCasingMotion>());
                }
            }

            Vector3 localPortOffset = _modelKind switch
            {
                ActiveModelKind.Uzi => new Vector3(0.032f, 0.024f, 0.045f),
                ActiveModelKind.AK47 => new Vector3(0.034f, 0.022f, 0.055f),
                _ => new Vector3(0.028f, 0.036f, 0.035f)
            };

            Vector3 casingScale = _modelKind == ActiveModelKind.AK47
                ? new Vector3(0.011f, 0.022f, 0.011f)
                : new Vector3(0.010f, 0.014f, 0.010f);

            ShellCasingMotion motion = _casingPool[_nextCasingIdx % _casingPool.Count];
            _nextCasingIdx = (_nextCasingIdx + 1) % _casingPool.Count;
            if (motion == null) return;

            GameObject casing = motion.gameObject;
            casing.transform.position = weaponPivot.TransformPoint(localPortOffset);
            casing.transform.rotation = weaponPivot.rotation * Quaternion.Euler(0f, 0f, 90f);
            casing.transform.localScale = casingScale;

            MeshRenderer mr = casing.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = _modelKind == ActiveModelKind.AK47 ? _akCopperCasingMat : _brassCasingMat;
            }

            // Launch cleanly out to the right-up-back of the weapon with lively spin!
            Vector3 right = _cameraTransform != null ? _cameraTransform.right : weaponPivot.right;
            Vector3 up = _cameraTransform != null ? _cameraTransform.up : weaponPivot.up;
            Vector3 fwd = _cameraTransform != null ? _cameraTransform.forward : weaponPivot.forward;

            float sideSpeed = _modelKind == ActiveModelKind.AK47 ? Random.Range(2.1f, 2.8f) : Random.Range(1.5f, 2.2f);
            float upSpeed = Random.Range(1.1f, 1.8f);
            float backSpeed = Random.Range(-0.25f, 0.45f);
            Vector3 vel = right * sideSpeed + up * upSpeed - fwd * backSpeed;
            Vector3 spin = new Vector3(Random.Range(420f, 880f), Random.Range(-520f, 520f), Random.Range(420f, 920f));

            casing.SetActive(true);
            motion.Init(vel, spin, 1.05f);
        }

        public void TriggerDryFireFeedback()
        {
            _currentRecoilPos += new Vector3(0f, -0.002f, -0.006f);
            _currentRecoilEuler += new Vector3(1.8f, 0f, Random.Range(-1.2f, 1.2f));
        }

        public void SetReloadingVisual(bool reloading)
        {
            _isReloading = reloading;
            _isReloadLedMode = reloading;
            if (!reloading)
            {
                _reloadProgress = 0f;
                ResetArticulatedPartsImmediate();
            }
        }

        public void SetReloadProgress(float normalizedProgress)
        {
            _reloadProgress = Mathf.Clamp01(normalizedProgress);
        }

        public void UpdateAmmoLed(int currentAmmo, int maxAmmo, bool isReloading)
        {
            _isReloadLedMode = isReloading;
            if (_isShotgunActive || statusLedRenderer == null || isReloading)
            {
                return;
            }

            Color ledColor;
            if (currentAmmo <= 0) ledColor = new Color(1.0f, 0.16f, 0.16f, 1f);
            else if (currentAmmo <= Mathf.Max(2, maxAmmo / 4)) ledColor = new Color(1.0f, 0.62f, 0.08f, 1f);
            else ledColor = new Color(0.18f, 0.95f, 0.45f, 1f);

            ApplyLedColor(ledColor);
        }

        public void SetWeaponVisible(bool visible)
        {
            _isWeaponVisible = visible;
            ApplyActiveWeaponModelVisibility();
            if (!visible)
            {
                SetAllMuzzleFlashesActive(false);
            }
        }

        private void ApplyActiveWeaponModelVisibility()
        {
            if (pistolModelRoot != null) pistolModelRoot.SetActive(_isWeaponVisible && _modelKind == ActiveModelKind.Pistol);
            if (shotgunModelRoot != null) shotgunModelRoot.SetActive(_isWeaponVisible && _modelKind == ActiveModelKind.Shotgun);
            if (_uziModelRoot != null) _uziModelRoot.SetActive(_isWeaponVisible && _modelKind == ActiveModelKind.Uzi);
            if (_ak47ModelRoot != null) _ak47ModelRoot.SetActive(_isWeaponVisible && _modelKind == ActiveModelKind.AK47);
        }

        private void BuildProceduralUziAndAK47IfNeeded()
        {
            Transform parent = weaponPivot != null ? weaponPivot : transform;
            if (_uziModelRoot == null)
            {
                _uziModelRoot = ProceduralFirearmModels.BuildUziModel(parent, out _uziMuzzlePoint, out _uziMuzzleFlash, out _uziBolt, out _uziMag);
                if (_uziBolt != null) _uziBoltRest = _uziBolt.localPosition;
                if (_uziMag != null) _uziMagRest = _uziMag.localPosition;
                _uziModelRoot.SetActive(false);
            }
            if (_ak47ModelRoot == null)
            {
                _ak47ModelRoot = ProceduralFirearmModels.BuildAK47Model(parent, out _ak47MuzzlePoint, out _ak47MuzzleFlash, out _ak47Bolt, out _ak47Mag);
                if (_ak47Bolt != null) _ak47BoltRest = _ak47Bolt.localPosition;
                if (_ak47Mag != null) _ak47MagRest = _ak47Mag.localPosition;
                _ak47ModelRoot.SetActive(false);
            }
        }

        public GameObject CreateCounterDisplayModel(int tier, Transform parent)
        {
            GameObject clone = null;
            if (tier == 0 && pistolModelRoot != null)
            {
                clone = Instantiate(pistolModelRoot, parent, false);
            }
            else if (tier == 1 && shotgunModelRoot != null)
            {
                clone = Instantiate(shotgunModelRoot, parent, false);
            }
            else if (tier == 2)
            {
                clone = ProceduralFirearmModels.BuildUziModel(parent, out _, out GameObject flash, out _, out _);
                if (flash != null) flash.SetActive(false);
            }
            else if (tier == 3)
            {
                clone = ProceduralFirearmModels.BuildAK47Model(parent, out _, out GameObject flash, out _, out _);
                if (flash != null) flash.SetActive(false);
            }

            if (clone != null)
            {
                clone.name = $"CounterDisplayWeapon_{tier}";
                clone.SetActive(true);
                foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (Light l in clone.GetComponentsInChildren<Light>(true)) l.enabled = false;
                foreach (ParticleSystem ps in clone.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                foreach (Transform t in clone.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.Contains("MuzzleFlash")) t.gameObject.SetActive(false);
                }
            }
            return clone;
        }

        /// <summary>
        /// Returns the exact screen viewport point for aiming:
        /// - Pistol / Assault Rifle / Plasma Rifle: true screen center (0.50, 0.50) matching Crosshair.
        /// - Double-Barrel Shotgun: exact live rendered world center of the white front sight bead
        ///   (or exact resting bead offset during recoil/reload)!
        /// </summary>
        public Vector2 GetExactAimViewportPoint(Camera cam)
        {
            if (!_isShotgunActive || cam == null || _cameraTransform == null)
            {
                return new Vector2(0.5f, 0.5f);
            }

            Vector3 beadWorld;
            bool isSettled = !_isReloading &&
                             _currentRecoilPos.sqrMagnitude < 0.000008f &&
                             _currentRecoilEuler.sqrMagnitude < 0.04f;
            if (isSettled && shotgunSightBeadRenderer != null && shotgunSightBeadRenderer.gameObject.activeInHierarchy)
            {
                beadWorld = shotgunSightBeadRenderer.bounds.center;
            }
            else
            {
                Vector3 restPos = ComputeAdaptiveRestLocalPosition();
                Quaternion restRot = ComputeAdaptiveRestLocalRotation(restPos);
                Vector3 beadLocal = restPos + restRot * shotgunLocalBeadOffset;
                beadWorld = _cameraTransform.TransformPoint(beadLocal);
            }

            Vector3 vp = cam.WorldToViewportPoint(beadWorld);
            if (vp.z > 0.05f && !float.IsNaN(vp.x) && !float.IsNaN(vp.y) && !float.IsInfinity(vp.x) && !float.IsInfinity(vp.y))
            {
                return new Vector2(Mathf.Clamp01(vp.x), Mathf.Clamp01(vp.y));
            }

            return new Vector2(0.5f, 0.5f);
        }

        private Vector3 ComputeAdaptiveRestLocalPosition()
        {
            if (_isShotgunActive)
            {
                // Shoulder-tucked shotgun pose: receiver sits at bottom-right shoulder edge
                // and the wooden buttstock (z < -0.05) remains cleanly behind the camera lens!
                return shotgunShoulderLocalPos;
            }

            if (useViewportAdaptivePlacement && _parentCamera != null && _cameraTransform != null)
            {
                Vector3 worldAnchor = _parentCamera.ViewportToWorldPoint(
                    new Vector3(pistolViewportAnchor.x, pistolViewportAnchor.y, pistolDistanceFromCamera));
                Vector3 localAnchor = _cameraTransform.InverseTransformPoint(worldAnchor);

                if (!float.IsNaN(localAnchor.x) && !float.IsInfinity(localAnchor.x) && localAnchor.z > 0.1f)
                {
                    return localAnchor;
                }
            }

            return fallbackRestLocalPosition;
        }

        private Quaternion ComputeAdaptiveRestLocalRotation(Vector3 restPos)
        {
            if (!_isShotgunActive)
            {
                return Quaternion.Euler(pistolRestLocalEuler);
            }

            // Compute exact convergence rotation so the glowing front sight bead at the barrel tip
            // projects directly underneath the center screen crosshair regardless of phone FOV / aspect ratio!
            float beadLen = shotgunLocalBeadOffset.magnitude;
            float tipDepth = restPos.z + Mathf.Sqrt(Mathf.Max(0.16f, beadLen * beadLen - (restPos.x * restPos.x + restPos.y * restPos.y)));
            Vector3 targetTipLocal = new Vector3(0f, -0.015f, tipDepth);

            if (_parentCamera != null && _cameraTransform != null)
            {
                Vector3 worldTip = _parentCamera.ViewportToWorldPoint(
                    new Vector3(shotgunTipCrosshairViewport.x, shotgunTipCrosshairViewport.y, tipDepth));
                Vector3 candidate = _cameraTransform.InverseTransformPoint(worldTip);
                if (!float.IsNaN(candidate.x) && !float.IsInfinity(candidate.x) && candidate.z > restPos.z + 0.15f)
                {
                    targetTipLocal = candidate;
                }
            }

            Vector3 dirToTip = targetTipLocal - restPos;
            if (dirToTip.sqrMagnitude < 0.0001f)
            {
                return Quaternion.identity;
            }

            Quaternion lookRot = Quaternion.LookRotation(dirToTip.normalized, Vector3.up);
            float beadElevationDeg = Mathf.Atan2(shotgunLocalBeadOffset.y, shotgunLocalBeadOffset.z) * Mathf.Rad2Deg;
            return lookRot * Quaternion.Euler(beadElevationDeg, 0f, 0f);
        }

        private void CacheArticulatedRestPoses()
        {
            if (slideTransform != null) { _slideRestLocalPos = slideTransform.localPosition; _hasSlideRest = true; }
            if (magazineTransform != null) { _magRestLocalPos = magazineTransform.localPosition; _hasMagRest = true; }
            if (shotgunBreakBarrelPivot != null) { _breakBarrelRestRot = shotgunBreakBarrelPivot.localRotation; _hasBreakBarrelRest = true; }
            if (shotgunShellsTransform != null) { _shellsRestLocalPos = shotgunShellsTransform.localPosition; _hasShellsRest = true; }
        }

        private void ResetArticulatedPartsImmediate()
        {
            if (_hasSlideRest && slideTransform != null) slideTransform.localPosition = _slideRestLocalPos;
            if (_hasMagRest && magazineTransform != null) magazineTransform.localPosition = _magRestLocalPos;
            if (_uziBolt != null) _uziBolt.localPosition = _uziBoltRest;
            if (_uziMag != null) _uziMag.localPosition = _uziMagRest;
            if (_ak47Bolt != null) _ak47Bolt.localPosition = _ak47BoltRest;
            if (_ak47Mag != null) _ak47Mag.localPosition = _ak47MagRest;
            if (_hasBreakBarrelRest && shotgunBreakBarrelPivot != null) shotgunBreakBarrelPivot.localRotation = _breakBarrelRestRot;
            if (_hasShellsRest && shotgunShellsTransform != null) shotgunShellsTransform.localPosition = _shellsRestLocalPos;
        }

        private void ApplyRestPose()
        {
            if (weaponPivot != null)
            {
                Vector3 restPos = ComputeAdaptiveRestLocalPosition();
                weaponPivot.localPosition = restPos;
                weaponPivot.localRotation = ComputeAdaptiveRestLocalRotation(restPos);
            }
        }

        private void UpdateSway()
        {
            if (_cameraTransform == null) return;

            float swayAmount = _activeConfig != null ? _activeConfig.swayPositionAmount : 0.012f;
            float swaySpeed = _activeConfig != null ? _activeConfig.swaySmoothSpeed : 8f;

            Quaternion deltaRotation = Quaternion.Inverse(_previousCameraRotation) * _cameraTransform.rotation;
            _previousCameraRotation = _cameraTransform.rotation;

            Vector3 deltaEuler = NormalizeEuler(deltaRotation.eulerAngles);
            Vector3 targetSway = new Vector3(
                Mathf.Clamp(-deltaEuler.y * 0.003f, -swayAmount, swayAmount),
                Mathf.Clamp(deltaEuler.x * 0.003f, -swayAmount, swayAmount),
                0f
            );

            _currentSwayPos = Vector3.Lerp(_currentSwayPos, targetSway, Time.deltaTime * swaySpeed);
        }

        private void UpdateRecoilRecovery()
        {
            float recoverySpeed = _activeConfig != null ? _activeConfig.recoilRecoverySpeed : 14f;
            _currentRecoilPos = Vector3.Lerp(_currentRecoilPos, Vector3.zero, Time.deltaTime * recoverySpeed);
            _currentRecoilEuler = Vector3.Lerp(_currentRecoilEuler, Vector3.zero, Time.deltaTime * recoverySpeed);
            _slideBlowback = Mathf.Lerp(_slideBlowback, 0f, Time.deltaTime * (recoverySpeed * 1.4f));
        }

        private void UpdateMuzzleFlashTimer()
        {
            if (_muzzleFlashTimer <= 0f) return;
            _muzzleFlashTimer -= Time.deltaTime;
            if (_muzzleFlashTimer <= 0f) SetAllMuzzleFlashesActive(false);
        }

        private void UpdateArticulatedParts()
        {
            if (_isShotgunActive)
            {
                UpdateShotgunBreakActionReload();
                return;
            }

            // Pistol blowback slide & magazine animation
            float reloadRackOffset = 0f;
            float magDropFactor = 0f;

            if (_isReloading)
            {
                if (_reloadProgress >= 0.08f && _reloadProgress < 0.34f)
                    magDropFactor = Mathf.SmoothStep(0f, 1f, (_reloadProgress - 0.08f) / 0.26f);
                else if (_reloadProgress >= 0.34f && _reloadProgress < 0.48f)
                    magDropFactor = 1f;
                else if (_reloadProgress >= 0.48f && _reloadProgress < 0.68f)
                    magDropFactor = Mathf.SmoothStep(1f, 0f, (_reloadProgress - 0.48f) / 0.20f);

                if (_reloadProgress >= 0.72f && _reloadProgress <= 0.90f)
                {
                    float rackT = (_reloadProgress - 0.72f) / 0.18f;
                    float blowback = _activeConfig != null ? _activeConfig.slideBlowbackDistance : 0.036f;
                    reloadRackOffset = Mathf.Sin(rackT * Mathf.PI) * blowback * 1.15f;
                }
            }

            if (_modelKind == ActiveModelKind.Uzi)
            {
                float totalBack = Mathf.Max(_slideBlowback, reloadRackOffset);
                if (_uziBolt != null) _uziBolt.localPosition = _uziBoltRest + new Vector3(0f, 0f, -totalBack);
                if (_uziMag != null) _uziMag.localPosition = _uziMagRest + new Vector3(0f, -magDropFactor * magazineDropDistance, 0f);
                return;
            }
            if (_modelKind == ActiveModelKind.AK47)
            {
                float totalBack = Mathf.Max(_slideBlowback, reloadRackOffset);
                if (_ak47Bolt != null) _ak47Bolt.localPosition = _ak47BoltRest + new Vector3(0f, 0f, -totalBack);
                if (_ak47Mag != null) _ak47Mag.localPosition = _ak47MagRest + new Vector3(0f, -magDropFactor * magazineDropDistance, -magDropFactor * 0.03f);
                return;
            }

            if (_hasSlideRest && slideTransform != null)
            {
                float totalSlideBack = Mathf.Max(_slideBlowback, reloadRackOffset);
                slideTransform.localPosition = _slideRestLocalPos + new Vector3(0f, 0f, -totalSlideBack);
            }

            if (_hasMagRest && magazineTransform != null)
            {
                Vector3 gripSlideDir = new Vector3(0f, -0.956f, -0.292f);
                magazineTransform.localPosition = _magRestLocalPos + gripSlideDir * (magDropFactor * magazineDropDistance);
            }
        }

        private void UpdateShotgunBreakActionReload()
        {
            float openFactor = 0f;
            float shellsBackFactor = 0f;

            if (_isReloading)
            {
                // Stage 1 (0.08 -> 0.24): Twin barrels hinge OPEN downward!
                // Stage 2 (0.24 -> 0.72): Held open while spent shells eject & fresh 12G shells slide in
                // Stage 3 (0.72 -> 0.88): Twin barrels SNAP SHUT!
                if (_reloadProgress >= 0.08f && _reloadProgress < 0.24f)
                    openFactor = Mathf.SmoothStep(0f, 1f, (_reloadProgress - 0.08f) / 0.16f);
                else if (_reloadProgress >= 0.24f && _reloadProgress <= 0.72f)
                    openFactor = 1f;
                else if (_reloadProgress > 0.72f && _reloadProgress <= 0.88f)
                    openFactor = Mathf.SmoothStep(1f, 0f, (_reloadProgress - 0.72f) / 0.16f);

                // Shells eject backward (0.20 -> 0.38), pause out (0.38 -> 0.48), then push smoothly INTO chambers (0.48 -> 0.70)
                if (_reloadProgress >= 0.20f && _reloadProgress < 0.38f)
                    shellsBackFactor = Mathf.SmoothStep(0f, 1f, (_reloadProgress - 0.20f) / 0.18f);
                else if (_reloadProgress >= 0.38f && _reloadProgress < 0.48f)
                    shellsBackFactor = 1f;
                else if (_reloadProgress >= 0.48f && _reloadProgress < 0.70f)
                    shellsBackFactor = Mathf.SmoothStep(1f, 0f, (_reloadProgress - 0.48f) / 0.22f);
            }

            if (_hasBreakBarrelRest && shotgunBreakBarrelPivot != null)
            {
                shotgunBreakBarrelPivot.localRotation = _breakBarrelRestRot * Quaternion.Euler(openFactor * breakBarrelOpenAngle, 0f, 0f);
            }

            if (_hasShellsRest && shotgunShellsTransform != null)
            {
                shotgunShellsTransform.localPosition = _shellsRestLocalPos + new Vector3(0f, 0f, -shellsBackFactor * shellLoadTravelDistance);
            }
        }

        private void UpdateReloadLedPulse()
        {
            if (_isShotgunActive || !_isReloadLedMode || statusLedRenderer == null) return;
            float pulse = 0.45f + 0.55f * Mathf.Sin(Time.time * 14f);
            ApplyLedColor(new Color(1.0f * pulse, 0.72f * pulse, 0.12f * pulse, 1f));
        }

        private void ApplyLedColor(Color color)
        {
            if (statusLedRenderer == null || statusLedRenderer.material == null) return;
            Material mat = statusLedRenderer.material;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 2.0f);
            }
        }

        private void ApplyCombinedTransform()
        {
            if (weaponPivot == null) return;

            float reloadPoseWeight = 0f;
            if (_isReloading)
            {
                if (_reloadProgress < 0.14f) reloadPoseWeight = Mathf.SmoothStep(0f, 1f, _reloadProgress / 0.14f);
                else if (_reloadProgress <= 0.86f) reloadPoseWeight = 1f;
                else reloadPoseWeight = Mathf.SmoothStep(1f, 0f, (_reloadProgress - 0.86f) / 0.14f);
            }

            Vector3 idleBob = new Vector3(
                Mathf.Cos(Time.time * idleBobFrequency * 0.5f) * idleBobAmplitude * 0.6f,
                Mathf.Sin(Time.time * idleBobFrequency) * idleBobAmplitude,
                0f
            );

            Vector3 restPos = ComputeAdaptiveRestLocalPosition();
            Quaternion baseRot = ComputeAdaptiveRestLocalRotation(restPos);
            Vector3 rTiltPos = _isShotgunActive ? shotgunReloadTiltPosition : reloadTiltPosition;
            Vector3 rTiltEuler = _isShotgunActive ? shotgunReloadTiltEuler : reloadTiltEuler;

            weaponPivot.localPosition = restPos + idleBob + _currentSwayPos + _currentRecoilPos + Vector3.Lerp(Vector3.zero, rTiltPos, reloadPoseWeight);
            weaponPivot.localRotation = baseRot * Quaternion.Euler(_currentRecoilEuler + Vector3.Lerp(Vector3.zero, rTiltEuler, reloadPoseWeight));
        }

        private void SetActiveMuzzleFlash(bool active)
        {
            if (_modelKind == ActiveModelKind.Uzi)
            {
                if (_uziMuzzleFlash != null) _uziMuzzleFlash.SetActive(active);
                if (muzzleLight != null) muzzleLight.enabled = active;
                return;
            }
            if (_modelKind == ActiveModelKind.AK47)
            {
                if (_ak47MuzzleFlash != null) _ak47MuzzleFlash.SetActive(active);
                if (muzzleLight != null) muzzleLight.enabled = active;
                return;
            }
            GameObject flash = _isShotgunActive ? shotgunMuzzleFlashVisual : muzzleFlashVisual;
            Light lightComp = _isShotgunActive ? shotgunMuzzleLight : muzzleLight;
            if (flash != null) flash.SetActive(active);
            if (lightComp != null) lightComp.enabled = active;
        }

        private void SetAllMuzzleFlashesActive(bool active)
        {
            if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(active);
            if (muzzleLight != null) muzzleLight.enabled = active;
            if (shotgunMuzzleFlashVisual != null) shotgunMuzzleFlashVisual.SetActive(active);
            if (shotgunMuzzleLight != null) shotgunMuzzleLight.enabled = active;
            if (_uziMuzzleFlash != null) _uziMuzzleFlash.SetActive(active);
            if (_ak47MuzzleFlash != null) _ak47MuzzleFlash.SetActive(active);
        }

        private static Vector3 NormalizeEuler(Vector3 euler)
        {
            euler.x = euler.x > 180f ? euler.x - 360f : euler.x;
            euler.y = euler.y > 180f ? euler.y - 360f : euler.y;
            euler.z = euler.z > 180f ? euler.z - 360f : euler.z;
            return euler;
        }
    }

    internal class ShellCasingMotion : MonoBehaviour
    {
        private Vector3 _velocity;
        private Vector3 _angularVel;
        private float _life;

        public void Init(Vector3 initialVelocity, Vector3 angularVelocityDeg, float lifetime)
        {
            _velocity = initialVelocity;
            _angularVel = angularVelocityDeg;
            _life = lifetime;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _velocity += Physics.gravity * dt;
            transform.position += _velocity * dt;
            transform.Rotate(_angularVel * dt, Space.Self);
            _life -= dt;
            if (_life <= 0f)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
