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
        await UnrollTools();
        Require(OnPage("tool_engine") is ItemSlot && OnPage("tool_name_engine") is Label { Text: "Empty" }, "The mill should show an empty engine slot in the Tools window.");
        await Click(await ShownBagCellOf(SteamEngines.Item));
        await Until(() => cursor.Item == SteamEngines.Item, "the Steam engine on the cursor", 3);
        await Click("tool_engine");
        await Until(() => OnPage("tool_name_engine") is Label { Text: "Steam engine" } && world.Backpack[SteamEngines.Item] == 0,
            "placing the Steam engine into its tool slot", 3);
        await Click("tool_engine");
        await Until(() => cursor.Item == SteamEngines.Item, "picking the fitted engine up from the tool slot", 3);
        await KeyStroke(Key.Escape);
        await Holding(Key.Shift, () => Click("tool_engine"));
        await Until(() => OnPage("tool_name_engine") is Label { Text: "Empty" } && world.Backpack[SteamEngines.Item] == 1,
            "the Steam engine returning to the backpack", 3);
        await Holding(Key.Shift, async () => await Click(await ShownBagCellOf(SteamEngines.Item)));
        await Until(() => OnPage("tool_name_engine") is Label { Text: "Steam engine" } && world.Backpack[SteamEngines.Item] == 0,
            "quick-fitting the Steam engine from the backpack", 3);
        Require(OnPage("output_flour") is ItemSlot, "The mill should show the existing Flour output.");
        foreach (string input in new[] { "wheat", "coal" }) await Holding(Key.Shift, async () => await Click(await ShownBagCellOf(input)));
        await Until(() => OnPage("grain_mill_status") is Label { Text: "Waiting for water." } && Shown(mill).Inventory["wheat"] == 16,
            "the panel showing the loaded wheat and asking for water", 3);
        int soundsBefore = sounds.Played;
        await Holding(Key.Shift, async () => await Click(await ShownBagCellOf(water)));
        await Until(() => OnPage("grain_mill_status") is Label { Text: "Grinding wheat" } && Shown(mill).Progress > 0
            && world.Backpack[water] == 0 && world.Backpack[Bucket.Item] == 1,
            "pouring the bucket starting the batch and leaving an empty bucket", 3);
        await Until(() => sounds.Heard("rail_clink", soundsBefore) && sounds.Heard("bellows_pump", soundsBefore),
            "the running engine sounding its crank and exhaust", 3);
        await CloseStation(mill);
    }
}
