using Godot;
using PerfectPilot.Core;
using PerfectPilot.Flight;
namespace PerfectPilot.Combat;

public partial class MissileCombat : Node
{
    public event Action<string>? Message;
    public float Cooldown { get; private set; }
    public int FiredCount { get; private set; }
    public void Reset() { Cooldown = 0; FiredCount = 0; }
    public void Step(float dt, bool pressed, PlayerJet player, MissileLock seeker)
    {
        Cooldown = Math.Max(0, Cooldown - dt); if (!pressed) return;
        if (Cooldown > 0) { Message?.Invoke("RELOADING / 재장전 중"); return; }
        var guided = seeker.Locked; var missile = new GuidedMissile { Target = guided ? seeker.Target : null, Direction = -player.GlobalBasis.Z };
        player.GetParent().AddChild(missile); missile.GlobalPosition = player.GlobalPosition + player.GlobalBasis * new Vector3(1.8f, -.6f, -3); missile.GlobalBasis = player.GlobalBasis;
        Cooldown = FlightConfig.MissileCooldown; FiredCount++; seeker.Reset(); Message?.Invoke(guided ? "GUIDED MISSILE / 유도 미사일 발사" : "UNGUIDED MISSILE / 직선 미사일 발사");
    }
}
