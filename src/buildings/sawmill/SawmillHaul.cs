namespace ChopChopMeow;

/// <summary>Brings Coal and vessels of water and takes the Wood planks off the outfeed.</summary>
internal sealed class SawmillHaul(World world) : PlaceHaul(world) {
    public override void Carries(Worker worker, Thing mill, ref Carry best) {
        var stock = mill.Inventory;
        int room = stock.SlotRoom(Sawmill.Coal);
        if (room > 0 && world.SourceFor(Sawmill.Coal, worker.Pos, mill.Id) is Thing coal)
            Offer(ref best, Bring(mill, coal, Sawmill.Coal, room, stock[Sawmill.Coal], 1));
        room = stock.SlotRoom(Water.Liquid);
        if (room > 0 && world.Data.VesselFor(Water.Liquid) is VesselDef carrier &&
            world.LiquidSource(carrier, worker.Pos) is (string filled, Thing holder)) {
            int liters = Vessels.LitersIn(holder.Inventory, filled);
            Offer(ref best, Bring(mill, holder, filled, (room + liters - 1) / liters, stock[Water.Liquid], 2));
        }
        int planks = stock.Free(Sawmill.Planks);
        if (planks > 0 && Taker(mill, Sawmill.Planks, planks, null) is (Thing store, int count))
            Offer(ref best, TakeOut(mill, store, CarryBox.Inventory, Sawmill.Planks, count, stock.SlotRoom(Sawmill.Planks) < mill.Sawmill!.Planks));
    }
}
