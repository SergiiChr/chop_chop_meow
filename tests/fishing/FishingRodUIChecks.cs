using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunFishingRodUIChecks() {
        await TestClean(CheckTheCarriedRodOpensAndTakesLures);
    }

    private async Task CheckTheCarriedRodOpensAndTakesLures() {
        string rod = GiveFishingRod(Hosted);
        int worms = Hosted.Backpack[FishingRod.Worm], firebugs = Hosted.Backpack[Firebugs.Item];
        Require(Give(Hosted, FishingRod.Worm, 4) == 4 && GiveFirebugs(Hosted, 2) == 2, "the lures should fit in the backpack");
        await ShowBackpack();
        await RightClick(BagCellOf(rod));
        Require(panel.Page == Page.FishingRod && Named("rod_lure") != null && world.InHand != rod,
            "opening a rod should show its lure slot without equipping it");
        await PickUp(BagCellOf(FishingRod.Worm));
        int held = cursor.Stack?.Count ?? 0;
        await RightClick("rod_lure");
        await Until(() => world.FishingRod.LoadedLure(rod) == (FishingRod.Worm, 1) && cursor.Stack?.Count == held - 1,
            "one held worm loading and the rest staying on the cursor", 4);
        await Click("rod_lure");
        await Until(() => world.FishingRod.LoadedLure(rod) == (FishingRod.Worm, held) && cursor.Empty,
            "the remaining held worms loading into the same slot", 4);
        await Click("rod_lure");
        await Until(() => world.FishingRod.LoadedLure(rod).Count == 0 && world.Backpack[FishingRod.Worm] == worms + 4,
            "the stack coming back to the backpack", 4);
        await Holding(Key.Shift, () => Click(BagCellOf(Firebugs.Item)));
        await Until(() => world.FishingRod.LoadedLure(rod).Lure == Firebugs.Item, "a stack of firebugs loading in the emptied slot", 4);
        await Click("rod_lure");
        await Until(() => world.Backpack[Firebugs.Item] == firebugs + 2, "the firebugs coming back to the backpack", 4);
        await CloseWithEsc();
        string previous = world.HotbarItem(8);
        SetHotbarSlot(Hosted, 8, rod);
        await Until(() => world.HotbarItem(8) == rod, "the rod appearing on the hotbar", 4);
        await RightClick(hotbar.Buttons[8]);
        Require(panel.Page == Page.FishingRod && bag.Visible && world.InHand != rod,
            "right-clicking the hotbar rod should open its lure slot and the backpack");
        await CloseWithEsc();
        SetHotbarSlot(Hosted, 8, previous);
        Drop(Hosted, rod); Drop(Hosted, FishingRod.Worm, 4); Drop(Hosted, Firebugs.Item, 2);
        await Until(() => world.Backpack[rod] == 0 && world.Backpack[FishingRod.Worm] == worms && world.Backpack[Firebugs.Item] == firebugs
            && world.HotbarItem(8) == previous, "the spare lures removed and the hotbar restored", 4);
    }
}
