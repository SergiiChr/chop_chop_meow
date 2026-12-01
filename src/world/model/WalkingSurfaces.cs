using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Reports an absolute walking height or leaves the ground at a point untouched.</summary>
internal interface IWalkingSurface {
    /// <summary>Also reports whether the point is within two metres of the surface, for stride and edge probes.</summary>
    float? HeightAt(Vector2 at, out bool nearby);

    /// <summary>The object whose solid footprint the reported walking surface replaces at this point, if any.</summary>
    Thing? OwnerAt(Vector2 at) => null;
}

/// <summary>Combines the surfaces added to a world, independently of what built or drew them.</summary>
internal sealed class WalkingSurfaces {
    private readonly List<IWalkingSurface> surfaces = new();

    internal void Add(IWalkingSurface surface) => surfaces.Add(surface);
    internal void Remove(IWalkingSurface surface) => surfaces.Remove(surface);

    internal float? HeightAt(Vector2 at, out bool nearby) => TopAt(at, out nearby, out _);

    internal bool BelongsTo(Thing thing, Vector2 at) =>
        TopAt(at, out _, out var surface) != null && surface?.OwnerAt(at) == thing;

    private float? TopAt(Vector2 at, out bool nearby, out IWalkingSurface? provider) {
        float? top = null;
        provider = null;
        nearby = false;
        foreach (var surface in surfaces) {
            float? height = surface.HeightAt(at, out bool near);
            nearby |= near;
            if (height is float y && (top == null || y > top.Value)) { top = y; provider = surface; }
        }
        return top;
    }
}
