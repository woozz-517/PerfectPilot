using Godot;
namespace PerfectPilot.Visuals;

public partial class LandingGear : Node3D
{
    public float Extension { get; set; } = 1;
    private readonly List<Node3D> _assemblies = [];
    public override void _Ready()
    {
        foreach (var pos in new[] { new Vector3(0, -.6f, -3.4f), new Vector3(-1.7f, -.6f, 1.3f), new Vector3(1.7f, -.6f, 1.3f) })
        {
            var assembly = new Node3D { Position = pos }; AddChild(assembly);
            JetVisual.Box(assembly, new(.16f, .9f, .16f), new(0, -.4f, 0), new("c3ccd2"));
            assembly.AddChild(new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = .5f, BottomRadius = .5f, Height = .28f, RadialSegments = 16 },
                MaterialOverride = JetVisual.Material(new("182025")),
                Rotation = new(0, 0, Mathf.Pi / 2),
                Position = new(0, -.9f, 0)
            });
            _assemblies.Add(assembly);
        }
    }
    public void Step(float delta, bool down)
    {
        Extension = Mathf.MoveToward(Extension, down ? 1 : 0, delta / 1.1f);
        foreach (var part in _assemblies)
        {
            part.Rotation = new((1 - Extension) * Mathf.Pi * .5f, 0, 0);
            part.Position = new(part.Position.X, -.6f + (1 - Extension) * .75f, part.Position.Z);
            part.Visible = Extension > .02f;
        }
    }
}
