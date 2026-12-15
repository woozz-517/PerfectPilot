using Godot;
using PerfectPilot.Networking;
namespace PerfectPilot.Flight;

public partial class FlightInput : Node
{
    public PiControllerClient Tcp { get; } = new();
    public bool UsePi { get; private set; }
    public float KeyboardThrottle { get; set; } = .5f;
    public override void _Ready()
    {
        AddChild(Tcp);
        Bind("roll_left", Key.A, Key.Left); Bind("roll_right", Key.D, Key.Right);
        Bind("pitch_up", Key.W, Key.Up); Bind("pitch_down", Key.S, Key.Down);
        Bind("fire_missile", Key.Space); Bind("camera_toggle", Key.C); Bind("gear_toggle", Key.G);
        Bind("pause_game", Key.Escape); Bind("restart_game", Key.R); Bind("input_mode", Key.F2); Bind("debug_damage", Key.H);
        Bind("throttle_up", Key.E, Key.Pageup); Bind("throttle_down", Key.Q, Key.Pagedown);
        var args = OS.GetCmdlineUserArgs(); var index = Array.IndexOf(args, "--pi-host");
        var portIndex = Array.IndexOf(args, "--pi-port");
        if (portIndex >= 0 && portIndex + 1 < args.Length && int.TryParse(args[portIndex + 1], out var port) && port is > 0 and <= 65535) Tcp.Port = port;
        if (index >= 0 && index + 1 < args.Length) { Tcp.Host = args[index + 1]; UsePi = true; Tcp.SetEnabled(true); }
    }
    private static void Bind(string action, params Key[] keys)
    {
        if (InputMap.HasAction(action)) return;
        InputMap.AddAction(action);
        foreach (var key in keys) InputMap.ActionAddEvent(action, new InputEventKey { PhysicalKeycode = key });
    }
    public FlightControls Sample()
    {
        if (Input.IsActionJustPressed("input_mode")) { UsePi = !UsePi; Tcp.SetEnabled(UsePi); }
        if (UsePi) return Tcp.Protocol.Consume(Tcp.IsLive);
        KeyboardThrottle = Math.Clamp(KeyboardThrottle + Input.GetAxis("throttle_down", "throttle_up") * (float)GetPhysicsProcessDeltaTime() * .4f, 0, 1);
        return new(Input.GetAxis("roll_left", "roll_right"), Input.GetAxis("pitch_down", "pitch_up"), KeyboardThrottle,
            Input.IsActionJustPressed("fire_missile"), Input.IsActionJustPressed("camera_toggle"), Input.IsActionJustPressed("gear_toggle"));
    }
    public string ConnectionLabel => !UsePi ? "KEYBOARD / LOCAL" : Tcp.IsLive ? "PI / LINKED" : "PI / NO INPUT · NEUTRAL";
}
