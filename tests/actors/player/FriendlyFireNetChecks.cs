using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static FriendlyFireSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A guest's swing hurts the host player and a worker and updates both machines.</summary>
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
        Signal("friendly-fire-ready", GD.VarToStr(worker.Id));

        await Until(() => Hosted.Health < health && worker.Health < 100,
            "the server applying the guest's swing to the host and worker", 6);
        await Until(() => world.Health < health, "the host's window showing the damage it took", 4);
        await Signaled("friendly-fire-seen");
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

        await KeyStroke(Key.Space);
        await Until(() => world.PlayerById(host)!.Health < health && world.Workers.Any(w => w.Id == worker && w.Health < 100),
            "the guest seeing damage to both the other player and the worker", 6);
        Require(world.Health == ownHealth, "The guest who swung must not take friendly-fire damage from their own axe.");
        Signal("friendly-fire-seen");
        var home = GD.StrToVar(await Signaled("friendly-fire-restored")).AsVector2();
        await Until(() => world.Player.DistanceTo(home) < .05f, "the guest returning from the swing check", 5);
    }
}
