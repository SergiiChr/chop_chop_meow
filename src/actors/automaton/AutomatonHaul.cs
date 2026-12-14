using Godot;

namespace ChopChopMeow;

/// <summary>A maintainer brings stored Coal and fresh water to an Automaton waiting at its resting point.</summary>
internal sealed class AutomatonHaul(World world) : PlaceHaul(world) {
    public override void Carries(Worker w, Thing place, ref Carry best) {
        if (Automatons.AtRest(place)) OfferSteamSupplies(w, place, place.Automaton!.Supplies, ref best);
    }

    /// <summary>Routes the maintainer to clear ground beside the Automaton’s wide footprint.</summary>
    internal static Vector2 SupplyStand(World world, Thing actor, Vector2 from) {
        float radius = Automatons.Clearance + CaveMap.BodyRadius + .12f;
        float nearest = float.PositiveInfinity;
        var stand = actor.Pos;
        for (int side = 0; side < 8; side++) {
            var spot = actor.Pos + Vector2.FromAngle(side * Mathf.Pi / 4) * radius;
            float distance = from.DistanceSquaredTo(spot);
            if (distance >= nearest || !world.CanStandDry(spot)) continue;
            stand = spot;
            nearest = distance;
        }
        return stand;
    }

    public override string Wait(Thing place) {
        if (place.Automaton?.RestingPoint == null) return "Waiting for a resting point";
        if (!Automatons.AtRest(place)) return "Waiting for the Automaton at its resting point";
        return "Waiting for room or supplies for the Automaton";
    }
}
