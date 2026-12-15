using Godot;
using PerfectPilot.Core;
using PerfectPilot.Networking;
using PerfectPilot.Visuals;
namespace PerfectPilot.Flight;

/// <summary>Immediate local-axis steering with full rolls/loops and neutral auto-level.</summary>
public partial class PlayerJet : Node3D
{
    public event Action<int>? Damaged;
    public float Pitch { get; private set; }
    public float Yaw { get; set; }
    public float Bank { get; private set; }
    public int Hp { get; set; } = 100;
    public float Speed { get; set; } = FlightConfig.CruiseSpeed;
    public float Throttle { get; private set; } = .5f;
    public Node3D Visual { get; private set; } = null!;
    public LandingGear Gear { get; private set; } = null!;
    public EngineExhaust Exhaust { get; private set; } = null!;
    public bool Grounded { get; set; }
    public bool GearDown { get; set; } = true;
    public float VerticalSpeed { get; private set; }
    public float AirborneSeconds { get; private set; }
    public float DisplayedSpeed => FlightConfig.DisplayedSpeed(Speed);
    public override void _Ready()
    {
        Visual = JetVisual.Build(this); Gear = new(); Visual.AddChild(Gear);
        Exhaust = new(); Visual.AddChild(Exhaust); Position = new(0, FlightConfig.StartAltitude, 0);
    }
    public bool ToggleGear()
    {
        if (Grounded && GearDown) return false;
        GearDown = !GearDown; return true;
    }
    public void ResetFlight()
    {
        Position = new(0, FlightConfig.StartAltitude, 0); Rotation = Vector3.Zero;
        Pitch = Yaw = Bank = 0; Hp = 100; Grounded = false; GearDown = true; Gear.Extension = 1;
        Gear.Step(0, true); Speed = FlightConfig.CruiseSpeed; VerticalSpeed = AirborneSeconds = 0;
    }
    public void SetGroundStart()
    {
        ResetFlight(); Position = new(0, 22, 500); Grounded = true; Speed = Throttle = 0;
    }
    public void Land()
    {
        Grounded = true; Position = new(Position.X, 22, Position.Z); Rotation = Vector3.Zero; Pitch = Yaw = Bank = 0; VerticalSpeed = 0;
    }
    public void TakeDamage(int amount)
    {
        var previous = Hp; Hp = Math.Max(0, Hp - Math.Max(0, amount));
        if (Hp < previous) Damaged?.Invoke(previous - Hp);
    }
    public void Step(float delta, FlightControls controls)
    {
        Throttle = Math.Clamp(controls.Throttle, 0, 1); Gear.Step(delta, GearDown); Exhaust.Step(delta, Speed);
        var oldY = Position.Y;
        if (Grounded)
        {
            var target = Throttle * FlightConfig.MaxSpeed;
            Speed = Mathf.MoveToward(Speed, target, (target >= Speed ? FlightConfig.GroundAcceleration : 10) * delta);
            Position += new Vector3(0, 0, -Speed * delta);
            if (Speed >= FlightConfig.TakeoffSpeed && controls.Y > .15f) { Grounded = false; RotateObjectLocal(Vector3.Right, Mathf.DegToRad(10)); }
        }
        else
        {
            AirborneSeconds += delta;
            Speed = Mathf.MoveToward(Speed, Mathf.Lerp(FlightConfig.MinSpeed, FlightConfig.MaxSpeed, Throttle), FlightConfig.Acceleration * delta);
            if (Math.Abs(controls.X) < .01f && Math.Abs(controls.Y) < .01f)
            {
                var direction = -Basis.Z; var horizontal = new Vector3(direction.X, 0, direction.Z);
                if (horizontal.Length() < .01f) horizontal = new(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
                Basis = Basis.Slerp(Basis.LookingAt(horizontal.Normalized(), Vector3.Up), 1 - Mathf.Exp(-1.4f * delta)).Orthonormalized();
            }
            else
            {
                RotateObjectLocal(Vector3.Right, controls.Y * Mathf.DegToRad(FlightConfig.PitchRateDegrees) * delta);
                RotateObjectLocal(Vector3.Back, -controls.X * Mathf.DegToRad(FlightConfig.RollRateDegrees) * delta);
                RotateY(Mathf.Sin(Bank) * Mathf.DegToRad(FlightConfig.TurnRateDegrees) * delta);
                Basis = Basis.Orthonormalized();
            }
            var forward = -Basis.Z; Pitch = Mathf.Asin(Math.Clamp(forward.Y, -1, 1));
            Yaw = Mathf.Atan2(-forward.X, -forward.Z); Bank = Mathf.Atan2(Basis.X.Y, Basis.Y.Y);
            Position += forward * Speed * delta;
        }
        VerticalSpeed = (Position.Y - oldY) / Math.Max(.001f, delta);
    }
}
