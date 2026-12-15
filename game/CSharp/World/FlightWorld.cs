using Godot;
using PerfectPilot.Visuals;
namespace PerfectPilot.World;

public static class FlightWorld
{
    public static void Build(Node3D parent)
    {
        var sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new("192641"), SkyHorizonColor = new("edab70"), GroundBottomColor = new("152840"), GroundHorizonColor = new("d08e68") } };
        parent.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = sky,
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new("c1b5c4"),
                AmbientLightEnergy = .85f
            }
        });
        parent.AddChild(new DirectionalLight3D { RotationDegrees = new(-16, -35, 0), LightColor = new("ffd19b"), LightEnergy = 1.2f });
        var ocean = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0 }; parent.AddChild(ocean);
        JetVisual.Box(ocean, new(24000, 2, 24000), new(0, -2, -5000), new("253b55"));
        ocean.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new(24000, 2, 24000) }, Position = new(0, -2, -5000) });
        for (var i = -20; i <= 20; i++) JetVisual.Box(parent, new(.5f, .05f, 16000), new(i * 250, -.9f, -5000), new("246577"));
        for (var i = -8; i < 55; i++) JetVisual.Box(parent, new(10000, .05f, .5f), new(0, -.9f, -i * 250), new("246577"));
        var random = new RandomNumberGenerator { Seed = 4112 };
        for (var i = 0; i < 26; i++)
        {
            var island = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = new((i % 2 == 0 ? -1 : 1) * random.RandfRange(220, 1800), 0, -i * 380 - 200) }; parent.AddChild(island);
            var mesh = new CylinderMesh { TopRadius = random.RandfRange(10, 55), BottomRadius = random.RandfRange(70, 140), Height = random.RandfRange(45, 110), RadialSegments = 6 };
            var pos = new Vector3(0, mesh.Height * .36f, 0);
            island.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = JetVisual.Material(new(i % 3 != 0 ? "668b85" : "829c8e")), Position = pos });
            island.AddChild(new CollisionShape3D { Shape = mesh.CreateConvexShape(), Position = pos });
        }
        Airfield.Build(parent);
    }
}
