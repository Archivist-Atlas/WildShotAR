using UnityEngine;

namespace ARLaserTag.Weapons
{
    /// <summary>
    /// Data-driven weapon definition. Allows creating multiple weapons
    /// (pistol, rifle, etc.) without modifying weapon scripts.
    /// </summary>
    [CreateAssetMenu(fileName = "Weapon_TacticalPistol", menuName = "AR Laser Tag/Weapon Config", order = 1)]
    public class WeaponConfigSO : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId = "tactical_pistol_9mm";
        public string displayName = "Pistolet 9mm AR";
        public bool isBreakActionShotgun = false;

        [Header("Fire Mode")]
        public bool supportsFireModeSwitch = false;
        public bool defaultAutomatic = true;

        [Header("Ballistics & Ammo")]
        [Min(1)] public int magazineSize = 12;
        [Min(1)] public int pelletCount = 1;
        [Min(0.5f)] public float shotsPerSecond = 4.2f;
        [Min(0.2f)] public float reloadDurationSeconds = 1.65f;
        [Min(1)] public int damagePerShot = 20;
        [Min(1f)] public float maxRangeMeters = 25f;

        [Header("First-Person Feel & Recoil")]
        [Tooltip("Backward recoil distance along local Z (meters).")]
        [Range(0f, 0.1f)] public float recoilKickback = 0.042f;

        [Tooltip("Upward pitch rotation on fire (degrees).")]
        [Range(0f, 25f)] public float recoilPitchDegrees = 9.5f;

        [Tooltip("How quickly the weapon returns to its rest pose.")]
        [Range(2f, 30f)] public float recoilRecoverySpeed = 14f;

        [Tooltip("Slide/bolt blowback travel distance (meters).")]
        [Range(0f, 0.08f)] public float slideBlowbackDistance = 0.036f;

        [Tooltip("Duration of the muzzle flash effect (seconds).")]
        [Range(0.02f, 0.2f)] public float muzzleFlashDuration = 0.055f;

        [Header("Camera Sway")]
        [Range(0f, 0.05f)] public float swayPositionAmount = 0.012f;
        [Range(1f, 20f)] public float swaySmoothSpeed = 8f;

        [Header("Ballistic Tracer VFX")]
        public Color beamColor = new Color(1.0f, 0.78f, 0.35f, 1f);
        [Range(0.002f, 0.03f)] public float beamWidth = 0.007f;
        [Range(0.02f, 0.20f)] public float beamDuration = 0.045f;

        [Header("Firearm Audio Clips (CC0 WAV Assets)")]
        public AudioClip fireClip;
        public AudioClip dryFireClip;
        public AudioClip reloadStartClip;    // Magazine eject
        public AudioClip reloadMagInClip;    // Magazine insert
        public AudioClip reloadCompleteClip; // Slide rack
        [Range(0f, 1f)] public float audioVolume = 0.92f;
        [Range(0f, 0.2f)] public float pitchVariance = 0.05f;
        [Range(0.5f, 1.5f)] public float basePitch = 1.0f;

        public float SecondsBetweenShots => 1f / Mathf.Max(0.1f, shotsPerSecond);
    }
}
