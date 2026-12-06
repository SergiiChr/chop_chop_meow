using Godot;

namespace ChopChopMeow;

/// <summary>Brings charges from storage to the marked spots, and later stone bricks and sand to the lining site.</summary>
internal sealed class TunnelHaul(World world) : PlaceHaul(world) {
    public override void Carries(Worker w, Thing site, ref Carry best) {
        if (site.TunnelStage == TunnelStage.RigExplosives) {
            if (world.SourceFor(Explosives.Item, w.Pos) is Thing store && NextSpot(world, w, store.Pos) is Thing spot) {
                var carry = Bring(site, store, Explosives.Item, 1, 0, 1);
                carry.To = spot;
                Offer(ref best, carry);
            }
            return;
        }
        foreach (var (item, wanted) in TunnelProject.Materials) {
            if (item == Water.Liquid) continue;
            int need = world.Tunnel.Need(site, item);
            if (need > 0 && world.SourceFor(item, w.Pos, site.Id) is Thing source)
                Offer(ref best, Bring(site, source, item, need, wanted - need, wanted));
        }
    }

    /// <summary>The nearest empty spot without another hauler already fetching or carrying its charge.</summary>
    internal static Thing? NextSpot(World world, Worker worker, Vector2 from) {
        Thing? next = null;
        float nearest = float.MaxValue;
        foreach (var spot in world.ThingsOf(ThingKind.TunnelSpot)) {
            float distance = from.DistanceSquaredTo(spot.Pos);
            if (spot.Remaining != 0 || distance >= nearest) continue;
            bool claimed = false;
            foreach (var other in world.Workers) {
                if (other == worker || !world.OnDuty(other) || other.WageDebt > 0 || other.Away > 0 || other.Commute > 0) continue;
                if (other.Plan.To == spot || other.Destination == spot.Id && other.Bag.Free(Explosives.Item) > 0) {
                    claimed = true;
                    break;
                }
            }
            if (!claimed) { nearest = distance; next = spot; }
        }
        return next;
    }

    public override string Wait(Thing site) => site.TunnelStage switch {
        TunnelStage.RigExplosives when world.ThingsOf(ThingKind.TunnelFuse).Count > 0 => "All explosive spots are supplied",
        TunnelStage.RigExplosives => "Waiting for an available charge or marked spot",
        TunnelStage.SupplyMaterials => "Waiting for lining materials in storage",
        _ => "The tunnel needs no deliveries now"
    };
}
