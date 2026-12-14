using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The chest, rump and shoulders a tool, pellet or pointer can meet on a valley deer.</summary>
internal static class DeerBody {
    internal const float ChestHeight = .87f;
    internal readonly record struct Section(float Along, float Height, float Radius);
    private static readonly Section[] Standing = [new(-.37f, ChestHeight, .22f), new(0, ChestHeight, .25f),
        new(.27f, .94f, .23f), new(.5f, 1.13f, .15f), new(.64f, 1.32f, .12f)];
    private static readonly Section[] Charging = [new(-.37f, .92f, .22f), new(0, .82f, .25f),
        new(.32f, .76f, .23f), new(.69f, .89f, .17f)];
    private static readonly Section[] Downed = [new(-.37f, .19f, .22f), new(0, .19f, .25f), new(.38f, .18f, .21f)];

    internal static ReadOnlySpan<Section> Sections(DeerActivity activity) => activity switch {
        DeerActivity.ChargeWarning or DeerActivity.Charging => Charging,
        DeerActivity.Downed => Downed,
        _ => Standing,
    };

    /// <summary>The first distance along a unit ray where it enters the body.</summary>
    internal static bool Meets(Vector3 origin, Vector3 direction, Vector2 pos, float ground, float heading,
        DeerActivity activity, ref float reach) {
        bool hit = false;
        var forward = Vector2.FromAngle(heading);
        foreach (var section in Sections(activity)) {
            var center = WorldView.To3(pos + forward * section.Along, ground + section.Height);
            var offset = center - origin;
            float along = offset.Dot(direction);
            float halfSquared = section.Radius * section.Radius - (offset.LengthSquared() - along * along);
            if (halfSquared < 0) continue;
            float half = MathF.Sqrt(halfSquared);
            float near = Math.Max(0, along - half);
            if (along + half < 0 || near >= reach) continue;
            reach = near;
            hit = true;
        }
        return hit;
    }
}
