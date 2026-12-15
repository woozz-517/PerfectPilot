using Godot;

namespace PerfectPilot.Visuals;

/// <summary>Procedurally generated F-22-style model; no external aircraft asset is required.</summary>
public static class JetVisual
{
    public static Vector3 V(double x, double y, double z) => new((float)x, (float)y, (float)z);
    public static StandardMaterial3D Material(Color color, float glow = 0)
    {
        var mat = new StandardMaterial3D { AlbedoColor = color, Roughness = .78f };
        if (glow > 0) { mat.EmissionEnabled = true; mat.Emission = color; mat.EmissionEnergyMultiplier = glow; }
        return mat;
    }
    public static MeshInstance3D Box(Node3D parent, Vector3 size, Vector3 position, Color color)
    {
        var node = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = Material(color), Position = position };
        parent.AddChild(node); return node;
    }
    public static MeshInstance3D Triangles(Node3D parent, Vector3[] vertices, Color color)
    {
        using var surface = new SurfaceTool(); surface.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var vertex in vertices) surface.AddVertex(vertex);
        surface.GenerateNormals(); var mat = Material(color); mat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        var node = new MeshInstance3D { Mesh = surface.Commit(), MaterialOverride = mat }; parent.AddChild(node); return node;
    }
    public static Node3D Build(Node3D parent, bool enemy = false)
    {
        var model = new Node3D { Name = enemy ? "EnemyVisual" : "F22_Raptor" }; parent.AddChild(model);
        if (enemy)
        {
            var body = new Color("d68065"); Box(model, V(1.1, .7, 5.5), Vector3.Zero, body);
            Triangles(model, new Vector3[]{
        V(-0.55, 0.0, -2.7), V(0.55, 0.0, -2.7), V(0, 0, -5.3),
        V(-0.55, 0.0, -2.7), V(0, 0, -5.3), V(0, 0.5, -2.7),
        V(0.55, 0.0, -2.7), V(0, 0.5, -2.7), V(0, 0, -5.3),
        V(-0.4, 0, -1.3), V(-5.5, -0.15, 1.5), V(-0.4, 0, 1.7),
        V(0.4, 0, -1.3), V(0.4, 0, 1.7), V(5.5, -0.15, 1.5),
        V(-0.3, 0.1, 1.8), V(-2.5, 0.2, 3.0), V(-0.3, 0.1, 2.7),
        V(0.3, 0.1, 1.8), V(0.3, 0.1, 2.7), V(2.5, 0.2, 3.0),
        V(0, 0.2, 1.0), V(0, 2, 2.8), V(0, 0.2, 2.8)
    }, body);
            Box(model, V(.72, .48, 1.8), V(0, .53, -1.1), new Color("17394e"));
            Box(model, V(.65, .35, .6), V(0, 0, 3), new Color("ffbd68")); return model;
        }
        var grey = new Color("87939d"); var dark = new Color("58636f");
        Box(model, V(2.5, .85, 10.5), V(0, 0, .6), grey);
        Triangles(model, new Vector3[]{
        V(-1.25,0,-4.7),V(1.25,0,-4.7),V(0,0,-9.3),
        V(-1.25,0,-4.7),V(0,0,-9.3),V(0,.65,-4.5),
        V(1.25,0,-4.7),V(0,.65,-4.5),V(0,0,-9.3),
        V(-1.1,0,-3.6),V(-6.6,-.15,.1),V(-5.8,-.15,3.1),
        V(-1.1,0,-3.6),V(-5.8,-.15,3.1),V(-1.1,0,3.8),
        V(1.1,0,-3.6),V(5.8,-.15,3.1),V(6.6,-.15,.1),
        V(1.1,0,-3.6),V(1.1,0,3.8),V(5.8,-.15,3.1),
        V(-1.2,.1,3.5),V(-4.1,.1,5.9),V(-2.6,.1,7),
        V(-1.2,.1,3.5),V(-2.6,.1,7),V(-1.2,.1,6.2),
        V(1.2,.1,3.5),V(2.6,.1,7),V(4.1,.1,5.9),
        V(1.2,.1,3.5),V(1.2,.1,6.2),V(2.6,.1,7)
    }, grey);
        foreach (var side in new[] { -1, 1 })
        {
            Triangles(model, new Vector3[]{
            V(side*1.35,.35,2.9),V(side*2.5,2.5,4.3),V(side*2.3,2.5,5.1),
            V(side*1.35,.35,2.9),V(side*2.3,2.5,5.1),V(side*1.4,.35,6.1)
        }, dark);
            Box(model, V(.9, .7, 6), V(side * .95, -.15, 2.9), dark);
            Box(model, V(.85, .65, .35), V(side * 1.1, -.1, -3.5), new Color("1c2932"));
            Box(model, V(.8, .35, .8), V(side * .95, -.1, 6.4), dark);
            Box(model, V(.65, .22, .3), V(side * .95, -.1, 6.7), new Color("252c35"));
        }
        Box(model, V(1.05, .62, 2.5), V(0, .83, -3.1), new Color("b6a269")); return model;
    }
}
