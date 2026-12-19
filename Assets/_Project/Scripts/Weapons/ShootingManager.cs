using System;
using System.Collections.Generic;
using ARLaserTag.AR;
using ARLaserTag.BallTrap;
using ARLaserTag.Combat;
using ARLaserTag.DuckHunt;
using ARLaserTag.Player;
using ARLaserTag.ShootingRange;
using ARLaserTag.Vision;
using ARLaserTag.ZombieDefense;
using UnityEngine;

namespace ARLaserTag.Weapons
{
    public enum AimLockState
    {
        None = 0,
        PasserbyIgnored = 1,
        OpponentHiddenBehindCover = 2,
        FaceSafetyWarning = 3,
        OpponentTorsoLocked = 4
    }

    public struct AimTargetInfo
    {
        public AimLockState State;
        public NetworkPlayerAvatar TargetAvatar;
        public string DisplayLabel;
        public float DistanceMeters;
        public Vector3 HitPointWorld;
    }

    /// <summary>
    /// Phase 4 Aiming & Hitbox Evaluation Manager.
    /// Continuously evaluates the center-screen aim ray against:
    /// 1) Detected 2D person boxes & safe torso zones from PlayerDetectionManager (confirms visual line-of-sight
    ///    so players hidden behind real walls/furniture cannot be hit, and passers-by are ignored!).
    /// 2) 3D torso-only PlayerHitbox colliders on calibrated remote NetworkPlayerAvatars.
    /// Emits OnLocalHitCandidateFired when FIRE hits a valid opponent (Phase 5 sends this to Server for authoritative validation).
    /// </summary>
    public class ShootingManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private ARManager arManager;
        [SerializeField] private SharedSpaceManager sharedSpaceManager;
        [SerializeField] private WeaponManager weaponManager;
        [SerializeField] private PlayerDetectionManager detectionManager;
        [SerializeField] private DuckHuntManager duckHuntManager;
        [SerializeField] private BallTrapManager ballTrapManager;
        [SerializeField] private ZombieDefenseManager zombieDefenseManager;
        [SerializeField] private ShootingRangeManager shootingRangeManager;

        [Header("Aim Settings")]
        [SerializeField] private float maxAimRangeMeters = 25f;

        public AimTargetInfo CurrentAimInfo { get; private set; }
        public event Action<AimTargetInfo> OnAimTargetChanged;
        public event Action<AimTargetInfo, Ray> OnLocalHitCandidateFired;

        private AimLockState _lastNotifiedState = AimLockState.None;
        private string _lastNotifiedLabel = "";

        private void Awake()
        {
            if (arManager == null) arManager = FindAnyObjectByType<ARManager>();
            if (sharedSpaceManager == null) sharedSpaceManager = FindAnyObjectByType<SharedSpaceManager>();
            if (weaponManager == null) weaponManager = FindAnyObjectByType<WeaponManager>();
            if (detectionManager == null) detectionManager = FindAnyObjectByType<PlayerDetectionManager>();
            if (duckHuntManager == null) duckHuntManager = FindAnyObjectByType<DuckHuntManager>();
            if (ballTrapManager == null) ballTrapManager = FindAnyObjectByType<BallTrapManager>();
            if (zombieDefenseManager == null) zombieDefenseManager = FindAnyObjectByType<ZombieDefenseManager>();
            if (shootingRangeManager == null) shootingRangeManager = FindAnyObjectByType<ShootingRangeManager>();
        }

        private void OnEnable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnWeaponFired += HandleWeaponFired;
            }
        }

        private void OnDisable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnWeaponFired -= HandleWeaponFired;
            }
        }

        private void Update()
        {
            Camera cam = arManager != null ? arManager.ARCamera : Camera.main;
            if (cam == null)
            {
                return;
            }

            Vector2 aimVp = weaponManager != null ? weaponManager.GetAimViewportPoint(cam) : new Vector2(0.5f, 0.5f);
            Ray centerRay = cam.ViewportPointToRay(new Vector3(aimVp.x, aimVp.y, 0f));
            CurrentAimInfo = EvaluateAimRay(centerRay);

            if (CurrentAimInfo.State != _lastNotifiedState || CurrentAimInfo.DisplayLabel != _lastNotifiedLabel)
            {
                _lastNotifiedState = CurrentAimInfo.State;
                _lastNotifiedLabel = CurrentAimInfo.DisplayLabel;
                OnAimTargetChanged?.Invoke(CurrentAimInfo);
            }
        }

        private void HandleWeaponFired(Ray aimRay)
        {
            // Solo & Multiplayer 3D Duck Hunt mode handles shots directly against 3D flying ducks
            if (duckHuntManager != null && duckHuntManager.IsRunning)
            {
                duckHuntManager.HandlePlayerShot(aimRay);
                return;
            }

            // Ball-Trap 3D clay pigeon shooting mode
            if (ballTrapManager != null && ballTrapManager.IsRunning)
            {
                ballTrapManager.HandlePlayerShot(aimRay);
                return;
            }

            // Tower Defense Zombie Invasion mode
            if (zombieDefenseManager != null && zombieDefenseManager.IsRunning)
            {
                int dmg = weaponManager != null && weaponManager.ActiveConfig != null ? weaponManager.ActiveConfig.damagePerShot : 20;
                zombieDefenseManager.HandlePlayerShot(aimRay, dmg);
                return;
            }

            // Indoor Tactical Shooting Range mode (pure geometric raycast!)
            if (shootingRangeManager != null && shootingRangeManager.IsRunning)
            {
                shootingRangeManager.HandlePlayerShot(aimRay);
                return;
            }

            AimTargetInfo shotEval = EvaluateAimRay(aimRay);
            if (shotEval.State == AimLockState.OpponentTorsoLocked && shotEval.TargetAvatar != null)
            {
                Debug.Log($"[ShootingManager] Sending hit candidate to authoritative server -> ClientId={shotEval.TargetAvatar.OwnerClientId} ({shotEval.DistanceMeters:F1}m)");
                OnLocalHitCandidateFired?.Invoke(shotEval, aimRay);

                NetworkPlayerAvatar localPlayer = PlayerManager.Instance != null ? PlayerManager.Instance.LocalPlayer : null;
                if (localPlayer != null && localPlayer.IsSpawned)
                {
                    Vector3 sharedOrigin = sharedSpaceManager != null
                        ? sharedSpaceManager.WorldToSharedPosition(aimRay.origin)
                        : aimRay.origin;
                    Vector3 sharedDir = sharedSpaceManager != null
                        ? (Quaternion.Inverse(sharedSpaceManager.OriginRotation) * aimRay.direction).normalized
                        : aimRay.direction.normalized;
                    int damage = weaponManager != null && weaponManager.ActiveConfig != null
                        ? weaponManager.ActiveConfig.damagePerShot
                        : 20;

                    localPlayer.SubmitShotToServerRpc(shotEval.TargetAvatar.OwnerClientId, sharedOrigin, sharedDir, damage);
                }
            }
            else if (shotEval.State == AimLockState.FaceSafetyWarning)
            {
                Debug.Log("[ShootingManager] Shot blocked by face-aim safety rule.");
            }
            else if (shotEval.State == AimLockState.OpponentHiddenBehindCover)
            {
                Debug.Log("[ShootingManager] Opponent is behind real cover (not visible on camera) — shot blocked.");
            }
        }

        private AimTargetInfo EvaluateAimRay(Ray aimRay)
        {
            // Shooting Range mode: keep crosshair neutral & crisp (no AR detection warnings!)
            if (shootingRangeManager != null && shootingRangeManager.IsRunning)
            {
                return new AimTargetInfo { State = AimLockState.None, DisplayLabel = "" };
            }

            // Solo AR Duck Hunt mode: highlight crosshair when aimed at a flying duck!
            if (duckHuntManager != null && duckHuntManager.IsRunning)
            {
                DuckTarget duck = duckHuntManager.RaycastDuck(aimRay, out float duckDist);
                if (duck != null)
                {
                    return new AimTargetInfo
                    {
                        State = AimLockState.OpponentTorsoLocked,
                        DisplayLabel = $"{duck.DisplayName} • {duck.BasePoints} PTS ({duckDist:F1} m)",
                        DistanceMeters = duckDist,
                        HitPointWorld = duck.transform.position
                    };
                }

                return new AimTargetInfo
                {
                    State = AimLockState.None,
                    DisplayLabel = ""
                };
            }

            Vector2 centerViewport = new Vector2(0.5f, 0.5f);
            float range = weaponManager != null && weaponManager.ActiveConfig != null
                ? weaponManager.ActiveConfig.maxRangeMeters
                : maxAimRangeMeters;

            // Step 1: Check live 2D camera person detections at screen center (0.5, 0.5)
            if (detectionManager != null && detectionManager.IsModelReady)
            {
                IReadOnlyList<DetectedPerson> detections = detectionManager.ActiveDetections;
                for (int i = 0; i < detections.Count; i++)
                {
                    DetectedPerson det = detections[i];
                    if (!det.ViewportRect.Contains(centerViewport))
                    {
                        continue;
                    }

                    // Safety rule: never allow targeting the head/face zone (top 22% of silhouette)
                    if (det.HeadExclusionRect.Contains(centerViewport))
                    {
                        return new AimTargetInfo
                        {
                            State = AimLockState.FaceSafetyWarning,
                            TargetAvatar = det.MatchedAvatar,
                            DisplayLabel = "NE VISEZ PAS LE VISAGE !",
                            DistanceMeters = det.EstimatedDistanceMeters
                        };
                    }

                    if (det.IsMatchedOpponent && det.MatchedAvatar != null && det.TorsoViewportRect.Contains(centerViewport))
                    {
                        Vector3 hitPos = det.MatchedAvatar.transform.position + Vector3.down * 0.40f;
                        return new AimTargetInfo
                        {
                            State = AimLockState.OpponentTorsoLocked,
                            TargetAvatar = det.MatchedAvatar,
                            DisplayLabel = $"CIBLE : {det.MatchedPlayerName} ({det.EstimatedDistanceMeters:F1} m)",
                            DistanceMeters = det.EstimatedDistanceMeters,
                            HitPointWorld = hitPos
                        };
                    }

                    if (!det.IsMatchedOpponent)
                    {
                        return new AimTargetInfo
                        {
                            State = AimLockState.PasserbyIgnored,
                            DisplayLabel = "PASSANT (NON-JOUEUR)",
                            DistanceMeters = -1f
                        };
                    }
                }
            }

            // Step 2: Check 3D Torso Hitbox raycast on synced remote players
            if (Physics.Raycast(aimRay, out RaycastHit hit, range))
            {
                PlayerHitbox hitbox = hit.collider.GetComponent<PlayerHitbox>();
                if (hitbox != null && hitbox.OwnerAvatar != null && !hitbox.OwnerAvatar.IsOwner && hitbox.OwnerAvatar.IsAlive.Value)
                {
                    NetworkPlayerAvatar target = hitbox.OwnerAvatar;
                    bool mlActive = detectionManager != null && detectionManager.IsModelReady;

                    // If vision ML is active, require visual confirmation so players cannot shoot through walls/sofas!
                    if (mlActive && !target.IsVisuallyConfirmedByCamera)
                    {
                        return new AimTargetInfo
                        {
                            State = AimLockState.OpponentHiddenBehindCover,
                            TargetAvatar = target,
                            DisplayLabel = $"{target.PlayerName.Value} CACHÉ (MUR / OBSTACLE)",
                            DistanceMeters = hit.distance,
                            HitPointWorld = hit.point
                        };
                    }

                    return new AimTargetInfo
                    {
                        State = AimLockState.OpponentTorsoLocked,
                        TargetAvatar = target,
                        DisplayLabel = $"CIBLE : {target.PlayerName.Value} ({hit.distance:F1} m)",
                        DistanceMeters = hit.distance,
                        HitPointWorld = hit.point
                    };
                }
            }

            return new AimTargetInfo
            {
                State = AimLockState.None,
                DisplayLabel = ""
            };
        }
    }
}
