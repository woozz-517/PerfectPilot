using Godot;
using PerfectPilot.Visuals;
namespace PerfectPilot.Missions;

public partial class TrainingCourse : Node3D
{
    public required StageDefinition Definition { get; init; }
    public Vector3 Origin { get; init; }
    public List<Vector3> Points => Definition.Points;
    public List<MeshInstance3D> Markers { get; } = [];
    public int Index { get; private set; }
    public float Elapsed { get; private set; }
    public float Penalties { get; private set; }
    public Vector3 Target => Points[Math.Min(Index, Points.Count - 1)];
    public override void _Ready()
    {
        for (var i = 0; i < Points.Count; i++)
        {
            var node = new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = Definition.Radius - 1, OuterRadius = Definition.Radius + 1, Rings = 32, RingSegments = 8 },
                MaterialOverride = JetVisual.Material(new(i == 0 ? "ffd18c" : "537e88"), .5f),
                Position = Points[i]
            };
            AddChild(node); var previous = i == 0 ? Origin : Points[i - 1];
            node.Basis = new Basis(new Quaternion(Vector3.Up, (Points[i] - previous).Normalized())); Markers.Add(node);
            if (Definition.Obstacles && i % 2 == 1) BuildGate(Points[i], node.Basis, Definition.Corridor);
            if (Definition.Posts && i > 0)
                Obstacle(previous.Lerp(Points[i], .5f) + node.Basis.X * (Definition.Radius + 25) * (i % 2 == 0 ? 1 : -1), new(12, 110, 16), Basis.Identity);
        }
    }
    private void Obstacle(Vector3 pos, Vector3 size, Basis basis)
    {
        var body = new StaticBody3D { CollisionLayer = 1, CollisionMask = 0, Position = pos, Basis = basis }; AddChild(body);
        JetVisual.Box(body, size, Vector3.Zero, new("db8e40")); body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
    }
    private void BuildGate(Vector3 pos, Basis basis, bool tunnel)
    {
        var depth = tunnel ? 90 : 12; var edge = Definition.Radius + 12;
        foreach (var side in new[] { -1, 1 })
        {
            Obstacle(pos + basis.X * edge * side, new(10, depth, edge * 2 + 10), basis);
            Obstacle(pos + basis.Z * edge * side, new(edge * 2 + 10, depth, 10), basis);
        }
    }
    public bool Step(Vector3 previous, Vector3 current, float delta, bool warning)
    {
        Elapsed += delta; if (warning) Penalties += delta;
        if (Index >= Points.Count) return true;
        var last = Index == 0 ? Origin : Points[Index - 1]; var normal = (Points[Index] - last).Normalized();
        var a = (previous - Points[Index]).Dot(normal); var b = (current - Points[Index]).Dot(normal);
        if (a <= 0 && b >= 0 && b - a > .0001f)
        {
            var crossing = previous.Lerp(current, -a / (b - a));
            if (crossing.DistanceTo(Points[Index]) <= Definition.Radius)
            {
                Markers[Index++].Visible = false;
                if (Index < Markers.Count) Markers[Index].MaterialOverride = JetVisual.Material(new("ffd18c"), .5f);
            }
        }
        return Index >= Points.Count;
    }
    public string Grade => Elapsed + Penalties * 3 <= Definition.Seconds * .6f ? "GOLD" : Elapsed + Penalties * 3 <= Definition.Seconds * .8f ? "SILVER" : "BRONZE";
}
