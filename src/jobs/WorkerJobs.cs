using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// How a worker goes through their jobs.
/// The list is read from the top: the first job that can be done is done for one round, then the list is read again.
/// A round is a delivery, a crafted batch or another unit of the job's work.
/// </summary>
public sealed partial class World {
    private void WorkJobs(Worker w, float dt) {
        if (w.CanningHaulTarget != 0 && w.Bag.Count == 0) Emptied(w);
        if (tunnelJobs.DeliverStone(w, dt)) return;
        if (w.MineSupportFor != 0 && Mines.CarrySupport(w, dt)) return;
        // A load nothing takes stays in hand, its status kept as what holds the worker up, while they do the jobs that need no hands.
        if (w.Bag.Count > 0 && !w.Loading && Deliver(w, dt)) return;
        string? held = w.Bag.Count > 0 && !w.Loading ? w.Status : null;
        if (w.InHand is JobEntry doing) {
            if (w.Jobs.Contains(doing) && Rounds(doing) == w.Mark && !(held != null && NeedsHands(doing)) && Do(w, doing, dt)) return;
            w.InHand = null;
        }
        w.Plan = default;
        w.WaterWalk = null;
        // A gatherer with no spot left carries off what they picked so far.
        if (w.Loading) {
            w.Loading = false;
            if (w.Bag.Count > 0 && Deliver(w, dt)) return;
            held = w.Bag.Count > 0 ? w.Status : null;
        }
        // With nothing to do, the list is read again a few times a second rather than on every tick.
        if (S.Time < w.ReadAgain) { Idle(w, held ?? w.Lacking, dt); return; }
        string? lacking = null;
        foreach (var entry in w.Jobs) {
            if (held != null && NeedsHands(entry)) { lacking ??= held; continue; }
            if (entry is Duty duty && (w.Assignment != duty.Thing || w.Doing != duty.Job)) { w.Assignment = duty.Thing; w.Doing = duty.Job; w.Timer = 0; }
            if (Do(w, entry, dt)) { w.InHand = entry; w.Mark = Rounds(entry); return; }
            lacking ??= w.Status;
        }
        w.Lacking = lacking; w.ReadAgain = S.Time + JobListSeconds;
        Idle(w, lacking, dt);
    }

    /// <summary>Whether a job carries loads in the worker's hands, as its row says; a haul group always does.</summary>
    private static bool NeedsHands(JobEntry entry) => entry is not Duty duty || Def(duty.Job).Hands;

    /// <summary>Seconds a worker with nothing to do waits before reading their job list again.</summary>
    private const float JobListSeconds = .25f;

    /// <summary>The rounds a job's place has counted, for the jobs whose round is a unit of the place's work; a delivery ends the round of the others.</summary>
    private int Rounds(JobEntry entry) => entry is Duty duty && Def(duty.Job).Rounds && Find(duty.Thing) is Thing place ? place.Rounds : 0;

    /// <summary>Does one of a worker's jobs, or a haul group, for a tick and tells whether there was anything to do; with nothing, the status says what the job lacks.</summary>
    private bool Do(Worker w, JobEntry entry, float dt) {
        if (entry is HaulGroup group) return hauling.Haul(w, group, dt);
        var duty = (Duty)entry;
        var place = Find(duty.Thing);
        var job = Def(duty.Job);
        if (place != null && !job.Allows(w, place)) { w.Status = JobDef.SkilledRequired; return false; }
        // Gather orders can move to another spot, and a pipe stays in its own layer.
        return (place != null || duty.Job == JobKind.Gather || duty.PipeIndex != null) && job.Do(this, w, duty, place, dt);
    }

    /// <summary>
    /// With no job to do, a worker sits at the nearest campfire they can reach, as at lunch, or with no campfire waits
    /// at the nearest trading post; their status says what their first job lacks.
    /// A tool none of their jobs uses goes back to a tool station first.
    /// </summary>
    private void Idle(Worker w, string? lacking, float dt) {
        w.JobsBlocked = w.Jobs.Count > 0;
        w.Assignment = FirstPlace(w); w.Doing = null;
        if (w.Tool != "" && !JobUses(w, ToolKind(w.Tool)) && !ReturnTool(w, dt)) return;
        if (!breakSeats.Rest(w, dt)) WaitAtPost(w, dt);
        if (w.WorkState != WorkerWorkState.Blocked) w.Status = lacking ?? "Available";
    }

    /// <summary>Whether one of a worker's jobs uses a kind of tool: building or working a mine, or gathering what needs it or goes faster with it.</summary>
    private bool JobUses(Worker w, string kind) {
        foreach (var d in w.Duties) {
            if (d.Job == JobKind.Haul && Find(d.Thing)?.Kind is ThingKind.Hut or ThingKind.Barrel && BarrelHaul.Vessel(w.Tool)) return true;
            if (d.Job == JobKind.Haul && Find(d.Thing)?.Kind == ThingKind.Farm && Bucket.Is(w.Tool)) return true;
            if (d.Job == JobKind.Build && Find(d.Thing) is { Kind: ThingKind.Pier } pier) {
                if (pier.PierStage != PierStage.Open && kind == Mines.FittingTool) return true;
                continue;
            }
            if (d.Job == JobKind.TunnelWork && TunnelJobs.Tool(Tunnel.Stage) == kind) return true;
            if (Array.IndexOf(Def(d.Job).Tools, kind) >= 0) return true;
            // A woodcutter's job covers trees and stumps, so the spot it is on now counts as well as the kind it was given.
            if (d.Job == JobKind.Gather && (Uses(d.Kind) || Uses(Find(d.Thing)?.Kind))) return true;
        }
        return false;

        bool Uses(ThingKind? spot) => spot is ThingKind known && GatherRules.Of(known) is GatherRule rule && (rule.WorkerNeeds == kind || rule.Helps == kind);
    }

    /// <summary>
    /// Carries what a worker holds to where it goes: the place it was fetched for while that still takes it,
    /// else the nearest station that uses it or storage asking for it, else storage taking everything,
    /// else back to the nearest building whose output filter lets it out (<see cref="TakeBack"/>).
    /// Emptied hands end the round.
    /// Tells whether the worker is busy with the load, or holds it with nowhere to take it.
    /// </summary>
    private bool Deliver(Worker w, float dt) {
        // A stack a player holds on the cursor stays in hand; the rest goes on its way.
        string? item = null;
        foreach (var (held, _) in w.Bag.Items) if (w.Bag.Free(held) > 0) { item = held; break; }
        if (item == null) {
            w.Status = "Waiting for the player to let go";
            w.JobsBlocked = w.Jobs.Count > 0;
            return true;
        }
        var dest = Find(w.Destination);
        if (dest is { Kind: ThingKind.TunnelSpot, Remaining: 1 } && item == Explosives.Item
            && Tunnel.Stage == TunnelStage.RigExplosives) dest = TunnelHaul.NextSpot(this, w, w.Pos);
        if (FillHaulVessels(w, dest, item, dt)) return true;
        // Keep the Canning station's empty bucket available for the next haul when storage can give it out again.
        if (item == Bucket.Item && w.CanningHaulTarget != 0 && PutBackCanningBucket(w, dest, dt)) return true;
        // Rules are read again every tick, so a filter changed or a slot filled while a load is on its way sends it elsewhere.
        var unit = w.Bag.Object(item);
        var intake = dest == null ? null : Intake(dest, item, w.Fueling, unit);
        // A load with nowhere to go looks for a place again only a few times a second, as a worker with nothing to do reads their list.
        if (intake == null && S.Time >= w.LookAgain) {
            dest = DepositFor(item, w.Pos, unit: unit); w.Fueling = false;
            intake = dest == null ? null : Intake(dest, item, false, unit);
            if (intake == null) { dest = takeBack.Nearest(item, w.Pos); w.LookAgain = S.Time + JobListSeconds; }
        }
        if (dest == null || intake is not (Inventory into, int room)) return takeBack.Bring(w, dest, item, dt);
        w.Destination = dest.Id; w.Status = Phrase("Carrying ", NameIn(w.Bag, item), " → ", Data.Name(dest.Kind));
        bool arrived = dest.Kind switch {
            ThingKind.Mine => Walk(w, Mines.Door(dest), dt),
            ThingKind.Pier => Walk(w, PierSite.Approach(dest), dt),
            ThingKind.Workshop => Walk(w, dest.ToWorld(WorkshopSite.IntakeStand), dt, .45f, exact: true),
            ThingKind.TunnelSpot => Walk(w, dest.Pos - TunnelTerrain.Side * .65f, dt, .45f, exact: true),
            ThingKind.MountainStairs => MountainStairs.WalkToWork(w, dest, dt),
            _ => WalkToCarrySlot(w, dest, dt),
        };
        if (!arrived) return true;
        // Every vessel carried pours, whatever it holds; the vessels stay in hand, emptier.
        if (PoursInto(dest, into, item, unit) is VesselDef pours) PourLiters(w.Bag, into, pours, room);
        else if (dest.Kind == ThingKind.TunnelSpot) Tunnel.PlantCharge(dest, w.Bag);
        else if (dest.Kind == ThingKind.Tunnel) Tunnel.Deliver(dest, w.Bag, item, Math.Min(w.Bag[item], room));
        else if (FuelSplit(dest, item, w.Bag[item], unit) is (int fuel, int input)) {
            w.Bag.TransferTo(dest.Burner!, item, fuel, true);
            w.Bag.TransferTo(dest.Inventory, item, input, true);
        } else w.Bag.TransferTo(into, item, Math.Min(w.Bag[item], room), true);
        w.Destination = 0;
        if (w.Bag.Count == 0) Emptied(w);
        return true;
    }

    /// <summary>Returns the empty bucket to storage that can give it out for another trip.</summary>
    private bool PutBackCanningBucket(Worker w, Thing? dest, float dt) {
        var store = dest != null && takeBack.Box(dest, Bucket.Item) != null ? dest : takeBack.Nearest(Bucket.Item, w.Pos);
        return store != null && takeBack.Bring(w, store, Bucket.Item, dt);
    }

    /// <summary>Brings the worker within transfer reach, using the loading steps at an oven.</summary>
    internal bool WalkToCarrySlot(Worker worker, Thing place, float dt) => place.Kind == ThingKind.BeehiveCokeOven
        ? CokeOven.WalkToCarrySlot(worker, place, dt) : Walk(worker, place.Pos, dt);

    /// <summary>Empty hands end the round.</summary>
    internal static void Emptied(Worker w) { w.Fueling = false; w.InHand = null; w.DrainingLiquid = null; w.CanningHaulTarget = 0; }

    /// <summary>
    /// Which box of a place takes a carried item now, and how many of it, or null when none does:
    /// a station's input slot up to a stack, or its fuel slot; what a mine site or a farm plot is short of;
    /// storage that holds the item, as far as it has room: a trading post only crates its filter asks for, a packing station its chosen good and empty crates up to the input limit,
    /// compost set to skip food no food, and a placed crate no crate.
    /// A vessel's room is the liters its liquid has room for.
    /// </summary>
    /// <param name="fueling">The load was fetched for the fuel slot, so it goes there even when the recipe also takes the item as an input.</param>
    /// <param name="unit">The object the item's key finds in the box it comes from, such as a packed crate, whose goods the filters judge.</param>
    internal (Inventory Box, int Room)? Intake(Thing dest, string item, bool fueling, Item? unit) {
        int room;
        if (IsStation(dest.Kind)) {
            if (!fueling && (room = InputRoom(dest, item, unit)) > 0) return (dest.Inventory, room);
            if (dest.SteamPress?.Supplies is Inventory supplies && SteamPresses.SupplyItem(item, unit) is string supply
                && (supply == SteamEngineSlot.Coal || Vessels.LiquidIn(unit) == Water.Liquid)
                && (room = supplies.SlotRoom(supply)) > 0) return (supplies, room);
            return dest.Burner is Inventory burner && FuelTakes(dest, item) && (room = burner.Room(item)) > 0 ? (burner, room) : null;
        }
        room = dest.Kind switch {
            ThingKind.Mine => Mines.Need(dest, item),
            ThingKind.Pier => Piers.Need(dest, item, hauling: true),
            ThingKind.MountainStairs => MountainStairs.Need(dest, item),
            ThingKind.Workshop => Workshops.IntakeRoom(dest, item),
            ThingKind.Tunnel when item != Water.Liquid => Tunnel.Need(dest, item),
            ThingKind.Tunnel => 0,
            ThingKind.TunnelSpot => item == Explosives.Item && dest.Remaining == 0 && Tunnel.Stage == TunnelStage.RigExplosives ? 1 : 0,
            ThingKind.Farm => Farms.SowRoom(dest, item),
            ThingKind.Barrel when PoursInto(dest, dest.Inventory, item, unit) is VesselDef vessel && dest.Inventory.Accepts(vessel.Liquid)
                => dest.Inventory.Room(vessel.Liquid),
            // A trading post takes only the crates its filter asks for, which is how it asks for goods to sell.
            ThingKind.Signpost when !dest.Inventory.Accepts(item, unit) => 0,
            ThingKind.Packer => dest.Inventory.Accepts(item, unit) && Holds(dest, item, unit) ? PackingRoom(dest, item) : 0,
            _ when dest.Compost && dest.SkipFood && IsFood(item, unit) => 0,
            _ when Nests(dest, item) => 0,
            _ => dest.Inventory.Accepts(item, unit) && Holds(dest, item, unit) ? dest.Inventory.Room(item) : 0
        };
        return room > 0 ? (dest.Inventory, room) : null;
    }

    /// <summary>
    /// How a load of an item that a station's recipe takes both as an input and as fuel is split between the two slots:
    /// in proportion to what a batch uses of each, as far as each has room.
    /// Null when the item goes into one slot only.
    /// </summary>
    /// <param name="unit">The object the item's key finds in the box it comes from.</param>
    private (int Fuel, int Input)? FuelSplit(Thing t, string item, int load, Item? unit) {
        if (!IsStation(t.Kind) || t.Burner is not Inventory burner || !BatchCost(t).TryGetValue(item, out int batch) || !FuelTakes(t, item)) return null;
        int fuelRoom = burner.Room(item);
        int units = StationFuel.Units(Data.Recipes[t.Recipe], item);
        int forFire = (load * units + batch + units - 1) / (batch + units);
        int input = Math.Min(load - Math.Min(forFire, fuelRoom), InputRoom(t, item, unit));
        return (Math.Min(load - input, fuelRoom), input);
    }

    /// <summary>
    /// How many more of an item a station's input slot takes: up to a stack of what the recipe it is on uses.
    /// A vessel counts as the liters of room for the liquid it pours.
    /// </summary>
    private int InputRoom(Thing t, string item, Item? unit) {
        string lands = PoursInto(t, t.Inventory, item, unit)?.Liquid ?? item;
        if (Data.VesselFor(lands) != null && lands == item || !(t.Kind == ThingKind.IndustrialCokeFurnace ? IndustrialCokeFurnace.Takes(lands) : BatchCost(t).ContainsKey(lands))) return 0;
        return Math.Max(0, t.Inventory.SlotRoom(lands));
    }

    internal bool IsStation(ThingKind kind) => isStation[(int)kind];

    /// <summary>
    /// Whether a worker's hands are clear of a tool the job in hand has no use for.
    /// They walk it back to a tool station first; with no station to take it they keep it and carry on.
    /// </summary>
    internal bool HandsFree(Worker w, float dt) {
        w.Missing = "";
        return w.Tool == "" || ReturnTool(w, dt);
    }

    internal enum Kit { Ready, Busy, Lacking }

    /// <summary>Gets a worker the tool a job needs: puts back one of another kind, then takes the best from a tool station; tells whether they hold it, are on the way, or have none to take.</summary>
    internal Kit Equip(Worker w, string need, Thing target, float dt, int tier = 0) =>
        Equip(w, need, dt, tier, target, null);

    internal Kit Equip(Worker w, string need, string task, float dt) =>
        Equip(w, need, dt, 0, null, task);

    private Kit Equip(Worker w, string need, float dt, int tier, Thing? target, string? task) {
        if (w.Tool != "" && (ToolKind(w.Tool) != need || tier > 0 && Data.Items[w.Tool].Tier < tier)) {
            if (!ReturnTool(w, dt)) return Kit.Busy;
            // With no room in a tool station the tool stays in hand, and a job that needs another kind waits for room.
            if (w.Tool != "") { w.Status = Phrase("No room to put back the ", Lower(Data.Name(w.Tool))); return Kit.Lacking; }
        }
        if (w.Tool != "") return Kit.Ready;
        FetchTool(w, need, target, task, dt, tier);
        return w.Missing != "" ? Kit.Lacking : Kit.Busy;
    }

    /// <summary>How many pieces one gather cycle yields, for the player and a worker alike.</summary>
    internal static int GatherYield(ThingKind kind) => kind switch { ThingKind.WolfCorpse => 2, ThingKind.Log => 8, _ => 4 };

    private bool WorkFarm(Worker w, Thing farm, float dt) {
        if (Farms.ValveNeedsWork(farm)) {
            w.Status = farm.FarmValveClosed ? "Opening the irrigation valve" : "Closing the irrigation valve";
            if (Walk(w, farm.Pos, dt)) Farms.TurnValve(farm, !farm.FarmValveClosed);
            return true;
        }
        bool cleanup = Farms.Damaged(farm.FarmStage);
        if (farm.FarmStage != FarmStage.Ripe && !cleanup) {
            w.Status = farm.FarmStage == FarmStage.Growing && Farms.Dry(farm) ? "Waiting for water" : Phrase("Waiting for the ", Farms.Crop(farm).Item, " to grow");
            return false;
        }
        if (farm.Progress >= Farms.HarvestSeconds && !(cleanup ? Farms.WasteFits(farm) : Farms.YieldFits(farm))) {
            w.Status = cleanup ? "Cleanup waiting for room on the plot" : "Harvest waiting for room on the plot";
            return false;
        }
        if (!HandsFree(w, dt)) return true;
        w.Status = Phrase(cleanup ? "Clearing damaged crops · " : Phrase("Harvesting ", Farms.Crop(farm).Item, " · "), Number(farm.Progress / Farms.HarvestSeconds * 100), "%");
        if (Farms.WorkerCropSpot(farm, w) is not Vector2 spot) {
            w.Status = BlockedPath; w.WorkState = WorkerWorkState.Blocked;
            return true;
        }
        if (!Walk(w, spot, dt, .18f, exact: true)) return true;
        w.WorkState = WorkerWorkState.Gathering;
        float worked = dt * w.WorkRate;
        if (cleanup) Farms.Clear(farm, worked); else Farms.Harvest(farm, worked);
        return true;
    }

    /// <summary>Whether a station's finished batch waits for room in its output slots, so working it does nothing.</summary>
    internal static bool Stalled(Thing station, RecipeDef recipe) =>
        station.Processing && station.Progress >= recipe.Seconds && !recipe.OutputFits(station.Inventory);

    /// <summary>
    /// One worker pumps a reinforced furnace's bellows while it smelts or holds a batch to smelt.
    /// With nothing to smelt, or someone else at the bellows, there is nothing to do.
    /// </summary>
    private bool Pump(Worker w, Thing forge, float dt) {
        if (GlassBlowing.IsRecipe(forge)) return glassBlowing.Pump(w, forge, dt);
        foreach (var other in S.Workers) if (other != w && AtBellows(other, forge)) { w.Status = "Bellows are manned"; return false; }
        if (!forge.Processing && !Stocked(forge) || Data.Recipes.TryGetValue(forge.Recipe, out var recipe) && Stalled(forge, recipe)) { w.Status = "Nothing to smelt"; return false; }
        if (!HandsFree(w, dt)) return true;
        w.Status = "Operating bellows";
        if (Walk(w, forge.ToWorld(BellowsStand), dt, .1f)) { w.WorkState = WorkerWorkState.Pumping; forge.Heat = Math.Min(100, forge.Heat + dt * 18 * w.WorkRate); }
        return true;
    }

    /// <summary>Whether a worker has a furnace's bellows in hand, on duty and not carrying a load somewhere first; a load nothing takes stays in hand while they pump.</summary>
    private bool AtBellows(Worker w, Thing forge) =>
        w.HeavyCarryId == 0 && !Rescue.IsRescuing(w) && w.Assignment == forge.Id && w.Doing == JobKind.Bellows && (w.Bag.Count == 0 || w.Destination == 0) && w.WageDebt <= 0 && w.WorkState != WorkerWorkState.Blocked && OnDuty(w);

    /// <summary>A campfire's keeper brings wood from storage once the fire runs low.</summary>
    private bool TendFire(Worker w, Thing fire, float dt) {
        if (fire.Burn > 120 || fire.Inventory["wood"] > 0) { w.Status = "Tending fire"; return false; }
        var source = SourceFor("wood", w.Pos);
        if (source == null) { w.Status = "Needs wood in output-enabled storage"; return false; }
        if (!HandsFree(w, dt)) return true;
        w.Status = "Fetching firewood";
        if (Walk(w, source.Pos, dt)) { source.Inventory.TransferTo(w.Bag, "wood", 3, true); w.Destination = fire.Id; }
        return true;
    }
}
