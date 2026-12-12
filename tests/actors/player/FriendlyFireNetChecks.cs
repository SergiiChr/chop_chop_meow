using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static FriendlyFireSteps;
using static SetupSteps;
using static WorkerSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Both windows receive the damage and the impact of a guest's swing on the host player and a worker.</summary>
    private NetScene FriendlyFireNetScene =>
        new("friendly-fire", null, HostReceivesFriendlyFire, GuestSeesFriendlyFireLand);

    private async Task HostReceivesFriendlyFire(PlayerState guest) {
        var guestHome = guest.Pos;
        float before = Hosted.Health;
        // One axe blow takes up to 64, so the host starts whole to survive it.
        SetNeeds(Hosted, health: 100);
        Signal("friendly-fire-start");
        var stood = GD.StrToVar(await Signaled("friendly-fire-aim")).AsVector2();
        await Until(() => guest.Pos.DistanceTo(stood) < .05f, "the server receiving where the guest stopped");
        var home = Hosted.Player;
        const float health = 100;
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
                && hit.Direction.Dot(NetSwingAim) > .9f), $"The two impacts must describe the nonfatal blows in the clearing: {string.Join(", ", impacts)}.");
            Require(starts == 1 && startBeforeImpact, "The swing must be shown exactly once, before either impact arrives.");
            await Signaled("friendly-fire-seen");
        } finally {
            net.Acted -= SawSwing;
            net.CombatImpacted -= SawImpact;
        }
        SetNeeds(Hosted, health: before);
        Warp(Hosted, home);
        Hosted.Fire(worker);
        // Only the server knows it is too early. The guest can prepare, but neither window may see a real swing.
        string previousSlot = guest.HotbarSlots[8];
        using (Hosted.ActAs(guest)) SetHotbarSlot(Hosted, 8, "steel_axe");
        guest.AttackClock = 12;
        net.Acted += SawSwing;
        try {
            Signal("friendly-fire-cooldown");
            await Signaled("friendly-fire-rejected");
            Require(starts == 1, "The other player must not see the rejected swing.");
        } finally {
            net.Acted -= SawSwing;
            guest.AttackClock = 0;
            using (Hosted.ActAs(guest)) SetHotbarSlot(Hosted, 8, previousSlot);
        }
        Warp(guest, guestHome);
        Signal("friendly-fire-restored", GD.VarToStr(guestHome));
    }

    private async Task GuestSeesFriendlyFireLand() {
        await Signaled("friendly-fire-start");
        Signal("friendly-fire-aim", GD.VarToStr(world.Player));
        int worker = GD.StrToVar(await Signaled("friendly-fire-ready")).AsInt32();
        await Until(() => world.Workers.Any(w => w.Id == worker), "the guest seeing the worker ahead");
        int host = world.Players.Single(player => player.Id != world.Me.Id).Id;
        float health = world.PlayerById(host)!.Health;
        float ownHealth = world.Health;

        var impacts = new List<CombatImpact>();
        ulong pressed = 0, sawStart = 0;
        int requested = 0;
        void Requested(int _, Command command) { if (command.Verb == Verb.Attack) requested++; }
        void SawSwing(int id, ActorAction action, Vector2 _) {
            if (id == world.Me.Id && Swings.IsSwing(action)) sawStart = Time.GetTicksUsec();
        }
        net.Acted += SawSwing;
        net.WindupRequested += Requested;
        net.CombatImpacted += impacts.Add;
        try {
            await Until(() => !Swings.IsSwing(view.PlayerAnimation), "the guest finishing the preceding swing", 3);
            Pose ready = view.PlayerRig.ShownPose;
            pressed = Time.GetTicksUsec();
            ulong sawWindup = 0;
            await AimingAtTheSwingAim(() => Holding(Key.Space, async () => {
                await Until(() => Anticipating(ready) || sawStart != 0, "the attack input moving the guest's arms", 2);
                Require(sawStart == 0 && impacts.Count == 0 && world.PlayerById(host)!.Health == health,
                    "Space must visibly start the guest's wind-up without waiting for the server or predicting a hit.");
                sawWindup = Time.GetTicksUsec();
            }));
            float startingRaise = StrikeArmTravel(ready, view.PlayerRig.ShownPose);
            await Until(() => sawStart != 0 || StrikeArmTravel(ready, view.PlayerRig.ShownPose) > startingRaise + 2,
                "the first wind-up lifting further or the server confirming it", 1);
            float raised = StrikeArmTravel(ready, view.PlayerRig.ShownPose);
            await AimingAtTheSwingAim(() => Holding(Key.Space, () => Until(() => requested == 2, "sending the second attack input", 2)));
            // Sample the first drawn pose after the second input.
            await NextFrame();
            float afterRepeat = StrikeArmTravel(ready, view.PlayerRig.ShownPose);
            Require(sawStart != 0 || afterRepeat >= raised - 1,
                $"A second press must not rewind an unanswered wind-up. Arm motion went from {raised:0.0}° to {afterRepeat:0.0}°.");
            await Until(() => world.PlayerById(host)!.Health < health && world.Workers.Any(w => w.Id == worker && w.Health < 100),
                "the guest seeing damage to both the other player and the worker", 6);
            await Until(() => impacts.Exists(hit => hit.Kind == CombatantKind.Player && hit.Id == host) &&
                impacts.Exists(hit => hit.Kind == CombatantKind.Worker && hit.Id == worker),
                "the guest's window receiving both impacts", 4);
            Require(impacts.Count == 2 && world.Health == ownHealth && sawStart > sawWindup,
                $"The guest who swung must see their wind-up, their confirmed swing and each impact in order, without hitting themself: {string.Join(", ", impacts)}, own health {world.Health} of {ownHealth}.");
            GD.Print($"Combat input to wind-up: {(sawWindup - pressed) / 1000.0:0} ms. Server-confirmed swing: {(sawStart - pressed) / 1000.0:0} ms.");
        } finally {
            net.Acted -= SawSwing;
            net.WindupRequested -= Requested;
            net.CombatImpacted -= impacts.Add;
        }
        Signal("friendly-fire-seen");
        await Signaled("friendly-fire-cooldown");
        await CheckRejectedWindup();
        Signal("friendly-fire-rejected");
        var home = GD.StrToVar(await Signaled("friendly-fire-restored")).AsVector2();
        await Until(() => world.Player.DistanceTo(home) < .05f, "the guest returning from the swing check", 5);
    }

    private async Task CheckRejectedWindup() {
        int previous = world.ActiveHotbar;
        await Until(() => world.HotbarItem(8) == "steel_axe" && !Swings.IsSwing(view.PlayerAnimation),
            "the guest ready to swing the selected axe", 3);
        await KeyStroke(Key.Key9);
        await Until(() => view.PlayerRig.ToolShown == "steel_axe" && view.PlayerAnimation == ActorAction.Idle &&
            view.PlayerAnimationTime >= ActorAnimation.BlendSeconds, "the guest holding the axe at rest", 3);
        var open = ClearSpotNearby(0);
        Pose ready = view.PlayerRig.ShownPose;
        int order = 0;
        bool rejected = false, confirmed = false;
        void Requested(int stamp, Command _) => order = stamp;
        void Rejected(int stamp) => rejected |= stamp == order;
        void Confirmed(int stamp, ActorAction _, Vector2 at) => confirmed |= stamp == order;
        net.WindupRequested += Requested;
        net.WindupRejected += Rejected;
        net.WindupConfirmed += Confirmed;
        var point = RightPress(open, 0);
        try {
            await Until(() => Anticipating(ready) || rejected || confirmed, "right-click moving the guest's arms", 2);
            Require(order > 0 && !rejected && !confirmed, "Right-click must move the guest's arms ahead of the server reply.");
            await Until(() => rejected || confirmed, "the server declining the guest's early swing", 3);
            Require(rejected && !confirmed && !Swings.IsSwing(view.PlayerAnimation), "A rejected wind-up must not start a real swing.");
            await Until(() => !Anticipating(ready), "the guest's arms returning after the rejected wind-up", 2);
        } finally {
            RightRelease(point);
            net.WindupRequested -= Requested;
            net.WindupRejected -= Rejected;
            net.WindupConfirmed -= Confirmed;
            world.SelectHotbar(previous);
        }
    }

    private bool Anticipating(Pose ready) =>
        !Swings.IsSwing(view.PlayerAnimation) && StrikeArmTravel(ready, view.PlayerRig.ShownPose) > 2;
}
