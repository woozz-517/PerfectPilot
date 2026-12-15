using Godot;
using PerfectPilot.Core;
using PerfectPilot.Flight;
using PerfectPilot.Visuals;
namespace PerfectPilot.Combat;

public partial class HostileMissile : Node3D
{
    public PlayerJet Player { get; set; } = null!;
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public int Damage { get; set; } = 25;
    public bool Tracking { get; private set; } = true;
    private float _age, _closest = float.PositiveInfinity;
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable;
        var body = JetVisual.Box(this, new(.25f, .25f, 2), Vector3.Zero, new Color("ff9e57")); body.MaterialOverride = JetVisual.Material(new Color("ff9e57"), 2);
    }
    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta; _age += dt; if (_age > 9 || !CombatMath.Valid(Player)) { QueueFree(); return; }
        var offset = Player.GlobalPosition - GlobalPosition; var distance = offset.Length(); _closest = Math.Min(_closest, distance);
        if (distance > _closest + FlightConfig.OvershootDistance && Direction.AngleTo(offset) > Mathf.DegToRad(100)) Tracking = false;
        if (Tracking) Direction = CombatMath.Turn(Direction, offset, Mathf.DegToRad(55) * dt);
        var previous = GlobalPosition; GlobalPosition += Direction * FlightConfig.EnemyMissileSpeed * dt; CombatMath.Face(this, Direction);
        if (CombatMath.Closest(previous, GlobalPosition, Player.GlobalPosition).DistanceTo(Player.GlobalPosition) < 4)
        { Player.TakeDamage(Damage); QueueFree(); return; }
        if (CombatMath.Ray(this, previous, GlobalPosition).Count > 0) QueueFree();
    }
}
