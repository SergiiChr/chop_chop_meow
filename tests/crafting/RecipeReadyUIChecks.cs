using System.Linq;
using System.Threading.Tasks;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

/// <summary>
/// Every station recipe at the moment it is ready to start: all its items and fuel are in the station, so the next tick starts the batch.
/// Each check takes one recipe and loads a fresh station with the player's own controls, using the Craft button or carrying from the backpack.
/// </summary>
public partial class Game {
    /// <summary>
    /// Runs each recipe check for every station recipe it applies to, as a check of its own named after the recipe,
    /// so each has its own time limit while all share the one window and world.
    /// </summary>
    private async Task RunRecipeReadyChecks() {
        foreach (var (id, r) in RecipeBoardRecipes) {
            // Glass has a two-person start and a bounded heat window, covered by its own furnace checks.
            if (id == GlassBlowing.Item) continue;
            await Test(() => CheckRecipeIsReadyToStartAfterPressingCraftWithAllItsItemsCarried(id, r), name: $"{nameof(CheckRecipeIsReadyToStartAfterPressingCraftWithAllItsItemsCarried)}({id})");
            if (r.Inputs.Values.Sum() > 1)
                await Test(() => CheckRecipeIsNotReadyToStartAfterPressingCraftWithOneOfItsItems(id, r), name: $"{nameof(CheckRecipeIsNotReadyToStartAfterPressingCraftWithOneOfItsItems)}({id})");
            if (r.Burns) {
                await Test(() => CheckRecipeIsNotReadyToStartAfterPressingCraftWithoutFuel(id, r), name: $"{nameof(CheckRecipeIsNotReadyToStartAfterPressingCraftWithoutFuel)}({id})");
                await Test(() => CheckRecipeIsNotReadyToStartAfterPressingCraftWithFuelAlone(id, r), name: $"{nameof(CheckRecipeIsNotReadyToStartAfterPressingCraftWithFuelAlone)}({id})");
            }
            await Test(() => CheckRecipeIsReadyToStartWhenLoadedByHand(id, r), name: $"{nameof(CheckRecipeIsReadyToStartWhenLoadedByHand)}({id})");
        }
    }

    /// <summary>With every item and the fuel of a batch in the backpack, pressing Craft leaves the recipe ready to start.</summary>
    private async Task CheckRecipeIsReadyToStartAfterPressingCraftWithAllItsItemsCarried(string id, RecipeDef r) {
        var station = await OpenStationFor(r);
        GiveInputs(r); if (r.Burns) GiveFuel(r);
        Settle();
        await SelectStationRecipe(station, id);
        await Click("craft_button");
        await ExpectStarts(station, id, "after pressing Craft with its items and fuel in the backpack");
        // Water poured from bottles leaves them in the backpack, empty.
        foreach (var (item, amount) in r.Inputs)
            if (world.Data.VesselFor(item) is VesselDef v)
                Require(world.Backpack[v.Empty] == (amount + v.Capacity - 1) / v.Capacity && world.Carried(item) == 0, $"The bottles that poured {id}'s {item} must stay in the backpack, empty.");
        await CloseStation(station);
    }

    /// <summary>
    /// With one unit of its first item, and its fuel, pressing Craft leaves the recipe not ready to start, shakes the slots and names what is missing.
    /// Runs only for a recipe whose whole batch is more than a single unit.
    /// </summary>
    private async Task CheckRecipeIsNotReadyToStartAfterPressingCraftWithOneOfItsItems(string id, RecipeDef r) {
        var station = await OpenStationFor(r);
        GiveInput(r.Inputs.Keys.First(), 1); if (r.Burns) GiveFuel(r);
        Settle();
        // Every item but the one carried is missing, and that one too when a batch takes more of it.
        var missing = r.Inputs.Where((p, i) => i > 0 || p.Value > 1).Select(p => world.Lower(world.Data.Name(p.Key))).ToArray();
        await ExpectRefusedCraft(station, id, "with one of its items in the backpack", missing);
        await CloseStation(station);
    }

    /// <summary>With its items but no fuel in the backpack, pressing Craft leaves a burning recipe not ready to start, shakes the slots and says fuel is missing.</summary>
    private async Task CheckRecipeIsNotReadyToStartAfterPressingCraftWithoutFuel(string id, RecipeDef r) {
        var station = await OpenStationFor(r);
        GiveInputs(r);
        Settle();
        await ExpectRefusedCraft(station, id, "with its items but no fuel in the backpack", "fuel");
        await CloseStation(station);
    }

    /// <summary>With fuel but none of its items in the backpack, pressing Craft leaves a burning recipe not ready to start, shakes the slots and names every item missing.</summary>
    private async Task CheckRecipeIsNotReadyToStartAfterPressingCraftWithFuelAlone(string id, RecipeDef r) {
        var station = await OpenStationFor(r);
        GiveFuel(r);
        Settle();
        await ExpectRefusedCraft(station, id, "with only fuel in the backpack", r.Inputs.Keys.Select(item => world.Lower(world.Data.Name(item))).ToArray());
        await CloseStation(station);
    }

    /// <summary>
    /// With its fuel and items put on their slots one by one, the recipe is ready to start: on its own, or at a station someone works,
    /// once a worker comes to it, since nobody queued a batch for the player to work.
    /// </summary>
    private async Task CheckRecipeIsReadyToStartWhenLoadedByHand(string id, RecipeDef r) {
        var station = await OpenStationFor(r);
        await LoadByHand(station, id, r);
        await ExpectStartsForTheHardHat(station, id, r, "once its fuel and items are put on their slots");
        await CloseStation(station);
    }
}
