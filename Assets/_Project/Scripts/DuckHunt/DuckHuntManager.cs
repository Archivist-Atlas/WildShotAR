using System;
using System.Collections.Generic;
using System.Text;
using ARLaserTag.AR;
using ARLaserTag.Core;
using ARLaserTag.Haptics;
using ARLaserTag.Network;
using ARLaserTag.Player;
using UnityEngine;

namespace ARLaserTag.DuckHunt
{
    public struct DuckHuntSummary
    {
        public int FinalScore;
        public int HighScore;
        public bool IsNewHighScore;
        public int DucksShot;
        public int ShotsFired;
        public int MaxCombo;
        public int AccuracyPercent;
        public string ModeLabel;
        public string RankMedalLabel;
    }

    /// <summary>
    /// Solo AR Duck Hunt Arcade Manager!
    /// Spawns 3D animated flying ducks in the player's real room around the AR camera,
    /// manages 60s countdown + golden duck time bonuses, waves, combo multiplier,
    /// saved High Score (PlayerPrefs), and directional radar hints for offscreen ducks.
    /// </summary>
    public class DuckHuntManager : MonoBehaviour
    {
        private const string HighScorePrefsKey = "AR_DuckHunt_HighScore";

        [Header("References")]
        [SerializeField] private ARManager arManager;
        [SerializeField] private HapticManager hapticManager;
        [SerializeField] private DuckHuntAudioController audioController;
        [SerializeField] private DuckHuntEnvironmentController environmentController;
        [SerializeField] private GameObject duckModelAsset;

        [Header("Materials (Assigned by Builder)")]
        [SerializeField] private Material matBodyBrown;
        [SerializeField] private Material matHeadGreen;
        [SerializeField] private Material matHeadBlue;
        [SerializeField] private Material matGolden;
        [SerializeField] private Material matWhite;
        [SerializeField] private Material matBeakOrange;
        [SerializeField] private Material matEyeDark;
        [SerializeField] private Material matWingBrown;
        [SerializeField] private Material matWingBlue;
        [SerializeField] private Material matCrimson;
        [SerializeField] private Material matRavenDark;
        [SerializeField] private Material matEyeRedGlow;

        [Header("Arcade Rules")]
        [SerializeField] private float matchDurationSeconds = 60f;
        [SerializeField] private float baseSpawnInterval = 2.0f;
        [SerializeField] private int maxConcurrentDucks = 4;

        public static DuckHuntManager Instance { get; private set; }

        public bool IsRunning { get; private set; }
        public bool IsMultiplayerMode { get; private set; }
        public DuckHuntAngleMode ActiveAngleMode { get; private set; } = DuckHuntAngleMode.Mode360;
        public DuckHuntEnvironment ActiveEnvironment { get; private set; } = DuckHuntEnvironment.ARCamera;
        public bool IsScenicNonArMode => ActiveEnvironment != DuckHuntEnvironment.ARCamera;
        public int Score { get; private set; }
        public int HighScore { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int DucksShot { get; private set; }
        public int ShotsFired { get; private set; }
        public float RemainingTime { get; private set; }
        public int CurrentWave { get; private set; } = 1;

        public event Action<int, int, int, int> OnHudStatsChanged; // (score, highScore, combo, ducksShot)
        public event Action<float, int> OnTimerUpdated;            // (remainingSec, wave)
        public event Action<int, string> OnWaveAdvanced;           // (wave, frenchBanner)
        public event Action<string> OnDirectionalHintChanged;
        public event Action<DuckTarget, int, int> OnDuckHitConfirmed; // (duck, points, combo)
        public event Action<DuckHuntSummary> OnSessionEnded;
        public event Action<string> OnMultiplayerScoreboardUpdated;
        public event Action<string, string, bool> OnMultiplayerMatchEnded; // (title, scoreboard, isHost)

        public static string GetHighScoreKey(DuckHuntAngleMode angleMode, DuckHuntEnvironment env)
        {
            string deg = angleMode == DuckHuntAngleMode.Mode360 ? "360" : "180";
            return $"AR_DuckHunt_HS_{deg}_{env}";
        }

        public static int GetSavedHighScore(DuckHuntAngleMode angleMode, DuckHuntEnvironment env)
        {
            return PlayerPrefs.GetInt(GetHighScoreKey(angleMode, env), 0);
        }

        public static int GetBestHighScoreForEnvironment(DuckHuntEnvironment env)
        {
            return Mathf.Max(
                GetSavedHighScore(DuckHuntAngleMode.Mode180, env),
                GetSavedHighScore(DuckHuntAngleMode.Mode360, env));
        }

        public static int GetBestHighScoreForAngle(DuckHuntAngleMode angle)
        {
            int best = 0;
            best = Mathf.Max(best, GetSavedHighScore(angle, DuckHuntEnvironment.Lake));
            best = Mathf.Max(best, GetSavedHighScore(angle, DuckHuntEnvironment.Fields));
            best = Mathf.Max(best, GetSavedHighScore(angle, DuckHuntEnvironment.Forest));
            return best;
        }

        public static int GetGlobalBestHighScore()
        {
            int best = PlayerPrefs.GetInt(HighScorePrefsKey, 0);
            foreach (DuckHuntEnvironment env in new[] { DuckHuntEnvironment.Lake, DuckHuntEnvironment.Fields, DuckHuntEnvironment.Forest })
            {
                best = Mathf.Max(best, GetBestHighScoreForEnvironment(env));
            }
            return best;
        }

        private readonly List<DuckTarget> _activeDucks = new List<DuckTarget>();
        private Vector3 _arenaForward = Vector3.forward;
        private float _nextSpawnTime;
        private float _nextHintUpdateTime;
        private string _lastHint = "";
        private int _lastDisplayedSecond = -1;

        // Strict per-game special duck quotas: EXACTLY 2 Golden (yellow) + 1 Crimson (red) per match!
        private readonly float[] _scheduledGoldenElapsed = new float[2];
        private float _scheduledCrimsonElapsed;
        private int _goldenSpawnedCount;
        private int _crimsonSpawnedCount;

        // Multiplayer Duck Hunt 3D state (synchronized ducks + 3D Remote Hunter Avatars!)
        private bool _isMultiHost;
        private int _nextNetworkDuckId = 1;
        private readonly Dictionary<ulong, RemoteHunterAvatar> _remoteHunters = new Dictionary<ulong, RemoteHunterAvatar>();
        private float _nextHunterSyncTime;

        private void Awake()
        {
            Instance = this;
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            if (hapticManager == null) hapticManager = FindAnyObjectByType<HapticManager>();
            if (environmentController == null) environmentController = FindAnyObjectByType<DuckHuntEnvironmentController>();
            if (audioController == null)
            {
                audioController = GetComponent<DuckHuntAudioController>();
                if (audioController == null) audioController = gameObject.AddComponent<DuckHuntAudioController>();
            }

            HighScore = PlayerPrefs.GetInt(HighScorePrefsKey, 0);
        }

        private void Update()
        {
            if (!IsRunning)
            {
                return;
            }

            if (IsMultiplayerMode)
            {
                UpdateMultiplayerMode();
                return;
            }

            // Countdown timer
            RemainingTime -= Time.deltaTime;
            int wholeSec = Mathf.CeilToInt(Mathf.Max(0f, RemainingTime));
            int newWave = 1 + Mathf.FloorToInt((matchDurationSeconds - Mathf.Clamp(RemainingTime, 0f, matchDurationSeconds)) / 15f);
            newWave = Mathf.Clamp(newWave, 1, 4);

            if (wholeSec != _lastDisplayedSecond || newWave != CurrentWave)
            {
                bool waveIncreased = newWave > CurrentWave;
                _lastDisplayedSecond = wholeSec;
                CurrentWave = newWave;
                OnTimerUpdated?.Invoke(RemainingTime, CurrentWave);

                if (waveIncreased)
                {
                    audioController?.PlayWaveUpFanfare();
                    string waveBanner = CurrentWave switch
                    {
                        2 => LocalizationManager.Get("wave_2"),
                        3 => LocalizationManager.Get("wave_3"),
                        _ => LocalizationManager.Get("wave_4")
                    };
                    OnWaveAdvanced?.Invoke(CurrentWave, waveBanner);
                }
            }

            if (RemainingTime <= 0f)
            {
                FinishSession();
                return;
            }

            CleanupDeadDucks();

            // Progressive wave spawning
            int desiredDucks = Mathf.Min(maxConcurrentDucks, 1 + CurrentWave);
            float spawnInterval = Mathf.Max(0.95f, baseSpawnInterval - (CurrentWave - 1) * 0.28f);

            if (_activeDucks.Count < desiredDucks && Time.time >= _nextSpawnTime)
            {
                SpawnDuck();
                _nextSpawnTime = Time.time + spawnInterval;
            }

            // Directional offscreen radar hint (updates at 10 Hz)
            if (Time.unscaledTime >= _nextHintUpdateTime)
            {
                _nextHintUpdateTime = Time.unscaledTime + 0.10f;
                UpdateDirectionalHint();
            }
        }

        public void StartSession(
            DuckHuntAngleMode angleMode = DuckHuntAngleMode.Mode180,
            DuckHuntEnvironment environment = DuckHuntEnvironment.Forest)
        {
            // Clean previous ducks without tearing down scenic mode prematurely
            IsRunning = false;
            IsMultiplayerMode = false;
            ClearAllDucks();
            ClearRemoteHunters();

            ActiveAngleMode = angleMode;
            ActiveEnvironment = environment == DuckHuntEnvironment.ARCamera ? DuckHuntEnvironment.Forest : environment;
            HighScore = GetSavedHighScore(ActiveAngleMode, ActiveEnvironment);

            // Activate the chosen 360° 3D World (Lake/Fields/Forest) — NO rear camera needed in Solo!
            environmentController?.ActivateEnvironment(ActiveEnvironment, ActiveAngleMode);

            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            if (ActiveEnvironment != DuckHuntEnvironment.ARCamera)
            {
                _arenaForward = Vector3.forward;
            }
            else if (cam != null)
            {
                Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                _arenaForward = f.sqrMagnitude > 0.001f ? f.normalized : Vector3.forward;
            }
            else
            {
                _arenaForward = Vector3.forward;
            }

            Score = 0;
            Combo = 0;
            MaxCombo = 0;
            DucksShot = 0;
            ShotsFired = 0;
            RemainingTime = matchDurationSeconds;
            CurrentWave = 1;
            _lastDisplayedSecond = -1;
            _lastHint = "";

            // Schedule EXACTLY 2 Golden (yellow) ducks and 1 Crimson (red) duck spaced across the round!
            _goldenSpawnedCount = 0;
            _crimsonSpawnedCount = 0;
            _scheduledGoldenElapsed[0] = UnityEngine.Random.Range(matchDurationSeconds * 0.16f, matchDurationSeconds * 0.38f);
            _scheduledGoldenElapsed[1] = UnityEngine.Random.Range(matchDurationSeconds * 0.56f, matchDurationSeconds * 0.80f);
            _scheduledCrimsonElapsed = UnityEngine.Random.Range(matchDurationSeconds * 0.34f, matchDurationSeconds * 0.68f);

            IsRunning = true;

            // Spawn initial duck right in front of the player so action starts immediately!
            SpawnDuck(spawnInFrontOfCamera: true);
            _nextSpawnTime = Time.time + 1.1f;

            OnHudStatsChanged?.Invoke(Score, HighScore, Combo, DucksShot);
            OnTimerUpdated?.Invoke(RemainingTime, CurrentWave);
            OnDirectionalHintChanged?.Invoke("");
            Debug.Log($"[DuckHuntManager] Solo Duck Hunt started! Mode={ActiveAngleMode}, Env={ActiveEnvironment}");
        }

        public void StartMultiplayerSession(
            DuckHuntAngleMode angleMode,
            DuckHuntEnvironment environment,
            bool isHost)
        {
            IsRunning = false;
            IsMultiplayerMode = true;
            _isMultiHost = isHost;
            ClearAllDucks();
            ClearRemoteHunters();

            ActiveAngleMode = angleMode;
            ActiveEnvironment = environment == DuckHuntEnvironment.ARCamera ? DuckHuntEnvironment.Lake : environment;
            environmentController?.ActivateEnvironment(ActiveEnvironment, ActiveAngleMode);
            _arenaForward = Vector3.forward;

            Score = 0;
            Combo = 0;
            MaxCombo = 0;
            DucksShot = 0;
            ShotsFired = 0;
            RemainingTime = matchDurationSeconds;
            CurrentWave = 1;
            _lastDisplayedSecond = -1;
            _lastHint = "";
            _goldenSpawnedCount = 0;
            _crimsonSpawnedCount = 0;
            _scheduledGoldenElapsed[0] = UnityEngine.Random.Range(matchDurationSeconds * 0.16f, matchDurationSeconds * 0.38f);
            _scheduledGoldenElapsed[1] = UnityEngine.Random.Range(matchDurationSeconds * 0.56f, matchDurationSeconds * 0.80f);
            _scheduledCrimsonElapsed = UnityEngine.Random.Range(matchDurationSeconds * 0.34f, matchDurationSeconds * 0.68f);
            _nextNetworkDuckId = 1;
            _nextSpawnTime = Time.time + 1.0f;
            _nextHunterSyncTime = 0f;

            if (_isMultiHost)
            {
                NetworkPlayerAvatar.ClearServerDuckRegistry();
            }

            IsRunning = true;
            SyncRemoteHunterAvatars();
            NotifyMultiplayerScoresChanged();
            OnTimerUpdated?.Invoke(RemainingTime, CurrentWave);
            OnDirectionalHintChanged?.Invoke("");
            Debug.Log($"[DuckHuntManager] MULTIPLAYER Duck Hunt 3D started! Host={_isMultiHost}, Mode={ActiveAngleMode}, Env={ActiveEnvironment}");
        }

        public void StopSession()
        {
            IsRunning = false;
            IsMultiplayerMode = false;
            ClearAllDucks();
            ClearRemoteHunters();
            OnDirectionalHintChanged?.Invoke("");
            environmentController?.DeactivateScenicEnvironment();
        }

        /// <summary>
        /// Evaluates a live aim ray to check if the crosshair is currently over a flying duck.
        /// </summary>
        public DuckTarget RaycastDuck(Ray aimRay, out float hitDistance)
        {
            hitDistance = 0f;
            if (!IsRunning)
            {
                return null;
            }

            DuckTarget bestDuck = null;
            float bestDist = float.MaxValue;

            RaycastHit[] directHits = Physics.RaycastAll(aimRay, 65f);
            for (int i = 0; i < directHits.Length; i++)
            {
                DuckTarget dt = directHits[i].collider.GetComponentInParent<DuckTarget>();
                if (dt != null && dt.IsAlive && directHits[i].distance < bestDist)
                {
                    bestDist = directHits[i].distance;
                    bestDuck = dt;
                }
            }

            if (bestDuck == null)
            {
                // Realistic 12-gauge hunting shotgun pellet spread forgiveness (~30 cm spread cone at distance!)
                RaycastHit[] sphereHits = Physics.SphereCastAll(aimRay, 0.30f, 65f);
                for (int i = 0; i < sphereHits.Length; i++)
                {
                    DuckTarget dt = sphereHits[i].collider.GetComponentInParent<DuckTarget>();
                    if (dt != null && dt.IsAlive && sphereHits[i].distance < bestDist)
                    {
                        bestDist = sphereHits[i].distance;
                        bestDuck = dt;
                    }
                }
            }

            if (bestDuck != null)
            {
                hitDistance = bestDist;
                return bestDuck;
            }

            return null;
        }

        /// <summary>
        /// Processes a player shot during Duck Hunt mode. Returns true if a duck was hit!
        /// </summary>
        public bool HandlePlayerShot(Ray aimRay)
        {
            if (!IsRunning)
            {
                return false;
            }

            ShotsFired++;

            if (IsMultiplayerMode)
            {
                NetworkPlayerAvatar local = PlayerManager.Instance?.LocalPlayer;
                local?.NotifyHunterShotServerRpc();

                DuckTarget netDuck = RaycastDuck(aimRay, out _);
                if (netDuck != null && netDuck.NetworkDuckId >= 0)
                {
                    local?.ClaimMultiDuckHitServerRpc(netDuck.NetworkDuckId);
                    return true;
                }
                return false;
            }

            DuckTarget hitDuck = RaycastDuck(aimRay, out _);

            if (hitDuck != null)
            {
                Combo = Mathf.Min(Combo + 1, 5);
                if (Combo > MaxCombo) MaxCombo = Combo;
                DucksShot++;

                int awarded = hitDuck.BasePoints * Combo;
                Score += awarded;

                if (hitDuck.TimeBonusSeconds > 0f)
                {
                    RemainingTime += hitDuck.TimeBonusSeconds;
                }

                if (Score > HighScore)
                {
                    HighScore = Score;
                    PlayerPrefs.SetInt(GetHighScoreKey(ActiveAngleMode, ActiveEnvironment), HighScore);
                    if (HighScore > PlayerPrefs.GetInt(HighScorePrefsKey, 0))
                    {
                        PlayerPrefs.SetInt(HighScorePrefsKey, HighScore);
                    }
                }

                bool isGolden = hitDuck.Variant == DuckVariant.GoldenBonus || hitDuck.Variant == DuckVariant.CrimsonAce;
                hitDuck.OnHit(awarded, Combo);
                _activeDucks.Remove(hitDuck);

                audioController?.PlayDuckHit(isGolden);
                audioController?.PlayFallWhistle();
                hapticManager?.TriggerHitConfirmedFeedback();

                OnHudStatsChanged?.Invoke(Score, HighScore, Combo, DucksShot);
                OnDuckHitConfirmed?.Invoke(hitDuck, awarded, Combo);
                return true;
            }

            // Missed shot resets combo
            if (Combo > 0)
            {
                Combo = 0;
                OnHudStatsChanged?.Invoke(Score, HighScore, Combo, DucksShot);
            }

            return false;
        }

        private void FinishSession()
        {
            IsRunning = false;
            ClearAllDucks();
            OnDirectionalHintChanged?.Invoke("");

            string modeKey = GetHighScoreKey(ActiveAngleMode, ActiveEnvironment);
            int prevModeRecord = PlayerPrefs.GetInt(modeKey, 0);
            bool isNewRecord = Score > 0 && Score >= HighScore && Score >= prevModeRecord;
            if (Score > prevModeRecord)
            {
                PlayerPrefs.SetInt(modeKey, Score);
            }
            if (Score > PlayerPrefs.GetInt(HighScorePrefsKey, 0))
            {
                PlayerPrefs.SetInt(HighScorePrefsKey, Score);
            }
            PlayerPrefs.Save();

            audioController?.PlayRoundEnd();

            int acc = ShotsFired > 0 ? Mathf.RoundToInt((float)DucksShot / ShotsFired * 100f) : 0;
            string rank = Score >= 4500 ? LocalizationManager.Get("rank_master")
                : Score >= 2500 ? LocalizationManager.Get("rank_gold")
                : Score >= 1200 ? LocalizationManager.Get("rank_silver")
                : Score >= 400 ? LocalizationManager.Get("rank_bronze")
                : LocalizationManager.Get("rank_novice");

            OnSessionEnded?.Invoke(new DuckHuntSummary
            {
                FinalScore = Score,
                HighScore = Mathf.Max(HighScore, Score),
                IsNewHighScore = isNewRecord,
                DucksShot = DucksShot,
                ShotsFired = ShotsFired,
                MaxCombo = MaxCombo,
                AccuracyPercent = Mathf.Clamp(acc, 0, 100),
                ModeLabel = DuckHuntModeLabels.GetHudTag(ActiveAngleMode, ActiveEnvironment),
                RankMedalLabel = rank
            });
        }

        private void SpawnDuck(bool spawnInFrontOfCamera = false)
        {
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            Vector3 playerPos = cam != null ? cam.transform.position : Vector3.zero;
            bool is180 = ActiveAngleMode == DuckHuntAngleMode.Mode180;

            Vector3 baseForward;
            if (is180)
            {
                baseForward = _arenaForward;
            }
            else
            {
                baseForward = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
                if (baseForward.sqrMagnitude < 0.001f) baseForward = Vector3.forward;
                baseForward.Normalize();
            }

            float angleOffset;
            if (is180)
            {
                // Spawn from left or right edge of the front sky arc (-50°..+50°) so ducks sweep cleanly across!
                angleOffset = spawnInFrontOfCamera
                    ? UnityEngine.Random.Range(-28f, 28f)
                    : (UnityEngine.Random.value < 0.5f ? UnityEngine.Random.Range(-52f, -24f) : UnityEngine.Random.Range(24f, 52f));
            }
            else
            {
                angleOffset = spawnInFrontOfCamera
                    ? UnityEngine.Random.Range(-42f, 42f)
                    : UnityEngine.Random.Range(-155f, 155f);
            }

            Vector3 spawnDir = Quaternion.Euler(0f, angleOffset, 0f) * baseForward;
            float dist = UnityEngine.Random.Range(9.0f, 14.5f);
            float height = UnityEngine.Random.Range(1.4f, 4.4f);
            Vector3 spawnPos = playerPos + spawnDir * dist + Vector3.up * height;

            DuckVariant variant = PickVariantForWave(CurrentWave);
            GameObject duckGo = new GameObject($"AR_Duck_{variant}");
            duckGo.transform.position = spawnPos;

            Transform visualRoot;
            Transform wingLeftPivot;
            Transform wingRightPivot;
            Color featherColor;
            BuildDuckVisual(duckGo.transform, variant, out visualRoot, out wingLeftPivot, out wingRightPivot, out featherColor);

            DuckTarget target = duckGo.AddComponent<DuckTarget>();
            float speedMult = 1.0f + (CurrentWave - 1) * 0.12f;
            target.Initialize(variant, cam, playerPos, speedMult, visualRoot, wingLeftPivot, wingRightPivot, featherColor, is180, _arenaForward);
            target.OnDuckEscaped += HandleDuckEscaped;

            _activeDucks.Add(target);
            audioController?.PlayQuack();
        }

        private void BuildDuckVisual(
            Transform parent,
            DuckVariant variant,
            out Transform visualRoot,
            out Transform wingLeftPivot,
            out Transform wingRightPivot,
            out Color featherColor)
        {
            wingLeftPivot = null;
            wingRightPivot = null;

            Material bodyMat = variant switch
            {
                DuckVariant.GoldenBonus => matGolden,
                DuckVariant.CrimsonAce => matCrimson != null ? matCrimson : matBodyBrown,
                DuckVariant.DecoyRaven => matRavenDark != null ? matRavenDark : matEyeDark,
                _ => matBodyBrown
            };
            Material headMat = variant switch
            {
                DuckVariant.BlueSpeedster => matHeadBlue,
                DuckVariant.GoldenBonus => matGolden,
                DuckVariant.CrimsonAce => matCrimson != null ? matCrimson : matHeadGreen,
                DuckVariant.DecoyRaven => matRavenDark != null ? matRavenDark : matEyeDark,
                _ => matHeadGreen
            };
            Material wingMat = variant switch
            {
                DuckVariant.BlueSpeedster => matWingBlue,
                DuckVariant.GoldenBonus => matGolden,
                DuckVariant.CrimsonAce => matWhite,
                DuckVariant.DecoyRaven => matRavenDark != null ? matRavenDark : matEyeDark,
                _ => matWingBrown
            };
            featherColor = variant switch
            {
                DuckVariant.BlueSpeedster => new Color(0.20f, 0.58f, 1.0f, 1f),
                DuckVariant.GoldenBonus => new Color(1.0f, 0.84f, 0.16f, 1f),
                DuckVariant.CrimsonAce => new Color(0.95f, 0.18f, 0.24f, 1f),
                DuckVariant.DecoyRaven => new Color(0.12f, 0.10f, 0.16f, 1f),
                _ => new Color(0.58f, 0.38f, 0.22f, 1f)
            };

            if (duckModelAsset != null)
            {
                GameObject inst = Instantiate(duckModelAsset, parent, false);
                inst.name = "DuckModel";
                inst.transform.localScale = Vector3.one * (variant == DuckVariant.CrimsonAce ? 1.38f : 1.55f);
                visualRoot = inst.transform;

                Transform wingLMesh = null;
                Transform wingRMesh = null;

                foreach (MeshRenderer mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = mr.gameObject.name;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;

                    if (n.Contains("Head")) mr.sharedMaterial = headMat;
                    else if (n.Contains("Body")) mr.sharedMaterial = bodyMat;
                    else if (n.Contains("NeckRing") || n.Contains("Tail")) mr.sharedMaterial = variant == DuckVariant.GoldenBonus ? matGolden : (variant == DuckVariant.DecoyRaven ? bodyMat : matWhite);
                    else if (n.Contains("Beak") || n.Contains("Feet")) mr.sharedMaterial = variant == DuckVariant.DecoyRaven ? bodyMat : matBeakOrange;
                    else if (n.Contains("Eyes")) mr.sharedMaterial = (variant == DuckVariant.DecoyRaven && matEyeRedGlow != null) ? matEyeRedGlow : matEyeDark;
                    else if (n.Contains("WingLeft")) { mr.sharedMaterial = wingMat; wingLMesh = mr.transform; }
                    else if (n.Contains("WingRight")) { mr.sharedMaterial = wingMat; wingRMesh = mr.transform; }
                    else mr.sharedMaterial = bodyMat;
                }

                // Mount WingLeft & WingRight on shoulder pivot GameObjects so local Z rotation flaps smoothly
                if (wingLMesh != null)
                {
                    GameObject pL = new GameObject("WingLeftPivot");
                    pL.transform.SetParent(inst.transform, false);
                    pL.transform.localPosition = new Vector3(-0.085f, 0.03f, 0.02f);
                    wingLMesh.SetParent(pL.transform, false);
                    wingLMesh.localPosition = Vector3.zero;
                    wingLeftPivot = pL.transform;
                }

                if (wingRMesh != null)
                {
                    GameObject pR = new GameObject("WingRightPivot");
                    pR.transform.SetParent(inst.transform, false);
                    pR.transform.localPosition = new Vector3(0.085f, 0.03f, 0.02f);
                    wingRMesh.SetParent(pR.transform, false);
                    wingRMesh.localPosition = Vector3.zero;
                    wingRightPivot = pR.transform;
                }
            }
            else
            {
                // Safety fallback if OBJ asset is ever missing
                GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fallback.transform.SetParent(parent, false);
                fallback.transform.localScale = new Vector3(0.28f, 0.22f, 0.45f);
                Destroy(fallback.GetComponent<Collider>());
                visualRoot = fallback.transform;
            }
        }

        private void HandleDuckEscaped(DuckTarget duck)
        {
            _activeDucks.Remove(duck);
        }

        private void UpdateDirectionalHint()
        {
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            if (cam == null || _activeDucks.Count == 0)
            {
                EmitHint("");
                return;
            }

            // If at least one living duck is visible on screen, no offscreen arrow needed
            DuckTarget nearest = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < _activeDucks.Count; i++)
            {
                DuckTarget d = _activeDucks[i];
                if (d == null || !d.IsAlive) continue;

                Vector3 vp = cam.WorldToViewportPoint(d.transform.position);
                if (vp.z > 0.2f && vp.x >= 0.05f && vp.x <= 0.95f && vp.y >= 0.05f && vp.y <= 0.95f)
                {
                    EmitHint("");
                    return;
                }

                float dist = Vector3.Distance(cam.transform.position, d.transform.position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    nearest = d;
                }
            }

            if (nearest == null)
            {
                EmitHint("");
                return;
            }

            Vector3 localDir = cam.transform.InverseTransformPoint(nearest.transform.position);
            string hint;
            if (localDir.z < 0f && Mathf.Abs(localDir.x) < 1.2f)
            {
                hint = LocalizationManager.Get("hint_behind");
            }
            else if (localDir.x < 0f)
            {
                hint = LocalizationManager.Get("hint_left");
            }
            else
            {
                hint = LocalizationManager.Get("hint_right");
            }

            EmitHint(hint);
        }

        private void EmitHint(string hint)
        {
            if (hint != _lastHint)
            {
                _lastHint = hint;
                OnDirectionalHintChanged?.Invoke(hint);
            }
        }

        private DuckVariant PickVariantForWave(int wave)
        {
            float elapsed = Mathf.Max(0f, matchDurationSeconds - RemainingTime);

            // Strict per-match quota: EXACTLY 1 Crimson (red) duck per game!
            if (_crimsonSpawnedCount < 1 && elapsed >= _scheduledCrimsonElapsed)
            {
                _crimsonSpawnedCount++;
                return DuckVariant.CrimsonAce;
            }

            // Strict per-match quota: EXACTLY 2 Golden (yellow) ducks per game!
            if (_goldenSpawnedCount < 2 && elapsed >= _scheduledGoldenElapsed[_goldenSpawnedCount])
            {
                _goldenSpawnedCount++;
                return DuckVariant.GoldenBonus;
            }

            // Regular pool: ONLY positive-scoring ducks (NO trap ravens / NO negative points!)
            float roll = UnityEngine.Random.value;
            float blueChance = 0.28f + (wave - 1) * 0.06f;

            if (roll < blueChance) return DuckVariant.BlueSpeedster;
            return DuckVariant.MallardGreen;
        }

        private void CleanupDeadDucks()
        {
            for (int i = _activeDucks.Count - 1; i >= 0; i--)
            {
                if (_activeDucks[i] == null || !_activeDucks[i].IsAlive)
                {
                    _activeDucks.RemoveAt(i);
                }
            }
        }

        private void ClearAllDucks()
        {
            for (int i = 0; i < _activeDucks.Count; i++)
            {
                if (_activeDucks[i] != null)
                {
                    Destroy(_activeDucks[i].gameObject);
                }
            }
            _activeDucks.Clear();
        }

        // =========================================================================
        // MULTIPLAYER DUCK HUNT 3D — HOST LOOP, SYNCED DUCKS & 3D HUNTERS
        // =========================================================================

        private void UpdateMultiplayerMode()
        {
            CleanupDeadDucks();

            if (Time.unscaledTime >= _nextHunterSyncTime)
            {
                _nextHunterSyncTime = Time.unscaledTime + 0.15f;
                SyncRemoteHunterAvatars();
            }

            if (Time.unscaledTime >= _nextHintUpdateTime)
            {
                _nextHintUpdateTime = Time.unscaledTime + 0.12f;
                UpdateDirectionalHint();
            }

            if (!_isMultiHost) return;

            RemainingTime = Mathf.Max(0f, RemainingTime - Time.deltaTime);
            float elapsed = matchDurationSeconds - RemainingTime;
            int newWave = elapsed < 15f ? 1 : (elapsed < 30f ? 2 : (elapsed < 45f ? 3 : 4));
            int wholeSec = Mathf.CeilToInt(RemainingTime);

            NetworkPlayerAvatar hostAvatar = PlayerManager.Instance?.LocalPlayer;
            if (wholeSec != _lastDisplayedSecond || newWave != CurrentWave)
            {
                _lastDisplayedSecond = wholeSec;
                CurrentWave = newWave;
                hostAvatar?.BroadcastMultiDuckTimerClientRpc(RemainingTime, CurrentWave);
            }

            if (RemainingTime <= 0f)
            {
                hostAvatar?.BroadcastMultiDuckMatchEndClientRpc();
                return;
            }

            int desiredDucks = Mathf.Min(maxConcurrentDucks + 1, 2 + CurrentWave);
            float spawnInterval = Mathf.Max(0.85f, baseSpawnInterval - (CurrentWave - 1) * 0.28f);

            if (_activeDucks.Count < desiredDucks && Time.time >= _nextSpawnTime && hostAvatar != null)
            {
                bool is180 = ActiveAngleMode == DuckHuntAngleMode.Mode180;
                float angle = is180 ? (UnityEngine.Random.value < 0.5f ? -50f : 50f) : UnityEngine.Random.Range(-175f, 175f);
                float dist = UnityEngine.Random.Range(9.5f, 14.5f);
                float height = is180 ? UnityEngine.Random.Range(1.8f, 4.6f) : UnityEngine.Random.Range(1.6f, 4.4f);
                Vector3 arenaCenter = new Vector3(0f, DuckHuntEnvironmentController.ComputeActiveCameraEyeY(ActiveEnvironment), 0f);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                Vector3 startPos = arenaCenter + dir * dist + Vector3.up * height;

                DuckVariant variant = PickVariantForWave(CurrentWave);
                int pts = variant switch
                {
                    DuckVariant.GoldenBonus => 500,
                    DuckVariant.CrimsonAce => 350,
                    DuckVariant.BlueSpeedster => 200,
                    _ => 100
                };

                int duckId = _nextNetworkDuckId++;
                float speedMult = 1.0f + (CurrentWave - 1) * 0.12f;
                float seed = UnityEngine.Random.Range(0f, 6.28f);
                NetworkPlayerAvatar.RegisterServerDuck(duckId, pts);
                hostAvatar.BroadcastMultiDuckSpawnClientRpc(duckId, (int)variant, startPos, speedMult, seed, is180);
                _nextSpawnTime = Time.time + spawnInterval;
            }
        }

        public void SpawnNetworkSyncedDuck(int duckId, DuckVariant variant, Vector3 startPos, float speedMult, float seed, bool is180)
        {
            if (!IsRunning || !IsMultiplayerMode) return;

            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            Vector3 arenaCenter = new Vector3(0f, DuckHuntEnvironmentController.ComputeActiveCameraEyeY(ActiveEnvironment), 0f);
            GameObject duckGo = new GameObject($"NetDuck_{duckId}_{variant}");
            duckGo.transform.position = startPos;

            BuildDuckVisual(duckGo.transform, variant, out Transform visualRoot, out Transform wingL, out Transform wingR, out Color featherCol);
            DuckTarget target = duckGo.AddComponent<DuckTarget>();
            target.Initialize(variant, cam, arenaCenter, speedMult, visualRoot, wingL, wingR, featherCol, is180, Vector3.forward);
            target.ConfigureDeterministicNetworkFlight(duckId, seed, startPos, arenaCenter, speedMult, is180);
            target.OnDuckEscaped += HandleDuckEscaped;

            _activeDucks.Add(target);
            audioController?.PlayQuack();
        }

        public void HandleNetworkDuckClaimed(int duckId, ulong winnerClientId, string winnerName, int pointsAwarded)
        {
            DuckTarget found = null;
            for (int i = 0; i < _activeDucks.Count; i++)
            {
                if (_activeDucks[i] != null && _activeDucks[i].NetworkDuckId == duckId)
                {
                    found = _activeDucks[i];
                    break;
                }
            }

            NetworkPlayerAvatar local = PlayerManager.Instance?.LocalPlayer;
            bool iWonIt = local != null && local.OwnerClientId == winnerClientId;

            if (found != null)
            {
                bool isSpecial = found.Variant == DuckVariant.GoldenBonus || found.Variant == DuckVariant.CrimsonAce;
                string customLabel = iWonIt ? null : LocalizationManager.Format("mduck_stolen", winnerName.ToUpperInvariant());
                found.OnHit(pointsAwarded, 1, customLabel);
                _activeDucks.Remove(found);
                audioController?.PlayDuckHit(isSpecial);
                audioController?.PlayFallWhistle();
            }

            if (iWonIt)
            {
                DucksShot++;
                hapticManager?.TriggerHitConfirmFeedback();
            }

            NotifyMultiplayerScoresChanged();
        }

        public void HandleRemoteHunterFired(ulong shooterClientId)
        {
            if (_remoteHunters.TryGetValue(shooterClientId, out RemoteHunterAvatar hunter) && hunter != null)
            {
                hunter.TriggerRemoteShotVfx();
            }
        }

        public void ApplySyncedTimerFromHost(float remainingSec, int wave)
        {
            RemainingTime = remainingSec;
            CurrentWave = wave;
            OnTimerUpdated?.Invoke(RemainingTime, CurrentWave);
        }

        public void NotifyMultiplayerScoresChanged()
        {
            if (!IsMultiplayerMode || PlayerManager.Instance == null) return;

            IReadOnlyList<NetworkPlayerAvatar> all = PlayerManager.Instance.AllPlayers;
            NetworkPlayerAvatar local = PlayerManager.Instance.LocalPlayer;

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayerAvatar p = all[i];
                if (p == null) continue;
                bool isMe = local != null && p.OwnerClientId == local.OwnerClientId;
                string tag = isMe ? $"<color=#5CE6FF>{p.PlayerName.Value}</color>" : p.PlayerName.Value.ToString();
                if (sb.Length > 0) sb.Append("   |   ");
                sb.Append($"{tag} : <color=#FFD84D>{p.DuckScore.Value}</color>");

                if (!isMe && _remoteHunters.TryGetValue(p.OwnerClientId, out RemoteHunterAvatar hunter) && hunter != null)
                {
                    hunter.UpdateLabel(p.PlayerName.Value.ToString(), p.DuckScore.Value);
                }
            }

            OnMultiplayerScoreboardUpdated?.Invoke(sb.ToString());
        }

        public void FinishMultiplayerMatchFromHost()
        {
            IsRunning = false;
            ClearAllDucks();

            List<NetworkPlayerAvatar> sorted = new List<NetworkPlayerAvatar>();
            if (PlayerManager.Instance != null)
            {
                foreach (NetworkPlayerAvatar p in PlayerManager.Instance.AllPlayers)
                {
                    if (p != null) sorted.Add(p);
                }
            }
            sorted.Sort((a, b) => b.DuckScore.Value.CompareTo(a.DuckScore.Value));

            string winnerTitle = sorted.Count > 0
                ? $"VICTOIRE : {sorted[0].PlayerName.Value.ToString().ToUpperInvariant()} !"
                : LocalizationManager.Get("end_title");

            StringBuilder board = new StringBuilder();
            for (int i = 0; i < sorted.Count; i++)
            {
                NetworkPlayerAvatar p = sorted[i];
                string medal = i == 0 ? "#1" : $"#{i + 1}";
                board.AppendLine($"{medal}  {p.PlayerName.Value.ToString().ToUpperInvariant()}  —  <color=#FFD84D>{p.DuckScore.Value} PTS</color>  ({p.DuckKills.Value} canards)");
            }

            OnMultiplayerMatchEnded?.Invoke(winnerTitle, board.ToString().TrimEnd(), _isMultiHost);
        }

        public void RestartMultiplayerRoundFromHost(DuckHuntAngleMode angle, DuckHuntEnvironment env)
        {
            StartMultiplayerSession(angle, env, _isMultiHost);
        }

        private void SyncRemoteHunterAvatars()
        {
            if (!IsMultiplayerMode || PlayerManager.Instance == null) return;

            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            NetworkPlayerAvatar local = PlayerManager.Instance.LocalPlayer;
            IReadOnlyList<NetworkPlayerAvatar> all = PlayerManager.Instance.AllPlayers;

            HashSet<ulong> aliveRemoteIds = new HashSet<ulong>();
            Vector3[] standOffsets =
            {
                new Vector3(2.15f, 0f, 1.15f),
                new Vector3(-2.15f, 0f, 1.15f),
                new Vector3(3.85f, 0f, 0.45f),
                new Vector3(-3.85f, 0f, 0.45f)
            };

            int slot = 0;
            for (int i = 0; i < all.Count; i++)
            {
                NetworkPlayerAvatar p = all[i];
                if (p == null || (local != null && p.OwnerClientId == local.OwnerClientId)) continue;

                aliveRemoteIds.Add(p.OwnerClientId);
                if (!_remoteHunters.TryGetValue(p.OwnerClientId, out RemoteHunterAvatar hunter) || hunter == null)
                {
                    GameObject go = new GameObject($"RemoteHunter3D_{p.OwnerClientId}");
                    hunter = go.AddComponent<RemoteHunterAvatar>();
                    Vector3 offset = standOffsets[slot % standOffsets.Length];
                    offset.y = environmentController != null ? environmentController.SampleGroundHeight(offset.x, offset.z) : 0f;
                    hunter.Initialize(p.OwnerClientId, p.PlayerName.Value.ToString(), p.PlayerAccentColor, offset, cam);
                    _remoteHunters[p.OwnerClientId] = hunter;
                }

                Vector2 aim = p.HunterAimAngles.Value;
                hunter.SetAimAngles(aim.x, aim.y);
                hunter.UpdateLabel(p.PlayerName.Value.ToString(), p.DuckScore.Value);
                slot++;
            }

            List<ulong> stale = new List<ulong>();
            foreach (KeyValuePair<ulong, RemoteHunterAvatar> kvp in _remoteHunters)
            {
                if (!aliveRemoteIds.Contains(kvp.Key)) stale.Add(kvp.Key);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                if (_remoteHunters[stale[i]] != null) Destroy(_remoteHunters[stale[i]].gameObject);
                _remoteHunters.Remove(stale[i]);
            }
        }

        private void ClearRemoteHunters()
        {
            foreach (KeyValuePair<ulong, RemoteHunterAvatar> kvp in _remoteHunters)
            {
                if (kvp.Value != null) Destroy(kvp.Value.gameObject);
            }
            _remoteHunters.Clear();
        }
    }
}
