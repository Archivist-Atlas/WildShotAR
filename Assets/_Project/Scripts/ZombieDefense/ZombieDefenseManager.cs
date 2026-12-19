using System;
using System.Collections;
using System.Collections.Generic;
using ARLaserTag.AR;
using ARLaserTag.Core;
using ARLaserTag.DuckHunt;
using ARLaserTag.Haptics;
using ARLaserTag.Weapons;
using UnityEngine;

namespace ARLaserTag.ZombieDefense
{
    public struct ZombieDefenseSummary
    {
        public int FinalScore;
        public int HighScore;
        public bool IsNewHighScore;
        public int WavesSurvived;
        public int ZombiesKilled;
        public string FinalWeaponName;
        public string ModeLabel;
    }

    /// <summary>
    /// Full 3D Zombie Tower Defense mode (180° & 360° across Lake, Fields, Forest — NO rear camera!).
    /// - Start with a small 9mm Pistol; earn points to automatically evolve weapons through 4 tiers:
    ///   Tier 0 (0 pts): 9mm Pistol -> Tier 1 (450 pts): 12G Shotgun -> Tier 2 (1200 pts): Pulse Assault Rifle -> Tier 3 (2400 pts): Overdrive Plasma Rifle!
    /// - Escalating horde waves of Walkers, fast Runners, and armored Brutes.
    /// - If ANY zombie reaches you: dramatic first-person fall-to-ground & zombies devouring you cinematic!
    /// </summary>
    public class ZombieDefenseManager : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private ARManager arManager;
        [SerializeField] private HapticManager hapticManager;
        [SerializeField] private WeaponManager weaponManager;
        [SerializeField] private DuckHuntEnvironmentController environmentController;

        [Header("Imported 3D Rigged Zombie Assets (FBX + PBR Materials)")]
        [SerializeField] private GameObject zombieModelPrefab;
        [SerializeField] private AnimationClip zombieWalkClip;
        [SerializeField] private AnimationClip zombieFuryClip;
        [SerializeField] private AnimationClip zombieDeadClip;
        [SerializeField] private Material matZombieWalker;
        [SerializeField] private Material matZombieRunner;
        [SerializeField] private Material matZombieBrute;
        [SerializeField] private float zombieModelYawOffset = 0f;

        public bool IsRunning { get; private set; }
        public bool IsPlayingDefeatCinematic { get; private set; }
        public DuckHuntAngleMode ActiveAngleMode { get; private set; } = DuckHuntAngleMode.Mode360;
        public DuckHuntEnvironment ActiveEnvironment { get; private set; } = DuckHuntEnvironment.ApocalypticCity;

        public int Score { get; private set; }
        public int HighScore { get; private set; }
        public int CurrentWave { get; private set; } = 1;
        public int ZombiesKilled { get; private set; }
        public int CurrentWeaponTier { get; private set; }

        public event Action<int, int, int, string> OnHudStatsChanged; // (score, wave, kills, remainingInWaveLabel)
        public event Action<int, int> OnWaveStatusChanged;            // (wave, remainingInWave)
        public event Action<string> OnBannerMessage;
        public event Action<string> OnDirectionalHintChanged;
        public event Action<bool> OnDevourBloodPulse; // triggers heavy red flash on UIManager
        public event Action OnDefeatCinematicStarted;
        public event Action<ZombieDefenseSummary> OnSessionEnded;

        private static readonly string[] TierWeaponNames =
        {
            "PISTOLET 9MM",
            "FUSIL DE CHASSE 12G",
            "FUSIL D'ASSAUT TACTIQUE",
            "FUSIL PLASMA SURCHARGÉ"
        };

        private readonly List<ZombieEnemy> _activeZombies = new List<ZombieEnemy>();
        private int _zombiesLeftToSpawnInWave;
        private float _waveIntermissionTimer;
        private float _nextSpawnTime;
        private float _nextHintTime;
        private float _nextGrowlTime;
        private string _lastHint = "";

        private Material _skinWalkerMat;
        private Material _skinRunnerMat;
        private Material _skinBruteMat;
        private Material _coatMat;
        private Material _armorMat;
        private Material _pantsMat;
        private Material _eyeYellowMat;
        private Material _eyeRedMat;

        private AudioSource _sfxSource;
        private AudioClip _growlClip;
        private AudioClip _biteClip;
        private AudioClip _upgradeClip;
        private Coroutine _defeatRoutine;

        public static string GetHighScoreKey(DuckHuntAngleMode angle, DuckHuntEnvironment env)
        {
            string deg = angle == DuckHuntAngleMode.Mode360 ? "360" : "180";
            return $"AR_ZombieTD_HS_{deg}_{env}";
        }

        public static int GetSavedHighScore(DuckHuntAngleMode angle, DuckHuntEnvironment env) =>
            PlayerPrefs.GetInt(GetHighScoreKey(angle, env), 0);

        public static int GetBestHighScoreForAngle(DuckHuntAngleMode angle)
        {
            int best = 0;
            best = Mathf.Max(best, GetSavedHighScore(angle, DuckHuntEnvironment.ApocalypticCity));
            best = Mathf.Max(best, GetSavedHighScore(angle, DuckHuntEnvironment.Lake));
            best = Mathf.Max(best, GetSavedHighScore(angle, DuckHuntEnvironment.Fields));
            best = Mathf.Max(best, GetSavedHighScore(angle, DuckHuntEnvironment.Forest));
            return best;
        }

        public static int GetGlobalBestHighScore()
        {
            return Mathf.Max(
                GetBestHighScoreForAngle(DuckHuntAngleMode.Mode180),
                GetBestHighScoreForAngle(DuckHuntAngleMode.Mode360));
        }

        private void Awake()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            if (hapticManager == null) hapticManager = FindAnyObjectByType<HapticManager>();
            if (weaponManager == null) weaponManager = FindAnyObjectByType<WeaponManager>();
            if (environmentController == null) environmentController = FindAnyObjectByType<DuckHuntEnvironmentController>();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            CreateZombieMaterials();
            BuildProceduralClips();
        }

        private void Update()
        {
            if (!IsRunning || IsPlayingDefeatCinematic) return;

            CleanupDeadZombies();

            // Short breather between completed wave and next wave
            if (_waveIntermissionTimer > 0f)
            {
                _waveIntermissionTimer -= Time.deltaTime;
                if (_waveIntermissionTimer <= 0f)
                {
                    BeginWave(CurrentWave + 1);
                }
                return;
            }

            // Spawn remaining zombies for the current wave cleanly spaced apart
            if (_zombiesLeftToSpawnInWave > 0 && Time.time >= _nextSpawnTime)
            {
                SpawnZombie(forceInFront: CurrentWave == 1 && _activeZombies.Count == 0);
                _zombiesLeftToSpawnInWave--;
                _nextSpawnTime = Time.time + Mathf.Max(1.05f, 1.70f - (CurrentWave - 1) * 0.06f);
                EmitHudStats();
            }
            else if (_zombiesLeftToSpawnInWave == 0 && _activeZombies.Count == 0)
            {
                // Entire wave eliminated! Check for weapon evolution milestone before starting next wave!
                TryEvolveWeaponAfterWave(CurrentWave);
                _waveIntermissionTimer = 1.65f;
                return;
            }

            if (Time.time >= _nextGrowlTime && _activeZombies.Count > 0)
            {
                _nextGrowlTime = Time.time + UnityEngine.Random.Range(3.4f, 6.2f);
                if (_sfxSource != null && _growlClip != null)
                {
                    _sfxSource.pitch = UnityEngine.Random.Range(0.76f, 1.12f);
                    _sfxSource.PlayOneShot(_growlClip, 0.42f);
                }
            }

            if (Time.unscaledTime >= _nextHintTime)
            {
                _nextHintTime = Time.unscaledTime + 0.12f;
                UpdateDirectionalHint();
            }
        }

        public void StartSession(DuckHuntAngleMode angleMode, DuckHuntEnvironment environment)
        {
            StopSession();

            ActiveAngleMode = angleMode;
            ActiveEnvironment = environment == DuckHuntEnvironment.ARCamera ? DuckHuntEnvironment.ApocalypticCity : environment;
            HighScore = GetSavedHighScore(ActiveAngleMode, ActiveEnvironment);

            environmentController?.ActivateEnvironment(ActiveEnvironment, ActiveAngleMode);

            Score = 0;
            CurrentWave = 1;
            ZombiesKilled = 0;
            CurrentWeaponTier = 0;
            _waveIntermissionTimer = 0f;
            _lastHint = "";
            IsPlayingDefeatCinematic = false;
            IsRunning = true;

            // Start with Tier 0: small 9mm Pistol!
            weaponManager?.EquipZombieTierWeapon(0);
            weaponManager?.SetWeaponVisible(true);

            _nextGrowlTime = Time.time + 2.5f;
            BeginWave(1);
            OnDirectionalHintChanged?.Invoke("");
        }

        private void BeginWave(int waveNumber)
        {
            CurrentWave = waveNumber;
            _zombiesLeftToSpawnInWave = GetZombieCountForWave(waveNumber);
            _nextSpawnTime = Time.time + 0.55f;
            if (waveNumber > 1)
            {
                OnBannerMessage?.Invoke(LocalizationManager.Format("zd_wave_up", CurrentWave));
            }
            EmitHudStats();
        }

        /// <summary>
        /// Structured fair wave progression tied to weapon tiers:
        /// - Tier 0 (9mm Pistol):   Wave 1 = 2, Wave 2 = 2, Wave 3 = 3 -> Upgrade to 12G Shotgun!
        /// - Tier 1 (12G Shotgun):  Wave 4 = 3, Wave 5 = 3, Wave 6 = 4 -> Upgrade to Assault Rifle!
        /// - Tier 2 (Assault Rifle):Wave 7 = 4, Wave 8 = 5, Wave 9 = 5 -> Upgrade to Overdrive Plasma!
        /// - Tier 3 (Plasma):       Wave 10+ = 6, 7, 8... escalating survival!
        /// </summary>
        private static int GetZombieCountForWave(int wave)
        {
            return wave switch
            {
                1 => 2,
                2 => 2,
                3 => 3,
                4 => 3,
                5 => 3,
                6 => 4,
                7 => 4,
                8 => 5,
                9 => 5,
                _ => Mathf.Min(10, 5 + (wave - 9))
            };
        }

        private void TryEvolveWeaponAfterWave(int clearedWave)
        {
            int targetTier = clearedWave >= 9 ? 3 : (clearedWave >= 6 ? 2 : (clearedWave >= 3 ? 1 : 0));
            if (targetTier > CurrentWeaponTier)
            {
                CurrentWeaponTier = targetTier;
                weaponManager?.EquipZombieTierWeapon(CurrentWeaponTier);
                hapticManager?.TriggerHeavyImpact();
                if (_sfxSource != null && _upgradeClip != null)
                {
                    _sfxSource.pitch = 1f;
                    _sfxSource.PlayOneShot(_upgradeClip, 0.90f);
                }
                OnBannerMessage?.Invoke(LocalizationManager.Format("zd_upgrade", TierWeaponNames[CurrentWeaponTier]));
            }
        }

        public void StopSession()
        {
            if (_defeatRoutine != null)
            {
                StopCoroutine(_defeatRoutine);
                _defeatRoutine = null;
            }
            IsRunning = false;
            IsPlayingDefeatCinematic = false;
            ClearAllZombies();
            OnDirectionalHintChanged?.Invoke("");
            environmentController?.ResetCameraOverride();
            environmentController?.DeactivateScenicEnvironment();
        }

        public bool HandlePlayerShot(Ray aimRay, int baseWeaponDamage)
        {
            if (!IsRunning || IsPlayingDefeatCinematic) return false;

            // Filter all hits strictly for live ZombieEnemy so trees/grass/terrain colliders NEVER block bullets!
            float castRadius = CurrentWeaponTier == 1 ? 0.30f : 0.14f;
            ZombieEnemy hitZombie = null;
            Vector3 hitPoint = aimRay.origin + aimRay.direction * 10f;
            float bestDist = float.MaxValue;

            RaycastHit[] directHits = Physics.RaycastAll(aimRay, 65f);
            for (int i = 0; i < directHits.Length; i++)
            {
                ZombieEnemy z = directHits[i].collider.GetComponentInParent<ZombieEnemy>();
                if (z != null && z.IsAlive && directHits[i].distance < bestDist)
                {
                    bestDist = directHits[i].distance;
                    hitZombie = z;
                    hitPoint = directHits[i].point;
                }
            }

            if (hitZombie == null)
            {
                RaycastHit[] sphereHits = Physics.SphereCastAll(aimRay, castRadius, 65f);
                for (int i = 0; i < sphereHits.Length; i++)
                {
                    ZombieEnemy z = sphereHits[i].collider.GetComponentInParent<ZombieEnemy>();
                    if (z != null && z.IsAlive && sphereHits[i].distance < bestDist)
                    {
                        bestDist = sphereHits[i].distance;
                        hitZombie = z;
                        hitPoint = sphereHits[i].point;
                    }
                }
            }

            if (hitZombie == null) return false;

            int dmg = CurrentWeaponTier switch
            {
                0 => Mathf.Max(22, baseWeaponDamage),
                1 => 85,   // 12G Shotgun blast
                2 => 40,   // Rapid Assault Rifle
                _ => 68    // Overdrive Plasma Rifle
            };

            bool killed = hitZombie.TakeDamage(dmg, hitPoint);
            if (killed)
            {
                ZombiesKilled++;
                Score += hitZombie.PointValue;
                if (Score > HighScore)
                {
                    HighScore = Score;
                    PlayerPrefs.SetInt(GetHighScoreKey(ActiveAngleMode, ActiveEnvironment), HighScore);
                    PlayerPrefs.Save();
                }

                _activeZombies.Remove(hitZombie);
                hapticManager?.TriggerKillFeedback();
                EmitHudStats();
            }
            else
            {
                hapticManager?.TriggerHitConfirmFeedback();
            }

            return true;
        }

        private void SpawnZombie(bool forceInFront = false)
        {
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            Vector3 playerPos = cam != null ? cam.transform.position : Vector3.zero;
            bool is180 = ActiveAngleMode == DuckHuntAngleMode.Mode180;

            float angleDeg;
            if (forceInFront)
            {
                angleDeg = UnityEngine.Random.Range(-22f, 22f);
            }
            else if (is180)
            {
                angleDeg = UnityEngine.Random.Range(-64f, 64f);
            }
            else
            {
                angleDeg = UnityEngine.Random.Range(-180f, 180f);
            }

            Vector3 dir = Quaternion.Euler(0f, angleDeg, 0f) * Vector3.forward;
            float dist = UnityEngine.Random.Range(15.5f, 21.0f);
            float sx = playerPos.x + dir.x * dist;
            float sz = playerPos.z + dir.z * dist;
            float groundY = environmentController != null ? environmentController.SampleGroundHeight(sx, sz) : 0f;
            Vector3 spawnPos = new Vector3(sx, groundY, sz);

            ZombieArchetype arch = PickArchetype(CurrentWave);
            float speedMult = 1.0f + Mathf.Min(0.45f, (CurrentWave - 1) * 0.04f);
            float hpMult = 1.0f + Mathf.Min(0.80f, (CurrentWave - 1) * 0.07f);

            Material pbrMat = arch == ZombieArchetype.Brute
                ? (matZombieBrute != null ? matZombieBrute : _skinBruteMat)
                : (arch == ZombieArchetype.Runner
                    ? (matZombieRunner != null ? matZombieRunner : _skinRunnerMat)
                    : (matZombieWalker != null ? matZombieWalker : _skinWalkerMat));

            GameObject go = new GameObject($"Zombie_{arch}");
            ZombieEnemy zombie = go.AddComponent<ZombieEnemy>();
            zombie.Initialize(
                arch,
                spawnPos,
                playerPos,
                (x, z) => environmentController != null ? environmentController.SampleGroundHeight(x, z) : 0f,
                speedMult,
                hpMult,
                cam,
                zombieModelPrefab,
                zombieWalkClip,
                zombieFuryClip,
                zombieDeadClip,
                pbrMat,
                zombieModelYawOffset);

            zombie.OnReachedPlayer += HandleZombieReachedPlayer;
            _activeZombies.Add(zombie);
        }

        private static ZombieArchetype PickArchetype(int wave)
        {
            if (wave <= 3) return ZombieArchetype.Walker; // Tier 0 Pistol waves: fair steady Walkers!
            float r = UnityEngine.Random.value;
            if (wave >= 7 && r < 0.22f) return ZombieArchetype.Brute;
            if (wave >= 4 && r < 0.38f) return ZombieArchetype.Runner;
            return ZombieArchetype.Walker;
        }

        private void HandleZombieReachedPlayer(ZombieEnemy killer)
        {
            if (IsPlayingDefeatCinematic || !IsRunning) return;
            IsPlayingDefeatCinematic = true;
            OnDefeatCinematicStarted?.Invoke();
            _defeatRoutine = StartCoroutine(FirstPersonFallAndDevourRoutine(killer));
        }

        /// <summary>
        /// Fast, punchy 1st-person defeat cinematic (~1.55s total):
        /// 1) Player falls hard to the ground (0.38s) with controls locked immediately.
        /// 2) Zombies loom directly over the fallen camera lens and devour (1.15s) before Match End!
        /// </summary>
        private IEnumerator FirstPersonFallAndDevourRoutine(ZombieEnemy killer)
        {
            OnDirectionalHintChanged?.Invoke("");
            weaponManager?.SetWeaponVisible(false);
            environmentController?.SetLookControlEnabled(false);

            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            Vector3 startPos = cam != null ? cam.transform.position : Vector3.zero;
            Quaternion startRot = cam != null ? cam.transform.rotation : Quaternion.identity;

            Vector3 toKiller = killer != null ? (killer.transform.position - startPos) : Vector3.forward;
            toKiller.y = 0f;
            Vector3 flatFwd = toKiller.sqrMagnitude > 0.001f ? toKiller.normalized : Vector3.forward;
            float yawToKiller = Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg;

            float groundY = environmentController != null ? environmentController.SampleGroundHeight(startPos.x, startPos.z) : 0f;
            Vector3 fallenPos = new Vector3(startPos.x, groundY + 0.34f, startPos.z);
            Quaternion fallenRot = Quaternion.Euler(-22f, yawToKiller, 72f);

            // Phase 1: Snappy brutal fall to the ground (0.38s)
            OnDevourBloodPulse?.Invoke(true);
            hapticManager?.TriggerHeavyImpact();
            if (_sfxSource != null && _biteClip != null) _sfxSource.PlayOneShot(_biteClip, 0.95f);

            float t = 0f;
            while (t < 0.38f)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / 0.38f);
                float easeIn = u * u;
                if (cam != null)
                {
                    Vector3 shake = UnityEngine.Random.insideUnitSphere * (0.055f * (1f - u));
                    cam.transform.position = Vector3.Lerp(startPos, fallenPos, easeIn) + shake;
                    cam.transform.rotation = Quaternion.Slerp(startRot, fallenRot, easeIn);
                }
                yield return null;
            }

            hapticManager?.TriggerHeavyImpact();
            OnDevourBloodPulse?.Invoke(true);

            // Phase 2: Fast looming devour bites (1.15s)
            int slot = 0;
            if (killer != null) killer.EnterDevourMode(fallenPos, groundY, flatFwd, slot++);
            for (int i = 0; i < _activeZombies.Count && slot < 3; i++)
            {
                ZombieEnemy z = _activeZombies[i];
                if (z != null && z != killer && z.IsAlive) z.EnterDevourMode(fallenPos, groundY, flatFwd, slot++);
            }

            float devourElapsed = 0f;
            float nextBite = 0.22f;
            while (devourElapsed < 1.15f)
            {
                devourElapsed += Time.deltaTime;
                if (devourElapsed >= nextBite)
                {
                    nextBite += 0.45f;
                    OnDevourBloodPulse?.Invoke(true);
                    hapticManager?.TriggerHeavyImpact();
                    if (_sfxSource != null && _biteClip != null)
                    {
                        _sfxSource.pitch = UnityEngine.Random.Range(0.82f, 1.10f);
                        _sfxSource.PlayOneShot(_biteClip, 0.92f);
                    }
                }

                if (cam != null)
                {
                    float shakeMag = 0.045f + Mathf.Abs(Mathf.Sin(devourElapsed * 16f)) * 0.032f;
                    cam.transform.position = fallenPos + UnityEngine.Random.insideUnitSphere * shakeMag;
                    cam.transform.rotation = fallenRot * Quaternion.Euler(
                        Mathf.Sin(devourElapsed * 14f) * 3.5f,
                        Mathf.Cos(devourElapsed * 11f) * 3.0f,
                        Mathf.Sin(devourElapsed * 16f) * 4.5f);
                }
                yield return null;
            }

            // Restore camera upright and conclude session
            if (cam != null)
            {
                cam.transform.position = startPos;
                cam.transform.rotation = Quaternion.identity;
            }
            environmentController?.SetLookControlEnabled(true);

            IsRunning = false;
            IsPlayingDefeatCinematic = false;
            ClearAllZombies();

            int saved = GetSavedHighScore(ActiveAngleMode, ActiveEnvironment);
            bool isNew = Score > 0 && Score >= saved;
            if (Score > saved)
            {
                PlayerPrefs.SetInt(GetHighScoreKey(ActiveAngleMode, ActiveEnvironment), Score);
                PlayerPrefs.Save();
            }

            OnSessionEnded?.Invoke(new ZombieDefenseSummary
            {
                FinalScore = Score,
                HighScore = Mathf.Max(saved, Score),
                IsNewHighScore = isNew,
                WavesSurvived = CurrentWave,
                ZombiesKilled = ZombiesKilled,
                FinalWeaponName = TierWeaponNames[Mathf.Clamp(CurrentWeaponTier, 0, TierWeaponNames.Length - 1)],
                ModeLabel = $"{LocalizationManager.Get("solo_zombie")} • {(ActiveAngleMode == DuckHuntAngleMode.Mode360 ? "360°" : "180°")}"
            });
        }

        private void EmitHudStats()
        {
            int remaining = _zombiesLeftToSpawnInWave + _activeZombies.Count;
            int nextUpgradeWave = CurrentWeaponTier == 0 ? 3 : (CurrentWeaponTier == 1 ? 6 : (CurrentWeaponTier == 2 ? 9 : -1));
            string nextLabel = nextUpgradeWave > 0 ? $"VAGUE {nextUpgradeWave}" : LocalizationManager.Get("zd_max_tier");
            OnHudStatsChanged?.Invoke(Score, CurrentWave, ZombiesKilled, nextLabel);
            OnWaveStatusChanged?.Invoke(CurrentWave, remaining);
        }

        private void UpdateDirectionalHint()
        {
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            if (cam == null || _activeZombies.Count == 0) { EmitHint(""); return; }

            ZombieEnemy closest = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _activeZombies.Count; i++)
            {
                ZombieEnemy z = _activeZombies[i];
                if (z == null || !z.IsAlive) continue;
                float d = Vector3.Distance(cam.transform.position, z.transform.position);
                if (d < bestDist) { bestDist = d; closest = z; }
            }

            if (closest == null) { EmitHint(""); return; }
            Vector3 vp = cam.WorldToViewportPoint(closest.transform.position + Vector3.up * 1.1f);
            if (vp.z > 0.2f && vp.x >= 0.08f && vp.x <= 0.92f) { EmitHint(""); return; }

            Vector3 local = cam.transform.InverseTransformPoint(closest.transform.position);
            string hint = (local.z < 0f && Mathf.Abs(local.x) < 1.8f)
                ? LocalizationManager.Get("zd_hint_behind")
                : (local.x < 0f ? LocalizationManager.Get("zd_hint_left") : LocalizationManager.Get("zd_hint_right"));
            EmitHint(hint);
        }

        private void EmitHint(string hint)
        {
            if (hint != _lastHint) { _lastHint = hint; OnDirectionalHintChanged?.Invoke(hint); }
        }

        private void CleanupDeadZombies()
        {
            for (int i = _activeZombies.Count - 1; i >= 0; i--)
                if (_activeZombies[i] == null || !_activeZombies[i].IsAlive) _activeZombies.RemoveAt(i);
        }

        private void ClearAllZombies()
        {
            for (int i = 0; i < _activeZombies.Count; i++)
                if (_activeZombies[i] != null) Destroy(_activeZombies[i].gameObject);
            _activeZombies.Clear();
        }

        private void CreateZombieMaterials()
        {
            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            Material Make(Color col, Color? emiss = null)
            {
                Material m = new Material(urp) { color = col };
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
                if (emiss.HasValue && m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emiss.Value);
                }
                return m;
            }

            _skinWalkerMat = Make(new Color(0.38f, 0.50f, 0.30f, 1f));
            _skinRunnerMat = Make(new Color(0.46f, 0.54f, 0.42f, 1f));
            _skinBruteMat = Make(new Color(0.28f, 0.34f, 0.25f, 1f));
            _coatMat = Make(new Color(0.16f, 0.18f, 0.21f, 1f));
            _armorMat = Make(new Color(0.22f, 0.14f, 0.15f, 1f));
            _pantsMat = Make(new Color(0.12f, 0.14f, 0.18f, 1f));
            _eyeYellowMat = Make(new Color(0.85f, 1.0f, 0.18f, 1f), new Color(1.4f, 1.8f, 0.2f, 1f));
            _eyeRedMat = Make(new Color(1.0f, 0.14f, 0.10f, 1f), new Color(2.4f, 0.2f, 0.1f, 1f));
        }

        private void BuildProceduralClips()
        {
            int sr = 22050;
            // Guttural zombie growl (0.55s)
            int nG = (int)(sr * 0.55f);
            float[] gData = new float[nG];
            for (int i = 0; i < nG; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Sin(Mathf.PI * (t / 0.55f));
                float f = 82f - 22f * (t / 0.55f) + Mathf.Sin(t * 26f) * 9f;
                float rasp = Mathf.Sin(2f * Mathf.PI * f * t) + 0.5f * Mathf.Sin(4f * Mathf.PI * f * t);
                float grit = (UnityEngine.Random.value * 2f - 1f) * 0.28f;
                gData[i] = Mathf.Clamp((rasp * 0.42f + grit) * env, -1f, 1f);
            }
            _growlClip = AudioClip.Create("SFX_ZombieGrowl", nG, 1, sr, false);
            _growlClip.SetData(gData, 0);

            // Visceral bite / crunch impact (0.35s)
            int nB = (int)(sr * 0.35f);
            float[] bData = new float[nB];
            for (int i = 0; i < nB; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 9f);
                float thump = Mathf.Sin(2f * Mathf.PI * (110f * Mathf.Exp(-t * 6f)) * t) * 0.75f;
                float crunch = (UnityEngine.Random.value * 2f - 1f) * (0.65f * Mathf.Exp(-t * 14f));
                bData[i] = Mathf.Clamp((thump + crunch) * env, -1f, 1f);
            }
            _biteClip = AudioClip.Create("SFX_ZombieBite", nB, 1, sr, false);
            _biteClip.SetData(bData, 0);

            // Heroic weapon evolution fanfare chord (0.45s)
            int nU = (int)(sr * 0.45f);
            float[] uData = new float[nU];
            float[] freqs = { 523.25f, 659.25f, 783.99f, 1046.5f };
            for (int i = 0; i < nU; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Min(1f, t * 40f) * Mathf.Exp(-t * 4.5f);
                float sum = 0f;
                for (int k = 0; k < freqs.Length; k++)
                {
                    if (t >= k * 0.055f)
                        sum += Mathf.Sin(2f * Mathf.PI * freqs[k] * (t - k * 0.055f)) * 0.25f;
                }
                uData[i] = Mathf.Clamp(sum * env, -1f, 1f);
            }
            _upgradeClip = AudioClip.Create("SFX_WeaponUpgrade", nU, 1, sr, false);
            _upgradeClip.SetData(uData, 0);
        }
    }
}
