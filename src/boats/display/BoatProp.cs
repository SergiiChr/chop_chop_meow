using Godot;

namespace ChopChopMeow;

/// <summary>World handle for a hull that stays in the water rather than resting on the ground.</summary>
internal sealed class BoatProp : Prop {
    internal readonly BoatModel Hull = new();
    private readonly LocalClock east = new(.6f), south = new(.6f), turn = new(.4f);
    internal static readonly Aabb PickBox = new(new(-.70f, -.19f, BoatShape.Stern), new(1.4f, .76f, BoatShape.Bow - BoatShape.Stern));

    internal BoatProp() {
        Body.AddChild(Hull);
    }

    internal Vector2 Seat(int seat) {
        var point = Hull.GlobalTransform * new Vector3(0, BoatShape.FloorTop, seat == 0 ? BoatShape.RowerZ : BoatShape.PassengerZ);
        return new Vector2(point.X, point.Z);
    }

    internal void Sync(Thing boat, float dt, float time, bool remote, bool rower, float seaLevel, bool still) {
        if (boat.Boat is not BoatState sailing) return;
        bool glide = remote && sailing.PierId == 0 && rower;
        float x = glide ? east.Follow(boat.X, time, dt) : east.Set(boat.X, time);
        float z = glide ? south.Follow(boat.Y, time, dt) : south.Set(boat.Y, time);
        float heading = glide ? turn.Follow(sailing.Heading, time, dt) : turn.Set(sailing.Heading, time);
        Root.Position = new Vector3(x, 0, z);
        Root.Rotation = new Vector3(0, Mathf.Pi / 2 - heading, 0);
        Hull.Float(new Vector2(x, z), heading, sailing.Thrust, sailing.Helm, dt, rower, seaLevel, still);
    }
}
