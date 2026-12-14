using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A ray from the player toward the sun, in world or model coordinates.</summary>
internal readonly record struct ShadeRay(Vector3 Origin, Vector3 Direction) {
    internal ShadeRay In(Transform3D inverse) => new(inverse * Origin, inverse.Basis * Direction);

    internal bool Crosses(Aabb bounds) {
        float enter = 0, leave = float.PositiveInfinity;
        var end = bounds.End;
        for (int axis = 0; axis < 3; axis++) {
            float origin = Origin[axis], direction = Direction[axis];
            if (Math.Abs(direction) < .000001f) {
                if (origin < bounds.Position[axis] || origin > end[axis]) return false;
                continue;
            }
            float a = (bounds.Position[axis] - origin) / direction, b = (end[axis] - origin) / direction;
            enter = Math.Max(enter, Math.Min(a, b)); leave = Math.Min(leave, Math.Max(a, b));
            if (enter > leave) return false;
        }
        return true;
    }

    internal bool Crosses(Vector3 a, Vector3 b, Vector3 c, out float u, out float v) {
        u = v = 0;
        var side = b - a;
        var edge = c - a;
        var across = Direction.Cross(edge);
        float det = side.Dot(across);
        if (Math.Abs(det) < .000001f) return false;
        var from = Origin - a;
        u = from.Dot(across) / det;
        if (u < 0 || u > 1) return false;
        var along = from.Cross(side);
        v = Direction.Dot(along) / det;
        return v >= 0 && u + v <= 1 && edge.Dot(along) / det > .00001f;
    }
}
