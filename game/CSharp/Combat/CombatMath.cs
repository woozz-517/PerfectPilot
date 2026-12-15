using Godot;
namespace PerfectPilot.Combat;

public interface IDamageable { void TakeHit(); }

public static class CombatMath
{
    public static bool Valid(GodotObject? node) => node != null && GodotObject.IsInstanceValid(node) && !(node is Node n && n.IsQueuedForDeletion());
    public static Vector3 Closest(Vector3 a, Vector3 b, Vector3 point)
    {
        var segment = b - a; return a + segment * Math.Clamp((point - a).Dot(segment) / Math.Max(segment.LengthSquared(), .000001f), 0, 1);
    }
    public static Vector3 Turn(Vector3 direction, Vector3 target, float radians)
    {
        if (target.LengthSquared() < .000001f) return direction;
        target = target.Normalized();
        if (direction.Dot(target) < -.999f) target = (target + direction.Cross(Math.Abs(direction.Y) > .99f ? Vector3.Right : Vector3.Up) * .01f).Normalized();
        return direction.Slerp(target, Math.Min(1, radians / Math.Max(.001f, direction.AngleTo(target)))).Normalized();
    }
    public static Godot.Collections.Dictionary Ray(Node3D owner, Vector3 from, Vector3 to, uint mask = 1)
        => owner.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to, mask));
    public static void Face(Node3D node, Vector3 direction) => node.LookAt(node.GlobalPosition + direction, Math.Abs(direction.Y) > .99f ? Vector3.Right : Vector3.Up);
}
