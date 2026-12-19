using System;
using UnityEngine;

namespace ARLaserTag.Combat
{
    /// <summary>
    /// Tracks and exposes the local player's authoritative health and alive state.
    /// Updated exclusively by server-validated RPC/NetworkVariable updates from NetworkPlayerAvatar.
    /// </summary>
    public class HealthManager : MonoBehaviour
    {
        public const int MaxHealth = 100;

        public int CurrentHealth { get; private set; } = MaxHealth;
        public bool IsAlive { get; private set; } = true;
        public string LastKillerName { get; private set; } = "";

        public event Action<int, int> OnHealthChanged;              // (current, max)
        public event Action<int, string> OnDamageReceived;          // (damage, attackerName)
        public event Action<string> OnPlayerEliminated;             // (killerName)
        public event Action OnPlayerRespawned;

        public void ResetToFullHealth()
        {
            CurrentHealth = MaxHealth;
            IsAlive = true;
            LastKillerName = "";
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
            OnPlayerRespawned?.Invoke();
        }

        /// <summary>
        /// Called when the authoritative server confirms a hit on the local player.
        /// </summary>
        public void ApplyAuthoritativeDamageFeedback(int damage, int newRemainingHealth, bool eliminated, string attackerName)
        {
            CurrentHealth = Mathf.Clamp(newRemainingHealth, 0, MaxHealth);
            IsAlive = !eliminated && CurrentHealth > 0;

            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
            OnDamageReceived?.Invoke(damage, attackerName);

            if (!IsAlive)
            {
                LastKillerName = attackerName;
                OnPlayerEliminated?.Invoke(attackerName);
            }
        }

        /// <summary>
        /// Syncs health directly from NetworkVariable (e.g. on reconnect or round restart).
        /// </summary>
        public void SyncFromNetwork(int health, bool alive)
        {
            bool wasDead = !IsAlive;
            CurrentHealth = Mathf.Clamp(health, 0, MaxHealth);
            IsAlive = alive && CurrentHealth > 0;
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);

            if (wasDead && IsAlive)
            {
                LastKillerName = "";
                OnPlayerRespawned?.Invoke();
            }
        }
    }
}
