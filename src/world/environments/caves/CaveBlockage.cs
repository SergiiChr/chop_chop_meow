using Godot;

namespace ChopChopMeow;

/// <summary>The stone deposit across the far exit, shared by everyone mining it.</summary>
public static class CaveBlockage {
    public const int Stone = 100;
    public const float Along = 1.8f;
    public const float CollapseSeconds = 1.4f;
    public static Vector3 At => ValleyCaves.OnFloor(ValleyCaves.FarSide, ValleyCaves.FarSideBack, Along, 0, .75f);
    public static bool Is(Thing thing) => thing.Kind == ThingKind.Stone && thing.CaveFloor != null;
}
