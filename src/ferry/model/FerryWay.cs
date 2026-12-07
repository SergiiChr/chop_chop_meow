using System;
using Godot;

namespace ChopChopMeow;

/// <summary>How someone gets over one stretch of the way between a landing and their place aboard.</summary>
internal enum FerryStretch {
    /// <summary>Walking a deck: the ferry's, or the Pier's.</summary>
    Deck,
    /// <summary>Walking the ferry's lowered ramp.</summary>
    Ramp,
    /// <summary>Hopping between the ramp's tip and the water off the open shore.</summary>
    Hop,
    /// <summary>Wading between the shore and the ferry.</summary>
    Wade
}

/// <summary>
/// The points someone passes between a landing's gate and their place aboard the ferry landed there, in that order.
/// Boarding follows them from the first to the last, and getting off from the last to the first.
/// </summary>
internal static class FerryWay {
    /// <summary>The most points a way has: off the open shore to a seat in the cabin.</summary>
    internal const int Longest = 6;

    /// <summary>Whether a worker's place aboard is a seat in the cabin rather than a spot on deck.</summary>
    internal static bool InCabin(int spot) => spot >= FerryPlan.DeckSpots.Length;

    /// <summary>The place on the ferry's plan of a worker's spot or seat, or of a cart's place in its lane.</summary>
    internal static Vector2 Place(bool cart, int spot) =>
        cart ? FerryPlan.CartSpots[Math.Clamp(spot, 0, FerryPlan.CartSpots.Length - 1)]
        : InCabin(spot) ? FerryPlan.Inside(FerryPlan.Row(spot)) : FerryPlan.DeckSpots[spot];

    /// <summary>How far from the ferry's middle someone crosses the ramp: a cart in its lane, a walker in theirs.</summary>
    internal static float Lane(bool atPier, bool cart, int spot) => cart ? FerryPlan.CartLane : FerryPlan.Lane(atPier, spot);

    /// <summary>
    /// Fills <paramref name="way"/> with the points from the gate to the place aboard, and returns how many there are.
    /// At a Pier walkers keep to their row all the way, so two cross the ramp side by side.
    /// </summary>
    internal static int Fill(Span<Vector2> way, FerryLanding landing, bool cart, int spot) {
        Vector2 dock = landing.Dock, bow = landing.Bow;
        float lane = Lane(landing.AtPier, cart, spot);
        var tip = FerryPlan.ToWorld(dock, bow, FerryPlan.RampTip(lane));
        int count = 0;
        way[count++] = landing.AtPier ? landing.Gate + bow.Orthogonal() * lane : landing.Gate;
        if (!landing.AtPier) way[count++] = tip - landing.Seaward * FerryLanding.Hop;
        way[count++] = tip;
        way[count++] = FerryPlan.ToWorld(dock, bow, FerryPlan.RampTop(lane));
        if (!cart && InCabin(spot)) way[count++] = FerryPlan.ToWorld(dock, bow, FerryPlan.Door);
        way[count++] = FerryPlan.ToWorld(dock, bow, Place(cart, spot));
        return count;
    }

    /// <summary>How the stretch between point <paramref name="from"/> of a way and the next one is crossed.</summary>
    internal static FerryStretch Stretch(bool atPier, int from) => atPier
        ? from == 1 ? FerryStretch.Ramp : FerryStretch.Deck
        : from switch { 0 => FerryStretch.Wade, 1 => FerryStretch.Hop, 2 => FerryStretch.Ramp, _ => FerryStretch.Deck };
}
