namespace ARLaserTag.Core
{
    /// <summary>
    /// High-level lifecycle states for the AR FPS application.
    /// </summary>
    public enum AppSessionState
    {
        SafetyDisclaimer = 0,
        InitializingAR = 1,
        MainMenu = 2,
        SoloGameSelect = 10,
        SoloAngleSelect = 3,
        SoloEnvSelect = 4,
        MultiGameSelect = 11,
        Lobby = 5,
        Playing = 6,
        Paused = 7,
        ARUnsupported = 8,
        LanguageSelect = 9
    }

    public enum SoloGameType
    {
        DuckHunt = 0,
        BallTrap = 1,
        ZombieDefense = 2,
        ShootingRange = 3
    }

    public enum MultiGameType
    {
        LaserTagAR = 0,
        DuckHunt3D = 1
    }
}
