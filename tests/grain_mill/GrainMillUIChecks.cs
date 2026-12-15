using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunGrainMillUIChecks() => await TestClean(CheckTheGrainMillPanelLoadsAndStartsItsBatch);

    private async Task CheckTheGrainMillPanelLoadsAndStartsItsBatch() {
        EmptyBackpack(Hosted);
        var mill = Hosted.Add(ThingKind.GrainMill, world.Player + Vector2.Left * 2.5f);
        Give(Hosted, SteamEngines.Item);
        Give(Hosted, "wheat", 16);
        Give(Hosted, "coal", 1);
        string water = GiveVessel(Hosted, Bucket.Item, Water.Liquid, 4);
        await ClickOn(mill);
        await ShowBackpack();
        await Click("grain_mill_engine");
        await Until(() => Named("grain_mill_engine") is Button { Text: "Remove Steam engine" },
            "the panel showing the fitted engine", 3);
        Require(Named("output_flour") is ItemSlot && world.Backpack[SteamEngines.Item] == 0,
            "The mill should show the existing Flour output and take the fitted engine from the backpack.");
        foreach (string input in new[] { "wheat", "coal" }) await Holding(Key.Shift, async () => await Click(await ShownBagCellOf(input)));
        await Until(() => OnPage("grain_mill_status") is Label { Text: "Waiting for water." } && Shown(mill).Inventory["wheat"] == 16,
            "the panel showing the loaded wheat and asking for water", 3);
        await Holding(Key.Shift, async () => await Click(await ShownBagCellOf(water)));
        await Until(() => OnPage("grain_mill_status") is Label { Text: "Grinding wheat" } && Shown(mill).Progress > 0
            && world.Backpack[water] == 0 && world.Backpack[Bucket.Item] == 1,
            "pouring the bucket starting the batch and leaving an empty bucket", 3);
        await CloseStation(mill);
    }
}
