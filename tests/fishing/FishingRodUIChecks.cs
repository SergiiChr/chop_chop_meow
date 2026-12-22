using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunFishingRodUIChecks() {
        await TestClean(CheckTheCarriedRodOpensAndTakesLures);
        await TestClean(CheckTheCastAndCatchDrawFromTheHost);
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

    private async Task CheckTheCastAndCatchDrawFromTheHost() {
        var home = world.Player;
        string previous = world.InHand;
        string rod = GiveFishingRod(Hosted);
        Require(GiveFirebugs(Hosted, 1) == 1 && Hosted.FishingRod.MoveLure(rod, Firebugs.Item, 1, true) == 1,
            "the rod should hold a live firebug");
        var bank = Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
        await WarpAndWait(bank);
        await ShowBackpack();
        await DoubleClick(BagCellOf(rod));
        await CloseWithEsc();
        await Until(() => world.InHand == rod && Hosted.InHand == rod, "the loaded rod equipped in the window and on the server", 3);
        var target = bank - Terrain.Seaward * 4;
        await RightClick(target, Terrain.LakeLevel);
        await Until(() => world.FishingRod.Cast is { Lure: Firebugs.Item } cast
            && Hosted.FishingRod.Cast is FishingCast sent && cast.StartedAt == sent.StartedAt && cast.At.DistanceTo(target) < .1f,
            "the accepted cast carrying the host's start time, target, and firebug to the window", 3);
        int fishBefore = world.Backpack[FishingRod.RawFish];
        await Until(() => world.FishingRod.Cast?.Stage == FishingStage.Bite, "the timed bite reaching the window", 5);
        await RightClick(target, Terrain.LakeLevel);
        await Until(() => world.Me.FishingCatch is FishingCatch caught && caught == Hosted.Me.FishingCatch
            && caught.At.DistanceTo(target) < .1f && world.Backpack[FishingRod.RawFish] == fishBefore + 1,
            "the host's catch starting the reel animation and adding one Raw fish", 3);
        world.SelectInHand(previous);
        Settle();
        Drop(Hosted, FishingRod.RawFish, 1);
        Drop(Hosted, rod);
        await WarpAndWait(home);
        await Until(() => world.Me.FishingCatch == null && world.Backpack[rod] == 0 && world.Backpack[FishingRod.RawFish] == fishBefore,
            "the catch animation, rod, and extra fish being cleared", 3);
    }
}
