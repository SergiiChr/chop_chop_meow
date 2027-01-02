using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene MineNetScene => new("mine", null, HostChecksTheGuestWorksTheMine, GuestWorksTheMine, Slow: true);
    private NetScene MineCaveInNetScene => new("mine-cave-in", null, HostChecksTheGuestSurvivesAMineCaveIn, GuestSeesTheMineCaveIn, Slow: true);

    private async Task HostChecksTheGuestWorksTheMine(PlayerState guest) {
        MineCaveInSteps.SetCaveInRolls(Hosted);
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

    private async Task HostChecksTheGuestSurvivesAMineCaveIn(PlayerState guest) {
        var home = guest.Pos;
        var hostHome = HostedMe.Pos;
        var mine = MineOreSteps.OpenIronMine(Hosted);
        int hostPicks = Give(Hosted, "steel_pick");
        int guestPicks = Give(guest, "steel_pick");
        int guestShovels = Give(guest, "steel_shovel");
        for (int i = 0; i < 8; i++) MineOreSteps.ExcavateLayer(Hosted, mine);
        Hosted.ResetGather();
        Warp(HostedMe, hostHome);
        MineCaveInSteps.SetCaveInRolls(Hosted, 0);
        var worker = WorkerSteps.AddWorkerOnStrike(Hosted, new MinePassage(mine).At(3.75f, -.82f));
        Warp(guest, new MinePassage(mine).At(4.18f));
        Signal("mine-cave-in-ready");
        await Until(() => mine.MineLastIncidentDay > 0 && new MinePassage(mine).Contains(guest.Pos),
            "the guest opening a section that collapses and being moved clear on the server", 14);
        await Signaled("mine-cave-in-seen");
        Require(worker.Health == 0 && !Hosted.Workers.Contains(worker), "the guest's collapse must kill the worker on the host");
        Require(MinePassage.Length(mine) > 2.5f && mine.MineSafety == MineSafety.WorkSafely,
            "the guest must be able to shovel the rubble after the server restores safe work");
        Warp(guest, home);
        Drop(Hosted, "steel_pick", hostPicks);
        Drop(guest, "steel_pick", guestPicks);
        Drop(guest, "steel_shovel", guestShovels);
        RemoveThings(Hosted, t => t == mine || t.MineDepositOf == mine.Id || t.HumanCorpse?.ActorId == worker.Id);
    }

    private async Task GuestSeesTheMineCaveIn() {
        await Signaled("mine-cave-in-ready");
        var mine = await Until(() => world.ThingsOf(ThingKind.Mine).SingleOrDefault(),
            t => t != null && new MinePassage(t).AtFace(world.Player), "the guest arriving at the open 5 m face", 8);
        var before = new MinePassage(mine!);
        var worker = await Until(() => world.Workers.FirstOrDefault(w => before.Contains(w.Pos)),
            w => w != null, "the guest seeing the worker in the passage", 6);
        await Until(() => view.PickMineFace(view.Screen(before.Face, .95f), out _)?.Id == mine!.Id, "the guest seeing the mine face under the pointer", 5);
        int heard = sounds.Played;
        world.Mines.SetSafety(mine!, MineSafety.DigWithoutSupports);
        await Until(() => world.Find(mine!.Id)?.MineSafety == MineSafety.DigWithoutSupports, "the unsafe setting reaching the guest", 6);
        var point = RightPress(before.Face, .95f);
        await Until(() => world.Find(mine!.Id) is { MineRubble: > 0, MineSafety: MineSafety.WorkSafely } collapsed
            && new MinePassage(collapsed).Contains(world.Player) && sounds.Heard("mine_cave_in", heard),
            "the guest seeing the collapsed face, hearing it and being moved out of the rubble", 8);
        RightRelease(point);
        await Until(() => world.Workers.All(w => w.Id != worker!.Id)
            && world.ThingsOf(ThingKind.HumanCorpse).Any(t => t.HumanCorpse?.ActorId == worker!.Id),
            "the guest seeing the worker's death from the same cave-in", 6);
        var after = new MinePassage(world.Find(mine!.Id)!);
        Require(after.OpenLength == 2.5f && !world.CanStand(before.At(4)), "the guest must see the same closed floor as the server");
        var rock = view.FindChild($"MineCaveInRock{worker!.Id}", true, false);
        Require(rock != null, "the guest must see the rock falling on the worker even if the worker's removal arrives first");
        panel.Select(world.Find(mine.Id)!);
        await Until(() => HasLabel(panel, "0 days since the last incident") && OnPage("mine_safety") is OptionButton { Selected: 0 },
            "the mine panel showing the new incident date and safe setting", 5);
        await CloseWithEsc();
        await Until(() => !GodotObject.IsInstanceValid(rock), "the fall finishing before aiming at the new face", 9);
        point = RightPress(after.Face, .52f);
        await Until(() => MinePassage.Length(world.Find(mine.Id)!) > after.OpenLength, "the guest shoveling the rubble through real input", 8);
        RightRelease(point);
        Signal("mine-cave-in-seen");
        await Until(() => world.ThingsOf(ThingKind.Mine).Count == 0, "the guest returning to the clearing", 5);
    }
}
