using Godot;

namespace ChopChopMeow;

/// <summary>The dimensions and weight of a whole Log or Steel beam, on the ground, in hands or on a cart.</summary>
public readonly record struct HeavyLoad(int Weight, float Length, float Width, float Height) {
    private static readonly HeavyLoad Log = new(2, 2.8f, .32f, .32f);
    private static readonly HeavyLoad SteelBeam = new(2, 3.2f, .26f, .30f);

    public static HeavyLoad? Of(ThingKind kind) => kind switch {
        ThingKind.Log => Log,
        ThingKind.SteelBeam => SteelBeam,
        _ => null
    };

    public float HalfLength => Length * .5f;
    public float CarrierDistance => HalfLength + .37f;
    internal Vector2 End(Vector2 center, float angle, bool far) => center + Vector2.FromAngle(angle) * (far ? CarrierDistance : -CarrierDistance);
    internal static bool Valid(Thing thing) => Of(thing.Kind) == null || (thing.Pos.IsFinite() && float.IsFinite(thing.Rotation) &&
        thing.CaveFloor == null && thing.Remaining > 0 && (thing.Kind != ThingKind.SteelBeam || thing.Remaining == 1));
}
