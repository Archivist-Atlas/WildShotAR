using System;
using System.Collections;
using UnityEngine;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Modular weapon controller (Phase 2.5 — realistic firearm audio & 3D pistol).
    /// Handles data-driven weapon configs, magazine & 3-stage reload sound/animation timing
    /// (mag out -> mag in -> slide rack), articulated rig feedback, and ballistic tracer VFX.
    /// </summary>
    public class WeaponManager : MonoBehaviour
    {
        [Header("Configuration & References")]
        [SerializeField] private WeaponConfigSO defaultWeaponConfig;
        [SerializeField] private WeaponConfigSO soloShotgunConfig;
        [SerializeField] private WeaponConfigSO pulseRifleConfig;   // UZI 9mm
        [SerializeField] private WeaponConfigSO ak47RifleConfig;    // AK-47 7.62mm
        [SerializeField] private FirstPersonWeaponRig weaponRig;
        [SerializeField] private WeaponAudioController audioController;
        [SerializeField] private LaserBeamVFX laserBeamVfx;

        public WeaponConfigSO ActiveConfig => _equippedConfig != null ? _equippedConfig : defaultWeaponConfig;
        public string ActiveWeaponName => ActiveConfig != null ? ActiveConfig.displayName : "Pistolet 9mm AR";
        public bool IsShotgunEquipped => ActiveConfig != null && ActiveConfig.isBreakActionShotgun;
        public bool SupportsFireModeSwitch => ActiveConfig != null && ActiveConfig.supportsFireModeSwitch;
        public bool IsAutomaticMode { get; private set; }
        public int CurrentAmmo { get; private set; }
        public int MagazineSize => ActiveConfig != null ? ActiveConfig.magazineSize : 12;
        public bool IsReloading { get; private set; }
        public float ReloadProgress { get; private set; }
        public bool CanFire => !IsReloading && CurrentAmmo > 0 && Time.time >= _nextAllowedFireTime;

        public event Action<Ray> OnWeaponFired;
        public event Action OnDryFireAttempted;
        public event Action OnReloadStarted;
        public event Action<float> OnReloadProgressChanged; // normalized 0..1
        public event Action OnReloadCompleted;
        public event Action<int, int> OnAmmoChanged; // (current, max)
        public event Action<WeaponConfigSO> OnWeaponEquipped;
        public event Action<bool, bool> OnFireModeChanged; // (supportsSwitch, isAutomatic)

        private WeaponConfigSO _equippedConfig;
        private WeaponConfigSO _runtimeOverdriveRifleConfig;
        private Camera _aimCamera;
        private float _nextAllowedFireTime;
        private Coroutine _reloadRoutine;

        private void Awake()
        {
            if (weaponRig == null)
            {
                weaponRig = FindFirstObjectByType<FirstPersonWeaponRig>();
            }

            if (audioController == null)
            {
                audioController = GetComponent<WeaponAudioController>();
                if (audioController == null)
                {
                    audioController = gameObject.AddComponent<WeaponAudioController>();
                }
            }

            if (laserBeamVfx == null)
            {
                laserBeamVfx = GetComponent<LaserBeamVFX>();
                if (laserBeamVfx == null)
                {
                    laserBeamVfx = gameObject.AddComponent<LaserBeamVFX>();
                }
            }

            if (defaultWeaponConfig != null)
            {
                EquipWeapon(defaultWeaponConfig);
            }
            else
            {
                CurrentAmmo = 12;
            }
        }

        private void Start()
        {
            weaponRig?.UpdateAmmoLed(CurrentAmmo, MagazineSize, IsReloading);
            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineSize);
            if (defaultWeaponConfig != null)
            {
                OnWeaponEquipped?.Invoke(defaultWeaponConfig);
            }
        }

        public void SetAimCamera(Camera cam)
        {
            _aimCamera = cam;
        }

        public void SetWeaponVisible(bool visible)
        {
            weaponRig?.SetWeaponVisible(visible);
        }

        public void EquipMultiplayerPistol()
        {
            if (defaultWeaponConfig != null) EquipWeapon(defaultWeaponConfig);
        }

        public void EquipSoloShotgun()
        {
            if (soloShotgunConfig != null) EquipWeapon(soloShotgunConfig);
            else if (defaultWeaponConfig != null) EquipWeapon(defaultWeaponConfig);
        }

        public void EquipRangeWeapon(int tier) => EquipZombieTierWeapon(tier);

        public void EquipZombieTierWeapon(int tier)
        {
            if (tier <= 0)
            {
                EquipMultiplayerPistol();
            }
            else if (tier == 1)
            {
                EquipSoloShotgun();
            }
            else if (tier == 2)
            {
                if (pulseRifleConfig != null) EquipWeapon(pulseRifleConfig);
                else EquipMultiplayerPistol();
            }
            else
            {
                if (ak47RifleConfig != null) EquipWeapon(ak47RifleConfig);
                else if (pulseRifleConfig != null) EquipWeapon(pulseRifleConfig);
                else EquipMultiplayerPistol();
            }
        }

        public void ToggleFireMode()
        {
            if (!SupportsFireModeSwitch) return;
            IsAutomaticMode = !IsAutomaticMode;
            audioController?.PlayDryFire();
            OnFireModeChanged?.Invoke(true, IsAutomaticMode);
        }

        public GameObject CreateWeaponDisplayModel(int tier, Transform parent)
        {
            return weaponRig != null ? weaponRig.CreateCounterDisplayModel(tier, parent) : null;
        }

        public void EquipWeapon(WeaponConfigSO config)
        {
            if (config == null)
            {
                Debug.LogWarning("[WeaponManager] Attempted to equip a null WeaponConfigSO.");
                return;
            }

            CancelReload();
            _equippedConfig = config;
            CurrentAmmo = config.magazineSize;
            IsAutomaticMode = config.supportsFireModeSwitch && config.defaultAutomatic;

            weaponRig?.Configure(config);
            weaponRig?.UpdateAmmoLed(CurrentAmmo, MagazineSize, false);
            audioController?.Configure(config);

            OnWeaponEquipped?.Invoke(config);
            OnFireModeChanged?.Invoke(config.supportsFireModeSwitch, IsAutomaticMode);
            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineSize);
        }

        public bool TryFire()
        {
            if (IsReloading)
            {
                return false;
            }

            if (Time.time < _nextAllowedFireTime)
            {
                return false;
            }

            if (CurrentAmmo <= 0)
            {
                _nextAllowedFireTime = Time.time + 0.18f;
                weaponRig?.TriggerDryFireFeedback();
                audioController?.PlayDryFire();
                OnDryFireAttempted?.Invoke();
                return false;
            }

            CurrentAmmo--;
            float cooldown = ActiveConfig != null ? ActiveConfig.SecondsBetweenShots : 0.24f;
            _nextAllowedFireTime = Time.time + cooldown;

            Ray aimRay = ComputeAimRay();
            SpawnShotVisuals(aimRay);

            weaponRig?.TriggerFireFeedback();
            weaponRig?.UpdateAmmoLed(CurrentAmmo, MagazineSize, false);
            audioController?.PlayFire();

            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineSize);
            OnWeaponFired?.Invoke(aimRay);
            return true;
        }

        public bool TryReload()
        {
            if (IsReloading || CurrentAmmo >= MagazineSize)
            {
                return false;
            }

            _reloadRoutine = StartCoroutine(ReloadRoutine());
            return true;
        }

        public void CancelReload()
        {
            if (_reloadRoutine != null)
            {
                StopCoroutine(_reloadRoutine);
                _reloadRoutine = null;
            }

            if (IsReloading)
            {
                IsReloading = false;
                ReloadProgress = 0f;
                weaponRig?.SetReloadingVisual(false);
                weaponRig?.UpdateAmmoLed(CurrentAmmo, MagazineSize, false);
                OnReloadProgressChanged?.Invoke(0f);
            }
        }

        public Vector2 GetAimViewportPoint(Camera cam)
        {
            return weaponRig != null ? weaponRig.GetExactAimViewportPoint(cam) : new Vector2(0.5f, 0.5f);
        }

        private Ray ComputeAimRay()
        {
            Camera cam = _aimCamera != null ? _aimCamera : Camera.main;
            if (cam != null)
            {
                Vector2 vp = GetAimViewportPoint(cam);
                return cam.ViewportPointToRay(new Vector3(vp.x, vp.y, 0f));
            }

            Transform origin = weaponRig != null && weaponRig.MuzzlePoint != null ? weaponRig.MuzzlePoint : transform;
            return new Ray(origin.position, origin.forward);
        }

        private void SpawnShotVisuals(Ray aimRay)
        {
            if (laserBeamVfx == null)
            {
                return;
            }

            float maxRange = ActiveConfig != null ? Mathf.Max(80f, ActiveConfig.maxRangeMeters) : 80f;
            Vector3 muzzleStart = weaponRig != null && weaponRig.MuzzlePoint != null
                ? weaponRig.MuzzlePoint.position
                : aimRay.origin + aimRay.direction * 0.25f;

            Vector3 beamEnd;
            bool hitSomething = Physics.Raycast(aimRay, out RaycastHit hit, maxRange);
            if (hitSomething)
            {
                beamEnd = hit.point;
            }
            else
            {
                beamEnd = aimRay.origin + aimRay.direction * maxRange;
            }

            laserBeamVfx.SpawnBeam(muzzleStart, beamEnd, ActiveConfig, hitSomething);
        }

        private IEnumerator ReloadRoutine()
        {
            IsReloading = true;
            ReloadProgress = 0f;

            weaponRig?.SetReloadingVisual(true);
            weaponRig?.SetReloadProgress(0f);
            weaponRig?.UpdateAmmoLed(CurrentAmmo, MagazineSize, true);

            OnReloadStarted?.Invoke();
            OnReloadProgressChanged?.Invoke(0f);

            float duration = ActiveConfig != null ? ActiveConfig.reloadDurationSeconds : 1.65f;
            float elapsed = 0f;
            bool playedMagOut = false;
            bool playedMagIn = false;
            bool playedSlideRack = false;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                ReloadProgress = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, duration));

                // Synchronized 3-stage reload audio (Pistol: mag out/in/rack | Shotgun: open/2 shells/snap shut)
                if (!playedMagOut && ReloadProgress >= 0.08f)
                {
                    playedMagOut = true;
                    audioController?.PlayReloadStart();
                }

                float loadTrigger = IsShotgunEquipped ? 0.34f : 0.54f;
                if (!playedMagIn && ReloadProgress >= loadTrigger)
                {
                    playedMagIn = true;
                    audioController?.PlayReloadMagIn();
                }

                float closeTrigger = IsShotgunEquipped ? 0.74f : 0.72f;
                if (!playedSlideRack && ReloadProgress >= closeTrigger)
                {
                    playedSlideRack = true;
                    audioController?.PlayReloadComplete();
                }

                weaponRig?.SetReloadProgress(ReloadProgress);
                OnReloadProgressChanged?.Invoke(ReloadProgress);
                yield return null;
            }

            CurrentAmmo = MagazineSize;
            IsReloading = false;
            ReloadProgress = 0f;
            _reloadRoutine = null;

            weaponRig?.SetReloadingVisual(false);
            weaponRig?.UpdateAmmoLed(CurrentAmmo, MagazineSize, false);

            OnReloadProgressChanged?.Invoke(0f);
            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineSize);
            OnReloadCompleted?.Invoke();
        }
    }
}
