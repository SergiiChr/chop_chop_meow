using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunBucketUIChecks() {
        await TestClean(CheckHoldingRightClickPoursABucketOutOnOpenGround);
        await TestClean(CheckABucketAndTheRoofBarrelPourIntoEachOther);
        await TestClean(CheckDoubleClickingJamInACookingTableEatsALiter);
    }

    /// <summary>A bucket bound to the selected hotbar slot pours a liter each half second while right-click is held on open ground, and stops when it is let go.</summary>
    private async Task CheckHoldingRightClickPoursABucketOutOnOpenGround() {
        var home = Hosted.Player;
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        string bucket = GiveVessel(Hosted, Bucket.Item, Water.Liquid, 3);
        await Until(() => world.Backpack[bucket] == 1, "the player carrying the three-liter bucket", 2);
        await KeyStroke(Key.Tab);
        await Carry(BagCell(c => c.TooltipText.StartsWith("Steel bucket")), hotbar.Buttons[8]);
        await Until(() => world.ActiveHotbar == 8 && world.HotbarStack(8) >= 0, "the bucket binding to the selected slot", 2);
        await KeyStroke(Key.Tab);
        var at = Enumerable.Range(0, 8).Select(i => (home + Vector2.Right.Rotated(i * Mathf.Tau / 8)).Round())
            .First(p => Uncovered(view.Screen(p, 0)) && view.Pick(view.Screen(p, 0)) == null && view.PickWorker(view.Screen(p, 0)) == null);
        var point = RightPress(at, 0);
        try {
            await Until(() => Vessels.LitersIn(world.Backpack, bucket) == 2, "the first liter pouring out while right-click is held", 3);
        } finally { RightRelease(point); }
        // Watch through two pouring intervals to check that releasing right mouse keeps the two remaining liters.
        await Seconds(1);
        Require(Vessels.LitersIn(Hosted.Backpack, bucket) == 2, "letting go of right-click should stop the pour");
        point = RightPress(at, 0);
        try {
            await Until(() => world.Backpack[Bucket.Item] == 1 && Vessels.LitersIn(world.Backpack, Bucket.Item) == 0, "the bucket emptying while right-click is held again", 4);
        } finally { RightRelease(point); }
        SetHotbarSlot(Hosted, 8, previous);
        world.SelectHotbar(active);
        Drop(Hosted, Bucket.Item);
        await WarpAndWait(home);
    }

    /// <summary>A bucket put down on the roof barrel slot pours into the barrel, and the barrel taken from its slot and put down on the bucket fills it back.</summary>
    private async Task CheckABucketAndTheRoofBarrelPourIntoEachOther() {
        var home = Hosted.Player;
        var cabin = Hosted.Add(ThingKind.Hut, home + new Vector2(0, 4));
        StockVessel(Hosted, cabin.Inventory, Barrel.Item, Water.Liquid, 45);
        string bucket = GiveVessel(Hosted, Bucket.Item, Water.Liquid, 10);
        await Until(() => world.Backpack[bucket] == 1, "the player carrying a bucket of water", 2);
        await ClickOn(cabin);
        await Until(() => Shows(cabin), "the cabin page", 2);
        await UnrollTools(); await ShowBackpack();
        await Carry(BagCellOf(bucket), (ItemSlot)panel.ToolsWindow.FindChild("cabin_barrel", true, false)!);
        await Until(() => Vessels.Count(Hosted.Find(cabin.Id)!.Inventory, Barrel.Item, Water.Liquid, 50) == 1, "the roof barrel filling from the bucket", 3);
        Require(Vessels.LitersIn(Hosted.Backpack, bucket) == 5 && HasLabel(panel.ToolsWindow, "50/50 L"),
            "the bucket should keep the five liters that did not fit, and the slot show a full barrel");
        cursor.Release();
        var slot = (ItemSlot)panel.ToolsWindow.FindChild("cabin_barrel", true, false)!;
        await Carry(slot, BagCellOf(bucket));
        await Until(() => Vessels.LitersIn(Hosted.Backpack, bucket) == 10, "the bucket filling from the roof barrel put down on it", 3);
        Require(Vessels.Count(Hosted.Find(cabin.Id)!.Inventory, Barrel.Item, Water.Liquid, 45) == 1 && HasLabel(panel.ToolsWindow, "45/50 L"),
            "the roof barrel should give the bucket five liters and stay in its slot");
        await CloseWithEsc();
        RemoveThings(Hosted, thing => thing == cabin);
        Drop(Hosted, bucket);
        await WarpAndWait(home);
    }

    /// <summary>A double click on a cooking table's jam eats a liter of it where it lies, and picks nothing up.</summary>
    private async Task CheckDoubleClickingJamInACookingTableEatsALiter() {
        var table = Hosted.Add(ThingKind.Cooktable, Hosted.Player + new Vector2(2, 0));
        Hosted.SetRecipe(table, BerryJam.Liquid);
        table.Inventory.Add(BerryJam.Liquid, 3);
        await ClickOn(table);
        await Until(() => Named($"output_{BerryJam.Liquid}") is ItemSlot cell && cell.TooltipText.Contains('3'), "the table's jam showing", 2);
        await DoubleClick(Named($"output_{BerryJam.Liquid}")!);
        await Until(() => Hosted.Find(table.Id)!.Inventory[BerryJam.Liquid] == 2, "a double click eating a liter of the table's jam", 2);
        Require(cursor.Empty, "a double click on jam must not pick it up");
        await CloseWithEsc();
        RemoveThings(Hosted, thing => thing == table);
        Settle();
    }
}
