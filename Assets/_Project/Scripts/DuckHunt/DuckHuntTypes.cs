using ARLaserTag.Core;

namespace ARLaserTag.DuckHunt
{
    public enum DuckHuntAngleMode
    {
        Mode360 = 0, // Full 360° hunting in the 3D world
        Mode180 = 1  // Front 180° arc only (no turning around!)
    }

    public enum DuckHuntEnvironment
    {
        ARCamera = 0,        // Legacy enum value (no longer used in Solo; Multiplayer uses AR directly)
        Lake = 1,            // Full 360° 3D World: Étang
        Fields = 2,          // Full 360° 3D World: Champs
        Forest = 3,          // Full 360° 3D World: Forêt
        ApocalypticCity = 4, // Full 360° 100% FLAT 3D World: Ville Infectée (Zombies 360°)
        ShootingRange = 5    // Full 3D Indoor Tactical Shooting Range (Stand de Tir)
    }

    public static class DuckHuntModeLabels
    {
        public static string GetEnvName(DuckHuntEnvironment env)
        {
            return env switch
            {
                DuckHuntEnvironment.Lake => LocalizationManager.Get("env_lake"),
                DuckHuntEnvironment.Fields => LocalizationManager.Get("env_fields"),
                DuckHuntEnvironment.Forest => LocalizationManager.Get("env_forest"),
                DuckHuntEnvironment.ApocalypticCity => LocalizationManager.Get("env_city"),
                DuckHuntEnvironment.ShootingRange => LocalizationManager.Get("env_range"),
                _ => LocalizationManager.Get("env_forest")
            };
        }

        public static string GetHudTag(DuckHuntAngleMode angleMode, DuckHuntEnvironment env)
        {
            string deg = angleMode == DuckHuntAngleMode.Mode360 ? "360°" : "180°";
            return $"{deg} • {GetEnvName(env)}";
        }

        public static string GetStartToast(DuckHuntAngleMode angleMode, DuckHuntEnvironment env)
        {
            return angleMode == DuckHuntAngleMode.Mode360
                ? LocalizationManager.Get("toast_start_360")
                : LocalizationManager.Get("toast_start_180");
        }
    }
}
