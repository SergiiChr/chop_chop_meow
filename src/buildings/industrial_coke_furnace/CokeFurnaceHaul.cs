namespace ChopChopMeow;

/// <summary>Brings stock and Coke to the furnace and takes small castings and Steel waste to storage.</summary>
internal sealed class CokeFurnaceHaul(World world) : PlaceHaul(world) {
    public override void Carries(Worker worker, Thing furnace, ref Carry best) {
        var pattern = world.CokeFurnace.Pattern(furnace);
        Stock(worker, furnace, IndustrialCokeFurnace.SteelBar, pattern.SteelBars, ref best);
        Stock(worker, furnace, BeehiveCokeOven.Coke, pattern.Coke, ref best);
        foreach (var (item, _) in furnace.Inventory.Items) {
            if (IndustrialCokeFurnace.Takes(item)) continue;
            int free = furnace.Inventory.Free(item);
            if (free > 0 && Taker(furnace, item, free, furnace.Inventory.Object(item)) is (Thing store, int count))
                Offer(ref best, TakeOut(furnace, store, CarryBox.Inventory, item, count, furnace.Inventory.SlotRoom(item) == 0));
        }
    }

    private void Stock(Worker worker, Thing furnace, string item, int batch, ref Carry best) {
        int room = furnace.Inventory.SlotRoom(item);
        if (room > 0 && world.SourceFor(item, worker.Pos, furnace.Id) is Thing source)
            Offer(ref best, Bring(furnace, source, item, room, furnace.Inventory[item], batch));
    }
}
