using System;
using System.Collections.Generic;
using ARLaserTag.AR;
using ARLaserTag.Core;
using ARLaserTag.DuckHunt;
using ARLaserTag.Haptics;
using ARLaserTag.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.Rendering;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace ARLaserTag.ShootingRange
{
    internal class CounterWeaponSlot : MonoBehaviour
    {
        public int Tier;
        public GameObject DisplayModel;
        public Renderer BorderRenderer;
    }
    /// <summary>
    /// Interactive 3D Tactical Shooting Range manager ("Stand de Tir"):
    /// - Motorized target trolley slides smoothly along the overhead rail to 5M, 10M, 25M, or 50M.
    /// - Pure geometric Physics.Raycast (ZERO SphereCast forgiveness!) against ONLY the paper target box
    ///   so players can verify TRUE weapon & white-bead precision at every distance.
    /// - Spawns persistent 3D bullet-hole markers parented directly to the target paper so holes stay
    ///   attached even when reeling a 50M target back to 5M to inspect grouping!
    /// - Cycles live across all 4 weapons (9mm Pistol -> 12G Shotgun -> Assault Rifle -> Plasma).
    /// </summary>
    public class ShootingRangeManager : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private ARManager arManager;
        [SerializeField] private HapticManager hapticManager;
        [SerializeField] private WeaponManager weaponManager;
        [SerializeField] private DuckHuntEnvironmentController environmentController;

        public bool IsRunning { get; private set; }
        public float CurrentDistanceMeters { get; private set; } = 10f;
        public int CurrentWeaponTier { get; private set; }

        public event Action<string, string, Color> OnRangeHudUpdated; // (topLeftSummary, topCenterLastShot, lastShotColor)
        public event Action<float> OnDistanceChanged;
        public event Action<int, string, bool> OnWeaponChanged;        // (tier, weaponName, isShotgun)

        private GameObject _trolleyRoot;
        private GameObject _counterRackRoot;
        private readonly List<CounterWeaponSlot> _counterSlots = new List<CounterWeaponSlot>();
        private Material _slotBorderIdleMat;
        private Material _slotBorderActiveMat;
        private Transform _targetBoardTransform;
        private BoxCollider _targetCollider;
        private Texture2D _bullseyeTex;
        private Material _holeRingMat;
        private Material _holeCenterMat;
        private readonly List<GameObject> _bulletHoles = new List<GameObject>();
        private const int MaxBulletHoles = 60;
        private const int CounterTapLayer = 2; // Ignore Raycast layer so bullets NEVER hit counter weapons!

        private int _tapFingerId = -1;
        private Vector2 _tapStartPos;
        private float _tapStartTime;

        private float _targetCurrentZ = 10f;
        private int _shotsFired;
        private int _shotsHit;
        private int _totalPoints;
        private string _lastShotLabel = "";
        private Color _lastShotColor = Color.white;

        private AudioSource _sfxSource;
        private AudioClip _paperThwackClip;
        private AudioClip _bullseyePingClip;
        private AudioClip _motorSlideClip;

        private void Awake()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            if (hapticManager == null) hapticManager = FindAnyObjectByType<HapticManager>();
            if (weaponManager == null) weaponManager = FindAnyObjectByType<WeaponManager>();
            if (environmentController == null) environmentController = FindAnyObjectByType<DuckHuntEnvironmentController>();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            BuildProceduralClips();
        }

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
        }

        private void Update()
        {
            if (!IsRunning) return;

            if (_trolleyRoot != null && Mathf.Abs(_targetCurrentZ - CurrentDistanceMeters) > 0.005f)
            {
                _targetCurrentZ = Mathf.MoveTowards(_targetCurrentZ, CurrentDistanceMeters, 24f * Time.deltaTime);
                _trolleyRoot.transform.localPosition = new Vector3(0f, 0f, _targetCurrentZ);
            }

            UpdateCounterWeaponTaps();
        }

        private void UpdateCounterWeaponTaps()
        {
            if (Time.timeScale < 0.01f) return;
            Camera cam = arManager != null && arManager.ARCamera != null ? arManager.ARCamera : Camera.main;
            if (cam == null) return;

            var touches = Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                Touch t = touches[i];
                if (_tapFingerId == -1 && t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (EventSystem.current != null && (EventSystem.current.IsPointerOverGameObject(t.touchId) || EventSystem.current.IsPointerOverGameObject()))
                        continue;
                    _tapFingerId = t.touchId;
                    _tapStartPos = t.screenPosition;
                    _tapStartTime = Time.unscaledTime;
                }
                else if (t.touchId == _tapFingerId && t.phase == UnityEngine.InputSystem.TouchPhase.Ended)
                {
                    float dist = Vector2.Distance(t.screenPosition, _tapStartPos);
                    float elapsed = Time.unscaledTime - _tapStartTime;
                    _tapFingerId = -1;

                    if (dist < 38f && elapsed < 0.45f)
                    {
                        Ray tapRay = cam.ScreenPointToRay(t.screenPosition);
                        TryInteractWithCounterOrControls(tapRay);
                    }
                }
                else if (t.touchId == _tapFingerId && t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                {
                    _tapFingerId = -1;
                }
            }
        }

        public void StartSession()
        {
            StopSession();

            CurrentDistanceMeters = 10f;
            _targetCurrentZ = 10f;
            CurrentWeaponTier = 0;
            _shotsFired = 0;
            _shotsHit = 0;
            _totalPoints = 0;
            _lastShotLabel = LocalizationManager.Get("range_ready");
            _lastShotColor = new Color(0.92f, 0.96f, 1.0f, 1f);

            environmentController?.ActivateEnvironment(DuckHuntEnvironment.ShootingRange, DuckHuntAngleMode.Mode180);

            BuildTargetTrolleyAssembly();
            BuildCounterWeaponRack();
            SelectWeapon(CurrentWeaponTier);
            IsRunning = true;

            OnDistanceChanged?.Invoke(CurrentDistanceMeters);
            EmitHudState();
        }

        public void StopSession()
        {
            IsRunning = false;
            _tapFingerId = -1;
            ClearTargetHoles();
            _counterSlots.Clear();
            if (_counterRackRoot != null)
            {
                Destroy(_counterRackRoot);
                _counterRackRoot = null;
            }
            if (_trolleyRoot != null)
            {
                Destroy(_trolleyRoot);
                _trolleyRoot = null;
            }
            _targetBoardTransform = null;
            _targetCollider = null;
            environmentController?.DeactivateScenicEnvironment();
        }

        public void SetDistanceMeters(float meters)
        {
            CurrentDistanceMeters = Mathf.Clamp(meters, ShootingRangeBuilder.CloseInspectDistanceMeters, 50f);
            if (_sfxSource != null && _motorSlideClip != null)
            {
                _sfxSource.pitch = 1.0f;
                _sfxSource.PlayOneShot(_motorSlideClip, 0.45f);
            }
            hapticManager?.TriggerLightTap();
            OnDistanceChanged?.Invoke(CurrentDistanceMeters);
            EmitHudState();
        }

        public void SelectWeapon(int tier)
        {
            CurrentWeaponTier = Mathf.Clamp(tier, 0, 3);
            EquipTierWeapon(CurrentWeaponTier);
            RefreshCounterSlotHighlights();
            if (_sfxSource != null && _paperThwackClip != null && IsRunning)
            {
                _sfxSource.pitch = 1.25f;
                _sfxSource.PlayOneShot(_paperThwackClip, 0.35f);
            }
            hapticManager?.TriggerLightTap();
            EmitHudState();
        }

        public void CycleWeapon()
        {
            SelectWeapon((CurrentWeaponTier + 1) % 4);
        }

        public void ClearTargetHoles()
        {
            for (int i = 0; i < _bulletHoles.Count; i++)
            {
                if (_bulletHoles[i] != null) Destroy(_bulletHoles[i]);
            }
            _bulletHoles.Clear();
            _shotsFired = 0;
            _shotsHit = 0;
            _totalPoints = 0;
            _lastShotLabel = LocalizationManager.Get("range_ready");
            _lastShotColor = Color.white;
            EmitHudState();
        }

        public bool HandlePlayerShot(Ray aimRay)
        {
            if (!IsRunning || _targetCollider == null || _targetBoardTransform == null) return false;

            _shotsFired++;

            // PURE geometric Physics.Raycast — NO SphereCast forgiveness! Reveals TRUE sight alignment!
            bool hitTarget = Physics.Raycast(aimRay, out RaycastHit hit, 100f) && hit.collider == _targetCollider;

            if (!hitTarget)
            {
                // Also test RaycastAll strictly against _targetCollider in case any stray trigger existed
                RaycastHit[] all = Physics.RaycastAll(aimRay, 100f);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].collider == _targetCollider)
                    {
                        hit = all[i];
                        hitTarget = true;
                        break;
                    }
                }
            }

            if (hitTarget)
            {
                _shotsHit++;
                Vector3 localHit = _targetBoardTransform.InverseTransformPoint(hit.point);
                float dx = localHit.x;
                float dy = localHit.y;
                float radialMeters = Mathf.Sqrt(dx * dx + dy * dy);
                float radialCm = radialMeters * 100f;

                int pts = radialMeters <= 0.055f ? 10
                    : radialMeters <= 0.105f ? 9
                    : radialMeters <= 0.165f ? 8
                    : radialMeters <= 0.235f ? 7
                    : radialMeters <= 0.315f ? 6
                    : radialMeters <= 0.405f ? 5
                    : 1;
                _totalPoints += pts;

                SpawnBulletHoleMarker(dx, dy);

                if (pts == 10)
                {
                    _lastShotLabel = LocalizationManager.Format("range_bullseye", radialCm);
                    _lastShotColor = new Color(1.0f, 0.84f, 0.16f, 1f);
                    if (_sfxSource != null && _bullseyePingClip != null) _sfxSource.PlayOneShot(_bullseyePingClip, 0.72f);
                    hapticManager?.TriggerKillFeedback();
                }
                else
                {
                    _lastShotLabel = LocalizationManager.Format("range_hit", pts, radialCm);
                    _lastShotColor = pts >= 8 ? new Color(0.28f, 1.0f, 0.56f, 1f) : new Color(0.86f, 0.94f, 1.0f, 1f);
                    if (_sfxSource != null && _paperThwackClip != null) _sfxSource.PlayOneShot(_paperThwackClip, 0.58f);
                    hapticManager?.TriggerHitConfirmedFeedback();
                }
            }
            else
            {
                _lastShotLabel = LocalizationManager.Get("range_miss");
                _lastShotColor = new Color(1.0f, 0.36f, 0.24f, 1f);
            }

            EmitHudState();
            return hitTarget;
        }

        private void EquipTierWeapon(int tier)
        {
            weaponManager?.EquipZombieTierWeapon(tier);
            weaponManager?.SetWeaponVisible(true);
            bool isShotgun = weaponManager != null && weaponManager.IsShotgunEquipped;
            string name = weaponManager != null ? weaponManager.ActiveWeaponName : "Pistolet 9mm AR";
            OnWeaponChanged?.Invoke(tier, name, isShotgun);
        }

        private void EmitHudState()
        {
            int pct = _shotsFired > 0 ? Mathf.RoundToInt(100f * _shotsHit / _shotsFired) : 100;
            string distStr = CurrentDistanceMeters < 2.5f
                ? $"{CurrentDistanceMeters:F1}"
                : $"{Mathf.RoundToInt(CurrentDistanceMeters)}";
            string topLeft = LocalizationManager.Format("range_hud_line",
                distStr, _shotsFired, pct, _totalPoints);
            OnRangeHudUpdated?.Invoke(topLeft, _lastShotLabel, _lastShotColor);
        }

        private void BuildCounterWeaponRack()
        {
            Transform parent = environmentController != null && environmentController.ScenicWorldRoot != null
                ? environmentController.ScenicWorldRoot
                : null;

            _counterRackRoot = new GameObject("CounterWeaponRack");
            if (parent != null) _counterRackRoot.transform.SetParent(parent, false);
            _counterSlots.Clear();

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            Material matPad = new Material(lit) { color = new Color(0.11f, 0.12f, 0.15f, 1f) };
            if (matPad.HasProperty("_Smoothness")) matPad.SetFloat("_Smoothness", 0.18f);

            _slotBorderIdleMat = new Material(unlit);
            if (_slotBorderIdleMat.HasProperty("_BaseColor")) _slotBorderIdleMat.SetColor("_BaseColor", new Color(0.28f, 0.36f, 0.48f, 1f));
            else _slotBorderIdleMat.color = new Color(0.28f, 0.36f, 0.48f, 1f);

            _slotBorderActiveMat = new Material(unlit);
            if (_slotBorderActiveMat.HasProperty("_BaseColor")) _slotBorderActiveMat.SetColor("_BaseColor", new Color(1.0f, 0.78f, 0.16f, 1f));
            else _slotBorderActiveMat.color = new Color(1.0f, 0.78f, 0.16f, 1f);

            float[] slotXs = { -1.08f, -0.36f, 0.36f, 1.08f };
            string[] labels = { "9MM", "12G", "UZI", "AK-47" };
            Vector3[] modelLocalPos =
            {
                new Vector3(0.0f, 0.045f, -0.02f),
                new Vector3(-0.08f, 0.045f, -0.02f),
                new Vector3(0.0f, 0.048f, -0.02f),
                new Vector3(-0.08f, 0.048f, -0.02f)
            };
            Vector3[] modelLocalEuler =
            {
                new Vector3(0f, 75f, 90f),
                new Vector3(0f, 88f, 90f),
                new Vector3(0f, 80f, 90f),
                new Vector3(0f, 86f, 90f)
            };
            float[] modelScales = { 0.85f, 0.56f, 0.90f, 0.54f };

            for (int i = 0; i < 4; i++)
            {
                GameObject slotGo = new GameObject($"WeaponSlot_{labels[i]}");
                slotGo.layer = CounterTapLayer;
                slotGo.transform.SetParent(_counterRackRoot.transform, false);
                slotGo.transform.localPosition = new Vector3(slotXs[i], ShootingRangeBuilder.CounterTopY + 0.005f, 0.94f);

                // Rubberized mat & active glow border
                GameObject border = CreateNoCol(PrimitiveType.Cube, "Border", slotGo.transform,
                    new Vector3(0f, 0.002f, 0f), new Vector3(0.62f, 0.006f, 0.44f), _slotBorderIdleMat);
                CreateNoCol(PrimitiveType.Cube, "Mat", slotGo.transform,
                    new Vector3(0f, 0.005f, 0f), new Vector3(0.58f, 0.008f, 0.40f), matPad);

                // Display 3D weapon model lying flat on the mat (clean, zero text labels!)
                GameObject display = weaponManager != null ? weaponManager.CreateWeaponDisplayModel(i, slotGo.transform) : null;
                if (display != null)
                {
                    display.transform.localPosition = modelLocalPos[i];
                    display.transform.localRotation = Quaternion.Euler(modelLocalEuler[i]);
                    display.transform.localScale = Vector3.one * modelScales[i];
                }

                // Generous invisible tap collider on Ignore Raycast layer (layer 2)
                BoxCollider tapCol = slotGo.AddComponent<BoxCollider>();
                tapCol.size = new Vector3(0.62f, 0.24f, 0.56f);
                tapCol.center = new Vector3(0f, 0.08f, 0f);

                CounterWeaponSlot slot = slotGo.AddComponent<CounterWeaponSlot>();
                slot.Tier = i;
                slot.DisplayModel = display;
                slot.BorderRenderer = border.GetComponent<Renderer>();
                _counterSlots.Add(slot);
            }

            // Compact 3D control buttons along the front counter lip (clickable by tap OR VR Cardboard magnet!)
            string[] ctrlLabels = { "PRÈS", "5M", "10M", "25M", "50M", "RESET" };
            float[] ctrlDists = { ShootingRangeBuilder.CloseInspectDistanceMeters, 5f, 10f, 25f, 50f, -1f };
            float[] ctrlXs = { -1.25f, -0.75f, -0.25f, 0.25f, 0.75f, 1.25f };
            for (int i = 0; i < ctrlLabels.Length; i++)
            {
                bool isReset = ctrlDists[i] < 0f;
                GameObject btnGo = new GameObject($"RangeCtrl_{ctrlLabels[i]}");
                btnGo.layer = CounterTapLayer;
                btnGo.transform.SetParent(_counterRackRoot.transform, false);
                btnGo.transform.localPosition = new Vector3(ctrlXs[i], ShootingRangeBuilder.CounterTopY + 0.03f, 0.62f);

                Material btnMat = new Material(unlit);
                Color bc = isReset ? new Color(0.76f, 0.20f, 0.18f, 1f) : new Color(0.14f, 0.44f, 0.72f, 1f);
                if (btnMat.HasProperty("_BaseColor")) btnMat.SetColor("_BaseColor", bc);
                else btnMat.color = bc;
                CreateNoCol(PrimitiveType.Cube, "Cap", btnGo.transform, Vector3.zero, new Vector3(0.36f, 0.045f, 0.12f), btnMat);

                GameObject lblGo = new GameObject("Lbl");
                lblGo.transform.SetParent(btnGo.transform, false);
                lblGo.transform.localPosition = new Vector3(0f, 0.03f, -0.01f);
                lblGo.transform.localRotation = Quaternion.Euler(65f, 0f, 0f);
                TextMeshPro tmp = lblGo.AddComponent<TextMeshPro>();
                tmp.text = ctrlLabels[i];
                tmp.fontSize = 0.85f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;

                BoxCollider bcCol = btnGo.AddComponent<BoxCollider>();
                bcCol.size = new Vector3(0.40f, 0.16f, 0.24f);
                CounterControlButton ctrl = btnGo.AddComponent<CounterControlButton>();
                ctrl.DistanceMeters = ctrlDists[i];
                ctrl.IsReset = isReset;
            }
        }

        public bool TryInteractWithCounterOrControls(Ray ray)
        {
            if (!IsRunning) return false;
            int layerMask = 1 << CounterTapLayer;
            if (!Physics.Raycast(ray, out RaycastHit hit, 6.0f, layerMask)) return false;

            CounterWeaponSlot slot = hit.collider.GetComponentInParent<CounterWeaponSlot>();
            if (slot != null && slot.Tier != CurrentWeaponTier)
            {
                SelectWeapon(slot.Tier);
                return true;
            }

            CounterControlButton ctrl = hit.collider.GetComponentInParent<CounterControlButton>();
            if (ctrl != null)
            {
                if (ctrl.IsReset) ClearTargetHoles();
                else SetDistanceMeters(ctrl.DistanceMeters);
                return true;
            }

            return false;
        }

        private void RefreshCounterSlotHighlights()
        {
            for (int i = 0; i < _counterSlots.Count; i++)
            {
                CounterWeaponSlot s = _counterSlots[i];
                if (s == null) continue;
                bool equipped = s.Tier == CurrentWeaponTier;
                if (s.DisplayModel != null) s.DisplayModel.SetActive(!equipped);
                if (s.BorderRenderer != null) s.BorderRenderer.sharedMaterial = equipped ? _slotBorderActiveMat : _slotBorderIdleMat;
            }
        }

        private void BuildTargetTrolleyAssembly()
        {
            Transform parent = environmentController != null && environmentController.ScenicWorldRoot != null
                ? environmentController.ScenicWorldRoot
                : null;

            _trolleyRoot = new GameObject("MotorizedTargetTrolley");
            if (parent != null) _trolleyRoot.transform.SetParent(parent, false);
            _trolleyRoot.transform.localPosition = new Vector3(0f, 0f, _targetCurrentZ);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            Material steelMat = new Material(lit) { color = new Color(0.28f, 0.30f, 0.34f, 1f) };
            if (steelMat.HasProperty("_Metallic")) steelMat.SetFloat("_Metallic", 0.80f);
            Material woodFrameMat = new Material(lit) { color = new Color(0.42f, 0.28f, 0.16f, 1f) };

            if (_holeRingMat == null)
            {
                _holeRingMat = new Material(unlit);
                if (_holeRingMat.HasProperty("_BaseColor")) _holeRingMat.SetColor("_BaseColor", new Color(1.0f, 0.88f, 0.12f, 1f));
                else _holeRingMat.color = new Color(1.0f, 0.88f, 0.12f, 1f);
            }
            if (_holeCenterMat == null)
            {
                _holeCenterMat = new Material(unlit);
                if (_holeCenterMat.HasProperty("_BaseColor")) _holeCenterMat.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.05f, 1f));
                else _holeCenterMat.color = new Color(0.05f, 0.05f, 0.05f, 1f);
            }

            // Overhead rail carriage at y = 3.85m
            CreateNoCol(PrimitiveType.Cube, "Carriage", _trolleyRoot.transform,
                new Vector3(0f, ShootingRangeBuilder.RailY, 0f), new Vector3(0.42f, 0.20f, 0.42f), steelMat);
            // Twin steel drop rods to clamp bar
            CreateNoCol(PrimitiveType.Cube, "DropRodL", _trolleyRoot.transform,
                new Vector3(-0.32f, 2.99f, 0f), new Vector3(0.03f, 1.72f, 0.03f), steelMat);
            CreateNoCol(PrimitiveType.Cube, "DropRodR", _trolleyRoot.transform,
                new Vector3(0.32f, 2.99f, 0f), new Vector3(0.03f, 1.72f, 0.03f), steelMat);
            CreateNoCol(PrimitiveType.Cube, "ClampBar", _trolleyRoot.transform,
                new Vector3(0f, 2.13f, 0f), new Vector3(1.12f, 0.07f, 0.08f), steelMat);

            // Target board dead-center at y = 1.60m (exact eye level!)
            GameObject boardGo = new GameObject("TargetPaperBoard");
            boardGo.transform.SetParent(_trolleyRoot.transform, false);
            boardGo.transform.localPosition = new Vector3(0f, ShootingRangeBuilder.TargetCenterY, 0f);
            _targetBoardTransform = boardGo.transform;

            // Backing wooden plate behind paper
            CreateNoCol(PrimitiveType.Cube, "WoodenBacker", _targetBoardTransform,
                new Vector3(0f, 0f, 0.03f), new Vector3(1.06f, 1.06f, 0.03f), woodFrameMat);

            // Crisp 1.00m x 1.00m concentric bullseye paper quad facing shooter (-Z)
            if (_bullseyeTex == null) _bullseyeTex = CreateOfficialBullseyeTexture(1024);
            GameObject paper = GameObject.CreatePrimitive(PrimitiveType.Quad);
            paper.name = "BullseyePaper";
            paper.transform.SetParent(_targetBoardTransform, false);
            paper.transform.localPosition = Vector3.zero;
            paper.transform.localRotation = Quaternion.identity;
            paper.transform.localScale = new Vector3(1.00f, 1.00f, 1.00f);

            Material paperMat = new Material(unlit);
            if (paperMat.HasProperty("_BaseMap")) paperMat.SetTexture("_BaseMap", _bullseyeTex);
            if (paperMat.HasProperty("_MainTex")) paperMat.SetTexture("_MainTex", _bullseyeTex);
            if (paperMat.HasProperty("_BaseColor")) paperMat.SetColor("_BaseColor", Color.white);
            else if (paperMat.HasProperty("_Color")) paperMat.SetColor("_Color", Color.white);
            paper.GetComponent<MeshRenderer>().sharedMaterial = paperMat;

            Destroy(paper.GetComponent<Collider>());
            _targetCollider = boardGo.AddComponent<BoxCollider>();
            _targetCollider.size = new Vector3(1.00f, 1.00f, 0.04f);
            _targetCollider.center = Vector3.zero;
        }

        private void SpawnBulletHoleMarker(float localX, float localY)
        {
            if (_targetBoardTransform == null) return;
            if (_bulletHoles.Count >= MaxBulletHoles)
            {
                if (_bulletHoles[0] != null) Destroy(_bulletHoles[0]);
                _bulletHoles.RemoveAt(0);
            }

            GameObject hole = new GameObject("BulletHole");
            hole.transform.SetParent(_targetBoardTransform, false);
            hole.transform.localPosition = new Vector3(localX, localY, -0.012f);

            // High-visibility yellow ring + dark puncture center so grouping is clear even at 25-50M!
            CreateNoCol(PrimitiveType.Cylinder, "Ring", hole.transform,
                Vector3.zero, new Vector3(0.036f, 0.002f, 0.036f), _holeRingMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreateNoCol(PrimitiveType.Cylinder, "Core", hole.transform,
                new Vector3(0f, 0f, -0.002f), new Vector3(0.020f, 0.002f, 0.020f), _holeCenterMat).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            _bulletHoles.Add(hole);
        }

        private static GameObject CreateNoCol(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        private static Texture2D CreateOfficialBullseyeTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color32[] pixels = new Color32[size * size];

            Color creamPaper = new Color(0.96f, 0.94f, 0.89f, 1f);
            Color darkCharcoal = new Color(0.11f, 0.12f, 0.14f, 1f);
            Color ringLine = new Color(0.24f, 0.24f, 0.26f, 1f);
            Color bullRed = new Color(0.92f, 0.15f, 0.12f, 1f);
            Color bullGold = new Color(1.0f, 0.84f, 0.14f, 1f);

            for (int y = 0; y < size; y++)
            {
                float ny = ((float)y / size) - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = ((float)x / size) - 0.5f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny); // 0..0.5m across 1m target

                    Color c = creamPaper;

                    // Outer dark silhouette rings (8, 9) for crisp contrast downrange at 50M
                    if (r <= 0.405f) c = creamPaper;
                    if (r <= 0.315f) c = new Color(0.90f, 0.88f, 0.83f, 1f);
                    if (r <= 0.235f) c = darkCharcoal;
                    if (r <= 0.165f) c = new Color(0.16f, 0.17f, 0.20f, 1f);
                    if (r <= 0.105f) c = bullRed;
                    if (r <= 0.055f) c = bullGold;
                    if (r <= 0.012f) c = Color.white;

                    // Thin crisp concentric scoring ring borders
                    float[] rings = { 0.405f, 0.315f, 0.235f, 0.165f, 0.105f, 0.055f };
                    for (int ri = 0; ri < rings.Length; ri++)
                    {
                        if (Mathf.Abs(r - rings[ri]) < 0.0032f)
                        {
                            c = rings[ri] <= 0.24f ? Color.white : ringLine;
                        }
                    }

                    // Hairline axis crosslines for precision calibration check
                    if ((Mathf.Abs(nx) < 0.0018f || Mathf.Abs(ny) < 0.0018f) && r <= 0.44f && r >= 0.016f)
                    {
                        c = r <= 0.235f ? new Color(1f, 1f, 1f, 0.7f) : new Color(0.25f, 0.25f, 0.28f, 0.7f);
                    }

                    // Dark frame border around outer target card
                    if (Mathf.Abs(nx) > 0.482f || Mathf.Abs(ny) > 0.482f)
                    {
                        c = darkCharcoal;
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        private void BuildProceduralClips()
        {
            const int sr = 22050;
            // Short crisp paper thwack
            int n1 = sr / 12;
            float[] d1 = new float[n1];
            for (int i = 0; i < n1; i++)
            {
                float t = (float)i / sr;
                d1[i] = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 52f) * 0.6f;
            }
            _paperThwackClip = AudioClip.Create("RangeThwack", n1, 1, sr, false);
            _paperThwackClip.SetData(d1, 0);

            // Clean steel bullseye ping
            int n2 = sr / 4;
            float[] d2 = new float[n2];
            for (int i = 0; i < n2; i++)
            {
                float t = (float)i / sr;
                d2[i] = (Mathf.Sin(2f * Mathf.PI * 1680f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 2520f * t) * 0.25f) * Mathf.Exp(-t * 14f);
            }
            _bullseyePingClip = AudioClip.Create("RangeBullseyePing", n2, 1, sr, false);
            _bullseyePingClip.SetData(d2, 0);

            // Subtle electric rail whirr when moving target distance
            int n3 = sr / 3;
            float[] d3 = new float[n3];
            for (int i = 0; i < n3; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Sin(Mathf.Clamp01(i / (float)n3) * Mathf.PI);
                d3[i] = Mathf.Sin(2f * Mathf.PI * 190f * t) * env * 0.22f;
            }
            _motorSlideClip = AudioClip.Create("RangeRailWhirr", n3, 1, sr, false);
            _motorSlideClip.SetData(d3, 0);
        }
    }

    internal class CounterControlButton : MonoBehaviour
    {
        public float DistanceMeters;
        public bool IsReset;
    }
}
