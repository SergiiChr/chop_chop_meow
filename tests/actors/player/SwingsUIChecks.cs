using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static PlayerSteps;
using static CabinSteps;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of a player's swings: a punch with Space and a torch with right-click.</summary>
    private async Task RunSwingsUIChecks() {
        await TestClean(CheckSpaceWithoutAnAxeThrowsAPunchTheWayThePlayerLastWalked);
        await TestClean(CheckFirstPersonUsesTheWorldSwingPoses);
        await TestClean(CheckSpaceSwingsTheSelectedBucket);
        await TestClean(CheckSpaceWithNoKeyHeldSwingsTheWayTheBodyFaces);
        await TestClean(CheckARightClickOnAWolfSwingsAtTheWolf);
        await TestClean(CheckSelectedChiselsAndHammersAreCarriedUpright);
        await TestClean(CheckRightClickLightsAndSwingsATorch);
    }

    /// <summary>Both cameras see the player's own arms and tool move through the same swing, even if the view crops them.</summary>
    private async Task CheckFirstPersonUsesTheWorldSwingPoses() {
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        int axes = Drop(Hosted, "steel_axe");
        try {
            var camera = GetViewport().GetCamera3D();
            var rig = view.PlayerRig;
            var worldPunch = await ObserveWorldStrike(ActorAction.Attack, camera);
            await ToggleFirstPersonPreviewInPauseMenu();
            Require(camera.Projection == Camera3D.ProjectionType.Perspective && view.PlayerRig == rig,
                "First person must look at the same player model from eye level.");
            var firstPersonPunch = await ObserveWorldStrike(ActorAction.Attack, camera);
            RequireSharedStrike(worldPunch, firstPersonPunch, ActorAction.Attack);

            Give(Hosted, "steel_axe"); SetHotbarSlot(Hosted, 8, "steel_axe");
            await Until(() => world.HotbarItem(8) == "steel_axe", "the axe in slot nine", 2);
            await KeyStroke(Key.Key9);
            await Until(() => view.PlayerRig.ToolShown == "steel_axe", "the player's axe in hand", 2);
            var strokes = HostedMe.SweepNext ? new[] { ActorAction.SteelAxeSweep, ActorAction.SteelAxeSwing }
                : new[] { ActorAction.SteelAxeSwing, ActorAction.SteelAxeSweep };
            var firstPersonAxe = new WorldStrikePose[strokes.Length];
            for (int i = 0; i < strokes.Length; i++) firstPersonAxe[i] = await ObserveWorldStrike(strokes[i], camera);
            await ToggleFirstPersonPreviewInPauseMenu();
            Require(camera.Projection == Camera3D.ProjectionType.Orthogonal && view.PlayerRig == rig,
                "Returning overhead must keep the same player model.");
            for (int i = 0; i < strokes.Length; i++)
                RequireSharedStrike(await ObserveWorldStrike(strokes[i], camera), firstPersonAxe[i], strokes[i]);
        } finally {
            if (FirstPersonPreview) await ToggleFirstPersonPreviewInPauseMenu();
            Drop(Hosted, "steel_axe");
            if (axes > 0) Give(Hosted, "steel_axe", axes);
            SetHotbarSlot(Hosted, 8, previous);
            world.SelectHotbar(active);
            await Until(() => world.HotbarItem(8) == previous, "the original hotbar slot restored", 2);
        }
    }

    /// <summary>
    /// Space without an axe throws a punch the way the player last walked, which whooshes and then thuds on a wolf
    /// there.
    /// </summary>
    private async Task CheckSpaceWithoutAnAxeThrowsAPunchTheWayThePlayerLastWalked() {
        var home = Hosted.Player;
        await CloseWithEsc();
        Drop(Hosted, "steel_axe");
        // By day wolves are calmed and sent home at once, which would clear the blow before the window shows it.
        float health = world.Health; RunUntilNight(Hosted);
        // Space swings the way the player last walked: a step to the right on screen aims the punch at a wolf there.
        var stood = world.Player;
        await HoldKeyUntil(Key.D, () => world.Player.DistanceTo(stood) > .15f, "a step right before punching");
        var aim = PlayerControl.KeyDirection(1, 0);
        var wolf = WolfSteps.StillWolf(Hosted, aim * WolfBodies.StandOff);
        int soundsBefore = sounds.Played;
        await KeyStroke(Key.Space);
        Require(view.PlayerAnimation == ActorAction.Attack, "Space without an axe must trigger the dedicated unarmed attack.");
        Require(sounds.Heard("tool_air_swing", soundsBefore) && !sounds.Heard("wolf_hit", soundsBefore), "A punch must whoosh before it lands.");
        await Until(() => sounds.Heard("wolf_hit", soundsBefore), "the punch thudding as it lands on the wolf", 2);

        // The punch roots the player until it has landed and they have recovered.
        var rooted = world.Player;
        await Holding(Key.A, () => Seconds(.07));
        Require(world.Player.DistanceTo(rooted) < .02f, "a swing should root the player where they stand");
        var facing = view.PlayerRig.Root.Basis.Z;
        Require(view.PlayerAnimation == ActorAction.Attack && new Vector2(facing.X, facing.Z).Dot(aim) > .99f,
            "the punch should keep facing its original aim with another key held");

        RemoveWolves(Hosted, w => w == wolf); RunUntilMorning(Hosted); SetNeeds(Hosted, health: health);
        await Until(() => view.PlayerAnimation != ActorAction.Attack, "the unarmed attack finishing", 3);
        await WarpAndWait(home);
    }

    /// <summary>Space uses a bucket selected on the hotbar instead of an axe also carried in the backpack.</summary>
    private async Task CheckSpaceSwingsTheSelectedBucket() {
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        Give(Hosted, Bucket.Item); Give(Hosted, "steel_axe");
        SetHotbarSlot(Hosted, 8, Bucket.Item);
        await KeyStroke(Key.Key9);
        await Until(() => world.HotbarItem(8) == Bucket.Item && world.ActiveHotbar == 8 && world.Carried(Bucket.Item) > 0,
            "the bucket selected on the hotbar", 2);
        await KeyStroke(Key.Space);
        await Until(() => view.PlayerAnimation == ActorAction.BucketStrike && view.PlayerRig.ToolShown == Bucket.Item,
            "the player swinging the selected bucket, not their axe", 2);
        await Until(() => view.PlayerAnimation != ActorAction.BucketStrike, "the bucket swing finishing", 3);
        // A right click swings it too, and roots the player as Space does.
        await ClickGround(MouseButton.Right);
        await Until(() => view.PlayerAnimation == ActorAction.BucketStrike, "a right click swinging the selected bucket", 2);
        var rooted = world.Player;
        await Holding(Key.A, () => Seconds(.07));
        Require(world.Player.DistanceTo(rooted) < .02f, "a swing begun by a right click should root the player where they stand");
        await Until(() => view.PlayerAnimation != ActorAction.BucketStrike, "the right-click bucket swing finishing", 3);
        SetHotbarSlot(Hosted, 8, previous);
        Drop(Hosted, Bucket.Item, 1); Drop(Hosted, "steel_axe", 1);
        // Restore the hotbar highlight without arming the previous slot's building plan.
        world.SelectHotbar(active);
        await Until(() => world.HotbarItem(8) == previous && world.Backpack[Bucket.Item] == Hosted.Backpack[Bucket.Item], "the bucket removed and the original hotbar slot restored", 2);
    }

    /// <summary>
    /// With no movement key held, Space swings the way the body is drawn facing: where a right click last turned it, not
    /// the way last walked.
    /// </summary>
    private async Task CheckSpaceWithNoKeyHeldSwingsTheWayTheBodyFaces() {
        var home = Hosted.Player;
        await CloseWithEsc();
        await WithBucketSelected(async () => {
            // A step to the right on screen, then a right click that turns the body to swing to the left.
            var stood = world.Player;
            await HoldKeyUntil(Key.D, () => world.Player.DistanceTo(stood) > .15f, "a step right before the right-click swing");
            var left = PlayerControl.KeyDirection(-1, 0);
            Require((await SwingAimAfter(() => RightClick(world.Player + left * 2, 0))).Dot(left) > .98f, "a right click on open ground should swing toward it");
            await Until(() => view.PlayerAnimation != ActorAction.BucketStrike && Facing(left) > .98f,
                "the right-click swing finishing with the body still facing left", 3);
            var aim = await SwingAimAfter(() => KeyStroke(Key.Space));
            Require(aim.Dot(left) > .98f, $"with no key held, Space should swing the way the body faces, {left}, not along {aim}");
            await Until(() => view.PlayerAnimation != ActorAction.BucketStrike, "the Space swing finishing", 3);
        });
        await WarpAndWait(home);
    }

    /// <summary>
    /// A right click on a wolf swings at the wolf, also where the ground seen through its body lies on the far side of
    /// the player, as it does for a wolf between them and the camera.
    /// </summary>
    private async Task CheckARightClickOnAWolfSwingsAtTheWolf() {
        var home = Hosted.Player;
        await CloseWithEsc();
        // By day wolves are calmed and sent home at once. Only the check's wolf comes.
        float health = world.Health; RunUntilNight(Hosted);
        RemoveWolves(Hosted, _ => true); ShutDens(Hosted);
        var toCamera = PlayerControl.KeyDirection(0, 1);
        // Side on to the player and held where it stands, as a howling wolf is.
        var wolf = PlaceWolf(Hosted, new Wolf { Pos = Hosted.Player + toCamera * .8f, Heading = toCamera.Angle() + Mathf.Pi / 2, Howl = 5, HowlLength = 5 });
        await WithBucketSelected(async () => {
            await Until(() => view.PickWolf(view.Screen(wolf.Pos, WolfBack)) != null, "the wolf drawn under the pointer", 2);
            Require((view.ToWorld(view.Screen(wolf.Pos, WolfBack)) - world.Player).Dot(toCamera) < 0,
                "the ground seen through the wolf's back should lie on the far side of the player");
            var aim = await SwingAimAfter(() => RightClick(wolf.Pos, WolfBack));
            Require(aim.Dot(toCamera) > .98f, $"a right click on a wolf should swing at the wolf, {toCamera}, not along {aim}");
            await Until(() => view.PlayerAnimation != ActorAction.BucketStrike, "the swing at the wolf finishing", 3);
        });
        RemoveWolves(Hosted, w => w == wolf); RunUntilMorning(Hosted); SetNeeds(Hosted, health: health);
        await WarpAndWait(home);
    }

    /// <summary>The selected chisel or hammer stays visible and points up even before any attack.</summary>
    private async Task CheckSelectedChiselsAndHammersAreCarriedUpright() {
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        foreach (var (item, action) in new[] { ("stone_chisel", ActorAction.StoneChiselStrike),
            ("steel_chisel", ActorAction.SteelChiselStrike), ("wood_hammer", ActorAction.MalletStrike),
            ("steel_hammer", ActorAction.SteelHammerStrike) }) {
            Give(Hosted, item);
            SetHotbarSlot(Hosted, 8, item);
            await Until(() => world.HotbarItem(8) == item && world.Carried(item) > 0, $"the carried {item} in slot nine", 2);
            await KeyStroke(Key.Key9);
            await Until(() => view.PlayerRig.ToolShown == item, $"the selected {item} in hand at rest", 2);
            var tool = view.PlayerRig.Root.GetNode<Node3D>($"WeaponModels/{action}");
            Require(tool.Visible && tool.GlobalBasis.Y.Y < -.85f,
                $"The selected {item} must point up at rest without swinging.");
            Drop(Hosted, item, 1);
        }
        SetHotbarSlot(Hosted, 8, previous);
        // Restore the selection without arming the previous slot's building plan.
        world.SelectHotbar(active);
        await Until(() => world.HotbarItem(8) == previous, "the original hotbar slot restored", 2);
    }

    /// <summary>A torch in the backpack is lit by a right-click after the kindling animation, and swung by the next right-click, standing still or walking.</summary>
    private async Task CheckRightClickLightsAndSwingsATorch() {
        var home = Hosted.Player;
        await CloseWithEsc(); Give(Hosted, "torch", 1); SetHotbarSlot(Hosted, 8, "torch");
        await KeyStroke(Key.Key9);
        Require(world.Torch == 0, "Selecting a torch must not light it.");
        await ClickGround(MouseButton.Right);
        Require(world.TorchKindling > 0, "The first right-click must start striking flint and steel.");
        Require(world.Backpack["torch"] == 1, "The first right-click must leave the torch it lights in the backpack.");
        Require(view.PlayerAnimation == ActorAction.Kindle, "The first right-click must play the kindling animation.");
        await Until(() => world.TorchLit, "the torch catching after the lighting animation", World.KindleSeconds + 2);
        await ClickGround(MouseButton.Right);
        Require(world.TorchFlare > 0 && view.PlayerAnimation == ActorAction.TorchSwing, "Right-clicking with a lit torch must swing it.");
        // A swing made on the move plays out in full instead of giving way to the walk.
        await Until(() => view.PlayerAnimation != ActorAction.TorchSwing, "the end of a torch swing made standing still", 2);
        var stood = world.Player;
        await Holding(Key.D, async () => {
            await Until(() => world.Player.DistanceTo(stood) > .15f, "the player walking before the torch swing", 2);
            await ClickGround(MouseButton.Right);
            await Until(() => view.PlayerAnimation == ActorAction.TorchSwing, "the torch swing beginning on the move", 2);
            var from = world.Player;
            await Until(() => world.Player.DistanceTo(from) > .3f, "the player walking on during the torch swing", 2);
            Require(view.PlayerAnimation == ActorAction.TorchSwing, "A torch swing made while walking must keep playing as the player walks on.");
        });
        await WarpAndWait(home);
    }
}
