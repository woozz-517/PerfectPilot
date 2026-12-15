using Godot;
using PerfectPilot.Core;
using PerfectPilot.Visuals;
namespace PerfectPilot.Combat;

/// <summary>A missile loses guidance permanently after overshooting outside its seeker cone.</summary>
public partial class GuidedMissile : Node3D
{
    public EnemyJet? Target { get; set; }
    public Vector3 Direction { get; set; } = Vector3.Forward;
    public bool GuidanceLost { get; private set; }
    public float Age { get; private set; }
    private float _closest = float.PositiveInfinity, _trail;
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable;
        JetVisual.Box(this, new(.22f, .22f, 1.8f), Vector3.Zero, Colors.White);
        JetVisual.Box(this, new(.8f, .08f, .35f), new(0, 0, .45f), new Color("8e99aa"));
        var flame = JetVisual.Box(this, new(.18f, .18f, .7f), new(0, 0, 1.1f), new Color("ffba6b"));
        flame.MaterialOverride = JetVisual.Material(new Color("ffba6b"), 2);
    }
    public void UpdateGuidance(Vector3 offset, float delta)
    {
        var distance = offset.Length(); _closest = Math.Min(_closest, distance);
        if (distance < .1f) return;
        if (distance >= _closest + FlightConfig.OvershootDistance && Direction.AngleTo(offset) > Mathf.DegToRad(FlightConfig.SeekerLimitDegrees))
        { GuidanceLost = true; Target = null; return; }
        Direction = CombatMath.Turn(Direction, offset, Mathf.DegToRad(FlightConfig.MissileTurnDegrees) * delta);
    }
    public override void _PhysicsProcess(double delta)
    {
        var dt = (float)delta; Age += dt; if (Age >= FlightConfig.MissileLife) { QueueFree(); return; }
        if (!GuidanceLost && CombatMath.Valid(Target) && Target!.Alive) UpdateGuidance(Target.GlobalPosition - GlobalPosition, dt);
        var previous = GlobalPosition; GlobalPosition += Direction * FlightConfig.MissileSpeed * dt; CombatMath.Face(this, Direction);
        var hit = CombatMath.Ray(this, previous, GlobalPosition, 3);
        if (hit.Count > 0) { if (hit["collider"].AsGodotObject() is IDamageable damageable) damageable.TakeHit(); QueueFree(); return; }
        _trail -= dt; if (_trail > 0) return; _trail = .06f;
        var puff = new MeshInstance3D { Mesh = new SphereMesh { Radius = .3f, Height = .6f }, MaterialOverride = JetVisual.Material(new Color("777b86")) };
        GetParent().AddChild(puff); puff.GlobalPosition = GlobalPosition;
        var tween = puff.CreateTween(); tween.TweenProperty(puff, "scale", Vector3.One * .01f, .7); tween.TweenCallback(Callable.From(puff.QueueFree));
    }
}
