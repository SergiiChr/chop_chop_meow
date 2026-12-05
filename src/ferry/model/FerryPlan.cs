using Godot;

namespace ChopChopMeow;

/// <summary>The plan of the ferry's hull, deck and ramp, shared by its model, its passengers and the room it takes on the water.</summary>
internal static class FerryPlan {
    // Axes run from stern to bow and right across, as a boat's do. The bow carries the ramp and faces the landing.
    internal const float HalfLength = 4.2f, HalfBeam = 1.5f;
    /// <summary>Metres the deck stands above the water.</summary>
    internal const float Freeboard = .4f;
    internal const float RampLength = 1.6f, RampHalfWidth = 1.2f;
    /// <summary>Where the cabin's front wall stands, its half width and its height above the deck.</summary>
    internal const float CabinFront = -2.3f, CabinHalfWidth = 1.25f, CabinHeight = 1.9f;
    /// <summary>How far from the middle people walk along the deck, carts roll along it and passengers stand at the rail.</summary>
    internal const float WalkLane = .15f, CartLane = -.75f, StandRow = 1.02f;
    internal static readonly Vector2 Door = new(CabinFront, WalkLane), Inside = new(CabinFront - .8f, WalkLane);
    /// <summary>Where the first workers aboard stand on deck, from the bow back; the rest sit in the cabin.</summary>
    internal static readonly Vector2[] DeckSpots = [
        new(3.3f, StandRow), new(2.3f, StandRow), new(1.3f, StandRow), new(.3f, StandRow), new(-.7f, StandRow), new(-1.7f, StandRow)
    ];
    /// <summary>Where carts stand, from the bow back.</summary>
    internal static readonly Vector2[] CartSpots = [new(2.6f, CartLane), new(.3f, CartLane)];
    /// <summary>The top of the ramp at the bow and its tip on the landing, in a walker's lane or a cart's.</summary>
    internal static Vector2 RampTop(bool cart) => new(HalfLength, cart ? CartLane : WalkLane);
    internal static Vector2 RampTip(bool cart) => new(HalfLength + RampLength, cart ? CartLane : WalkLane);
    /// <summary>Metres from its middle the hull and its lowered ramp reach.</summary>
    internal const float Reach = HalfLength + RampLength;

    /// <summary>Where a point of the plan lies in the world for a ferry at <paramref name="at"/> whose bow points along <paramref name="bow"/>.</summary>
    internal static Vector2 ToWorld(Vector2 at, Vector2 bow, Vector2 plan) => at + bow * plan.X + bow.Orthogonal() * plan.Y;
    /// <summary>Where a point of the world lies on the plan of that ferry.</summary>
    internal static Vector2 ToPlan(Vector2 at, Vector2 bow, Vector2 point) => new((point - at).Dot(bow), (point - at).Dot(bow.Orthogonal()));

    /// <summary>Whether a point on the plan is over the hull or its lowered ramp, with <paramref name="margin"/> metres to spare.</summary>
    internal static bool Covers(Vector2 plan, float margin) =>
        plan.X > -HalfLength - margin && plan.X < Reach + margin && Mathf.Abs(plan.Y) < HalfBeam + margin;
}
