using UnityEngine;

namespace ARLaserTag.Player
{
    /// <summary>
    /// Dedicated torso-only collision hitbox attached to remote networked players.
    /// Intentionally excludes the head/face region for real-world safety.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PlayerHitbox : MonoBehaviour
    {
        public NetworkPlayerAvatar OwnerAvatar { get; private set; }
        public ulong OwnerClientId => OwnerAvatar != null ? OwnerAvatar.OwnerClientId : ulong.MaxValue;

        public void Initialize(NetworkPlayerAvatar owner)
        {
            OwnerAvatar = owner;
        }
    }
}
