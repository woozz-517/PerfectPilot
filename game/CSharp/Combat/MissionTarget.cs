using Godot;
using PerfectPilot.Flight;
using PerfectPilot.Visuals;
namespace PerfectPilot.Combat;

public partial class MissionTarget : StaticBody3D, IDamageable
{
    public event Action<MissionTarget>? Destroyed;
    public event Action? Struck;
    public int Hp { get; set; } = 200;
    public bool Hostile { get; set; }
    public bool Mobile { get; set; }
    public string Label { get; set; } = "BASE";
    public PlayerJet? Player { get; set; }
    private float _attackClock;
    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Pausable; CollisionLayer = Hostile ? 2u : 1u; CollisionMask = 0;
        var size = Mobile ? new Vector3(20, 6, 22) : new Vector3(26, 14, 28);
        AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        var color = new Color(Hostile ? "b16b47" : "6088a9"); JetVisual.Box(this, size, Vector3.Zero, color);
        if (Mobile) { JetVisual.Box(this, new(55, 1, 10), Vector3.Zero, color); JetVisual.Box(this, new(1, 10, 8), new(0, 5, 8), color); }
        else
        {
            JetVisual.Box(this, new(6, 12, 6), new(0, 13, 0), color);
            var foundation = new StaticBody3D { CollisionLayer = 1, Position = new(0, -(Position.Y + 7) * .5f, 0) };
            AddChild(foundation); var support = new Vector3(70, Math.Max(1, Position.Y - 7), 70);
            foundation.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = support } }); JetVisual.Box(foundation, support, Vector3.Zero, new Color("343c47"));
        }
    }
    public override void _PhysicsProcess(double delta)
    {
        if (!Hostile || !CombatMath.Valid(Player) || Hp <= 0) return; _attackClock -= (float)delta;
        if (_attackClock > 0 || GlobalPosition.DistanceTo(Player!.GlobalPosition) >= 800) return;
        var direction = (Player.GlobalPosition - GlobalPosition).Normalized(); var bolt = new EnemyBolt { Player = Player, Direction = direction, Damage = 12 };
        GetParent().AddChild(bolt); bolt.GlobalPosition = GlobalPosition + direction * 22; _attackClock = 2;
    }
    public void StepMobile(float dt) { if (Mobile) Position += Vector3.Forward * 24 * dt; }
    public void TakeDamage(int damage)
    {
        if (Hp <= 0) return; Hp = Math.Max(0, Hp - Math.Max(0, damage)); if (Hp > 0) return;
        CollisionLayer = 0; Destroyed?.Invoke(this); QueueFree();
    }
    public void TakeHit() { if (!Hostile || Hp <= 0) return; Struck?.Invoke(); TakeDamage(100); }
}
