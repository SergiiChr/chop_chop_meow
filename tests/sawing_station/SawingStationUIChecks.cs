using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunSawingStationUIChecks() => await TestClean(CheckHotbarPlanAndMapFollowTheSawingStationPreview);

    private async Task CheckHotbarPlanAndMapFollowTheSawingStationPreview() {
        int active = world.ActiveHotbar;
        int slot = active == 7 ? 8 : 7;
        string plan = ThingKind.SawingStation.Id(), previous = world.HotbarItem(slot);
        Achieve(Hosted, HandheldSaw.Planks);
        SetHotbarSlot(Hosted, slot, plan);
        await Until(() => world.HotbarItem(slot) == plan, "the saved plan reaching the hotbar");
        await KeyStroke(Key.B);
        Require(Named("build_sawing_station") == null, "the disabled preview should hide its plan in Building plans");
        await CloseWithEsc();
        await KeyStroke(Key.Key1 + slot);
        Require(player.Mode.Placing == null && world.ActiveHotbar == active && hotbar.Buttons[slot].Disabled,
            "the saved plan should stay visible but unavailable, including from its number key");
        await Click(hotbar.Buttons[slot], alt: true);
        Require(!recipeMap.Visible, "the disabled plan should not open its Recipe map entry");
        await OpenRecipeMap();
        Require(recipeMap.Visible && recipeMap.NodeOf(plan) == null, "the Recipe map should omit the disabled plan");
        await KeyStroke(Key.Escape);

        world.SawingStation.Preview = true;
        await KeyStroke(Key.B);
        Require(Named("build_sawing_station") != null, "enabling the preview should return the building plan");
        await CloseWithEsc();
        await Click(hotbar.Buttons[slot], alt: true);
        Require(recipeMap.Visible && recipeMap.Chosen == plan, "the enabled plan should open its Recipe map entry");
        await Click((Control)recipeMap.FindChild("use_planks", true, false));
        Require(recipeMap.Chosen == HandheldSaw.Planks && recipeMap.FindChild("also_made_at_sawing_station", true, false) != null,
            "the enabled preview should link the Sawing station and its Wood planks");
        await Click((Control)recipeMap.FindChild("also_made_at_sawing_station", true, false));
        Require(recipeMap.Chosen == plan, "the alternate source should link back to the Sawing station");
        await KeyStroke(Key.Escape);
        await KeyStroke(Key.Key1 + slot);
        Require(player.Mode.Placing == ThingKind.SawingStation, "the preserved hotbar binding should start placing when the preview is enabled");
        await CloseWithEsc();
        world.SawingStation.Preview = false;
        SetHotbarSlot(Hosted, slot, previous);
        await KeyStroke(Key.Key1 + active);
        await CloseWithEsc();
        Settle();
    }
}
