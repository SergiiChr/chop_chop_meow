using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>A crafting station's part of the Haul job: it brings inputs and fuel and carries out what is made and what the recipe no longer uses.</summary>
internal sealed class StationHaul : PlaceHaul {
    public StationHaul(World world) : base(world) { }

    public override void Carries(Worker w, Thing t, ref Carry best) {
        var data = world.Data;
        RecipeDef? recipe = data.Recipes.GetValueOrDefault(t.Recipe);
        bool outputBlocked = recipe != null && !recipe.OutputFits(t.Inventory);
        foreach (var (item, _) in t.Inventory.Items) {
            int free = t.Inventory.Free(item);
            if (free == 0 || world.Pending(t, item)) continue;
            // What another recipe left keeps the station from starting a batch, so it leaves as a full output does.
            bool full = recipe != null && (!recipe.Makes(item) || outputBlocked);
            if (data.VesselFor(item) is VesselDef v) {
                // A liquid leaves in vessels with room for it, which the hauler brings, fills here and stores.
                var filled = world.FullVessel(v);
                if (world.DepositFor(filled.Key, t.Pos, t.Id, filled) == null || RoomySource(v, w.Pos) is not (string roomy, Thing holder)) continue;
                Offer(ref best, new Carry { Place = t, From = holder, To = t, Item = roomy, Count = (free + v.Capacity - 1) / v.Capacity, Fill = (t, item), Rule = full ? 2 : 4, Order = -free });
            } else if (Taker(t, item, free, t.Inventory.Object(item)) is (Thing store, int count)) Offer(ref best, TakeOut(t, store, CarryBox.Inventory, item, count, full));
        }
        if (recipe == null) return;
        foreach (var (input, batch) in recipe.Inputs) {
            int have = t.Inventory[input], room = t.Inventory.SlotRoom(input);
            if (room <= 0) continue;
            // A liquid comes in filled vessels, or a bucket the hauler fills at the station that made the jam.
            if (data.VesselFor(input) is VesselDef carrier) {
                if (world.LiquidSource(carrier, w.Pos) is (string filled, Thing holder)) Offer(ref best, Bring(t, holder, filled, (room + Vessels.LitersIn(holder.Inventory, filled) - 1) / Vessels.LitersIn(holder.Inventory, filled), have, batch));
                else if (input == BerryJam.Liquid && data.VesselOf(Bucket.Item, input) is VesselDef bucket
                    && world.SourceForItem(input, w.Pos, t.Id, ThingKind.Cooktable) is (Thing liquidSource, _)
                    && world.RoomAfterIncomingLiquid(t, input, room) > 0
                    && world.NearestFill(bucket, 0, 0, w.Pos, preferToolStations: true) is (string empty, Thing bucketSource))
                    Offer(ref best, Bring(t, bucketSource, empty, 1, have, batch) with { Fill = (liquidSource, input) });
            } else if (world.SourceFor(input, w.Pos, t.Id) is Thing source) Offer(ref best, Bring(t, source, input, room + FuelRoom(t, input), have, batch));
        }
        if (t.SteamPress?.Supplies is Inventory supplies) {
            string coal = SteamEngineSlot.Coal;
            int coalRoom = supplies.SlotRoom(coal), waterRoom = supplies.SlotRoom(Water.Liquid);
            if (coalRoom > 0 && world.SourceFor(coal, w.Pos, t.Id) is Thing fuelSource)
                Offer(ref best, Bring(t, fuelSource, coal, coalRoom, supplies[coal], 1) with { Fuel = true });
            if (waterRoom > 0 && data.VesselFor(Water.Liquid) is VesselDef vessel && world.LiquidSource(vessel, w.Pos) is (string vesselItem, Thing waterSource)) {
                int liters = Vessels.LitersIn(waterSource.Inventory, vesselItem);
                Offer(ref best, Bring(t, waterSource, vesselItem, (waterRoom + liters - 1) / liters, supplies[Water.Liquid], 1) with { Fuel = true });
            }
        }
        if (recipe.Fuels.Count == 0 || t.Burner is not Inventory burner) return;
        if (burner.First() is string held && world.FuelOf(t) == null) {
            // Fuel the recipe does not burn leaves the fuel slot, so the right one can go in.
            if (!t.Processing && Taker(t, held, burner.Free(held), burner.Object(held)) is (Thing store, int count)) Offer(ref best, new Carry { Place = t, From = t, To = store, Box = CarryBox.Burner, Item = held, Count = count, Rule = 1 });
        } else if (WantsFire(t, recipe) && FuelSource(t, w.Pos) is (string fuel, Thing from))
            Offer(ref best, Bring(t, from, fuel, burner.Room(fuel) + (recipe.Inputs.ContainsKey(fuel) ? Math.Max(0, t.Inventory.SlotRoom(fuel)) : 0), burner[fuel], StationFuel.Units(recipe, fuel)) with { Fuel = true });
    }

    public override string Wait(Thing place) {
        if (!world.Data.Recipes.ContainsKey(place.Recipe)) return "Nothing queued or set to produce";
        if (!place.Processing && place.Inventory.Short(world.BatchCost(place)) is string input) return world.Phrase("Needs ", world.Data.Name(input), " in output-enabled storage");
        return base.Wait(place);
    }

    /// <summary>The room a station's fuel slot has for an input that its recipe also burns; a load of it is shared between the two slots.</summary>
    private int FuelRoom(Thing t, string input) => t.Burner is Inventory burner && world.FuelTakes(t, input) ? burner.Room(input) : 0;

    /// <summary>Stocked fuel burns away even while a station is idle, so haulers leave it in storage until there is a batch to make.</summary>
    private bool WantsFire(Thing t, RecipeDef recipe) => t.Processing || world.InputsReady(t, recipe) && recipe.OutputFits(t.Inventory);

    /// <summary>The nearest storage with vessels that have room for a liquid, emptiest first, and that vessel; or null.</summary>
    private (string Item, Thing Source)? RoomySource(VesselDef v, Vector2 from) => world.NearestFill(v, 0, v.Capacity - 1, from);

    /// <summary>
    /// The fuel a hauler brings a station and where from: more of what its fuel slot burns,
    /// or for an empty slot the first fuel the recipe burns that storage gives out.
    /// </summary>
    private (string Fuel, Thing Source)? FuelSource(Thing t, Vector2 from) {
        if (t.Burner is not Inventory burner) return null;
        if (burner.First() is string held) return world.FuelOf(t) == held && world.SourceFor(held, from, t.Id) is Thing source ? (held, source) : null;
        // One pass over storage: the first fuel in the recipe's order that any of it gives out, from the nearest that does.
        var fuels = world.Fuels(t);
        Thing? best = null; int rank = fuels.Count; float nearest = 0;
        foreach (var kind in World.Stores)
            foreach (var s in world.ThingsOf(kind))
                for (int i = 0; i < fuels.Count && i <= rank; i++) {
                    if (s.CaveFloor != null || s.Inventory.Free(fuels[i]) <= 0 || !s.Inventory.AllowsWithdrawal(fuels[i])) continue;
                    float distance = s.Pos.DistanceSquaredTo(from);
                    if (i < rank || distance < nearest) { best = s; rank = i; nearest = distance; }
                    break;
                }
        return best == null ? null : (fuels[rank], best);
    }
}
