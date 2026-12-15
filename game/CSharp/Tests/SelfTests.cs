using Godot;
using System.Text;
using System.Text.Json;
using PerfectPilot.Core;
using PerfectPilot.Combat;
using PerfectPilot.Missions;
using PerfectPilot.Networking;
namespace PerfectPilot.Tests;

/// <summary>Executable regression checks inside the actual Godot/.NET runtime.</summary>
public static class SelfTests
{
    public static async Task Run(GameManager game)
    {
        var checks = new List<string>();
        void Check(bool condition, string name) { if (!condition) throw new InvalidOperationException("FAIL: " + name); checks.Add(name); GD.Print("PASS: " + name); }
        static string Packet(int seq, int missile = 0, int camera = 0, int gear = 0) => JsonSerializer.Serialize(new { type = "input", seq, x = .4, y = -.2, throttle = .7, missile_event = missile, camera_event = camera, gear_event = gear });
        var protocol = new ControllerProtocol(); var bytes = Encoding.UTF8.GetBytes(Packet(1) + "\n");
        Check(protocol.Feed(bytes.AsSpan(0, 13), 1) && protocol.AcceptedPackets == 0, "fragment buffered");
        Check(protocol.Feed(bytes.AsSpan(13), 1) && protocol.AcceptedPackets == 1, "fragment reconstructed");
        Check(!protocol.Consume(true).Missile, "initial counters do not replay");
        Check(protocol.Accept(Packet(2, 1, 1, 1), 2), "all buttons accepted"); var controls = protocol.Consume(true);
        Check(controls.Missile && controls.Camera && controls.Gear && Math.Abs(controls.Throttle - .7f) < .0001f, "three button edges and throttle");
        Check(!protocol.Consume(true).Missile && !protocol.Accept(Packet(2, 2), 3), "edges consumed once and duplicate sequence rejected");
        Check(!protocol.Accept("{\"type\":\"input\",\"seq\":3,\"x\":1e999}", 3) && protocol.LastInputAt == 2, "invalid packet cannot refresh timeout");
        Check(!protocol.Accept(Packet(3), 3), "counter regression rejected");
        Check(!protocol.Feed(new byte[ControllerProtocol.MaxBufferedBytes + 1], 3), "buffer bounded");
        protocol.Reset(); Check(protocol.Accept(Packet(0, 7, 9, 2), 4) && !protocol.Consume(true).Missile, "reconnect counters seeded");
        Check(protocol.Consume(false) == new FlightControls(), "disconnected neutral input");
        Check(FlightConfig.DisplayedSpeed(18) == 200 && FlightConfig.DisplayedSpeed(90) == 1000, "speed unit conversion");
        foreach (var mode in Enum.GetValues<FlightMode>()) for (var n = 1; n <= 10; n++)
        {
            var data = StageCatalog.Create(mode, n); Check(data.Number == n && data.Seconds >= 120 && game.Progress.Unlocked(mode, n), $"{mode} stage {n} data/unlock");
            game.StartMode(mode, n); game.GetTree().Paused = true;
            Check(game.Player.GearDown == !(mode == FlightMode.Training && n == 2), $"{mode} stage {n} initial gear");
            Check(mode != FlightMode.Combat || game.Enemies.Count == 0, $"{mode} stage {n} departure spawn gate");
            await game.ToSignal(game.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        game.StartMode(FlightMode.Training, 1); game.GetTree().Paused = true; var p = game.Player;
        Check(p.Grounded && p.Speed == 0, "runway zero speed");
        for (var i = 0; i < 540; i++) p.Step(1f / 60, new(0, 0, 1)); Check(p.Grounded && p.Speed >= 35.9f, "slow ground acceleration");
        p.Step(1f / 60, new(0, 1, 1)); Check(!p.Grounded, "takeoff requires speed and pitch input");
        p.ResetFlight(); p.Position = new(0, 650, -3000); var maxRoll = 0f;
        for (var i = 0; i < 240; i++) { p.Step(1f / 60, new(1, 0, .5f)); maxRoll = Math.Max(maxRoll, Math.Abs(p.Bank)); }
        Check(maxRoll > 2.8f, "roll passes inverted attitude");
        for (var i = 0; i < 600; i++) p.Step(1f / 60, new()); Check(Math.Abs(p.Bank) < .03f && Math.Abs(p.Pitch) < .03f, "neutral auto level");
        var maxPitch = 0f; for (var i = 0; i < 600; i++) { p.Step(1f / 60, new(0, 1, .5f)); maxPitch = Math.Max(maxPitch, Math.Abs(p.Pitch)); }
        Check(maxPitch > 1.4f && p.Basis.Determinant() > .99f, "pitch loop keeps valid orientation");
        p.ResetFlight(); var course = game.Course!;
        for (var i = 0; i < course.Points.Count; i++)
        {
            var previous = i == 0 ? course.Origin : course.Points[i - 1]; var direction = (course.Points[i] - previous).Normalized();
            course.Step(course.Points[i] - direction * 10, course.Points[i] + direction * 10, .2f, false);
        }
        Check(course.Index == 3, "stage one swept crossing completes all three rings");
        var missile = new GuidedMissile { Direction = Vector3.Forward }; missile.UpdateGuidance(Vector3.Forward * 20, 0); missile.UpdateGuidance(Vector3.Back * 80, 0);
        Check(missile.GuidanceLost && missile.Target == null, "overshoot permanently drops guidance"); missile.Free();
        Check(CombatMath.Closest(new(-10, 0, 0), new(10, 0, 0), Vector3.Zero) == Vector3.Zero, "swept collision detects pass through");
        game.StartMode(FlightMode.Training, 2); game.GetTree().Paused = true;
        Check(game.Player.Position == new Vector3(1950, 260, 600) && Math.Abs(game.Player.Yaw - Mathf.Pi / 2) < .001f && !game.Player.GearDown, "landing start position perpendicular and gear retracted");
        Check(game.Progress.Record(FlightMode.Training, 1, "GOLD") && game.Progress.Medals["TRAINING-1"] == "GOLD", "progress records medal");
        Check(game.Progress.Reset() && game.Progress.Medals.Count == 0 && game.Progress.HighestUnlocked(FlightMode.Combat) == 10, "reset preserves demonstration unlocks");
        for (var n = 1; n <= 10; n++)
        {
            game.StartMode(FlightMode.Combat, n); game.GetTree().Paused = true; p.Position = new(0, 650, -250); p.Grounded = false;
            game._PhysicsProcess(1f / 60); game.GetTree().Paused = true;
            Check(game.MissionActive && game.Enemies.Count == game.Definition.Simultaneous, $"combat {n} activates after runway");
            Check(game.Enemies.All(e => e.Position.DistanceTo(p.Position) > 250), $"combat {n} safe random spawn distance");
            Check((game.Objective != null) == (game.Definition.Kind is MissionKind.Defend or MissionKind.Escort), $"combat {n} defend/escort objective");
            for (var frame = 0; frame < 180; frame++) foreach (var enemy in game.Enemies.ToArray()) enemy.Step(1f / 60, p);
            Check(game.Enemies.All(e => e.Basis.Determinant() > .99f && Math.Abs((-e.Basis.Z).Y) < .51f), $"combat {n} forward bounded AI");
            await game.ToSignal(game.GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        game.StartMode(FlightMode.Training, 1); game.GetTree().Paused = true; course = game.Course!;
        for (var i = 0; i < course.Points.Count; i++)
        {
            var origin = i == 0 ? course.Origin : course.Points[i - 1]; var direction = (course.Points[i] - origin).Normalized(); course.Step(course.Points[i] - direction, course.Points[i] + direction, .1f, false);
        }
        p.Grounded = false; p.Position = new(0, 500, -2500); game._PhysicsProcess(1f / 60); game.GetTree().Paused = true;
        Check(game.State == "VICTORY" && p.GearDown, "stage one wins without retracting gear");
        game.StartMode(FlightMode.Training, 2); game.GetTree().Paused = true; p.GearDown = true; p.Gear.Extension = 1; p.Position = new(0, 22.01f, 300); p.Rotation = new(-.1f, 0, 0); p.Speed = 25; game.InputSource.KeyboardThrottle = 0;
        game._PhysicsProcess(.1); game.GetTree().Paused = true; Check(p.Grounded && game.Phase == "LANDED", "safe runway touchdown");
        for (var i = 0; i < 40 && game.State == "PLAYING"; i++) game._PhysicsProcess(.1); game.GetTree().Paused = true; Check(game.State == "VICTORY", "landing wins after stopping");
        game.StartMode(FlightMode.Training, 1); game.GetTree().Paused = true; p.Grounded = false; p.Position = new(0, 1201, -2500); game._PhysicsProcess(.01); game.GetTree().Paused = true; Check(game.State == "CRASHING", "ceiling crash lifecycle");
        game._PhysicsProcess(2.1); Check(game.State == "FAILED", "crash ends in failure");
        game.StartMode(FlightMode.Training, 1); game.GetTree().Paused = true; p.Grounded = false; p.Position = new(0, -.1f, -2500); game._PhysicsProcess(.01); game.GetTree().Paused = true; Check(game.State == "CRASHING", "sea crash lifecycle");
        game.StartMode(FlightMode.Combat, 1); game.GetTree().Paused = true; p.Grounded = false; p.Position = new(3000, 700, -4000); p.Rotation = Vector3.Zero;
        var target = new EnemyJet { Position = p.Position + Vector3.Forward * 80, Hp = 200 }; game.AddChild(target);
        await game.ToSignal(game.GetTree(), SceneTree.SignalName.PhysicsFrame);
        await game.ToSignal(game.GetTree(), SceneTree.SignalName.ProcessFrame);
        var seeker = new MissileLock(); seeker.Track(target, .5f); Check(!seeker.Locked && Math.Abs(seeker.Progress - .25f) < .001f, "lock progresses over two seconds"); seeker.Reset();
        game.Combat.Step(0, true, p, seeker); var straight = game.GetChildren().OfType<GuidedMissile>().Last();
        Check(straight.Target == null && straight.Direction == Vector3.Forward, "unlocked launch creates straight missile");
        game.Combat.Step(0, true, p, seeker); Check(game.Combat.FiredCount == 1, "reload blocks repeat launch");
        straight._PhysicsProcess(.5); Check(target.Hp == 100, "straight missile swept ray damages enemy");
        seeker.Track(target, 2); Check(seeker.Locked, "seeker locks after two seconds");
        game.Combat.Step(1.3f, true, p, seeker); var guided = game.GetChildren().OfType<GuidedMissile>().Last();
        Check(guided.Target == target && !seeker.Locked, "locked launch assigns target and resets seeker");
        guided._PhysicsProcess(.5); Check(!target.Alive, "guided missile destroys damaged enemy");
        var hp = p.Hp; var hitEvent = game.PlayerHitEvent;
        var hostile = new HostileMissile { Player = p, Direction = Vector3.Forward, Position = p.Position + Vector3.Back * 8 }; game.AddChild(hostile); hostile._PhysicsProcess(.2);
        Check(p.Hp == hp - 25 && game.PlayerHitEvent == hitEvent + 1, "hostile missile swept hit raises player feedback");
        var bolt = new EnemyBolt { Player = p, Direction = Vector3.Forward, Position = p.Position + Vector3.Back * 8 }; game.AddChild(bolt); bolt._PhysicsProcess(.1);
        Check(p.Hp == hp - 37, "enemy bolt swept hit damages player");
        game.TogglePause(); Check(game.State == "PAUSED", "pause enters paused state"); game.TogglePause(); game.GetTree().Paused = true; Check(game.State == "PLAYING", "resume restores playing state");
        var args = OS.GetCmdlineUserArgs(); var index = Array.IndexOf(args, "--report");
        if (index >= 0 && index + 1 < args.Length) System.IO.File.WriteAllText(args[index + 1], JsonSerializer.Serialize(new { passed = checks.Count, checks }, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"SELF_TEST_PASS {checks.Count}"); game.GetTree().Quit();
    }
}
