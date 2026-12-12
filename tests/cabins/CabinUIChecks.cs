using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static PlayerSteps;
using static CabinSteps;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of cabins: a click opening the page, going in by a double click or Enter, the page inside and stepping out.</summary>
    private async Task RunCabinUIChecks() {
        await TestClean(CheckADoubleClickTakesAPlayerIntoACabinWhereTheyLockUpAndStepOutAgain);
        await TestClean(CheckCabinHasARoofBarrelSlotAndOffersHaulWhileABarrelIsMounted);
        await TestClean(CheckTheCabinForecastUpdatesWhenTheRoofBarrelRunsDry);
        await TestClean(CheckAClickOpensACabinPageWhoseEnterWalksAroundAStationAndCanBeCancelled);
        await TestClean(CheckUnreachableCabinDoorLeavesThePlayerFreeToWalk);
    }

    private async Task CheckTheCabinForecastUpdatesWhenTheRoofBarrelRunsDry() {
        var home = Hosted.Player;
        var cabin = Hosted.Add(ThingKind.Hut, home + new Vector2(0, 4));
        StockVessel(Hosted, cabin.Inventory, Barrel.Item, Water.Liquid, Bucket.Capacity);
        Give(Hosted, Bucket.Item);
        await ClickOn(cabin);
        await Until(() => Shows(cabin) && HasLabel(panel, "Water is refilled from the roof barrel."),
            "the cabin forecast showing that the roof barrel has water", 2);
        await UnrollTools(); await ShowBackpack();
        var slot = (ItemSlot)panel.ToolsWindow.FindChild("cabin_barrel", true, false)!;
        await Carry(slot, BagCellOf(Bucket.Item));
        await Until(() => slot.GetChildren().OfType<Badge>().Any(badge => badge.IsVisibleInTree() && badge.Text == "0/50 L"),
            "the mounted roof barrel emptying into the bucket", 3);
        Require(HasLabel(panel, "Roof barrel is empty") && !HasLabel(panel, "Water is refilled"),
            "Drawing the last water should change the cabin forecast to say the roof barrel is empty.");

        await CloseWithEsc();
        RemoveThings(Hosted, thing => thing == cabin);
        DropVessels(Hosted, Bucket.Item, Water.Liquid, Bucket.Capacity);
        await WarpAndWait(home);
    }

    private async Task CheckAClickOpensACabinPageWhoseEnterWalksAroundAStationAndCanBeCancelled() {
        var home = Hosted.Player;
        var cabin = Hosted.Add(ThingKind.Hut, home + new Vector2(0, -4));
        var bench = Hosted.Add(ThingKind.Bench, Doorways.DoorPoint(cabin) + Vector2.Down * 2);
        await WarpAndWait(Doorways.DoorPoint(cabin) + Vector2.Down * 6);
        var standing = world.Player;
        await ClickOn(cabin);
        await Until(() => Shows(cabin), "a click on the cabin opening its page", 2);
        var enter = FindButton(panel, "Enter")!;
        // Watch the player for a while: a walk to the door that started late must not pass unseen.
        await Seconds(.3);
        Require(world.Player == standing && !player.Entering(Shown(cabin)) && enter.GetThemeStylebox("normal") == Style.Pill(Style.Sage).Item1,
            "A single click on a cabin must only open its page, not walk to its door.");
        await Click(enter);
        await Until(() => enter.GetThemeStylebox("normal") == Style.Pill(Style.Mustard).Item1, "highlighted Enter while walking to the cabin", 2);
        await Click(enter);
        Require(enter.GetThemeStylebox("normal") == Style.Pill(Style.Sage).Item1, "cancelling should clear the highlight");
        var stopped = world.Player;
        // Watch the player for a while: a cancelled walk that started again must not pass unseen.
        await Seconds(.3);
        Require(world.Player == stopped && !player.Entering(Shown(cabin)) && world.Sheltered == 0, "clicking Enter again should stop the automatic walk");
        await Click(enter);
        await Until(() => world.Sheltered == cabin.Id && world.Door == Doorway.None, "walking around the bench and stepping inside", 7);
        await Until(() => FindButton(panel, "Exit the cabin.") != null, "the cabin panel showing the exit button", 2);
        await Click(FindButton(panel, "Exit the cabin.")!);
        await Until(() => world.Sheltered == 0 && world.Door == Doorway.None, "stepping out of the cabin", 4);
        RemoveThings(Hosted, thing => thing == cabin || thing == bench);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    private async Task CheckUnreachableCabinDoorLeavesThePlayerFreeToWalk() {
        var home = Hosted.Player;
        var cabin = Hosted.Add(ThingKind.Hut, home + new Vector2(0, -4));
        // An old layout can have a building on the door spot that new construction keeps clear.
        var bench = Hosted.Add(ThingKind.Bench, Doorways.DoorPoint(cabin));
        await DoubleClickOn(cabin);
        await Until(() => messages.Last == "No clear path to the cabin door.", "the blocked-door message", 2);
        await Until(() => FindButton(panel, "Enter")?.GetThemeStylebox("normal") == Style.Pill(Style.Sage).Item1,
            "the cabin panel clearing Enter's highlight after an unreachable door", 2);
        var stopped = world.Player;
        await Holding(Key.D, () => Until(() => world.Player.DistanceTo(stopped) > .2f, "the player walking away from the unreachable door", 2));
        Require(world.Player.DistanceTo(stopped) > .2f && world.Sheltered == 0, "the player can walk away from an unreachable door");
        RemoveThings(Hosted, thing => thing == cabin || thing == bench);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    private async Task CheckCabinHasARoofBarrelSlotAndOffersHaulWhileABarrelIsMounted() {
        var home = Hosted.Player;
        var cabin = Hosted.Add(ThingKind.Hut, home + new Vector2(0, 4));
        Give(Hosted, Barrel.Item);
        string bucket = GiveVessel(Hosted, Bucket.Item, Water.Liquid, Bucket.Capacity);
        await Until(() => world.Backpack[Barrel.Item] == 1 && world.Backpack[bucket] == 1, "the player carrying an empty barrel and a full bucket", 2);
        await DoubleClickOn(cabin);
        await Until(() => Shows(cabin) && world.Sheltered == cabin.Id && world.Door == Doorway.None, "the cabin page after entering", 5);
        var slot = panel.ToolsWindow.FindChild("cabin_barrel", true, false) as ItemSlot;
        Require(panel.ToolsWindow.Visible && slot != null && HasLabel(panel.ToolsWindow, "Roof barrel") && HasLabel(panel.ToolsWindow, "Empty"),
            "The cabin must show an empty barrel slot in its Tools window.");
        Require(panel.ToolsWindow.GetGlobalRect().End.X <= panel.GetGlobalRect().Position.X, "The Tools window must stand left of the cabin page.");
        Require(Named("workers") == null, "A cabin without a barrel must not offer Haul.");

        await UnrollTools(); await ShowBackpack();
        await Carry(BagCellOf(Barrel.Item), slot!);
        await Until(() => cursor.Empty && world.Find(cabin.Id)?.Inventory[Barrel.Item] == 1 && Named("workers") is { Visible: true },
            "the cabin offering Haul as soon as the barrel goes in", 3);
        Require(HasLabel(panel.ToolsWindow, "Steel barrel") && HasLabel(panel.ToolsWindow, "0/50 L"),
            "The Tools window must name the mounted barrel and show it is empty.");
        Require(HasLabel(panel, "Roof barrel is empty"), "The sleep forecast should say that the mounted roof barrel is empty.");

        await Holding(Key.Shift, () => Click(BagCellOf(bucket)));
        await Until(() => HasLabel(panel.ToolsWindow, "10/50 L"), "the roof barrel filling from the bucket", 3);
        string item = Barrel.FilledIn(world.Find(cabin.Id)!.Inventory)!;
        Require(HasLabel(panel, "Water is refilled from the roof barrel."), "The sleep forecast should name its mounted roof barrel.");
        Require(OnPage("thirst")?.TooltipText == "Thirst at dawn 100%",
            "A cabin barrel with plenty of water must show a full thirst gauge at dawn.");

        await Holding(Key.Shift, () => Click((ItemSlot)panel.ToolsWindow.FindChild("cabin_barrel", true, false)!));
        await Until(() => world.Backpack[item] == 1 && Named("workers") == null && HasLabel(panel.ToolsWindow, "Empty"),
            "taking back the barrel, hiding Haul and leaving the slot empty", 3);
        Require(!HasLabel(panel, "Water is refilled") && !HasLabel(panel, "Roof barrel is empty"),
            "Removing the roof barrel should also remove the sleep refill note.");
        Drop(Hosted, item);
        Drop(Hosted, Bucket.Item);
        await Click(FindButton(panel, "Exit the cabin.")!);
        await Until(() => world.Sheltered == 0 && world.Door == Doorway.None, "stepping out of the cabin", 4);
        RemoveThings(Hosted, thing => thing == cabin);
        await CloseWithEsc();
        Require(!panel.ToolsWindow.Visible, "The Tools window must close with the cabin page.");
        await WarpAndWait(home);
    }

    /// <summary>
    /// A double click takes a player into a cabin, walking or standing; inside they lock the door, see what a night's sleep would
    /// leave them and cannot walk out, and using the exit button lets them out and unlocks the door.
    /// It is one visit to a cabin from the first double click to the last step out, which loses its point when split.
    /// </summary>
    private async Task CheckADoubleClickTakesAPlayerIntoACabinWhereTheyLockUpAndStepOutAgain() {
        var home = Hosted.Player;
        await CloseWithEsc();
        var hut = Hosted.Add(ThingKind.Hut, world.Player + new Vector2(0, 4));
        // The double click lands while the player is still walking, as when running from a wolf.
        await Holding(Key.D, async () => {
            await Until(() => world.Player.DistanceTo(home) > .05f && view.PropOf(hut.Id) is HutProp, "the player already walking with the cabin in sight", 2);
            await DoubleClick(view.Screen(hut.Pos, 1.5f));
            await Until(() => world.Door == Doorway.Entering && world.Me.DoorTime > .12f, "stepping up to the cabin door", 4);
            CheckBodyAtDoor(hut, "entering");
            await Until(() => world.Sheltered == hut.Id && Shows(hut), "a cabin double clicked while walking taking the player inside and opening", 4);
        });
        await Until(() => view.PropOf(hut.Id) is HutProp { Open: 0 }, "the cabin's door closing behind the player once they are inside", 3);
        await Until(() => Named("sleep") is { Visible: true }, "the Sleep button appearing after entering", 2);
        // The door's key shows under the door's button for a player inside; a click turns it, which locks the door.
        await Until(() => Named("key") is { Visible: true }, "the cabin page showing the door's key to a player inside", 2);
        await Click(Named("key")!);
        await Until(() => world.Find(hut.Id) is { Locked: true }, "a click on the key locking the cabin's door", 2);
        RunUntilNight(Hosted); SetNeeds(Hosted, hunger: 5);
        await Until(() => HasLabel(panel, "up to ") && Named("sleep")?.TooltipText.Contains("Sleep now") == true,
            "low hunger should shorten the forecast without blocking sleep", 2);
        // Under "Stats after sleep" the page shows only what a night would leave, each capsule over its icon as in the corner; a fed night heals.
        SetNeeds(Hosted, 100, 100, 40);
        await Until(() => (panel.FindChild("health", true, false) as Control)?.TooltipText == $"Health at dawn {Hosted.Sleep.Preview(hut).Health:0}%" && Hosted.Sleep.Preview(hut).Health > 40,
            "the cabin page showing the health a fed night's sleep would leave", 2);
        Require(HasLabel(panel, "Stats after sleep") && panel.FindChildren("*", "", true, false).OfType<NeedGauge>().Count() == 3,
            "The cabin page must title its needs \"Stats after sleep\" and show a heart, a stomach and a droplet under them.");
        Require(!HasLabel(panel, "Water is refilled"), "A cabin without a roof barrel should omit the sleep refill note.");
        SetNeeds(Hosted, hunger: 5);
        RunUntilMorning(Hosted);
        // Hold a movement key across game updates to check that sustained movement input keeps the player inside.
        await Holding(Key.S, () => Seconds(.2));
        Require(world.Sheltered == hut.Id, "Moving must not step the player out of the cabin.");
        await Click(FindButton(panel, "Exit the cabin.")!);
        Require(world.Sheltered == 0, "The exit button must leave the cabin.");
        await Until(() => world.Door == Doorway.Leaving && world.Me.DoorTime > .12f, "stepping out of the cabin door", 2);
        var start = CheckBodyAtDoor(hut, "starting to leave");
        await Until(() => world.Door == Doorway.Leaving && world.Me.DoorTime > .45f, "moving out through the cabin door", 2);
        var later = CheckBodyAtDoor(hut, "further through the exit");
        Require(later.DistanceTo(Doorways.DoorPoint(hut)) < start.DistanceTo(Doorways.DoorPoint(hut)) - .15f,
            "the player model should move toward the doorstep while leaving");
        await Until(() => world.Find(hut.Id) is { Locked: false } && Named("key") is { Visible: false }, "stepping out unlocking the door and hiding its key", 2);
        Require(Named("sleep") is { Visible: false }, "the Sleep button must be hidden outside the cabin.");
        // With no key held the player stops where they stepped in, right by the door.
        await DoubleClick(view.Screen(hut.Pos, 1.5f));
        await Until(() => world.Sheltered == hut.Id, "a double click on the cabin taking a standing player inside", 4);
        await Until(() => view.PropOf(hut.Id) is HutProp { Open: 0 }, "the cabin's door closing behind a player who stepped in from beside it", 3);
        // A click on the cabin from inside opens its page again, and stepping out then keeps the player out.
        await CloseWithEsc();
        await Click(view.Screen(hut.Pos, 1.5f));
        await Click(FindButton(panel, "Exit the cabin.")!);
        await Until(() => world.Sheltered == 0 && world.Door == Doorway.None && view.PropOf(hut.Id) is HutProp { Open: 0 },
            "the player outside with the door closed after stepping out", Doorways.LeaveSeconds + 2);
        Require(!player.Entering(Shown(hut)), "A player who clicked the cabin they were in and stepped out must stay outside.");
        RemoveThings(Hosted, t => t == hut); await CloseWithEsc();
        await WarpAndWait(home);
    }

    private Vector2 CheckBodyAtDoor(Thing cabin, string action) {
        var root = view.RigOf(world.Me.Id)!.Root;
        var feet = new Vector2(root.Position.X, root.Position.Z);
        Require(root.Visible && feet.DistanceTo(Doorways.DoorPoint(cabin)) < DoorwayPath.IntoCabin.Length() + .2f,
            $"the player model should stay visible at the doorway while {action}, feet at {feet}");
        return feet;
    }
}
