using Godot;

namespace ChopChopMeow;

/// <summary>Reports an absolute walking height or leaves the ground at a point untouched.</summary>
internal interface IWalkingSurface {
    /// <summary>Also reports whether the point is within two metres of the surface, for stride and edge probes.</summary>
    float? HeightAt(Vector2 at, out bool nearby);

    /// <summary>The object whose solid footprint the reported walking surface replaces at this point, if any.</summary>
    Thing? OwnerAt(Vector2 at) => null;
}
