namespace ChopChopMeow;

/// <summary>Plants berry bushes and advances their first fruit and later harvests.</summary>
internal static class BerryPlanting {
    private const int BerriesNeeded = 10, FertilizerNeeded = 1, DaysToFirstFruit = 2;
    private const string Berries = "berries", Fertilizer = "fertilizer";

    /// <summary>Plants in a fixture using a hole in reach, the planting supplies and water from a carried vessel.</summary>
    internal static Thing? Plant(World world, Thing hole, string waterVessel, int waterNeeded) {
        if (world.Remote || world.Busy() || hole.Kind != ThingKind.Hole || hole.CaveFloor != null ||
            world.Find(hole.Id) != hole || !world.Reaches(hole) || waterNeeded <= 0) return null;
        var bag = world.S.Backpack;
        if (bag.Free(Berries) < BerriesNeeded || bag.Free(Fertilizer) < FertilizerNeeded ||
            bag.Free(waterVessel) == 0 || Vessels.LiquidIn(bag.Object(waterVessel)) != Water.Liquid) return null;
        int water = Vessels.LitersIn(bag, waterVessel);
        if (water < waterNeeded || world.SetFill(bag, waterVessel, Water.Liquid, water - waterNeeded) == null) return null;

        bag.Remove(Berries, BerriesNeeded);
        bag.Remove(Fertilizer, FertilizerNeeded);
        world.S.Things.Remove(hole);
        var bush = world.Add(ThingKind.Berries, hole.Pos);
        bush.FirstBerryFruitAt = world.Time + DaysToFirstFruit * world.Data.DaySeconds;
        return bush;
    }

    internal static bool Valid(Thing thing) => thing.FirstBerryFruitAt == 0 || (
        thing.Kind == ThingKind.Berries && thing.CaveFloor == null && thing.Remaining == 0 && thing.Regrow == 0 &&
        float.IsFinite(thing.FirstBerryFruitAt) && thing.FirstBerryFruitAt > 0);

    internal static void Tick(World world) {
        float now = world.Time;
        bool canGrow = world.BerriesCanRegrow;
        foreach (var bush in world.ThingsOf(ThingKind.Berries)) {
            if (bush.FirstBerryFruitAt > 0) {
                if (!canGrow || now < bush.FirstBerryFruitAt) continue;
                bush.FirstBerryFruitAt = 0;
                bush.Remaining = World.BushBerries;
            } else if (bush.Remaining < World.BushBerries) {
                // Start the timer at the first pick. If it comes due in winter, the bush refills in spring.
                if (bush.Regrow == 0) bush.Regrow = now + world.Data.BerryRegrowSeconds;
                else if (canGrow && now >= bush.Regrow) { bush.Regrow = 0; bush.Remaining = World.BushBerries; }
            }
        }
    }
}
