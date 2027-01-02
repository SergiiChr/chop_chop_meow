using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private const int SteelCarrySaveSlot = 2;
    private NetScene MineSteelSupportNetScene => new("mine steel support", null, HostSeesTheGuestOrderDeliveryAndFitSteel, GuestOrdersAndFitsSteelForTheMine, Slow: true);

    /// <summary>Keeps one delivery through a real host save and the guest's return, so both windows see the same unfinished and fitted beam.</summary>
    private async Task HostSeesTheGuestOrderDeliveryAndFitSteel(PlayerState guest) {
        await Signaled("steel-guest-ready");
        float clock = Hosted.Time;
        var home = guest.Pos;
        var hostHome = HostedMe.Pos;
        // The earlier barrel scene leaves empty barrels in the guest's hands.
        int barrels = Drop(guest, Barrel.Item);
        SkipClock(Hosted, (.06f - Hosted.DayPhase) * Hosted.Data.DaySeconds);
        NourishEveryone(Hosted);
        var mine = MineOreSteps.OpenIronMine(Hosted);
        var miner = MineCaveInSteps.AddMinerWithTimber(Hosted, mine, 3);
        var passage = new MinePassage(mine);
        int chest = Hosted.ThingsOf(ThingKind.Chest).Single(t => t.Pos == passage.At(-3.5f, 2.5f)).Id;
        Work(Hosted, 340, () => MinePassage.Length(mine) == 20);
        Require(MinePassage.Length(mine) == 20, "the host crew must reach the timber limit");
        passage = new MinePassage(mine);
        Hosted.SetDuty(miner, mine, JobKind.Mine, false);
        SkipClock(Hosted, (.3f - Hosted.DayPhase) * Hosted.Data.DaySeconds);
        var approach = passage.At(-4.5f);
        RemoveThings(Hosted, t => t.Kind == ThingKind.Tree && t.Pos.DistanceSquaredTo(approach) < 25);
        var beam = Hosted.Add(ThingKind.SteelBeam, passage.At(-6.35f), 1, passage.Inward.Angle());
        var helper = AddWorker(Hosted, passage.At(-6, .5f));
        miner.Pos = passage.At(-6, -.5f);
        Warp(guest, passage.At(-5.5f, -2.4f));
        int mineWarp = guest.Warp;
        Require(Hosted.As(guest, () => Hosted.Reaches(beam)), "the guest must be awake and outside within reach of the beam");
        Signal("steel-mine-ready", mineWarp.ToString(CultureInfo.InvariantCulture));
        await Until(() => beam.HeavyOrderBy == guest.Id, "the host accepting the guest's delivery order", 10);
        Work(Hosted, 25, () => Hosted.Mines.Steel.Supplied(mine) == 1 && beam.HeavyOrderBy == 0);
        Require(Hosted.Mines.Steel.Supplied(mine) == 1, "the delivery must reach Supply before the guest starts fitting");
        await Signaled("steel-mine-supplied");
        Warp(guest, passage.At(18.9f, .35f));
        Signal("steel-face-ready", guest.Warp.ToString(CultureInfo.InvariantCulture));
        await Until(() => guest.HeavyCarryId == beam.Id && mine.MineFittingBeam == beam.Id,
            "the host reserving the delivered beam for the guest’s Steel support plan", 10);
        Work(Hosted, 55, () => beam.HeavyCarried && passage.Depth(beam.Pos) > 11);
        Require(beam.HeavyCarried && passage.Depth(beam.Pos) is > 11 and < 14 && !Hosted.Reached(MineSteelSupports.FirstFitted),
            "the host must save while the guest and helper are still carrying the beam inside");
        float savedFrom = passage.Depth(beam.Pos);
        await KeyStroke(Key.Escape);
        await Click(menu.SaveButton);
        await Click(FindButton(startMenu.Screen, Saves.SlotLabel(SteelCarrySaveSlot))!);
        await Until(() => Saves.SlotUsed(SteelCarrySaveSlot), "the host saving during the manual carry", 5);
        Signal("steel-carry-saved");
        await Until(() => Hosted.Players.Count == 1, "the guest leaving before the host loads the carry", 10);
        ShowStart();
        await LoadAndHost(SteelCarrySaveSlot);
        mine = Hosted.Find(mine.Id)!;
        beam = Hosted.Find(beam.Id)!;
        miner = Hosted.Workers.Single(w => w.Id == miner.Id);
        helper = Hosted.Workers.Single(w => w.Id == helper.Id);
        Require(Hosted.ThingsOf(ThingKind.SteelBeam).Count == 1 && !beam.HeavyCarried && beam.HeavyOrderBy == 0
            && passage.Depth(beam.Pos) >= savedFrom - .1f && passage.Contains(beam.Pos) && mine.MineFittingBeam == 0
            && Hosted.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active,
            $"loading must keep the same beam in the passage and release the unfinished fitting. Beam depth {passage.Depth(beam.Pos):0.##} m, starting from {savedFrom:0.##} m. Fitting beam {mine.MineFittingBeam}, order {beam.HeavyOrderBy}, carried {beam.HeavyCarried}");
        int firstFits = 0;
        void FirstFit(Thing _, int depth) { Require(depth == 20, "the first fitted support must be at 20 m"); firstFits++; }
        var supports = Hosted.Mines.Steel;
        supports.FirstSupportFitted += FirstFit;
        Signal("steel-host-loaded");
        await Until(() => Hosted.Players.Count == 2, "the guest joining the loaded mine save", 55);
        guest = ConnectedGuest;
        await Until(() => guest.HeavyCarryId == beam.Id && mine.MineFittingBeam == beam.Id,
            "the returning guest claiming the same beam again", 12);
        Work(Hosted, 75, () => beam.Progress > 0);
        await Until(() => Hosted.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed,
            "the guest and helper finishing the support in real time", 8);
        RunUntilOnDutyFor(Hosted, 30);
        miner.Pos = passage.At(18.8f);
        Hosted.SetDuty(miner, mine, JobKind.Mine, true);
        Work(Hosted, 30, () => MinePassage.Length(mine) > 20);
        Require(Hosted.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed && MinePassage.Length(mine) > 20 && firstFits == 1,
            "the shared mine must advance safely after the guest fits the original beam and signals the first fit once");
        await Signaled("steel-mine-fitted");
        Require(firstFits == 1 && Hosted.Find(beam.Id) == null, "a second guest placement must neither refit the support nor recreate the beam");
        supports.FirstSupportFitted -= FirstFit;
        miner.Tool = "";
        Hosted.Fire(miner);
        Hosted.Fire(helper);
        RemoveThings(Hosted, t => t == mine || t.Id == chest || t.MineDepositOf == mine.Id);
        if (barrels > 0) Give(guest, Barrel.Item, barrels);
        Warp(guest, home);
        Signal("steel-return", guest.Warp.ToString(CultureInfo.InvariantCulture));
        Warp(HostedMe, hostHome);
        SkipClock(Hosted, clock - Hosted.Time);
    }

    private async Task GuestOrdersAndFitsSteelForTheMine() {
        Signal("steel-guest-ready");
        int mineWarp = int.Parse(await Signaled("steel-mine-ready"), CultureInfo.InvariantCulture);
        var beam = await Until(() => world.ThingsOf(ThingKind.SteelBeam).SingleOrDefault(),
            t => t != null && world.Me.Warp == mineWarp && world.Reaches(t), "the guest seeing the beam within reach", 10);
        var mine = await Until(() => world.ThingsOf(ThingKind.Mine).SingleOrDefault(),
            t => t != null && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active, "the guest receiving the steel support plan");
        world.HeavyCarry.Start(beam!, default, false, mine);
        await Until(() => world.Mines.Steel.Supplied(mine!) == 1, "the guest seeing one beam in Supply", 8);
        Signal("steel-mine-supplied");
        int faceWarp = int.Parse(await Signaled("steel-face-ready"), CultureInfo.InvariantCulture);
        var passage = new MinePassage(mine!);
        await Until(() => world.Me.Warp == faceWarp && passage.Contains(world.Player), "the guest reaching the steel support point", 8);
        world.Construction.Build(ThingKind.SteelSupport, passage.At(19.8f, .4f));
        int mineId = mine!.Id, beamId = beam!.Id;
        await Signaled("steel-carry-saved");
        if (world.Me.HeavyCarryId != 0) {
            await KeyStroke(Key.Escape);
            await Until(() => world.Me.HeavyCarryId == 0, "the guest lowering the beam in the game the host just saved", 5);
        }
        if (menu.Visible) await KeyStroke(Key.Escape);
        await LeaveGame();
        await Signaled("steel-host-loaded");
        await JoinFromStart();
        mine = world.Find(mineId);
        beam = world.Find(beamId);
        Require(mine is { MineFittingBeam: 0 } && beam is { HeavyCarried: false, HeavyOrderBy: 0 }
            && passage.Contains(beam.Pos) && passage.Contains(world.Player) && world.Me.HeavyCarryId == 0
            && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active,
            "the returning guest must see the original beam on the floor and the steel goal still active");
        world.Construction.Build(ThingKind.SteelSupport, passage.At(19.8f, .4f));
        await Until(() => world.Find(beamId) is { HeavyCarried: true, Progress: > 0 } && view.PlayerRig.ToolShown == "steel_hammer",
            "the returning guest seeing their hammer before the support is complete", 10);
        await Until(() => mine!.MineSteelSupports == 8 && MinePassage.Length(mine) > 20 && world.Find(beam!.Id) == null
            && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed, "the guest seeing the fitted support and the completed goal", 10);
        world.Construction.Build(ThingKind.SteelSupport, passage.At(19.8f, .4f));
        Signal("steel-mine-fitted");
        int returnWarp = int.Parse(await Signaled("steel-return"), CultureInfo.InvariantCulture);
        await Until(() => world.Find(mine!.Id) == null && world.Me.Warp == returnWarp, "the guest receiving the return from the mine", 8);
    }
}
