using System.Collections.Generic;
using ARLaserTag.AR;
using ARLaserTag.Combat;
using ARLaserTag.DuckHunt;
using ARLaserTag.Network;
using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace ARLaserTag.Player
{
    /// <summary>
    /// Networked representation of each participant in the AR match (Phase 5 — Authoritative Combat).
    /// - Synchronizes identity, 6DoF AR pose in Shared Arena Space, Health (0..100), Alive state,
    ///   Eliminations, and HitsLanded.
    /// - Validates all shot requests exclusively on the Server (IsServer): checks shooter alive,
    ///   rate limit, target alive, and shared-space geometric ray-to-torso alignment.
    /// - Broadcasts confirmed hits, eliminations, match end, and instant round restarts to all devices.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class NetworkPlayerAvatar : NetworkBehaviour
    {
        private static readonly Color[] PlayerPalette =
        {
            new Color(0.15f, 0.85f, 1.0f, 1f),
            new Color(1.0f, 0.32f, 0.22f, 1f),
            new Color(0.25f, 0.95f, 0.45f, 1f),
            new Color(1.0f, 0.78f, 0.15f, 1f),
            new Color(0.85f, 0.40f, 1.0f, 1f),
            new Color(1.0f, 0.45f, 0.75f, 1f),
        };

        public NetworkVariable<FixedString32Bytes> PlayerName = new NetworkVariable<FixedString32Bytes>(
            new FixedString32Bytes("Joueur"),
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> ColorIndex = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<Vector3> SharedPosition = new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public NetworkVariable<Quaternion> SharedRotation = new NetworkVariable<Quaternion>(
            Quaternion.identity,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public NetworkVariable<bool> IsCalibrated = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        public NetworkVariable<int> Health = new NetworkVariable<int>(
            HealthManager.MaxHealth,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<bool> IsAlive = new NetworkVariable<bool>(
            true,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> Eliminations = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> HitsLanded = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        // Multiplayer Duck Hunt 3D synchronized state
        public NetworkVariable<int> DuckScore = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> DuckKills = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> MatchModeType = new NetworkVariable<int>(
            0, // 0 = LaserTag AR, 1 = Multi Duck Hunt 3D
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> DuckAngleModeNet = new NetworkVariable<int>(
            1, // 0 = Mode360, 1 = Mode180
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<int> DuckEnvModeNet = new NetworkVariable<int>(
            1, // 1 = Lake, 2 = Fields, 3 = Forest
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        public NetworkVariable<Vector2> HunterAimAngles = new NetworkVariable<Vector2>(
            Vector2.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Owner);

        private static readonly HashSet<int> ServerClaimedDuckIds = new HashSet<int>();
        private static readonly Dictionary<int, int> ServerDuckPointMap = new Dictionary<int, int>();

        public static void ClearServerDuckRegistry()
        {
            ServerClaimedDuckIds.Clear();
            ServerDuckPointMap.Clear();
        }

        public static void RegisterServerDuck(int duckId, int points)
        {
            ServerClaimedDuckIds.Remove(duckId);
            ServerDuckPointMap[duckId] = points;
        }

        public Color PlayerAccentColor => GetPlayerColor(ColorIndex.Value);

        public bool IsVisuallyConfirmedByCamera { get; private set; }
        public PlayerHitbox TorsoHitbox { get; private set; }

        private const float PoseSendInterval = 0.05f; // 20 Hz
        private const float RemoteLerpSpeed = 14f;
        private const float ServerMinShotInterval = 0.14f;
        private const float ServerMaxShotRange = 28f;
        private const float ServerMaxRayMissRadius = 1.05f;

        private SharedSpaceManager _sharedSpace;
        private Camera _localArCamera;
        private float _nextSendTime;
        private float _lastServerShotTime = -10f;
        private bool _serverMatchEnded;

        private GameObject _remoteVisualRoot;
        private TextMeshPro _nameplateText;
        private MeshRenderer _torsoRingRenderer;
        private bool _hasInitializedWorldPos;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            _sharedSpace = FindAnyObjectByType<SharedSpaceManager>();
            ARManager arManager = FindAnyObjectByType<ARManager>();
            _localArCamera = arManager != null ? arManager.ARCamera : Camera.main;

            PlayerName.OnValueChanged += OnMetadataChanged;
            IsCalibrated.OnValueChanged += OnCalibratedChanged;
            ColorIndex.OnValueChanged += OnColorChanged;
            Health.OnValueChanged += OnHealthChanged;
            IsAlive.OnValueChanged += OnAliveChanged;

            if (IsServer)
            {
                ColorIndex.Value = (int)(OwnerClientId % (ulong)PlayerPalette.Length);
                Health.Value = HealthManager.MaxHealth;
                IsAlive.Value = true;
                Eliminations.Value = 0;
                HitsLanded.Value = 0;
                DuckScore.Value = 0;
                DuckKills.Value = 0;
                if (ARNetworkManager.Instance != null)
                {
                    MatchModeType.Value = ARNetworkManager.Instance.IsMultiDuckHuntMode ? 1 : 0;
                    DuckAngleModeNet.Value = (int)ARNetworkManager.Instance.HostDuckAngleMode;
                    DuckEnvModeNet.Value = (int)ARNetworkManager.Instance.HostDuckEnvironment;
                }
            }

            DuckScore.OnValueChanged += OnDuckScoreChanged;
            MatchModeType.OnValueChanged += OnMatchModeSynced;

            if (IsOwner)
            {
                string desiredName = ARNetworkManager.Instance != null
                    ? ARNetworkManager.Instance.LocalPlayerName
                    : $"Joueur_{OwnerClientId + 1}";
                SubmitPlayerIdentityServerRpc(desiredName);

                if (_sharedSpace != null)
                {
                    IsCalibrated.Value = _sharedSpace.IsCalibrated;
                    _sharedSpace.OnCalibrationStateChanged += HandleLocalCalibrationChanged;
                }
            }
            else
            {
                BuildRemoteAvatarAndHitbox();
                ApplyAvatarColor(ColorIndex.Value);
                UpdateRemoteVisibility();
            }

            PlayerManager.Instance?.RegisterPlayer(this);
        }

        public override void OnNetworkDespawn()
        {
            PlayerName.OnValueChanged -= OnMetadataChanged;
            IsCalibrated.OnValueChanged -= OnCalibratedChanged;
            ColorIndex.OnValueChanged -= OnColorChanged;
            Health.OnValueChanged -= OnHealthChanged;
            IsAlive.OnValueChanged -= OnAliveChanged;
            DuckScore.OnValueChanged -= OnDuckScoreChanged;
            MatchModeType.OnValueChanged -= OnMatchModeSynced;

            if (IsOwner && _sharedSpace != null)
            {
                _sharedSpace.OnCalibrationStateChanged -= HandleLocalCalibrationChanged;
            }

            PlayerManager.Instance?.UnregisterPlayer(this);
            base.OnNetworkDespawn();
        }

        public void SetVisuallyConfirmedByCamera(bool confirmed)
        {
            IsVisuallyConfirmedByCamera = confirmed;
        }

        /// <summary>
        /// Called by the local shooter's ShootingManager to request authoritative hit validation on the Server.
        /// Never applies damage locally until confirmed by the Server!
        /// </summary>
        [Rpc(SendTo.Server)]
        public void SubmitShotToServerRpc(ulong targetClientId, Vector3 sharedRayOrigin, Vector3 sharedRayDir, int requestedDamage)
        {
            if (!IsAlive.Value)
            {
                Debug.Log($"[CombatServer] Rejected shot from eliminated Client {OwnerClientId}.");
                return;
            }

            if (Time.unscaledTime - _lastServerShotTime < ServerMinShotInterval)
            {
                return;
            }
            _lastServerShotTime = Time.unscaledTime;

            if (PlayerManager.Instance == null)
            {
                return;
            }

            NetworkPlayerAvatar target = PlayerManager.Instance.FindByClientId(targetClientId);
            if (target == null || target.OwnerClientId == OwnerClientId || !target.IsAlive.Value)
            {
                return;
            }

            // Authoritative geometric ray-to-body-segment check (head + torso) in Shared Arena Space
            Vector3 dir = sharedRayDir.sqrMagnitude > 0.0001f ? sharedRayDir.normalized : Vector3.forward;
            Vector3 targetPos = target.SharedPosition.Value;
            Vector3 segBottom = targetPos + Vector3.down * 0.78f;
            Vector3 segTop = targetPos + Vector3.up * 0.34f;
            Vector3 toTargetCenter = (segBottom + segTop) * 0.5f - sharedRayOrigin;
            float alongRay = Vector3.Dot(toTargetCenter, dir);

            if (alongRay < 0.20f || alongRay > ServerMaxShotRange)
            {
                Debug.Log($"[CombatServer] Rejected shot: invalid range ({alongRay:F2}m).");
                return;
            }

            Vector3 closestOnRay = sharedRayOrigin + dir * alongRay;
            float clampedY = Mathf.Clamp(closestOnRay.y, segBottom.y, segTop.y);
            Vector3 closestOnBody = new Vector3(targetPos.x, clampedY, targetPos.z);
            float missDist = Vector3.Distance(closestOnRay, closestOnBody);
            if (missDist > ServerMaxRayMissRadius)
            {
                Debug.Log($"[CombatServer] Rejected shot: ray missed target body by {missDist:F2}m (max {ServerMaxRayMissRadius}m).");
                return;
            }

            Vector3 targetTorsoShared = closestOnBody;

            // Validated! Apply authoritative damage
            int damage = Mathf.Clamp(requestedDamage, 1, 35);
            int newHealth = Mathf.Max(0, target.Health.Value - damage);
            bool eliminated = newHealth <= 0;

            target.Health.Value = newHealth;
            HitsLanded.Value += 1;

            if (eliminated)
            {
                target.IsAlive.Value = false;
                Eliminations.Value += 1;
            }

            Debug.Log($"[CombatServer] HIT CONFIRMED: {PlayerName.Value} -> {target.PlayerName.Value} (-{damage} HP, rem={newHealth}, elim={eliminated})");

            BroadcastHitConfirmedClientRpc(
                OwnerClientId,
                target.OwnerClientId,
                damage,
                newHealth,
                eliminated,
                PlayerName.Value,
                target.PlayerName.Value,
                targetTorsoShared);

            if (eliminated)
            {
                CheckServerMatchEndCondition();
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestRestartRoundServerRpc()
        {
            if (OwnerClientId != NetworkManager.ServerClientId || PlayerManager.Instance == null)
            {
                return;
            }

            _serverMatchEnded = false;
            IReadOnlyList<NetworkPlayerAvatar> all = PlayerManager.Instance.AllPlayers;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null) continue;
                all[i].Health.Value = HealthManager.MaxHealth;
                all[i].IsAlive.Value = true;
                all[i]._serverMatchEnded = false;
            }

            Debug.Log("[CombatServer] Authoritative round restart broadcast to all players.");
            BroadcastRoundRestartedClientRpc();
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastHitConfirmedClientRpc(
            ulong shooterClientId,
            ulong victimClientId,
            int damage,
            int remainingHealth,
            bool eliminated,
            FixedString32Bytes shooterName,
            FixedString32Bytes victimName,
            Vector3 sharedHitPos)
        {
            Vector3 worldHit = _sharedSpace != null
                ? _sharedSpace.SharedToWorldPosition(sharedHitPos)
                : sharedHitPos;

            SpawnTransientImpactBurst(worldHit, eliminated);

            PlayerManager.Instance?.NotifyAuthoritativeHit(new ConfirmedHitEvent
            {
                ShooterClientId = shooterClientId,
                VictimClientId = victimClientId,
                Damage = damage,
                RemainingHealth = remainingHealth,
                VictimEliminated = eliminated,
                ShooterName = shooterName.ToString(),
                VictimName = victimName.ToString(),
                WorldHitPosition = worldHit
            });
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastMatchEndedClientRpc(FixedString32Bytes winnerName, ulong winnerClientId)
        {
            PlayerManager.Instance?.NotifyMatchEnded(winnerName.ToString(), winnerClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastRoundRestartedClientRpc()
        {
            PlayerManager.Instance?.NotifyRoundRestarted();
        }

        private void CheckServerMatchEndCondition()
        {
            if (!IsServer || _serverMatchEnded || PlayerManager.Instance == null)
            {
                return;
            }

            IReadOnlyList<NetworkPlayerAvatar> all = PlayerManager.Instance.AllPlayers;
            if (all.Count < 2)
            {
                return;
            }

            NetworkPlayerAvatar lastAlive = null;
            int aliveCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].IsAlive.Value)
                {
                    aliveCount++;
                    lastAlive = all[i];
                }
            }

            if (aliveCount <= 1)
            {
                _serverMatchEnded = true;
                FixedString32Bytes winName = lastAlive != null ? lastAlive.PlayerName.Value : new FixedString32Bytes("Égalité");
                ulong winId = lastAlive != null ? lastAlive.OwnerClientId : ulong.MaxValue;
                BroadcastMatchEndedClientRpc(winName, winId);
            }
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (_localArCamera == null)
            {
                _localArCamera = Camera.main;
            }

            if (IsOwner)
            {
                UpdateLocalPoseTransmission();
                if (_localArCamera != null && Time.time >= _nextSendTime - 0.01f)
                {
                    Vector3 fwd = _localArCamera.transform.forward;
                    float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
                    float pitch = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                    HunterAimAngles.Value = new Vector2(yaw, pitch);
                }
            }
            else
            {
                bool inMultiDuck = DuckHuntManager.Instance != null && DuckHuntManager.Instance.IsMultiplayerMode;
                if (inMultiDuck)
                {
                    if (_remoteVisualRoot != null && _remoteVisualRoot.activeSelf) _remoteVisualRoot.SetActive(false);
                }
                else
                {
                    UpdateRemoteVisibility();
                    UpdateRemoteVisualInterpolation();
                }
            }
        }

        [Rpc(SendTo.Server)]
        private void SubmitPlayerIdentityServerRpc(FixedString32Bytes requestedName)
        {
            string clean = requestedName.ToString().Trim();
            if (string.IsNullOrEmpty(clean))
            {
                clean = $"Joueur_{OwnerClientId + 1}";
            }

            if (clean.Length > 18)
            {
                clean = clean.Substring(0, 18);
            }

            PlayerName.Value = new FixedString32Bytes(clean);
        }

        private void HandleLocalCalibrationChanged(bool calibrated)
        {
            if (IsOwner && IsSpawned)
            {
                IsCalibrated.Value = calibrated;
                _nextSendTime = 0f;
            }
        }

        private void UpdateLocalPoseTransmission()
        {
            if (_localArCamera == null || Time.unscaledTime < _nextSendTime)
            {
                return;
            }

            _nextSendTime = Time.unscaledTime + PoseSendInterval;

            Vector3 worldPos = _localArCamera.transform.position;
            Quaternion worldRot = _localArCamera.transform.rotation;

            if (_sharedSpace != null && _sharedSpace.IsCalibrated)
            {
                SharedPosition.Value = _sharedSpace.WorldToSharedPosition(worldPos);
                SharedRotation.Value = _sharedSpace.WorldToSharedRotation(worldRot);
            }
            else
            {
                SharedPosition.Value = worldPos;
                SharedRotation.Value = worldRot;
            }
        }

        private void UpdateRemoteVisibility()
        {
            if (_remoteVisualRoot == null)
            {
                return;
            }

            bool localCalibrated = _sharedSpace != null && _sharedSpace.IsCalibrated;
            bool bothCalibrated = localCalibrated && IsCalibrated.Value;
            bool shouldShow = bothCalibrated && IsAlive.Value;

            if (_remoteVisualRoot.activeSelf != shouldShow)
            {
                _remoteVisualRoot.SetActive(shouldShow);
                if (shouldShow)
                {
                    _hasInitializedWorldPos = false;
                }
            }
        }

        private void UpdateRemoteVisualInterpolation()
        {
            if (_remoteVisualRoot == null || !_remoteVisualRoot.activeSelf)
            {
                return;
            }

            Vector3 targetWorldPos = _sharedSpace != null
                ? _sharedSpace.SharedToWorldPosition(SharedPosition.Value)
                : SharedPosition.Value;

            Quaternion targetWorldRot = _sharedSpace != null
                ? _sharedSpace.SharedToWorldRotation(SharedRotation.Value)
                : SharedRotation.Value;

            if (!_hasInitializedWorldPos)
            {
                transform.SetPositionAndRotation(targetWorldPos, targetWorldRot);
                _hasInitializedWorldPos = true;
            }
            else
            {
                transform.position = Vector3.Lerp(transform.position, targetWorldPos, Time.deltaTime * RemoteLerpSpeed);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetWorldRot, Time.deltaTime * RemoteLerpSpeed);
            }

            if (_nameplateText != null && _localArCamera != null)
            {
                Vector3 toCam = _nameplateText.transform.position - _localArCamera.transform.position;
                if (toCam.sqrMagnitude > 0.001f)
                {
                    _nameplateText.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                }

                float dist = Vector3.Distance(_localArCamera.transform.position, transform.position);
                string label = PlayerName.Value.ToString();
                string visTag = IsVisuallyConfirmedByCamera ? " [EN VUE]" : " [CACHÉ]";
                _nameplateText.text = $"{label} ({Health.Value} PV)\n{dist:F1} m{visTag}";
                _nameplateText.color = IsVisuallyConfirmedByCamera
                    ? new Color(1f, 0.35f, 0.25f, 1f)
                    : new Color(0.75f, 0.85f, 0.95f, 0.85f);
            }
        }

        private void BuildRemoteAvatarAndHitbox()
        {
            _remoteVisualRoot = new GameObject("RemotePlayerVisual");
            _remoteVisualRoot.transform.SetParent(transform, false);

            Color teamCol = GetPlayerColor(ColorIndex.Value);
            Material ringMat = CreateAvatarMaterial(teamCol, emissive: true);

            GameObject torsoHitboxGo = new GameObject("TorsoHitbox");
            torsoHitboxGo.transform.SetParent(_remoteVisualRoot.transform, false);
            torsoHitboxGo.transform.localPosition = new Vector3(0f, -0.28f, 0f);

            CapsuleCollider capsule = torsoHitboxGo.AddComponent<CapsuleCollider>();
            capsule.radius = 0.28f;
            capsule.height = 1.24f;
            capsule.center = Vector3.zero;
            capsule.isTrigger = false;

            TorsoHitbox = torsoHitboxGo.AddComponent<PlayerHitbox>();
            TorsoHitbox.Initialize(this);

            GameObject chestRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            chestRing.name = "TorsoBeacon";
            chestRing.transform.SetParent(torsoHitboxGo.transform, false);
            chestRing.transform.localPosition = new Vector3(0f, -0.16f, 0f);
            chestRing.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            chestRing.transform.localScale = new Vector3(0.24f, 0.012f, 0.24f);
            Collider ringCol = chestRing.GetComponent<Collider>();
            if (ringCol != null) Destroy(ringCol);
            _torsoRingRenderer = chestRing.GetComponent<MeshRenderer>();
            if (_torsoRingRenderer != null)
            {
                _torsoRingRenderer.sharedMaterial = ringMat;
                _torsoRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _torsoRingRenderer.receiveShadows = false;
            }

            GameObject labelGo = new GameObject("Nameplate");
            labelGo.transform.SetParent(_remoteVisualRoot.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            labelGo.transform.localScale = Vector3.one * 0.055f;

            _nameplateText = labelGo.AddComponent<TextMeshPro>();
            _nameplateText.text = PlayerName.Value.ToString();
            _nameplateText.fontSize = 24f;
            _nameplateText.alignment = TextAlignmentOptions.Center;
            _nameplateText.color = Color.white;

            _remoteVisualRoot.SetActive(false);
        }

        private static void SpawnTransientImpactBurst(Vector3 worldPos, bool eliminated)
        {
            GameObject burst = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            burst.name = "HitImpactFlash";
            burst.transform.position = worldPos;
            burst.transform.localScale = Vector3.one * (eliminated ? 0.42f : 0.22f);

            Collider col = burst.GetComponent<Collider>();
            if (col != null) Destroy(col);

            MeshRenderer mr = burst.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                Material m = new Material(sh);
                Color c = eliminated ? new Color(1f, 0.15f, 0.10f, 1f) : new Color(1f, 0.65f, 0.15f, 1f);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                else if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                mr.sharedMaterial = m;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            Destroy(burst, eliminated ? 0.35f : 0.16f);
        }

        private void ApplyAvatarColor(int idx)
        {
            Color col = GetPlayerColor(idx);
            if (_torsoRingRenderer != null && _torsoRingRenderer.material != null)
            {
                SetMaterialColor(_torsoRingRenderer.material, col, true);
            }
        }

        // =========================================================================
        // MULTIPLAYER DUCK HUNT 3D — HOST-AUTHORITATIVE SYNCHRONIZATION RPCs
        // =========================================================================

        [Rpc(SendTo.ClientsAndHost)]
        public void BroadcastMultiDuckSpawnClientRpc(int duckId, int variantInt, Vector3 startPos, float speedMult, float seed, bool is180)
        {
            DuckHuntManager.Instance?.SpawnNetworkSyncedDuck(duckId, (DuckVariant)variantInt, startPos, speedMult, seed, is180);
        }

        [Rpc(SendTo.Server)]
        public void ClaimMultiDuckHitServerRpc(int duckId)
        {
            if (ServerClaimedDuckIds.Contains(duckId))
            {
                return; // Already claimed by faster rival!
            }

            ServerClaimedDuckIds.Add(duckId);
            int pts = ServerDuckPointMap.TryGetValue(duckId, out int mapped) ? mapped : 100;
            DuckScore.Value += pts;
            DuckKills.Value += 1;

            BroadcastMultiDuckClaimedClientRpc(duckId, OwnerClientId, PlayerName.Value, pts);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastMultiDuckClaimedClientRpc(int duckId, ulong winnerClientId, FixedString32Bytes winnerName, int pointsAwarded)
        {
            DuckHuntManager.Instance?.HandleNetworkDuckClaimed(duckId, winnerClientId, winnerName.ToString(), pointsAwarded);
        }

        [Rpc(SendTo.Server)]
        public void NotifyHunterShotServerRpc()
        {
            BroadcastHunterShotClientRpc(OwnerClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastHunterShotClientRpc(ulong shooterClientId)
        {
            DuckHuntManager.Instance?.HandleRemoteHunterFired(shooterClientId);
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void BroadcastMultiDuckTimerClientRpc(float remainingSec, int wave)
        {
            DuckHuntManager.Instance?.ApplySyncedTimerFromHost(remainingSec, wave);
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void BroadcastMultiDuckMatchEndClientRpc()
        {
            DuckHuntManager.Instance?.FinishMultiplayerMatchFromHost();
        }

        [Rpc(SendTo.Server)]
        public void RequestRestartMultiDuckRoundServerRpc()
        {
            if (!IsServer) return;
            ClearServerDuckRegistry();
            if (PlayerManager.Instance != null)
            {
                foreach (NetworkPlayerAvatar p in PlayerManager.Instance.AllPlayers)
                {
                    if (p != null) { p.DuckScore.Value = 0; p.DuckKills.Value = 0; }
                }
            }
            BroadcastMultiDuckRoundRestartClientRpc(DuckAngleModeNet.Value, DuckEnvModeNet.Value);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BroadcastMultiDuckRoundRestartClientRpc(int angleInt, int envInt)
        {
            DuckHuntManager.Instance?.RestartMultiplayerRoundFromHost((DuckHuntAngleMode)angleInt, (DuckHuntEnvironment)envInt);
        }

        private void OnDuckScoreChanged(int oldVal, int newVal)
        {
            DuckHuntManager.Instance?.NotifyMultiplayerScoresChanged();
        }

        private void OnMatchModeSynced(int oldVal, int newVal)
        {
            if (newVal == 1 && !IsServer && ARNetworkManager.Instance != null)
            {
                ARNetworkManager.Instance.IsMultiDuckHuntMode = true;
                ARNetworkManager.Instance.HostDuckAngleMode = (DuckHuntAngleMode)DuckAngleModeNet.Value;
                ARNetworkManager.Instance.HostDuckEnvironment = (DuckHuntEnvironment)DuckEnvModeNet.Value;
            }
        }

        private void OnMetadataChanged(FixedString32Bytes oldVal, FixedString32Bytes newVal) => PlayerManager.Instance?.NotifyPlayerDataUpdated();
        private void OnCalibratedChanged(bool oldVal, bool newVal) { UpdateRemoteVisibility(); PlayerManager.Instance?.NotifyPlayerDataUpdated(); }
        private void OnColorChanged(int oldVal, int newVal) => ApplyAvatarColor(newVal);
        private void OnHealthChanged(int oldVal, int newVal) => PlayerManager.Instance?.NotifyPlayerDataUpdated();
        private void OnAliveChanged(bool oldVal, bool newVal) { UpdateRemoteVisibility(); PlayerManager.Instance?.NotifyPlayerDataUpdated(); }

        private static Color GetPlayerColor(int idx) => PlayerPalette[Mathf.Abs(idx) % PlayerPalette.Length];

        private static Material CreateAvatarMaterial(Color color, bool emissive)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            SetMaterialColor(mat, color, emissive);
            return mat;
        }

        private static void SetMaterialColor(Material mat, Color color, bool emissive)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (emissive && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * 1.8f);
            }
        }
    }
}
