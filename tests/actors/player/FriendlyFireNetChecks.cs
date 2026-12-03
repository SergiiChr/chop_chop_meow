using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static FriendlyFireSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Both windows receive the damage and the impact of a guest's swing on the host player and a worker.</summary>
    private NetScene FriendlyFireNetScene =>
        new("friendly-fire", null, HostReceivesFriendlyFire, GuestSeesFriendlyFireLand);

    private async Task HostReceivesFriendlyFire(PlayerState guest) {
        var guestHome = guest.Pos;
        Signal("friendly-fire-start");
        var stood = GD.StrToVar(await Signaled("friendly-fire-aim")).AsVector2();
        await Until(() => guest.Pos.DistanceTo(stood) < .05f, "the server receiving where the guest stopped");
        var home = Hosted.Player;
        float health = Hosted.Health;
        Warp(Hosted, stood + NetSwingAim * .88f);
        var worker = AddWorkerOnStrike(Hosted, stood + NetSwingAim * 1.30f);
        var impacts = new List<CombatImpact>();
        int starts = 0;
        bool startBeforeImpact = true;
        void SawSwing(int id, ActorAction action, Vector2 _) { if (id == guest.Id && Swings.IsSwing(action)) starts++; }
        void SawImpact(CombatImpact hit) {
            startBeforeImpact &= starts == 1;
            impacts.Add(hit);
        }
        net.Acted += SawSwing;
        net.CombatImpacted += SawImpact;
        try {
            Signal("friendly-fire-ready", GD.VarToStr(worker.Id));

            await Until(() => Hosted.Health < health && worker.Health < 100,
                "the server applying the guest's swing to the host and worker", 6);
            await Until(() => world.Health < health, "the host's window showing the damage it took", 4);
            await Until(() => impacts.Exists(hit => hit.Kind == CombatantKind.Player && hit.Id == world.Me.Id) &&
                impacts.Exists(hit => hit.Kind == CombatantKind.Worker && hit.Id == worker.Id),
                "the struck player's window receiving both impacts", 4);
            Require(impacts.Count == 2 && impacts.TrueForAll(hit => hit is { CaveFloor: null, Damage: > 0, Fatal: false }
                && hit.Direction.Dot(NetSwingAim) > .9f), "The two impacts must describe the nonfatal blows in the clearing.");
            Require(starts == 1 && startBeforeImpact, "The swing must be shown exactly once, before either impact arrives.");
            await Signaled("friendly-fire-seen");
        } finally {
            net.Acted -= SawSwing;
            net.CombatImpacted -= SawImpact;
        }
        SetNeeds(Hosted, health: health);
        Warp(Hosted, home); Warp(guest, guestHome);
        Hosted.Fire(worker);
        Signal("friendly-fire-restored", GD.VarToStr(guestHome));
    }

    private async Task GuestSeesFriendlyFireLand() {
        await Signaled("friendly-fire-start");
        await Holding(Key.A, () => Frames(8));
        await Frames();
        Signal("friendly-fire-aim", GD.VarToStr(world.Player));
        int worker = GD.StrToVar(await Signaled("friendly-fire-ready")).AsInt32();
        await Until(() => world.Workers.Any(w => w.Id == worker), "the guest seeing the worker ahead");
        int host = world.Players.Single(player => player.Id != world.Me.Id).Id;
        float health = world.PlayerById(host)!.Health;
        float ownHealth = world.Health;

        var impacts = new List<CombatImpact>();
        ulong pressed = 0, sawStart = 0;
        void SawSwing(int id, ActorAction action, Vector2 _) {
            if (id == world.Me.Id && Swings.IsSwing(action)) sawStart = Time.GetTicksUsec();
        }
        net.Acted += SawSwing;
        net.CombatImpacted += impacts.Add;
        try {
            pressed = Time.GetTicksUsec();
            await KeyStroke(Key.Space);
            await Until(() => world.PlayerById(host)!.Health < health && world.Workers.Any(w => w.Id == worker && w.Health < 100),
                "the guest seeing damage to both the other player and the worker", 6);
            await Until(() => impacts.Exists(hit => hit.Kind == CombatantKind.Player && hit.Id == host) &&
                impacts.Exists(hit => hit.Kind == CombatantKind.Worker && hit.Id == worker),
                "the guest's window receiving both impacts", 4);
            Require(impacts.Count == 2 && world.Health == ownHealth && sawStart >= pressed,
                "The guest who swung must see their swing, see each impact once and take no damage from their own axe.");
            GD.Print($"Combat input to confirmed swing over the test relay: {(sawStart - pressed) / 1000.0:0} ms");
        } finally {
            net.Acted -= SawSwing;
            net.CombatImpacted -= impacts.Add;
        }
        Signal("friendly-fire-seen");
        var home = GD.StrToVar(await Signaled("friendly-fire-restored")).AsVector2();
        await Until(() => world.Player.DistanceTo(home) < .05f, "the guest returning from the swing check", 5);
    }
}
