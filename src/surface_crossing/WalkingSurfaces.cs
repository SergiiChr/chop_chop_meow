using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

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
