using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene MineSteelSupportNetScene => new("mine steel support", null, HostFitsTheBeamDeliveredByTheGuest, GuestOrdersSteelForTheMine, Slow: true);

    private async Task HostFitsTheBeamDeliveredByTheGuest(PlayerState guest) {
        float clock = Hosted.Time;
        var home = guest.Pos;
        var hostHome = HostedMe.Pos;
        SkipClock(Hosted, (.06f - Hosted.DayPhase) * Hosted.Data.DaySeconds);
        NourishEveryone(Hosted);
        var mine = MineOreSteps.OpenIronMine(Hosted);
        var miner = MineCaveInSteps.AddMinerWithTimber(Hosted, mine, 3);
        var passage = new MinePassage(mine);
        var chest = Hosted.ThingsOf(ThingKind.Chest).Single(t => t.Pos == passage.At(-3.5f, 2.5f));
        Work(Hosted, 340, () => MinePassage.Length(mine) == 20);
        Require(MinePassage.Length(mine) == 20, "the host crew must reach the timber limit");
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
        Require(Hosted.Mines.Steel.Supplied(mine) == 1, "the delivery must reach Supply before the guest assigns a miner");
        await Signaled("steel-mine-supplied");
        Hosted.SetDuty(miner, mine, JobKind.Mine, true);
        Work(Hosted, 90, () => MinePassage.Length(mine) > 20);
        Require(Hosted.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed && MinePassage.Length(mine) > 20,
            "the shared mine must advance safely after the guest's delivery");
        await Signaled("steel-mine-fitted");
        miner.Tool = "";
        Hosted.Fire(miner);
        Hosted.Fire(helper);
        RemoveThings(Hosted, t => t == mine || t == chest || t.MineDepositOf == mine.Id);
        Warp(guest, home);
        Warp(HostedMe, hostHome);
        SkipClock(Hosted, clock - Hosted.Time);
    }

    private async Task GuestOrdersSteelForTheMine() {
        int mineWarp = int.Parse(await Signaled("steel-mine-ready"), CultureInfo.InvariantCulture);
        var beam = await Until(() => world.ThingsOf(ThingKind.SteelBeam).SingleOrDefault(),
            t => t != null && world.Me.Warp == mineWarp && world.Reaches(t), "the guest seeing the beam within reach", 10);
        var mine = await Until(() => world.ThingsOf(ThingKind.Mine).SingleOrDefault(),
            t => t != null && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active, "the guest receiving the steel support plan");
        world.HeavyCarry.Start(beam!, default, false, mine);
        await Until(() => world.Mines.Steel.Supplied(mine!) == 1, "the guest seeing one beam in Supply", 8);
        Signal("steel-mine-supplied");
        await Until(() => mine!.MineSteelSupports == 8 && MinePassage.Length(mine) > 20 && world.Find(beam!.Id) == null
            && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed, "the guest seeing the fitted support and the completed goal", 10);
        Signal("steel-mine-fitted");
        await Until(() => world.Find(mine!.Id) == null && world.Me.Warp > mineWarp,
            "the guest receiving the return from the mine", 8);
    }
}
