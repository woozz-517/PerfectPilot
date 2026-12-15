namespace PerfectPilot.Core;

/// <summary>Shared game units: metres, seconds and radians (unless named Degrees).</summary>
public static class FlightConfig
{
    public const float CruiseSpeed = 48, MinSpeed = 18, MaxSpeed = 90;
    public const float GroundAcceleration = 4, TakeoffSpeed = 36, Acceleration = 12;
    public const float StartAltitude = 650, HighWarning = 900, Ceiling = 1200, LowWarning = 400, SeaLevel = 0;
    public const float PitchRateDegrees = 46.2f, TurnRateDegrees = 37.4f, RollRateDegrees = 100;
    public const float LockSeconds = 2, LockRange = 650, MissileCooldown = 1.2f, MissileSpeed = 165;
    public const float MissileTurnDegrees = 100, MissileLife = 8, OvershootDistance = 50, SeekerLimitDegrees = 100;
    public const float EnemyMissileSpeed = 77, EnemyMissileReload = 14 / .3f, EnemyMissileDelay = 16 / .3f;
    public const float RadarRange = 1500, CollisionRadius = 8, InputTimeout = .5f, ReconnectSeconds = 2;
    public const int WarningHp = 30, PiPort = 8765;
    public static readonly float LockAngleDegrees = MathF.Atan(MathF.Tan(8.25f * MathF.PI / 180) * 2) * 180 / MathF.PI;
    public static float DisplayedSpeed(float speed) => Math.Clamp(speed, 0, MaxSpeed) * 200 / MinSpeed;
}
