using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene AutomatonHeavyCarryNetScene => new("Automaton heavy carry", null, HostSeesTheGuestOrderASoloCarry, GuestOrdersASoloCarry, Slow: true);
    private static readonly Vector2 SoloCarryAt = Terrain.Spawn + new Vector2(1, -4);

    private async Task HostSeesTheGuestOrderASoloCarry(PlayerState guest) {
        var home = guest.Pos;
        RemoveThings(Hosted, t => t.IsResource && t.Pos.DistanceSquaredTo(SoloCarryAt) < 64);
        var actor = AutomatonHeavyCarrySteps.StockedAutomaton(Hosted, SoloCarryAt + Vector2.Down * 2.4f);
        var beam = Hosted.Add(ThingKind.SteelBeam, SoloCarryAt, 1);
        Warp(guest, actor.Pos + Vector2.Right * 2);
        Signal("automaton-carry-ready", $"{actor.Id} {beam.Id}");
        await Until(() => beam.HeavyCarried && beam.HeavyOrderBy == guest.Id && actor.Automaton?.CarryLoad == beam.Id,
            "the host lifting the beam with the guest’s Automaton order", 20);
        await Until(() => !beam.HeavyCarried && beam.HeavyOrderBy == 0 && actor.Automaton?.CarryLoad == 0
            && beam.Pos.DistanceTo(SoloCarryAt + Vector2.Up * 5) < .25f, "the host setting the same beam down", 15);
        await Signaled("automaton-carry-done");
        RemoveThings(Hosted, t => t == actor || t == beam);
        Warp(guest, home);
        Signal("automaton-carry-return", GD.VarToStr(home));
    }

    private async Task GuestOrdersASoloCarry() {
        var ids = (await Signaled("automaton-carry-ready")).Split(' ');
        int actorId = int.Parse(ids[0]), loadId = int.Parse(ids[1]);
        var actor = (await Until(() => world.Find(actorId), t => t != null && world.Reaches(t)
            && view.PropOf(actorId) is { Shown: true } && view.PropOf(loadId) is { Shown: true },
            "the guest seeing the Automaton and beam", 16))!;
        await Click(view.Screen(actor.Pos, .45f));
        await Click("automaton_heavy_carry");
        await Click(view.Screen(SoloCarryAt, .16f));
        await Click(view.Screen(SoloCarryAt + Vector2.Up * 5));
        var beam = (await Until(() => world.Find(loadId), t => t is { HeavyCarried: true } && actor.Automaton?.CarryLoad == loadId,
            "the guest receiving the loaded Automaton and moving beam", 18))!;
        await Until(() => AutomatonHeavyCarryVisualSteps.HandsMeetLoad(view, actorId, loadId),
            "both rendered Automaton hands visibly holding the beam", 8);
        await Until(() => !beam.HeavyCarried && actor.Automaton?.CarryLoad == 0 && beam.Pos.DistanceTo(SoloCarryAt + Vector2.Up * 5) < .25f,
            "the guest receiving the same beam at the drop point", 12);
        Signal("automaton-carry-done");
        var home = GD.StrToVar(await Signaled("automaton-carry-return")).AsVector2();
        await Until(() => world.Find(actorId) == null && world.Find(loadId) == null && world.Player.DistanceTo(home) < .05f,
            "the carry fixtures removed and the guest back home", 15);
    }
}
