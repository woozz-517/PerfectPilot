using Godot;
using PerfectPilot.Visuals;
namespace PerfectPilot.World;

public static class Airfield
{
    public const float NorthEnd = -200, SouthEnd = 600;
    public static bool Contains(Vector3 position) => Math.Abs(position.X) <= 45 && position.Z >= NorthEnd && position.Z <= SouthEnd;
    public static void Build(Node3D parent)
    {
        var ground = new StaticBody3D { Name = "Airfield", CollisionLayer = 1 }; parent.AddChild(ground);
        JetVisual.Box(ground, new(420, 20, 1080), new(0, 10, 200), new("4b655b"));
        ground.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(420, 20, 1080) }, Position = new(0, 10, 200) });
        JetVisual.Box(ground, new(90, .1f, 800), new(0, 20.05f, 200), new("343d44"));
        for (var z = -160; z < 550; z += 80)
        {
            JetVisual.Box(ground, new(2, .12f, 35), new(0, 20.12f, z), new("edf1e5"));
            foreach (var x in new[] { -44, 44 }) JetVisual.Box(ground, new(1.3f, .5f, 1.3f), new(x, 20.3f, z), new("8fdfed")).MaterialOverride = JetVisual.Material(new("8fdfed"), 1);
        }
        foreach (var x in new[] { -30, -20, -10, 10, 20, 30 }) JetVisual.Box(ground, new(4, .12f, 40), new(x, 20.12f, 540), new("edf1e5"));
        JetVisual.Box(ground, new(45, 25, 65), new(140, 32.5f, 50), new("607c86"));
        JetVisual.Box(ground, new(16, 60, 16), new(-135, 50, 140), new("80949b"));
        JetVisual.Box(ground, new(30, 10, 30), new(-135, 85, 140), new("356573"));
    }
    public static Node3D Scenery(Node3D parent, IReadOnlyList<Vector3> points, string theme)
    {
        var region = new Node3D(); parent.AddChild(region); if (theme == "COAST") return region;
        for (var i = 0; i < points.Count; i++) foreach (var side in new[] { -1, 1 })
        {
            var point = points[i]; var height = Math.Max(220 + i * 73 % 350, point.Y + (theme == "CITY" ? 120 : 60));
            var body = new StaticBody3D { CollisionLayer = 1, Position = new(point.X + side * 125, height * .5f, point.Z) }; region.AddChild(body);
            var size = new Vector3(70, height, 130); body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            JetVisual.Box(body, size, Vector3.Zero, new(theme == "CITY" ? "52626d" : "796f5f"));
            if (theme == "CITY")
            {
                for (var floor = 1; floor < (int)(height / 22); floor++) JetVisual.Box(body, new(70.4f, 3, 130.4f), new(0, -height * .5f + floor * 22, 0), new("7fbdcb"));
                JetVisual.Box(body, new(14, 40, 14), new(0, height * .5f + 20, 0), new("596572"));
            }
        }
        return region;
    }
}
