using Godot;

namespace ChopChopMeow;

/// <summary>World handle for a hull that stays in the water rather than resting on the ground.</summary>
internal sealed class BoatProp : Prop {
    internal readonly BoatModel Hull = new();
    internal static readonly Aabb PickBox = new(new(-.70f, -.19f, BoatShape.Stern), new(1.4f, .76f, BoatShape.Bow - BoatShape.Stern));

    internal BoatProp() {
        Body.AddChild(Hull);
    }

    /// <summary>Floats the hull at the server's place and heading, so its crew sit where the game has them.</summary>
    internal void Sync(Thing boat, double time, float oarsOut, float seaLevel, bool still, float? recovery = null) {
        if (boat.Boat is not BoatState sailing) return;
        Root.Position = new Vector3(boat.X, 0, boat.Y);
        Root.Rotation = new Vector3(0, Mathf.Pi / 2 - sailing.Heading, 0);
        Hull.Float(boat.Pos, sailing.Heading, sailing, time, oarsOut, seaLevel, still, BoatHullPlan.Heel(sailing, recovery));
    }
}
