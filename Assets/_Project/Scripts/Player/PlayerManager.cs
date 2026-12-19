using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ARLaserTag.Player
{
    public struct PlayerListRowData
    {
        public string PlayerName;
        public bool IsHost;
        public bool IsLocal;
        public bool IsAlive;
        public int Health;
        public int Eliminations;
        public bool IsCalibrated;
    }

    public struct ConfirmedHitEvent
    {
        public ulong ShooterClientId;
        public ulong VictimClientId;
        public int Damage;
        public int RemainingHealth;
        public bool VictimEliminated;
        public string ShooterName;
        public string VictimName;
        public Vector3 WorldHitPosition;
    }

    /// <summary>
    /// Central registry of the local player and all connected remote players,
    /// plus match combat event bus (Phase 5).
    /// </summary>
    public class PlayerManager : MonoBehaviour
    {
        public static PlayerManager Instance { get; private set; }

        public NetworkPlayerAvatar LocalPlayer { get; private set; }
        public IReadOnlyList<NetworkPlayerAvatar> AllPlayers => _allPlayers;

        public event Action OnPlayersChanged;
        public event Action<ConfirmedHitEvent> OnAuthoritativeHitConfirmed;
        public event Action<string, ulong, string> OnMatchEnded; // (winnerName, winnerId, scoreboard)
        public event Action OnRoundRestarted;

        private readonly List<NetworkPlayerAvatar> _allPlayers = new List<NetworkPlayerAvatar>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void RegisterPlayer(NetworkPlayerAvatar player)
        {
            if (player == null || _allPlayers.Contains(player))
            {
                return;
            }

            _allPlayers.Add(player);
            if (player.IsOwner)
            {
                LocalPlayer = player;
            }

            Debug.Log($"[PlayerManager] Registered player ClientId={player.OwnerClientId} (Total={_allPlayers.Count})");
            OnPlayersChanged?.Invoke();
        }

        public void UnregisterPlayer(NetworkPlayerAvatar player)
        {
            if (player == null)
            {
                return;
            }

            if (_allPlayers.Remove(player))
            {
                if (LocalPlayer == player)
                {
                    LocalPlayer = null;
                }

                Debug.Log($"[PlayerManager] Unregistered player ClientId={player.OwnerClientId} (Total={_allPlayers.Count})");
                OnPlayersChanged?.Invoke();
            }
        }

        public NetworkPlayerAvatar FindByClientId(ulong clientId)
        {
            for (int i = 0; i < _allPlayers.Count; i++)
            {
                if (_allPlayers[i] != null && _allPlayers[i].OwnerClientId == clientId)
                {
                    return _allPlayers[i];
                }
            }
            return null;
        }

        public void NotifyPlayerDataUpdated()
        {
            OnPlayersChanged?.Invoke();
        }

        public void NotifyAuthoritativeHit(ConfirmedHitEvent hitEvent)
        {
            OnAuthoritativeHitConfirmed?.Invoke(hitEvent);
            OnPlayersChanged?.Invoke();
        }

        public void NotifyMatchEnded(string winnerName, ulong winnerClientId)
        {
            OnMatchEnded?.Invoke(winnerName, winnerClientId, BuildScoreboardText());
        }

        public void NotifyRoundRestarted()
        {
            OnRoundRestarted?.Invoke();
            OnPlayersChanged?.Invoke();
        }

        public int GetAlivePlayerCount()
        {
            int count = 0;
            for (int i = 0; i < _allPlayers.Count; i++)
            {
                if (_allPlayers[i] != null && _allPlayers[i].IsAlive.Value)
                {
                    count++;
                }
            }
            return count;
        }

        public List<PlayerListRowData> BuildPlayerRowList()
        {
            List<PlayerListRowData> rows = new List<PlayerListRowData>();
            for (int i = 0; i < _allPlayers.Count; i++)
            {
                NetworkPlayerAvatar p = _allPlayers[i];
                if (p == null) continue;

                string name = p.PlayerName.Value.ToString();
                if (string.IsNullOrWhiteSpace(name)) name = $"Joueur #{p.OwnerClientId + 1}";

                rows.Add(new PlayerListRowData
                {
                    PlayerName = name,
                    IsHost = p.OwnerClientId == 0,
                    IsLocal = p.IsOwner,
                    IsAlive = p.IsAlive.Value,
                    Health = p.Health.Value,
                    Eliminations = p.Eliminations.Value,
                    IsCalibrated = p.IsCalibrated.Value
                });
            }
            return rows;
        }

        public string BuildFormattedPlayerList()
        {
            if (_allPlayers.Count == 0)
            {
                return "Aucun joueur connecté";
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _allPlayers.Count; i++)
            {
                NetworkPlayerAvatar p = _allPlayers[i];
                if (p == null) continue;

                string name = p.PlayerName.Value.ToString();
                if (string.IsNullOrWhiteSpace(name)) name = $"Joueur #{p.OwnerClientId + 1}";

                string selfTag = p.IsOwner ? " (Vous)" : "";
                string stateTag = p.IsAlive.Value ? $"{p.Health.Value} PV" : "ÉLIMINÉ";
                string calibTag = p.IsCalibrated.Value ? "AR OK" : "À calibrer";
                sb.AppendLine($"• {name}{selfTag}\n  {stateTag} • {p.Eliminations.Value} élim. • {calibTag}");
            }

            return sb.ToString().TrimEnd();
        }

        public string BuildScoreboardText()
        {
            List<NetworkPlayerAvatar> sorted = new List<NetworkPlayerAvatar>(_allPlayers);
            sorted.Sort((a, b) =>
            {
                int aliveCmp = b.IsAlive.Value.CompareTo(a.IsAlive.Value);
                if (aliveCmp != 0) return aliveCmp;
                int elimCmp = b.Eliminations.Value.CompareTo(a.Eliminations.Value);
                if (elimCmp != 0) return elimCmp;
                return b.Health.Value.CompareTo(a.Health.Value);
            });

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < sorted.Count; i++)
            {
                NetworkPlayerAvatar p = sorted[i];
                if (p == null) continue;
                string name = p.PlayerName.Value.ToString();
                string status = p.IsAlive.Value ? $"{p.Health.Value} PV" : "ÉLIMINÉ";
                sb.AppendLine($"{i + 1}. {name}  —  {status}  |  {p.Eliminations.Value} élim.  ({p.HitsLanded.Value} touches)");
            }

            return sb.ToString().TrimEnd();
        }
    }
}
