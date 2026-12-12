using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunInventoryUIChecks() => await TestClean(CheckCarriedStackShowsItsCount);

    /// <summary>A held stack shows its count by the cursor: the whole stack by left click, half of one by right click.</summary>
    private async Task CheckCarriedStackShowsItsCount() {
        Drop(Hosted, "wood", world.Backpack["wood"]);
        Require(Give(Hosted, "wood", 10) == 10, "The backpack must have room for ten wood.");
        var crate = Hosted.Add(ThingKind.Crate, world.Player + new Vector2(-1, 0));
        await ClickOn(crate);
        await PickUp(await ShownBagCellOf("wood"));
        await Until(() => CarriedCount() == "10", "the held stack of ten showing 10 by the cursor", 2);
        await Click(Cell(0, c => c.TooltipText == ""));
        await Until(() => crate.Inventory["wood"] == 10 && cursor.Empty, "a click on the crate putting the ten wood down there", 2);
        await PickUpHalf(await Showing(0, c => c.TooltipText.StartsWith("Wood")));
        await Until(() => CarriedCount() == "5", "a right click on ten wood picking up half and showing 5 by the cursor", 2);
        await Click(Cell(1, c => c.TooltipText == ""));
        await Until(() => world.Backpack["wood"] == 5 && crate.Inventory["wood"] == 5, "the picked up half going into the backpack", 2);
        RemoveThings(Hosted, t => t == crate);
        await CloseWithEsc();
    }

    /// <summary>A press on one backpack slot let go of over another does nothing.</summary>
    private async Task CheckAPressLetGoOverAnotherSlotDoesNothing() {
        await CloseWithEsc();
        Give(Hosted, "stone", 2);
        await KeyStroke(Key.Tab);
        await PressAndLetGoOver(BagCell(c => c.TooltipText.StartsWith("Stone")), BagCell(c => c.TooltipText == ""));
        // Give any wrongly queued single click its full double-click window to act.
        await Seconds(SlotInput.UseDoubleClickMs / 1000.0);
        Require(cursor.Empty && world.Backpack["stone"] == 2, "A press on the stone let go of over an empty slot must pick nothing up.");
        await CloseWithEsc();
        Drop(Hosted, "stone"); Settle();
    }
}
