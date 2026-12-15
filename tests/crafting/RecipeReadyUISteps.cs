using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

/// <summary>Steps for driving a station's page through a recipe's batch with the player's own controls.</summary>
public partial class Game {
    /// <summary>Every recipe on a station’s recipe board, with its id. The Beehive coke oven and Grain mill show their batches in their own panels.</summary>
    private IEnumerable<(string Id, RecipeDef Recipe)> RecipeBoardRecipes => world.Data.Recipes.Where(p => p.Value.Station is not (null or ThingKind.BeehiveCokeOven or ThingKind.GrainMill)).Select(p => (p.Key, p.Value));

    /// <summary>
    /// Places a fresh station for a recipe beside an empty-handed player, carrying the recipe's tool if it needs one, and opens its page.
    /// A reinforced furnace is pumped hot with its Pump button, so heat is never what holds a batch back.
    /// </summary>
    private async Task<Thing> OpenStationFor(RecipeDef r) {
        await CloseWithEsc();
        EmptyBackpack(Hosted);
        if (r.Tool != "") Give(Hosted, world.Data.PlainestTool(r.Tool, r.Tier, r.Station));
        var station = Hosted.Add(r.Station!.Value, world.Player + (r.Station == ThingKind.SteamPress ? -SteamPresses.WorkStand : Vector2.Right));
        if (station.Kind == ThingKind.SteamPress) {
            Give(Hosted, SteamEngines.Item);
            SteamPressSteps.FitSteamEngine(Hosted, station);
            SteamPressSteps.SupplySteamPress(Hosted, station, coal: 1, water: 1);
        }
        await ClickOn(station);
        await Until(() => Shows(station), "the station opening its recipe page", 2);
        if (station.Kind == ThingKind.Reinforced) {
            await Until(() => Named("pump") != null, "the furnace showing the Pump button", 2);
            ulong deadline = Time.GetTicksMsec() + 6000;
            while (station.Heat < World.SteelHeat + 12) {
                Require(Time.GetTicksMsec() < deadline, $"Pumping must heat the furnace for a steel batch. Heat reached {station.Heat:0.0}.");
                float heat = station.Heat;
                await Click("pump");
                await Until(() => station.Heat > heat, "a bellows stroke heating the furnace", 2);
            }
        }
        return station;
    }

    /// <summary>Takes a station away with its page, and empties the backpack.</summary>
    private async Task CloseStation(Thing station) {
        RemoveThings(Hosted, t => t == station); EmptyBackpack(Hosted); await CloseWithEsc();
    }

    /// <summary>Puts units of a recipe input in the backpack: a liquid in full vessels, with what is left over in one part-full vessel.</summary>
    private void GiveInput(string item, int amount) {
        if (world.Data.VesselFor(item) is not VesselDef v) { Give(Hosted, item, amount); return; }
        if (amount / v.Capacity > 0) GiveVessel(Hosted, v.Empty, v.Liquid, v.Capacity, amount / v.Capacity);
        if (amount % v.Capacity > 0) GiveVessel(Hosted, v.Empty, v.Liquid, amount % v.Capacity);
    }

    /// <summary>Puts one batch of every input of a recipe in the backpack.</summary>
    private void GiveInputs(RecipeDef r) { foreach (var (item, amount) in r.Inputs) GiveInput(item, amount); }

    /// <summary>A fuel a recipe burns, one that is not also among its items where it has one, so fuel never stands in for an item.</summary>
    private static string FuelFor(RecipeDef r) => r.Fuels.FirstOrDefault(f => !r.Inputs.ContainsKey(f)) ?? r.Fuels[0];

    /// <summary>Puts one unit of fuel for a recipe in the backpack.</summary>
    private void GiveFuel(RecipeDef r) => Give(Hosted, FuelFor(r));

    /// <summary>The visible backpack cell that holds this item or object key.</summary>
    private ItemSlot BagCellOf(string item) => FindBagCellOf(item) ?? throw new InvalidOperationException($"The backpack shows no {item}.");

    /// <summary>
    /// Waits for the backpack to show an item and gives its cell: the page draws what the server gave on its next refresh,
    /// which a slow frame can put off past the frames after the gift.
    /// </summary>
    private async Task<ItemSlot> ShownBagCellOf(string item) =>
        (await Until(() => FindBagCellOf(item), cell => cell != null, $"the backpack showing {item}", 2))!;

    private ItemSlot? FindBagCellOf(string item) =>
        bag.FindChildren("*", "GridContainer", true, false).FirstOrDefault()?.GetChildren().OfType<ItemSlot>()
            .FirstOrDefault(c => CellShowsItem(c, item));

    /// <summary>Whether the visible cell picks up the given item, including a specific object's key.</summary>
    private static bool CellShowsItem(ItemSlot cell, string item) =>
        cell.IsVisibleInTree() && cell.Controls?.Pick?.Invoke() is { } stack
        && (uint)stack.Slot < (uint)stack.Box.Layout.Count && stack.Box.Layout[stack.Slot].Item == item;

    /// <summary>Waits for a station to begin a batch of the recipe: everything it takes was in it, so the next tick started it.</summary>
    private async Task ExpectStarts(Thing station, string recipe, string how) =>
        await Until(() => station.Processing && station.Making == recipe, $"{recipe} starting {how}", 3);

    /// <summary>Seconds of game time a worker placed beside a station has to walk to it and begin its batch.</summary>
    private const float WorkerReachSeconds = 10;

    /// <summary>
    /// Waits for a station loaded for its hard-hat recipe to begin a batch: on its own, or at a station someone works, once a worker
    /// with the recipe's tool slotted comes to it, since a player cannot start an unqueued hard-hat batch.
    /// </summary>
    private async Task ExpectStartsForTheHardHat(Thing station, string recipe, RecipeDef r, string how) {
        if (!Hosted.Worked(station)) { await ExpectStarts(station, recipe, how); return; }
        if (r.Tool != "") Require(Hosted.SlotTool(station, world.Data.PlainestTool(r.Tool, r.Tier, station.Kind)), $"The {r.Tool} {recipe} takes should fit the station's slot.");
        // The window's clock runs on in real time, so on a slow machine it may near dusk, when workers head home.
        RunUntilOnDutyFor(Hosted, WorkerReachSeconds);
        var crafter = AddWorker(Hosted, station.Pos + new Vector2(0, 1.2f)); Hosted.Assign(crafter, station);
        // The worker's walk to the station is run on the world's own clock, so a slow machine has no part in how long it takes.
        Work(Hosted, WorkerReachSeconds, () => station.Processing && station.Making == recipe);
        Require(station.Processing && station.Making == recipe, $"{recipe} must start {how}, with a worker at it, within {WorkerReachSeconds} seconds of game time.");
        Hosted.Fire(crafter);
    }

    /// <summary>
    /// Requires that pressing Craft left a station short of a batch: its slots shake at once, a new message names each thing it is missing,
    /// and several ticks later it has begun no batch.
    /// </summary>
    private async Task ExpectRefusedCraft(Thing station, string id, string how, params string[] missing) {
        await SelectStationRecipe(station, id);
        int posted = messages.Posted, shakes = ProcessRow.ShakesBegun;
        await Click("craft_button");
        Require(ProcessRow.ShakesBegun > shakes, $"Pressing Craft for {id} {how} must shake the slots.");
        await Until(() => messages.Posted > posted && messages.Last.StartsWith("Missing ", StringComparison.Ordinal) && missing.All(messages.Last.Contains),
            $"a message that {id} is missing {string.Join(", ", missing)} {how}", 2);
        // Give the station its next simulation tick after the refusal to catch any batch it still queued.
        Hosted.Tick(.1f);
        Require(!station.Processing && station.Making == "", $"{id} must not start {how}.");
    }

    /// <summary>
    /// Loads one batch of a recipe by hand: the station turned to it in the Worker assignment window when it is on another recipe, the fuel carried onto the fuel slot first,
    /// then each input carried from the backpack onto its input slot.
    /// </summary>
    private async Task LoadByHand(Thing station, string id, RecipeDef r) {
        await ShowBackpack();
        if (station.Recipe != id) {
            await OpenWorkers();
            await ChooseProducing(RecipeBoard.Title(world, r));
            await Until(() => station.Recipe == id && Named($"input_{r.Inputs.Keys.First()}") != null, $"picking {id} to produce turning the station to it", 2);
            await Click("worker_window_close");
            await Until(() => !panel.Workers.Visible, "the Worker assignment window closing", 2);
        }
        if (r.Burns) {
            GiveFuel(r);
            await Carry(await ShownBagCellOf(FuelFor(r)), Named("fuel")!);
            await Until(() => station.Burner![FuelFor(r)] == 1 && cursor.Empty, $"{FuelFor(r)} put on the fuel slot of {id}", 2);
        }
        foreach (var (item, amount) in r.Inputs) {
            GiveInput(item, amount); Settle();
            string carried = world.Data.VesselFor(item) is VesselDef v ? Vessels.First(world.Backpack, v.Empty, v.Liquid, Math.Min(amount, v.Capacity))! : item;
            await Carry(await ShownBagCellOf(carried), Named($"input_{item}")!);
            // The window empties its cursor before the server has the put: the checks after run on the server's station,
            // so they wait for the item to reach it there, or for a batch that already took it.
            await Until(() => cursor.Empty && (station.Inventory[item] >= amount || station.Processing),
                $"{carried} put on the input slot of {id} reaching the server", 2);
        }
    }
}
