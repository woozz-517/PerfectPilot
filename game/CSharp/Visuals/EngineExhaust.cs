using Godot;
using PerfectPilot.Core;
namespace PerfectPilot.Visuals;

public partial class EngineExhaust : Node3D
{
    private readonly List<(MeshInstance3D Node, int Side, bool Inner)> _flames = [];
    private float _clock;
    public float FlameLength { get; private set; } = .8f;
    public override void _Ready()
    {
        foreach (var side in new[] { -1, 1 }) foreach (var inner in new[] { false, true })
        {
            var mat = JetVisual.Material(new(inner ? "fff3bc" : "548bff"), 2);
            mat.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            if (!inner) { mat.Transparency = BaseMaterial3D.TransparencyEnum.Alpha; mat.AlbedoColor = new Color("548bff", .65f); }
            var flame = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = .02f, BottomRadius = inner ? .28f : .42f, Height = 1, RadialSegments = 12 }, Rotation = new(Mathf.Pi / 2, 0, 0), MaterialOverride = mat };
            AddChild(flame); _flames.Add((flame, side, inner));
        }
        Step(0, 0);
    }
    public void Step(float delta, float speed)
    {
        _clock += delta; var fraction = Math.Clamp(speed / FlightConfig.MaxSpeed, 0, 1);
        FlameLength = Mathf.Lerp(.8f, 6.6f, fraction);
        foreach (var (node, side, inner) in _flames)
        {
            var length = FlameLength * (inner ? .65f : 1) * (1 + .035f * Mathf.Sin(_clock * 31));
            node.Position = new(side * .95f, -.1f, 6.8f + length * .5f);
            node.Scale = new(.75f + fraction * .35f, length, .75f + fraction * .35f);
        }
    }
}
