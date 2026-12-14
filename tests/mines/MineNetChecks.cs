using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene MineNetScene => new("mine", null, HostChecksTheGuestWorksTheMine, GuestWorksTheMine, Slow: true);

    private async Task HostChecksTheGuestWorksTheMine(PlayerState guest) {
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = Hosted.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        var home = guest.Pos;
        int picks = Give(guest, "steel_pick");
        Require(Give(guest, "wood") == 1, "the test guest must have Wood for Supply");
        int oreBefore = guest.Backpack["iron_ore"];
        Warp(guest, cliff.MineSpot - cliff.Face * 4.5f);
        Signal("mine-ready");
        await Until(() => mine.Output!["stone"] > 0, "the server receiving the guest's work at the mine face", 9);
        var deposit = await Until(() => Hosted.ThingsOf(ThingKind.Iron).FirstOrDefault(t => t.MineDepositOf == mine.Id),
            ore => ore != null, "the server exposing the first iron deposit", 12);
        Require(guest.Backpack["iron_ore"] == oreBefore && mine.Output!.Count == mine.Output["stone"], "excavating must only produce stone");
        int reserve = deposit!.Remaining;
        Signal("mine-deposit-ready");
        await Until(() => guest.Backpack["iron_ore"] > oreBefore, "the host awarding ore from the deposit", 10);
        await Until(() => mine.MineSafety == MineSafety.DigWithoutSupports && mine.Inventory["wood"] == 1,
            "the host accepting the guest’s safety setting and Supply delivery", 8);
        await Signaled("mine-ore-seen");
        Require(deposit.Remaining + guest.Backpack["iron_ore"] - oreBefore == reserve, "the guest's ore must come out of this deposit");
        Warp(guest, home);
        Drop(guest, "steel_pick", picks);
        Drop(guest, "iron_ore", guest.Backpack["iron_ore"] - oreBefore);
        RemoveThings(Hosted, t => t == mine || t.MineDepositOf == mine.Id);
    }

    private async Task GuestWorksTheMine() {
        await Signaled("mine-ready");
        var cliff = Cliff.Of(ThingKind.Iron);
        var face = cliff.MineSpot - cliff.Face * 5.28f;
        var nextFloor = cliff.MineSpot - cliff.Face * 5.4f;
        await Until(() => world.ThingsOf(ThingKind.Mine).Any() && world.Player.DistanceTo(face) < 1
            && view.PickMineFace(view.Screen(face, .95f), out _) != null, "the guest seeing the mine face within reach", 7);
        Require(!world.CanStand(nextFloor), "the guest must see solid rock before the face advances");
        var point = RightPress(face, .95f);
        await Until(() => world.ThingsOf(ThingKind.Mine).Single().Output!["stone"] > 0 && world.CanStand(nextFloor),
            "the guest seeing the excavated stone and its new walkable floor", 6);
        await Signaled("mine-deposit-ready");
        RightRelease(point);
        var mine = world.ThingsOf(ThingKind.Mine).Single();
        var deposit = await Until(() => world.ThingsOf(ThingKind.Iron).FirstOrDefault(t => t.MineDepositOf == mine.Id),
            ore => ore != null && view.Pick(view.Screen(ore.Pos, .32f))?.Id == ore.Id, "the exposed iron being visible and selectable", 6);
        int oreBefore = world.Backpack["iron_ore"], reserve = deposit!.Remaining;
        point = RightPress(deposit.Pos, .32f);
        await Until(() => world.Backpack["iron_ore"] > oreBefore && world.Find(deposit.Id)!.Remaining < reserve,
            "the guest receiving ore and seeing the deposit shrink", 8);
        RightRelease(point);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        world.Mines.Supply(mine, "wood", 1);
        await Until(() => world.Find(mine.Id) is { MineSafety: MineSafety.DigWithoutSupports } changed
            && changed.Inventory["wood"] == 1, "the safety setting and supplied wood reaching the guest", 7);
        Signal("mine-ore-seen");
        // The next scene aims at the cabin by its screen position, so let the return trip reach this window first.
        await Until(() => world.ThingsOf(ThingKind.Mine).Count == 0, "the guest receiving the return to the clearing", 5);
    }
}
