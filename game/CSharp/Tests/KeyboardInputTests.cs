using Godot;
using PerfectPilot.Core;
using PerfectPilot.Missions;
namespace PerfectPilot.Tests;

/// <summary>Exercises physical key events through Godot's InputMap, not direct flight controls.</summary>
public static class KeyboardInputTests
{
    public static async Task Run(GameManager game)
    {
        game.SetPhysicsProcess(false);
        void Check(bool condition,string label){if(!condition)throw new InvalidOperationException(label);GD.Print("KEYBOARD_PASS "+label);}
        static void KeyEvent(Key key,bool pressed){Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=key,Keycode=key,Pressed=pressed});Input.FlushBufferedEvents();}
        Check(!game.InputSource.UsePi,"standalone selects keyboard");
        foreach(var (key,x,y) in new[]{(Key.W,0f,1f),(Key.S,0f,-1f),(Key.A,-1f,0f),(Key.D,1f,0f),(Key.Up,0f,1f),(Key.Right,1f,0f)})
        {
            KeyEvent(key,true);var controls=game.InputSource.Sample();GD.Print($"KEYBOARD_VALUES {key}: {controls.X}, {controls.Y}; bindings={InputMap.ActionGetEvents("pitch_up").Count}");Check(controls.X==x&&controls.Y==y,"axis "+key);KeyEvent(key,false);
        }
        game.StartMode(FlightMode.Training,1);game.GetTree().Paused=true;
        KeyEvent(Key.W,true);game._PhysicsProcess(1f/60);Check(game.Player.Grounded&&game.Player.Speed==0,"pitch alone cannot take off at zero throttle");KeyEvent(Key.W,false);
        KeyEvent(Key.E,true);
        for(var frame=0;frame<600;frame++)game._PhysicsProcess(1f/60);
        KeyEvent(Key.E,false);
        Check(game.InputSource.KeyboardThrottle>.99f&&game.Player.Speed>=36,"E accelerates to takeoff speed");
        KeyEvent(Key.W,true);game._PhysicsProcess(1f/60);KeyEvent(Key.W,false);
        Check(!game.Player.Grounded,"W lifts aircraft after acceleration");
        KeyEvent(Key.D,true);for(var frame=0;frame<30;frame++)game._PhysicsProcess(1f/60);KeyEvent(Key.D,false);
        Check(Math.Abs(game.Player.Bank)>.3f,"D rolls airborne aircraft");
        foreach(var (key,action) in new[]{(Key.C,"camera_toggle"),(Key.G,"gear_toggle"),(Key.Space,"fire_missile")})
        {
            await game.ToSignal(game.GetTree(),SceneTree.SignalName.ProcessFrame);
            KeyEvent(key,true);Check(Input.IsActionPressed(action),"button "+key);KeyEvent(key,false);
        }
        GD.Print("KEYBOARD_TEST_PASS");game.GetTree().Quit();
    }
}
