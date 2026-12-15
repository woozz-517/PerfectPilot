using Godot;
using PerfectPilot.Core;
namespace PerfectPilot.Tests;

public static class NetworkTests
{
    public static async Task Run(GameManager game)
    {
        game.SetPhysicsProcess(false); var client = game.InputSource.Tcp;
        async Task Until(Func<bool> condition, string label)
        {
            var deadline = Time.GetTicksMsec() + 12000;
            while (!condition())
            {
                if (Time.GetTicksMsec() > deadline) throw new TimeoutException(label);
                await game.ToSignal(game.GetTree().CreateTimer(.03), SceneTreeTimer.SignalName.Timeout);
            }
            GD.Print("NETWORK_PASS " + label);
        }
        await Until(() => client.IsLive, "initial connection");
        GD.Print("NETWORK_READY");
        var deadline = Time.GetTicksMsec() + 2000;
        while (Time.GetTicksMsec() < deadline)
        {
            client.QueueState("PLAYING", false, true, 1, 0, 0);
            await game.ToSignal(game.GetTree().CreateTimer(.04), SceneTreeTimer.SignalName.Timeout);
        }
        var input = client.Protocol.Consume(true);
        if (Math.Abs(input.X) < .2f || input.Throttle < .7f || !input.Missile || !input.Camera || !input.Gear) throw new InvalidOperationException("network axes/throttle/button edges");
        GD.Print("NETWORK_PASS axes throttle three buttons");
        deadline = Time.GetTicksMsec() + 400;
        while (Time.GetTicksMsec() < deadline)
        { client.QueueState("PLAYING", true, true, 1, 1, 1); await game.ToSignal(game.GetTree().CreateTimer(.04), SceneTreeTimer.SignalName.Timeout); }
        GD.Print("NETWORK_REQUEST_RESTART");
        await Until(() => !client.IsLive, "disconnect detection");
        await Until(() => client.IsLive, "automatic reconnect");
        if (client.Protocol.Consume(true).Missile) throw new InvalidOperationException("reconnect replayed missile");
        client.QueueState("MENU", false, false, 0, 1, 1);
        await game.ToSignal(game.GetTree().CreateTimer(.15), SceneTreeTimer.SignalName.Timeout);
        GD.Print("NETWORK_TEST_PASS"); game.GetTree().Quit();
    }
}
