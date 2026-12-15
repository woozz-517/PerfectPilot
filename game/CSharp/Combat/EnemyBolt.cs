using Godot;
using PerfectPilot.Flight;
using PerfectPilot.Visuals;
namespace PerfectPilot.Combat;

public partial class EnemyBolt : Node3D
{
    public PlayerJet Player { get; set; } = null!;
    public MissionTarget? Objective { get; set; }
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public int Damage { get; set; } = 12;
    private float _age;
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable;
        var body = JetVisual.Box(this, new(.15f, .15f, 3.5f), Vector3.Zero, new Color("ff795e")); body.MaterialOverride = JetVisual.Material(new Color("ff795e"), 2);
    }
    public override void _PhysicsProcess(double delta)
    {
        _age += (float)delta; if (_age > 3 || !CombatMath.Valid(Player)) { QueueFree(); return; }
        var previous = GlobalPosition; GlobalPosition += Direction * 145 * (float)delta; CombatMath.Face(this, Direction);
        if (CombatMath.Valid(Objective) && CombatMath.Closest(previous, GlobalPosition, Objective!.GlobalPosition).DistanceTo(Objective.GlobalPosition) < 18)
        { Objective.TakeDamage(Damage); QueueFree(); return; }
        if (CombatMath.Closest(previous, GlobalPosition, Player.GlobalPosition).DistanceTo(Player.GlobalPosition) < 3.5f)
        { Player.TakeDamage(Damage); QueueFree(); return; }
        if (CombatMath.Ray(this, previous, GlobalPosition).Count > 0) QueueFree();
    }
}
