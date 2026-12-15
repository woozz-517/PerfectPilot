using Godot;
using PerfectPilot.Core;
using PerfectPilot.Flight;
namespace PerfectPilot.Combat;

public sealed class MissileLock
{
    public EnemyJet? Target { get; private set; }
    public float Elapsed { get; private set; }
    public bool Locked => CombatMath.Valid(Target) && Target!.Alive && Elapsed >= FlightConfig.LockSeconds;
    public float Progress => Elapsed / FlightConfig.LockSeconds;
    public void Reset() { Target = null; Elapsed = 0; }
    public void Track(EnemyJet? candidate, float dt)
    {
        if (!CombatMath.Valid(candidate) || !candidate!.Alive) { Reset(); return; }
        if (candidate != Target) { Target = candidate; Elapsed = 0; }
        Elapsed = Math.Min(FlightConfig.LockSeconds, Elapsed + dt);
    }
    public void Update(Camera3D camera, PlayerJet player, IEnumerable<EnemyJet> enemies, float dt)
    {
        EnemyJet? best = null; var alignment = Mathf.Cos(Mathf.DegToRad(FlightConfig.LockAngleDegrees));
        foreach (var enemy in enemies)
        {
            if (!CombatMath.Valid(enemy) || !enemy.Alive || player.GlobalPosition.DistanceTo(enemy.GlobalPosition) > FlightConfig.LockRange) continue;
            var direction = (enemy.GlobalPosition - camera.GlobalPosition).Normalized(); var dot = (-camera.GlobalBasis.Z).Dot(direction);
            if (dot < alignment) continue;
            var hit = CombatMath.Ray(player, camera.GlobalPosition, enemy.GlobalPosition, 3);
            if (hit.Count > 0 && hit["collider"].AsGodotObject() != enemy) continue;
            alignment = dot; best = enemy;
        }
        Track(best, dt);
    }
}
