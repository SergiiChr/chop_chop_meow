using System.Collections.Generic;

namespace ChopChopMeow;

/// <summary>A farm plot's part of Haul: seed from the harvest goes back in, the next sowing is stocked and the harvest and Organic waste go out.</summary>
internal sealed class FarmHaul : PlaceHaul {
    public FarmHaul(World world) : base(world) { }

    public override void Carries(Worker w, Thing farm, ref Carry best) {
        var plot = world.Farms.Crop(farm);
        foreach (var (item, sowing) in plot.Sow) {
            int room = world.Farms.SowRoom(farm, item);
            if (room <= 0) continue;
            if (farm.Output?.Free(item) > 0) Offer(ref best, Bring(farm, farm, item, room, farm.Inventory[item], sowing) with { Box = CarryBox.Output });
            else if (world.SourceFor(item, w.Pos, farm.Id) is Thing source) Offer(ref best, Bring(farm, source, item, room, farm.Inventory[item], sowing));
        }
        if (farm.Output == null) return;
        bool blocked = farm.Progress >= world.Farms.HarvestSeconds && (Farms.Damaged(farm.FarmStage) ? !Farms.WasteFits(farm)
            : farm.FarmStage == FarmStage.Ripe && !world.Farms.YieldFits(farm));
        foreach (var (item, _) in farm.Output.Items) {
            int free = farm.Output.Free(item);
            if (free == 0) continue;
            // When all slots are occupied, taking any stack away can make room for the next harvest or cleanup.
            bool full = blocked || farm.Output.Room(item) < plot.Yield.GetValueOrDefault(item);
            if (Taker(farm, item, free, farm.Output.Object(item)) is (Thing store, int count)) Offer(ref best, TakeOut(farm, store, CarryBox.Output, item, count, full));
            // With no storage for it, spare seed stacks up in the plot's own input slots.
            else if (plot.Sow.ContainsKey(item) && farm.Inventory.SlotRoom(item) > 0)
                Offer(ref best, TakeOut(farm, farm, CarryBox.Output, item, System.Math.Min(free, farm.Inventory.SlotRoom(item)), full));
        }
    }

    public override string Wait(Thing farm) =>
        farm.Inventory.Short(world.Farms.Crop(farm).Sow) is string seed ? world.Phrase("Needs ", world.Data.Name(seed), " in output-enabled storage") : base.Wait(farm);
}
