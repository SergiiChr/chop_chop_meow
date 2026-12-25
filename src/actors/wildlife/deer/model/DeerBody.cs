using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The chest, rump and shoulders a tool, pellet or pointer can meet on a valley deer.</summary>
internal static class DeerBody {
    internal const float ChestHeight = .95f;
    internal const float HindSize = .92f;
    internal readonly record struct Section(float Along, float Height, float Radius);
    private static readonly Section[] Standing = [new(-.43f, ChestHeight, .25f), new(0, ChestHeight, .27f),
        new(.28f, .96f, .25f), new(.4f, 1.24f, .16f), new(.62f, 1.48f, .16f)];
    private static readonly Section[] Charging = [new(-.43f, 1.02f, .25f), new(0, .91f, .27f),
        new(.33f, .85f, .24f), new(.87f, 1.10f, .18f)];
    private static readonly Section[] Downed = [new(-.43f, .26f, .25f), new(0, .26f, .27f), new(.38f, .25f, .23f)];

    internal static ReadOnlySpan<Section> Sections(DeerActivity activity) => activity switch {
        DeerActivity.ChargeWarning or DeerActivity.Charging => Charging,
        DeerActivity.Downed => Downed,
        _ => Standing,
    };

    /// <summary>The first distance along a unit ray where it enters the body.</summary>
    internal static bool Meets(Vector3 origin, Vector3 direction, Vector2 pos, float ground, float heading,
        ValleyDeer deer, ref float reach) {
        bool hit = false;
        float size = deer.Antlers ? 1 : HindSize;
        var forward = Vector2.FromAngle(heading);
        foreach (var section in Sections(deer.Activity)) {
            var center = WorldView.To3(pos + forward * (section.Along * size), ground + section.Height * size);
            var offset = center - origin;
            float along = offset.Dot(direction);
            float radius = section.Radius * size;
            float halfSquared = radius * radius - (offset.LengthSquared() - along * along);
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
