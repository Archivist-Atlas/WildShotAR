using System;
using System.Collections.Generic;
using ARLaserTag.AR;
using ARLaserTag.Core;
using ARLaserTag.DuckHunt;
using ARLaserTag.Haptics;
using UnityEngine;

namespace ARLaserTag.BallTrap
{
    public struct BallTrapSummary
    {
        public int FinalScore;
        public int HighScore;
        public bool IsNewHighScore;
        public int ClaysSmashed;
        public int ShotsFired;
        public int MaxCombo;
        public int AccuracyPercent;
        public string ModeLabel;
        public string RankMedalLabel;
    }

    /// <summary>
    /// Full 3D Ball-Trap (Clay Pigeon / Skeet) game mode running inside the 3D Lake, Fields, or Forest worlds.
    /// Features realistic ballistic launcher arcs, escalating single & crossing-double launches,
    /// crisp procedural trap-launch & clay-shatter SFX, and per-environment high score persistence.
    /// </summary>
    public class BallTrapManager : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private ARManager arManager;
        [SerializeField] private HapticManager hapticManager;
        [SerializeField] private DuckHuntEnvironmentController environmentController;

        [Header("Match Settings")]
        [SerializeField] private float matchDurationSeconds = 60f;

        public bool IsRunning { get; private set; }
        public DuckHuntEnvironment ActiveEnvironment { get; private set; } = DuckHuntEnvironment.Fields;
        public int Score { get; private set; }
        public int HighScore { get; private set; }
        public int Combo { get; private set; }
        public int MaxCombo { get; private set; }
        public int ClaysSmashed { get; private set; }
        public int ShotsFired { get; private set; }
        public float RemainingTime { get; private set; }
        public int CurrentWave { get; private set; } = 1;

        public event Action<int, int, int, int> OnHudStatsChanged; // (score, highScore, combo, smashed)
        public event Action<float, int> OnTimerUpdated;
        public event Action<string> OnAnnouncement;
        public event Action<BallTrapSummary> OnSessionEnded;

        private readonly List<ClayPigeonTarget> _activeClays = new List<ClayPigeonTarget>();
        private float _nextLaunchTime;
        private int _lastDisplayedSec = -1;
        private int _goldSpawnedCount;

        private Material _orangeClayMat;
        private Material _goldClayMat;
        private Material _charcoalRimMat;
        private AudioSource _sfxSource;
        private AudioClip _launchClip;
        private AudioClip _shatterClip;

        public static string GetHighScoreKey(DuckHuntEnvironment env) => $"AR_BallTrap_HS_{env}";
        public static int GetSavedHighScore(DuckHuntEnvironment env) => PlayerPrefs.GetInt(GetHighScoreKey(env), 0);

        public static int GetGlobalBestHighScore()
        {
            int best = 0;
            best = Mathf.Max(best, GetSavedHighScore(DuckHuntEnvironment.Lake));
            best = Mathf.Max(best, GetSavedHighScore(DuckHuntEnvironment.Fields));
            best = Mathf.Max(best, GetSavedHighScore(DuckHuntEnvironment.Forest));
            return best;
        }

        private void Awake()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            if (hapticManager == null) hapticManager = FindAnyObjectByType<HapticManager>();
            if (environmentController == null) environmentController = FindAnyObjectByType<DuckHuntEnvironmentController>();

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            CreateRuntimeMaterials();
            BuildProceduralClips();
        }

        private void Update()
        {
            if (!IsRunning) return;

            RemainingTime = Mathf.Max(0f, RemainingTime - Time.deltaTime);
            float elapsed = matchDurationSeconds - RemainingTime;
            int newWave = elapsed < 15f ? 1 : (elapsed < 30f ? 2 : (elapsed < 45f ? 3 : 4));
            int wholeSec = Mathf.CeilToInt(RemainingTime);

            if (wholeSec != _lastDisplayedSec || newWave != CurrentWave)
            {
                bool waveUp = newWave > CurrentWave;
                _lastDisplayedSec = wholeSec;
                CurrentWave = newWave;
                OnTimerUpdated?.Invoke(RemainingTime, CurrentWave);
                if (waveUp && CurrentWave == 2)
                {
                    OnAnnouncement?.Invoke(LocalizationManager.Get("bt_double"));
                }
            }

            if (RemainingTime <= 0f)
            {
                FinishSession();
                return;
            }

            CleanupDeadClays();

            if (Time.time >= _nextLaunchTime && _activeClays.Count < 3)
            {
                bool doDouble = (CurrentWave >= 2 && UnityEngine.Random.value < (CurrentWave >= 3 ? 0.58f : 0.35f));
                if (doDouble)
                {
                    LaunchClay(fromLeft: true, isGold: false);
                    LaunchClay(fromLeft: false, isGold: TryConsumeBonusGold(elapsed));
                    _nextLaunchTime = Time.time + Mathf.Max(1.9f, 2.85f - (CurrentWave - 1) * 0.28f);
                }
                else
                {
                    LaunchClay(fromLeft: UnityEngine.Random.value < 0.5f, isGold: TryConsumeBonusGold(elapsed));
                    _nextLaunchTime = Time.time + Mathf.Max(1.35f, 2.25f - (CurrentWave - 1) * 0.25f);
                }
            }
        }

        public void StartSession(DuckHuntEnvironment environment)
        {
            IsRunning = false;
            ClearAllClays();

            ActiveEnvironment = environment == DuckHuntEnvironment.ARCamera ? DuckHuntEnvironment.Fields : environment;
            HighScore = GetSavedHighScore(ActiveEnvironment);

            // Ball-Trap runs in crisp 180° forward trap-station view inside the chosen 3D world!
            environmentController?.ActivateEnvironment(ActiveEnvironment, DuckHuntAngleMode.Mode180);

            Score = 0;
            Combo = 0;
            MaxCombo = 0;
            ClaysSmashed = 0;
            ShotsFired = 0;
            RemainingTime = matchDurationSeconds;
            CurrentWave = 1;
            _lastDisplayedSec = -1;
            _goldSpawnedCount = 0;
            IsRunning = true;

            LaunchClay(fromLeft: true, isGold: false);
            _nextLaunchTime = Time.time + 2.0f;

            OnHudStatsChanged?.Invoke(Score, HighScore, Combo, ClaysSmashed);
            OnTimerUpdated?.Invoke(RemainingTime, CurrentWave);
        }

        public void StopSession()
        {
            IsRunning = false;
            ClearAllClays();
            environmentController?.DeactivateScenicEnvironment();
        }

        public bool HandlePlayerShot(Ray aimRay)
        {
            if (!IsRunning) return false;
            ShotsFired++;

            ClayPigeonTarget hit = RaycastClay(aimRay);
            if (hit != null)
            {
                Combo = Mathf.Min(Combo + 1, 5);
                MaxCombo = Mathf.Max(MaxCombo, Combo);
                ClaysSmashed++;

                int awarded = hit.BasePoints * Combo;
                Score += awarded;
                if (Score > HighScore)
                {
                    HighScore = Score;
                    PlayerPrefs.SetInt(GetHighScoreKey(ActiveEnvironment), HighScore);
                    PlayerPrefs.Save();
                }

                hit.OnShattered(awarded, Combo);
                _activeClays.Remove(hit);

                if (_sfxSource != null && _shatterClip != null)
                {
                    _sfxSource.pitch = UnityEngine.Random.Range(0.92f, 1.10f);
                    _sfxSource.PlayOneShot(_shatterClip, 0.85f);
                }
                hapticManager?.TriggerHitConfirmFeedback();
                OnHudStatsChanged?.Invoke(Score, HighScore, Combo, ClaysSmashed);
                return true;
            }

            Combo = 0;
            OnHudStatsChanged?.Invoke(Score, HighScore, Combo, ClaysSmashed);
            return false;
        }

        private ClayPigeonTarget RaycastClay(Ray aimRay)
        {
            ClayPigeonTarget bestClay = null;
            float bestDist = float.MaxValue;

            RaycastHit[] directHits = Physics.RaycastAll(aimRay, 65f);
            for (int i = 0; i < directHits.Length; i++)
            {
                ClayPigeonTarget c = directHits[i].collider.GetComponentInParent<ClayPigeonTarget>();
                if (c != null && c.IsAlive && directHits[i].distance < bestDist)
                {
                    bestDist = directHits[i].distance;
                    bestClay = c;
                }
            }

            if (bestClay == null)
            {
                // Realistic 12-gauge clay-shooting choke spread cone (~38cm forgiveness)
                RaycastHit[] sphereHits = Physics.SphereCastAll(aimRay, 0.38f, 65f);
                for (int i = 0; i < sphereHits.Length; i++)
                {
                    ClayPigeonTarget c = sphereHits[i].collider.GetComponentInParent<ClayPigeonTarget>();
                    if (c != null && c.IsAlive && sphereHits[i].distance < bestDist)
                    {
                        bestDist = sphereHits[i].distance;
                        bestClay = c;
                    }
                }
            }

            return bestClay;
        }

        private bool TryConsumeBonusGold(float elapsed)
        {
            if (_goldSpawnedCount == 0 && elapsed > 16f) { _goldSpawnedCount++; return true; }
            if (_goldSpawnedCount == 1 && elapsed > 38f) { _goldSpawnedCount++; return true; }
            return false;
        }

        private void LaunchClay(bool fromLeft, bool isGold)
        {
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            Vector3 playerPos = cam != null ? cam.transform.position : Vector3.zero;

            float side = fromLeft ? -1f : 1f;
            float launchDist = UnityEngine.Random.Range(12.5f, 17.0f);
            Vector3 startPos = playerPos + new Vector3(side * UnityEngine.Random.Range(7.5f, 11.5f), UnityEngine.Random.Range(0.6f, 1.8f), launchDist);

            // Parabolic cross-field arc sweeping cleanly in front of the shooter
            float speedScale = 1.0f + (CurrentWave - 1) * 0.11f;
            float vx = -side * UnityEngine.Random.Range(5.6f, 8.2f) * speedScale;
            float vy = UnityEngine.Random.Range(5.8f, 7.9f);
            float vz = UnityEngine.Random.Range(-1.4f, 1.8f);

            GameObject go = new GameObject(isGold ? "ClayPigeon_Gold" : "ClayPigeon_Orange");
            ClayPigeonTarget target = go.AddComponent<ClayPigeonTarget>();
            target.Initialize(
                startPos,
                new Vector3(vx, vy, vz),
                -4.1f,
                isGold,
                cam,
                isGold ? _goldClayMat : _orangeClayMat,
                _charcoalRimMat);

            target.OnClayMissed += HandleClayMissed;
            _activeClays.Add(target);

            if (_sfxSource != null && _launchClip != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.95f, 1.08f);
                _sfxSource.PlayOneShot(_launchClip, 0.58f);
            }
        }

        private void HandleClayMissed(ClayPigeonTarget clay)
        {
            _activeClays.Remove(clay);
        }

        private void FinishSession()
        {
            IsRunning = false;
            ClearAllClays();

            int saved = GetSavedHighScore(ActiveEnvironment);
            bool isNew = Score > 0 && Score >= saved;
            if (Score > saved)
            {
                PlayerPrefs.SetInt(GetHighScoreKey(ActiveEnvironment), Score);
                PlayerPrefs.Save();
            }

            int acc = ShotsFired > 0 ? Mathf.RoundToInt((ClaysSmashed / (float)ShotsFired) * 100f) : 0;
            string rank = Score >= 2600 ? LocalizationManager.Get("rank_master")
                : Score >= 1700 ? LocalizationManager.Get("rank_gold")
                : Score >= 1000 ? LocalizationManager.Get("rank_silver")
                : Score >= 450 ? LocalizationManager.Get("rank_bronze")
                : LocalizationManager.Get("rank_novice");

            OnSessionEnded?.Invoke(new BallTrapSummary
            {
                FinalScore = Score,
                HighScore = Mathf.Max(saved, Score),
                IsNewHighScore = isNew,
                ClaysSmashed = ClaysSmashed,
                ShotsFired = ShotsFired,
                MaxCombo = MaxCombo,
                AccuracyPercent = Mathf.Clamp(acc, 0, 100),
                ModeLabel = $"{LocalizationManager.Get("solo_balltrap")} • {DuckHuntModeLabels.GetEnvName(ActiveEnvironment)}",
                RankMedalLabel = rank
            });
        }

        private void CleanupDeadClays()
        {
            for (int i = _activeClays.Count - 1; i >= 0; i--)
            {
                if (_activeClays[i] == null || !_activeClays[i].IsAlive) _activeClays.RemoveAt(i);
            }
        }

        private void ClearAllClays()
        {
            for (int i = 0; i < _activeClays.Count; i++)
            {
                if (_activeClays[i] != null) Destroy(_activeClays[i].gameObject);
            }
            _activeClays.Clear();
        }

        private void CreateRuntimeMaterials()
        {
            Shader urp = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");

            _orangeClayMat = new Material(urp) { color = new Color(1.0f, 0.34f, 0.04f, 1f) };
            if (_orangeClayMat.HasProperty("_BaseColor")) _orangeClayMat.SetColor("_BaseColor", new Color(1.0f, 0.34f, 0.04f, 1f));
            if (_orangeClayMat.HasProperty("_EmissionColor"))
            {
                _orangeClayMat.EnableKeyword("_EMISSION");
                _orangeClayMat.SetColor("_EmissionColor", new Color(0.55f, 0.14f, 0.0f, 1f));
            }

            _goldClayMat = new Material(urp) { color = new Color(1.0f, 0.84f, 0.12f, 1f) };
            if (_goldClayMat.HasProperty("_BaseColor")) _goldClayMat.SetColor("_BaseColor", new Color(1.0f, 0.84f, 0.12f, 1f));
            if (_goldClayMat.HasProperty("_EmissionColor"))
            {
                _goldClayMat.EnableKeyword("_EMISSION");
                _goldClayMat.SetColor("_EmissionColor", new Color(0.75f, 0.52f, 0.04f, 1f));
            }

            _charcoalRimMat = new Material(urp) { color = new Color(0.10f, 0.10f, 0.12f, 1f) };
            if (_charcoalRimMat.HasProperty("_BaseColor")) _charcoalRimMat.SetColor("_BaseColor", new Color(0.10f, 0.10f, 0.12f, 1f));
        }

        private void BuildProceduralClips()
        {
            int sr = 22050;
            // Mechanical spring trap launcher "THWACK-TWANG" (0.22s)
            int nLaunch = (int)(sr * 0.22f);
            float[] launchData = new float[nLaunch];
            for (int i = 0; i < nLaunch; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 22f);
                float spring = Mathf.Sin(2f * Mathf.PI * (220f + 160f * Mathf.Exp(-t * 18f)) * t);
                float snap = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 55f);
                launchData[i] = Mathf.Clamp((spring * 0.55f + snap * 0.75f) * env, -1f, 1f);
            }
            _launchClip = AudioClip.Create("SFX_TrapLaunch", nLaunch, 1, sr, false);
            _launchClip.SetData(launchData, 0);

            // Crisp ceramic clay shatter "CRACK-CRUNCH" (0.28s)
            int nShatter = (int)(sr * 0.28f);
            float[] shatterData = new float[nShatter];
            for (int i = 0; i < nShatter; i++)
            {
                float t = i / (float)sr;
                float burst1 = (UnityEngine.Random.value * 2f - 1f) * Mathf.Exp(-t * 26f);
                float tink = Mathf.Sin(2f * Mathf.PI * 1950f * t) * Mathf.Exp(-t * 34f) * 0.35f
                           + Mathf.Sin(2f * Mathf.PI * 3180f * t) * Mathf.Exp(-t * 42f) * 0.25f;
                float crunch = (i % 7 < 3 ? (UnityEngine.Random.value * 2f - 1f) : 0f) * Mathf.Exp(-Mathf.Abs(t - 0.07f) * 28f) * 0.45f;
                shatterData[i] = Mathf.Clamp(burst1 * 0.8f + tink + crunch, -1f, 1f);
            }
            _shatterClip = AudioClip.Create("SFX_ClayShatter", nShatter, 1, sr, false);
            _shatterClip.SetData(shatterData, 0);
        }
    }
}
