using Godot;

namespace ChopChopMeow;

/// <summary>World handle for a hull that stays in the water rather than resting on the ground.</summary>
internal sealed class BoatProp : Prop {
    internal readonly BoatModel Hull = new();
    internal readonly LocalClock CrewClock = new(.16f);
    private readonly LocalClock east = new(.6f), south = new(.6f), turn = new(.4f);
    private float heel;
    private bool shown;
    internal static readonly Aabb PickBox = new(new(-.70f, -.19f, BoatShape.Stern), new(1.4f, .76f, BoatShape.Bow - BoatShape.Stern));

    internal BoatProp() {
        Body.AddChild(Hull);
    }

    internal void Sync(Boats boats, Thing boat, float dt, float time, bool remote, bool occupied, float oarsOut, float seaLevel, bool still, float? recovery = null) {
        if (boat.Boat is not BoatState sailing) return;
        bool glide = remote && (sailing.LaunchLeft > 0 || sailing.PierId == 0 && (occupied || Boats.Drifting(boat)));
        float x = glide ? east.Follow(boat.X, time, dt) : east.Set(boat.X, time);
        float z = glide ? south.Follow(boat.Y, time, dt) : south.Set(boat.Y, time);
        float heading = glide ? turn.Follow(sailing.Heading, time, dt) : turn.Set(sailing.Heading, time);
        // Between two server updates the predicted hull can reach the deck before the server says it stopped.
        if (glide && !boats.DeckAllows(boat, new Vector2(x, z), Vector2.FromAngle(heading))) {
            x = east.Set(boat.X, time);
            z = south.Set(boat.Y, time);
            heading = turn.Set(sailing.Heading, time);
        }
        Root.Position = new Vector3(x, 0, z);
        Root.Rotation = new Vector3(0, Mathf.Pi / 2 - heading, 0);
        float targetHeel = recovery is float share ? Mathf.Pi * (1 - Mathf.SmoothStep(0, .35f, share))
            : sailing.Overturned ? Mathf.Pi : 2.6f * Mathf.SmoothStep(2.5f, BoatState.OverturnSeconds, sailing.RoughSeconds);
        heel = !shown || recovery != null ? targetHeel : Mathf.MoveToward(heel, targetHeel, dt * 5);
        shown = true;
        Hull.Float(new Vector2(x, z), heading, sailing, dt, oarsOut, seaLevel, still, heel);
    }
}
