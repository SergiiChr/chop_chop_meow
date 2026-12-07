using Godot;

namespace ChopChopMeow;

/// <summary>
/// Where a ferry lands: the end of a Pier's finger, or a stretch of open shore it stops short of.
/// </summary>
/// <param name="Id">The Pier's id, or <see cref="Ferries.Shore"/>.</param>
/// <param name="Gate">Where travellers wait for the ferry and step back onto ground they can walk.</param>
/// <param name="RampTip">Where the tip of the lowered ramp rests: on the Pier's deck, or on the water short of the shore.</param>
/// <param name="Seaward">The unit step from the landing straight out to the ferry.</param>
internal readonly record struct FerryLanding(int Id, Vector2 Gate, Vector2 RampTip, Vector2 Seaward) {
    /// <summary>Metres from the low-tide edge of the shore the ramp's tip stops at without a Pier.</summary>
    internal const float StandOff = 4;
    /// <summary>Metres the ramp's tip rests in from the end of a Pier's finger, and how far in from there travellers wait.</summary>
    private const float RampOverlap = .3f, PierQueue = 1.5f;
    /// <summary>Metres past the ramp's tip a traveller lands in the water, having hopped off it.</summary>
    internal const float Hop = .8f;

    internal bool AtPier => Id != Ferries.Shore;
    /// <summary>The ferry's middle when it lies at the landing.</summary>
    internal Vector2 Dock => RampTip + Seaward * FerryPlan.Reach;
    /// <summary>The way a landed ferry's bow points.</summary>
    internal Vector2 Bow => -Seaward;

    /// <summary>The landing at the end of the finger of a Pier anchored at a point of the shore and turned to face the sea.</summary>
    internal static FerryLanding AtFinger(int id, Vector2 anchor, float rotation) {
        float middle = PierSite.Finger.GetCenter().X, end = PierSite.Finger.End.Y;
        return new FerryLanding(id, anchor + new Vector2(middle, end - RampOverlap - PierQueue).Rotated(rotation),
            anchor + new Vector2(middle, end - RampOverlap).Rotated(rotation), new Vector2(0, 1).Rotated(rotation));
    }

    internal static FerryLanding At(Thing pier) => AtFinger(pier.Id, pier.Pos, pier.Rotation);

    /// <summary>The landing off a point on the low-tide edge of the shore that faces the sea at <paramref name="rotation"/>.</summary>
    internal static FerryLanding OffShore(Vector2 edge, float rotation) {
        var seaward = new Vector2(0, 1).Rotated(rotation);
        return new FerryLanding(Ferries.Shore, edge - seaward * .5f, edge + seaward * StandOff, seaward);
    }
}
