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
    /// <summary>One sideways sweep reaches two people at different times and both windows see the hits in that order.</summary>
    private NetScene SweepContactNetScene =>
        new("sweep-contact", null, HostChecksSweepContact, GuestChecksSweepContact);

    private async Task HostChecksSweepContact(PlayerState guest) {
        var guestHome = guest.Pos;
        var home = Hosted.Player;
        float before = Hosted.Health;
        // One axe blow takes up to 64, so the host starts whole to survive it.
        SetNeeds(Hosted, health: 100);
        const float health = 100;
        Warp(Hosted, guestHome - NetSwingAim * 3.5f);
        Signal("sweep-contact-start");
        var pose = GD.StrToVar(await Signaled("sweep-contact-aim")).AsVector4();
        var stood = new Vector2(pose.X, pose.Y);
        var aim = new Vector2(pose.Z, pose.W);
        await Until(() => guest.Pos.DistanceTo(stood) < .05f, "the server receiving where the sweeping guest stopped");
        var first = AddWorkerOnStrike(Hosted, stood + aim.Rotated(Mathf.DegToRad(-95)) * 1.12f);
        Warp(Hosted, stood + aim.Rotated(Mathf.DegToRad(48)) * 1.12f);

        var contacts = new List<(CombatImpact Hit, float At)>();
        var seen = new List<CombatImpact>();
        void Landed(CombatImpact hit) => contacts.Add((hit, Hosted.Time));
        Hosted.CombatImpacted += Landed;
        net.CombatImpacted += seen.Add;
        try {
            Signal("sweep-contact-ready", GD.VarToStr(first.Id));
            await Until(() => contacts.Count >= 2 && seen.Count >= 2, "the host seeing both hits of one sideways sweep", 6);
            Require(IsSweepContactOrder(seen, first.Id, world.Me.Id) && contacts.Count == 2 &&
                contacts[0].Hit.Kind == CombatantKind.Worker && contacts[1].Hit.Kind == CombatantKind.Player &&
                contacts[1].At - contacts[0].At > .045f,
                "The server and the host window must register the left-hand hit before the right-hand hit as the blade passes.");
            Require(first.Health < 100 && Hosted.Health < health, "Both people must take health damage from that one sweep.");
            await Signaled("sweep-contact-seen");
        } finally {
            Hosted.CombatImpacted -= Landed;
            net.CombatImpacted -= seen.Add;
            SetNeeds(Hosted, health: before);
            Hosted.Fire(first);
            Warp(Hosted, home);
            Warp(guest, guestHome);
        }
        Signal("sweep-contact-restored", GD.VarToStr(guestHome));
    }

    private async Task GuestChecksSweepContact() {
        await Signaled("sweep-contact-start");
        var actions = new List<(ActorAction Action, Vector2 Aim)>();
        void Swing(int id, ActorAction action, Vector2 aim) {
            if (id == world.Me.Id && Swings.IsSwing(action)) actions.Add((action, aim));
        }
        var seen = new List<CombatImpact>();
        net.Acted += Swing;
        try {
            // Swing at open ground until an overhead chop leaves a sideways sweep as the next attack.
            await AimingAtTheSwingAim(() => KeyStroke(Key.Space));
            await Until(() => actions.Count == 1, "the first clearing swing", 3);
            if (actions[0].Action == ActorAction.SteelAxeSweep) {
                await Until(() => view.PlayerAnimation == ActorAction.SteelAxeSweep, "the first clearing swing appearing", 3);
                await Until(() => !Swings.IsSwing(view.PlayerAnimation), "the clearing sweep finishing", 3);
                await AimingAtTheSwingAim(() => KeyStroke(Key.Space));
                await Until(() => actions.Count == 2, "the clearing chop", 3);
            }
            Require(actions[^1].Action == ActorAction.SteelAxeSwing, "The last clearing swing must be an overhead chop.");
            await Until(() => view.PlayerAnimation == ActorAction.SteelAxeSwing, "the clearing chop appearing", 3);
            await Until(() => !Swings.IsSwing(view.PlayerAnimation), "the clearing chop finishing", 3);
            var aim = actions[^1].Aim;
            Signal("sweep-contact-aim", GD.VarToStr(new Vector4(world.Player.X, world.Player.Y, aim.X, aim.Y)));
            int first = GD.StrToVar(await Signaled("sweep-contact-ready")).AsInt32();
            int host = world.Players.Single(p => p.Id != world.Me.Id).Id;
            await Until(() => world.Workers.Any(w => w.Id == first), "the guest seeing the first person in the sweep", 5);

            actions.Clear();
            net.CombatImpacted += seen.Add;
            await AimingAtTheSwingAim(() => KeyStroke(Key.Space));
            await Until(() => actions.Count > 0, "the guest seeing their sideways sweep start", 3);
            Require(actions is [{ Action: ActorAction.SteelAxeSweep }] && actions[0].Aim.Dot(aim) > .99f,
                "The guest must see a sideways sweep along the clearing chop’s aim.");
            await Until(() => seen.Count >= 2, "the swinging guest seeing both impacts", 6);
            Require(actions.Count == 1 && IsSweepContactOrder(seen, first, host),
                "The guest must see one sideways sweep with the left-hand hit before the right-hand hit.");
            Signal("sweep-contact-seen");
        } finally {
            net.Acted -= Swing;
            net.CombatImpacted -= seen.Add;
        }
        var home = GD.StrToVar(await Signaled("sweep-contact-restored")).AsVector2();
        await Until(() => world.Player.DistanceTo(home) < .05f, "the guest returning from the sweep", 5);
    }
}
