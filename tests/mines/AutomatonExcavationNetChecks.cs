using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene AutomatonExcavationNetScene => new("Automaton excavation", null, HostRunsTheGuestsExcavationOrder, GuestOrdersExcavation, Slow: true);

    private async Task HostRunsTheGuestsExcavationOrder(PlayerState guest) {
        var home = guest.Pos;
        var cliff = Cliff.Of(ThingKind.Iron);
        var mine = Hosted.Add(ThingKind.Mine, cliff.MineSpot);
        OpenMine(mine);
        var passage = new MinePassage(mine);
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(Hosted, passage.At(-2.6f, -.9f));
        Warp(guest, passage.At(-4.4f, .6f));
        Signal("automaton-excavation-ready", $"{actor.Id} {mine.Id}");
        await Until(() => mine.MineExcavated >= 2 && actor.Automaton?.Excavation?.Mine == mine.Id,
            "the host excavating two layers from the guest's order", 15);
        await Until(() => actor.Automaton?.Excavation == null, "the host receiving the guest's stop order", 15);
        Require(actor.Automaton!.ActiveSeconds > 0, "The guest's excavation should have used powered time on the host.");
        RemoveThings(Hosted, t => t == actor || t == mine);
        Warp(guest, home);
        Signal("automaton-excavation-return", GD.VarToStr(home));
    }

    private async Task GuestOrdersExcavation() {
        var ids = (await Signaled("automaton-excavation-ready")).Split(' ');
        int actorId = int.Parse(ids[0]), mineId = int.Parse(ids[1]);
        var actor = (await Until(() => world.Find(actorId), t => t != null && world.Reaches(t) && view.PropOf(actorId) is { Shown: true },
            "the guest seeing the supplied Automaton", 12))!;
        var mine = (await Until(() => world.Find(mineId), t => t != null && view.PropOf(mineId) is { Shown: true },
            "the guest seeing the fitted mine", 12))!;
        var passage = new MinePassage(mine);
        await Click(view.Screen(actor.Pos, .52f));
        await Click("automaton_excavate");
        await Until(() => view.PickMineFace(view.Screen(passage.Face, .95f))?.Id == mine.Id, "the guest aiming at the fitted mine face", 5);
        await Click(view.Screen(passage.Face, .95f));
        await Until(() => mine.MineExcavated >= 2 && mine.Output!["stone"] >= 2 && actor.Automaton?.Excavation?.Mine == mine.Id,
            "the guest receiving the advancing face, stone and Automaton's order", 15);
        Require(passage.Depth(actor.Pos) > 0 && world.CanStand(passage.At(passage.OpenLength + .2f, .9f)),
            "The guest should see the Automaton inside and the excavated floor become walkable.");
        await Click("automaton_stop_excavation");
        var home = GD.StrToVar(await Signaled("automaton-excavation-return")).AsVector2();
        await Until(() => world.Find(actorId) == null && world.Find(mineId) == null && world.Player.DistanceTo(home) < .05f,
            "the guest receiving the return to the clearing", 12);
    }
}
