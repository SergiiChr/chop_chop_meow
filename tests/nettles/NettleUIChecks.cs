using System;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunNettleUIChecks() {
        await TestClean(CheckItemTextShowsUnderItsNameInTheBackpackAndOnTheHotbar);
        await TestClean(CheckRecipeMapShowsTheMalletRopeNeeds);
        await TestClean(CheckRopePopupSaysASteelHammerWillDamageTheFibers);
        await TestClean(CheckPickingRopeWithOnlyASteelHammerKeepsTheBenchsBatches);
        await TestClean(CheckPickingANettleByHandGroansUntilItIsPicked);
        await TestClean(CheckPickingANettleWithAShovelMakesNoGroan);
    }

    private async Task CheckItemTextShowsUnderItsNameInTheBackpackAndOnTheHotbar() {
        await CloseWithEsc();
        string before = world.HotbarItem(7);
        Give(Hosted, "nettle", 2); Give(Hosted, "bug_net"); SetHotbarSlot(Hosted, 7, "bug_net");
        await KeyStroke(Key.Tab);
        await Until(() => FindBagCellOf("nettle") != null && hotbar.Buttons[7].TooltipText.StartsWith("Bug net\n", StringComparison.Ordinal),
            "the nettles showing in the backpack and the bug net on the hotbar", 2);
        Require(BagCellOf("nettle").TooltipText == "Nettle\n\"It stings but my grandma used to make ropes out of it.\"\nAlt-click: Recipe map",
            $"a stack must show its item name without the count, then the quoted description and one control on each row: {BagCellOf("nettle").TooltipText}");
        Require(hotbar.Buttons[7].TooltipText == "Bug net\n\"I can catch all kinds of bugs with this.\"\nLeft click: Equip\nRight click: Equip\nDouble click: Equip\nAlt-click: Recipe map",
            $"the hotbar must show the same layout: {hotbar.Buttons[7].TooltipText}");
        var hotbarTooltip = hotbar.Buttons[7].Popup!();
        try {
            Require(HasMouseShortcut(hotbarTooltip, "Equip") && HasMouseShortcut(hotbarTooltip, "Equip", right: true)
                && HasMouseShortcut(hotbarTooltip, "Equip", "Double") && HasMouseShortcut(hotbarTooltip, "Recipe map", "Alt +"),
                "the hotbar should render each mouse shortcut as an icon while keeping readable fallback text");
        } finally { hotbarTooltip.Free(); }
        Require(BagCellOf("steel_axe").TooltipText == "Steel axe\nDouble click: Equip\nAlt-click: Recipe map",
            "a backpack tool with no status or description should list Equip and Recipe map without blank rows or pickup hints");
        Drop(Hosted, "nettle"); Drop(Hosted, "bug_net"); SetHotbarSlot(Hosted, 7, before);
        await CloseWithEsc();
    }

    private async Task CheckRecipeMapShowsTheMalletRopeNeeds() {
        await CloseWithEsc();
        Achieve(Hosted, "firebug", "nettle_rope", "wood_hammer"); Settle();
        await Click((Button)hotbar.FindChild("map", true, false));
        var details = (Node)recipeMap.FindChild("map_details", true, false);
        await Click((Control)recipeMap.NodeOf("nettle_rope")!.FindChild("slot", true, false));
        // Ten seconds, halved by the bench, at the mallet's speed of 1.
        Require(HasLabel(details, "wooden mallet · 5 s") && recipeMap.FindChild("detail_text", true, false) == null, "Nettle rope must name the wooden mallet it needs and show no text of its own.");
        await KeyStroke(Key.Escape);
        await CloseWithEsc();
    }

    private async Task CheckRopePopupSaysASteelHammerWillDamageTheFibers() {
        await CloseWithEsc();
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1.5f, 0));
        bench.Tools!.Add("steel_hammer", 1);
        await ClickOn(bench);
        await Until(() => Named("craft_nettle_rope") != null, "the bench's page with the rope card", 2);
        string Popup(string label) => PopupLabel("nettle_rope", label);
        await Until(() => Popup("tool_hint") == "Steel hammer will damage the fibers.", "the rope popup saying a steel hammer will damage the fibers", 2);
        bench.Tools.Clear();
        await Until(() => Popup("tool_state") == "not available", "the rope popup saying its mallet is not available at a bench with no hammer", 2);
        bench.Tools.Add("wood_hammer", 1);
        await Until(() => Popup("tool_state") == "available", "the rope popup showing the mallet available once it is slotted", 2);
        RemoveThings(Hosted, t => t == bench);
        await CloseWithEsc();
    }

    private async Task CheckPickingRopeWithOnlyASteelHammerKeepsTheBenchsBatches() {
        await CloseWithEsc();
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-1.5f, 0));
        bench.Tools!.Add("steel_hammer", 1);
        // With nothing of a bug net carried, its batches wait at a bench with empty slots.
        int wood = world.Backpack["wood"], parts = world.Backpack["wood_parts"];
        Drop(Hosted, "wood", wood); Drop(Hosted, "wood_parts", parts);
        Hosted.QueueBatch(bench, "bug_net", 2);
        Require(Hosted.Waiting(bench, "bug_net") == 2 && bench.Inventory.Count == 0, $"two bug nets should wait at an empty bench: {Hosted.Waiting(bench, "bug_net")}");
        await ClickOn(bench);
        await Until(() => Named("craft_nettle_rope") != null, "the bench's page with the rope card", 2);
        int posted = messages.Posted;
        await Click("craft_nettle_rope");
        await Until(() => messages.Posted > posted && messages.Last == "Steel hammer will damage the fibers.",
            "the bench refusing to use a steel hammer for nettle rope", 2);
        Require(panel.Details.Visible, "The refused recipe must still show its details.");
        Require(bench.Recipe == "bug_net" && Hosted.Waiting(bench, "bug_net") == 2,
            $"A refused selection of rope must leave the bench on bug nets with both batches waiting: {bench.Recipe}, {Hosted.Waiting(bench, "bug_net")}.");
        RemoveThings(Hosted, t => t == bench);
        Give(Hosted, "wood", wood); Give(Hosted, "wood_parts", parts);
        await CloseWithEsc();
    }

    private async Task CheckPickingANettleByHandGroansUntilItIsPicked() {
        await CloseWithEsc();
        int shovels = Drop(Hosted, "steel_shovel");
        var (groaned, brokeOff) = await PickNettleBesideThePlayer();
        Require(groaned && !brokeOff, $"Picking a nettle by hand must groan for as long as it stings: groaned {groaned}, broke off {brokeOff}.");
        await Until(() => !sounds.Holding("sting_groan"), "the groan fading out once the nettle is picked", 1);
        Give(Hosted, "steel_shovel", shovels);
    }

    private async Task CheckPickingANettleWithAShovelMakesNoGroan() {
        await CloseWithEsc();
        int shovels = Drop(Hosted, "steel_shovel");
        Give(Hosted, "steel_shovel");
        int soundsBefore = sounds.Played;
        var (groaned, _) = await PickNettleBesideThePlayer();
        Require(!groaned && !sounds.Heard("sting_groan", soundsBefore), "Picking a nettle with a shovel carried must make no groan, since it does not sting.");
        Drop(Hosted, "steel_shovel"); Give(Hosted, "steel_shovel", shovels);
    }
}
