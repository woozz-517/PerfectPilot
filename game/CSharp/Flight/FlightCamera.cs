using Godot;
using PerfectPilot.Core;
namespace PerfectPilot.Flight;

public partial class FlightCamera : Node3D
{
    public Camera3D Camera { get; } = new() { Fov = 72, Far = 9000, Near = .1f };
    public bool FirstPerson { get; private set; }
    public bool Initialized { get; set; }
    private float _shakeRemaining, _shakeStrength, _clock;
    public override void _Ready() { AddChild(Camera); Camera.MakeCurrent(); }
    public void HitShake(int amount) { _shakeRemaining = .32f; _shakeStrength = Math.Clamp(amount / 20f, .4f, 1); }
    public void ClearShake() { _shakeRemaining = _shakeStrength = 0; Camera.Position = Camera.Rotation = Vector3.Zero; }
    public void Toggle(PlayerJet player) { FirstPerson = !FirstPerson; Initialized = false; player.Visual.Visible = !FirstPerson; }
    public void Step(float delta, PlayerJet player)
    {
        var fraction = Math.Clamp((player.Speed - FlightConfig.MinSpeed) / (FlightConfig.MaxSpeed - FlightConfig.MinSpeed), 0, 1);
        var fov = Mathf.Lerp(72, 94, fraction); Camera.Fov = Initialized ? Mathf.Lerp(Camera.Fov, fov, 1 - Mathf.Exp(-3 * delta)) : fov;
        var heading = FirstPerson ? player.GlobalBasis : Basis.FromEuler(new(player.Pitch, player.Yaw, player.Bank * .18f));
        var goal = player.GlobalPosition + heading * (FirstPerson ? new Vector3(0, 1.2f, -3.8f) : new Vector3(0, 5, 23));
        if (FirstPerson || !Initialized) { GlobalPosition = goal; GlobalBasis = heading; Initialized = true; }
        else { GlobalPosition = GlobalPosition.Lerp(goal, 1 - Mathf.Exp(-7 * delta)); GlobalBasis = GlobalBasis.Slerp(heading, 1 - Mathf.Exp(-9 * delta)).Orthonormalized(); }
        _clock += delta; _shakeRemaining = Math.Max(0, _shakeRemaining - delta); var strength = _shakeStrength * _shakeRemaining / .32f;
        Camera.Position = new Vector3(Mathf.Sin(_clock * 67), Mathf.Cos(_clock * 53), 0) * strength * .18f;
        Camera.Rotation = new Vector3(Mathf.Sin(_clock * 49) * .008f, Mathf.Cos(_clock * 61) * .006f, Mathf.Sin(_clock * 73) * .009f) * strength;
    }
}
