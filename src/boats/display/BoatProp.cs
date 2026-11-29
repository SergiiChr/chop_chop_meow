using Godot;

namespace ChopChopMeow;

/// <summary>World handle for a hull that stays in the water rather than resting on the ground.</summary>
internal sealed class BoatProp : Prop {
    internal readonly BoatModel Hull = new();
    internal static readonly Aabb PickBox = new(new(-.70f, -.19f, BoatShape.Stern), new(1.4f, .76f, BoatShape.Bow - BoatShape.Stern));

    internal BoatProp() {
        Body.AddChild(Hull);
    }

    internal void Sync(Thing boat, float dt, bool rower, float seaLevel, bool still) {
        if (boat.Boat is not BoatState sailing) return;
        Root.Rotation = new Vector3(0, Mathf.Pi / 2 - sailing.Heading, 0);
        Hull.Float(boat.Pos, sailing.Heading, sailing.Thrust, sailing.Helm, dt, rower, seaLevel, still);
    }
}
