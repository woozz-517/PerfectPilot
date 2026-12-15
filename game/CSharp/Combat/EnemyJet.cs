using Godot;
using PerfectPilot.Core;
using PerfectPilot.Flight;
using PerfectPilot.Visuals;
namespace PerfectPilot.Combat;

/// <summary>Forward-only aircraft AI with bounded climb, evasion and predictable reapproach.</summary>
public partial class EnemyJet : StaticBody3D, IDamageable
{
    public event Action<EnemyJet>? Destroyed;
    public event Action? Struck;
    public bool Alive { get; private set; } = true;
    public int Hp { get; set; } = 100;
    public string Callsign { get; set; } = "BANDIT 01";
    public string State { get; private set; } = "CHASE";
    public int AttackDamage { get; set; } = 12;
    public float FireInterval { get; set; } = 2.5f;
    public float FlightSpeed { get; set; } = 48;
    public float ChaseSpeed { get; set; } = 62;
    public float GraceSeconds { get; set; } = 8;
    public float AttackCooldown { get; set; } = 1;
    public float MissileCooldown { get; set; } = 8;
    public bool MissilesEnabled { get; set; }
    public MissionTarget? Objective { get; set; }
    private float _elapsed, _evade, _disengage, _disengageCooldown;
    private int _burst, _turn = 1;
    private Vector3 _disengageDirection;
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable; CollisionLayer = 2; CollisionMask = 0;
        AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 4 } }); JetVisual.Build(this, true);
        // Stable across processes, unlike the randomized .NET string hash.
        _turn = Callsign.Aggregate(0, (hash, ch) => unchecked(hash * 31 + ch)) % 2 == 0 ? 1 : -1;
    }
    public void Step(float dt, PlayerJet player)
    {
        if (!Alive) return; _elapsed += dt; AttackCooldown -= dt; MissileCooldown -= dt;
        _disengage = Math.Max(0, _disengage - dt); _disengageCooldown = Math.Max(0, _disengageCooldown - dt);
        var forward = -GlobalBasis.Z;
        if (_elapsed < GraceSeconds) { GlobalPosition += forward * FlightSpeed * dt; return; }
        var objectiveLive = CombatMath.Valid(Objective) && Objective!.Hp > 0;
        var offset = (objectiveLive ? Objective!.GlobalPosition : player.GlobalPosition) - GlobalPosition;
        var distance = offset.Length(); var aim = offset.Normalized(); var desired = aim;
        if (_evade <= 0)
            foreach (var node in GetParent().GetChildren())
                if (node is GuidedMissile missile && missile.Target == this && missile.GlobalPosition.DistanceTo(GlobalPosition) < 280) { _evade = 1.4f; break; }
        if (!objectiveLive && _evade <= 0 && _disengage <= 0 && _disengageCooldown <= 0 && (distance < 180 || distance < 400 && forward.Dot(aim) < -.1f))
        { _disengage = 7; _disengageCooldown = 12; _disengageDirection = new Vector3(forward.X, 0, forward.Z).Normalized(); }
        State = distance < 400 ? "ATTACK" : "CHASE";
        if (_evade > 0) { State = "EVADING"; desired = forward + GlobalBasis.X * _turn * .8f + Vector3.Up * .2f; _evade -= dt; }
        else if (_disengage > 0) { State = "DISENGAGE"; desired = _disengageDirection; }
        else if (distance < 140) desired = forward + GlobalBasis.X * .6f;
        if (GlobalPosition.Y < 160) desired.Y = Math.Max(desired.Y, .45f);
        if (GlobalPosition.Y > 850) desired.Y = Math.Min(desired.Y, -.45f);
        if (CombatMath.Ray(this, GlobalPosition, GlobalPosition + forward * 100).Count > 0) desired.Y = .5f;
        desired = desired.Normalized(); var pitch = Math.Clamp(Mathf.Asin(desired.Y), -Mathf.Pi / 6, Mathf.Pi / 6);
        var horizontal = new Vector3(desired.X, 0, desired.Z);
        if (horizontal.LengthSquared() < .0001f) horizontal = new(forward.X, 0, forward.Z);
        if (horizontal.LengthSquared() < .0001f) horizontal = Vector3.Forward;
        desired = horizontal.Normalized() * Mathf.Cos(pitch) + Vector3.Up * Mathf.Sin(pitch);
        var direction = CombatMath.Turn(forward, desired, Mathf.DegToRad(objectiveLive || State == "EVADING" ? 35 : 18) * dt);
        var heading = forward.SignedAngleTo(desired, Vector3.Up);
        var bank = Mathf.Lerp(Rotation.Z, Math.Clamp(-heading, -Mathf.Pi / 4, Mathf.Pi / 4), 1 - Mathf.Exp(-2 * dt));
        GlobalBasis = Basis.LookingAt(direction, Vector3.Up); RotateObjectLocal(Vector3.Back, bank); GlobalPosition += direction * ChaseSpeed * dt;
        if (State == "ATTACK" && AttackCooldown <= 0 && direction.Dot(aim) > Mathf.Cos(Mathf.DegToRad(10)))
        {
            var bolt = new EnemyBolt { Player = player, Direction = direction, Damage = AttackDamage, Objective = objectiveLive ? Objective : null };
            GetParent().AddChild(bolt); bolt.GlobalPosition = GlobalPosition + direction * 7.3f;
            _burst++; AttackCooldown = _burst < 3 ? .26f : FireInterval; if (_burst >= 3) _burst = 0;
        }
        if (MissilesEnabled && MissileCooldown <= 0 && distance < 700 && !objectiveLive && direction.Dot(aim) > Mathf.Cos(Mathf.DegToRad(25)))
        {
            var missile = new HostileMissile { Player = player, Direction = direction, Damage = Math.Min(35, AttackDamage + 12) };
            GetParent().AddChild(missile); missile.GlobalPosition = GlobalPosition + direction * 8; MissileCooldown = FlightConfig.EnemyMissileReload;
        }
    }
    public void TakeHit()
    {
        if (!Alive) return; Struck?.Invoke(); Hp -= 100; if (Hp > 0) return;
        Alive = false; State = "DESTROYED"; CollisionLayer = 0; Visible = false; Destroyed?.Invoke(this); QueueFree();
    }
    public void Crash() { if (!Alive) return; Alive = false; CollisionLayer = 0; Visible = false; QueueFree(); }
}
