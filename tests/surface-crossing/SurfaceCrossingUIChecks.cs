using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunSurfaceCrossingUIChecks() {
        await TestClean(CheckAClimbStowsAndRestoresTheSelectedTool);
        await TestClean(CheckAHandStepKeepsABottleSteadyWithALitTorch);
        await TestClean(CheckAHandLandingRecoversToTheHeldMovement);
        await TestClean(CheckAWorkerClimbingALedgeIsDrawnWhereTheServerHasThem);
    }

    private async Task CheckAWorkerClimbingALedgeIsDrawnWhereTheServerHasThem() {
        var edge = Terrain.Spawn + new Vector2(9, 14);
        var start = edge - Vector2.Right * 1.3f;
        var serverPlatform = new WalkingSurfaceSteps.FlatSurface(edge) { Height = 1.5f };
        var clientPlatform = new WalkingSurfaceSteps.FlatSurface(edge) { Height = 1.5f };
        Hosted.WalkingSurfaces.Add(serverPlatform);
        world.WalkingSurfaces.Add(clientPlatform);
        var worker = AddWorker(Hosted, start);
        try {
            await Until(() => world.Workers.Any(copy => copy.Id == worker.Id), "the window's copy of the worker at the ledge", 3);
            float placeOff = 0, drawnOff = 0, heightOff = 0;
            int frames = 0;
            await Until(() => {
                // The check walks the worker at the wall until the climb begins: the game carries them through it.
                if (worker.SurfaceCrossing.Crossing == null && worker.Pos.X < edge.X) Hosted.Walk(worker, edge + Vector2.Right * 1.3f, (float)GetProcessDeltaTime(), .08f, exact: true);
                var copy = world.Workers.First(candidate => candidate.Id == worker.Id);
                var report = world.ReportedCrossings.GetValueOrDefault(-worker.Id);
                if (report.Valid && SurfaceCrossing.Observe(world, report) is SurfaceCrossing crossing) {
                    var (at, height) = crossing.BodyAt(world, report.Phase, report.TravelOn);
                    var root = view.WorkerRig(worker.Id).Root.GlobalPosition;
                    // The window's copy of the crossing has the worker where its copy of their place does, as the server's has them.
                    placeOff = Math.Max(placeOff, copy.Pos.DistanceTo(at));
                    drawnOff = Math.Max(drawnOff, new Vector2(root.X, root.Z).DistanceTo(at));
                    heightOff = Math.Max(heightOff, Math.Abs(root.Y - height));
                    frames++;
                }
                return frames > 0 && worker.SurfaceCrossing.Crossing == null && worker.Pos.X > edge.X && !report.Valid;
            }, "the worker pulling up onto the 1.5 m ledge", 6);
            Require(frames > 20, $"the window must follow the worker's climb, saw it on {frames} frames");
            Require(placeOff < .001f && drawnOff < .001f && heightOff < .001f,
                $"the window must draw the climbing worker where the server has them: its copy {placeOff:F3} m off the reported climb, drawn {drawnOff:F3} m off it and {heightOff:F3} m off its height");
        } finally {
            Hosted.Fire(worker);
            Hosted.WalkingSurfaces.Remove(serverPlatform);
            world.WalkingSurfaces.Remove(clientPlatform);
        }
        await Until(() => world.Workers.All(copy => copy.Id != worker.Id), "the worker gone from the window", 3);
    }

    private async Task CheckAClimbStowsAndRestoresTheSelectedTool() {
        const string tool = "steel_axe";
        var home = Hosted.Player;
        var edge = Terrain.Spawn + new Vector2(9, 14);
        var direction = PlayerControl.KeyDirection(0, 1);
        var start = edge - direction * 1.45f;
        var serverPlatform = new WalkingSurfaceSteps.FlatSurface(edge) { Height = 1.08f };
        var clientPlatform = new WalkingSurfaceSteps.FlatSurface(edge) { Height = 1.08f };
        int slot = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        int count = Hosted.Carried(tool) + 1;
        Hosted.WalkingSurfaces.Add(serverPlatform);
        world.WalkingSurfaces.Add(clientPlatform);
        try {
            Give(Hosted, tool);
            SetHotbarSlot(Hosted, 8, tool);
            Warp(Hosted, start);
            await Until(() => world.Carried(tool) == count && world.HotbarItem(8) == tool && world.Player.DistanceTo(start) < .05f,
                "a player with an axe waiting at the practice ledge", 3);
            await KeyStroke(Key.Key9);
            await Until(() => view.PlayerRig.ToolShown == tool, "the player showing the selected axe before the climb", 2);
            int stowedFrames = 0;
            await Holding(Key.S, () => Until(() => {
                var motion = world.Me.SurfaceCrossing;
                if (motion.Crossing?.Tier == SurfaceCrossingTier.LegOver && motion.Phase is > .20f and < .80f) {
                    Require(view.PlayerRig.ToolShown == null && world.Carried(tool) == count && world.ActiveHotbar == 8,
                        "the player needs both hands to climb, but the selected axe must stay in their backpack");
                    stowedFrames++;
                }
                return (world.Player - edge).Dot(direction) > 1.15f;
            }, "the player climbing onto the platform", 5));
            Require(stowedFrames >= 4, "the player must visibly stow the axe through the climb");
            await Until(() => view.PlayerRig.ToolShown == tool && world.Carried(tool) == count,
                "the same selected axe returning to the player's hand after the climb", 2);
        } finally {
            Hosted.WalkingSurfaces.Remove(serverPlatform);
            world.WalkingSurfaces.Remove(clientPlatform);
            SetHotbarSlot(Hosted, 8, previous);
            Drop(Hosted, tool, 1);
            world.SelectHotbar(slot);
            Warp(Hosted, home);
        }
        await Until(() => world.Player.DistanceTo(home) < .01f && world.HotbarItem(8) == previous, "the player and hotbar restored after the crossing", 2);
    }

    private async Task CheckAHandStepKeepsABottleSteadyWithALitTorch() {
        var home = Hosted.Player;
        var edge = Terrain.Spawn + new Vector2(9, 14);
        var direction = PlayerControl.KeyDirection(0, 1);
        var start = edge - direction * 1.40f;
        var platform = new WalkingSurfaceSteps.FlatSurface(edge) { Height = .67f };
        int slot = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        bool lit = Hosted.TorchLit;
        Hosted.WalkingSurfaces.Add(platform);
        world.WalkingSurfaces.Add(platform);
        try {
            Give(Hosted, Water.Empty);
            SetHotbarSlot(Hosted, 8, Water.Empty);
            if (!lit) {
                Give(Hosted, World.TorchItem);
                Hosted.UseTorch(Vector2.Zero);
            }
            Warp(Hosted, start);
            await Until(() => world.TorchLit && world.HotbarItem(8) == Water.Empty && world.Player.DistanceTo(start) < .05f,
                "the torch and bottle ready at the practice ledge", 5);
            await KeyStroke(Key.Key9);
            var rig = view.PlayerRig;
            await Until(() => rig.BottleShown != null && rig.TorchShown, "the player holding both the torch and bottle", 3);
            int braced = 0;
            await Holding(Key.S, () => Until(() => {
                var motion = world.Me.SurfaceCrossing;
                if (motion.Crossing?.Tier == SurfaceCrossingTier.HandStep && motion.Phase is > .29f and < .53f) {
                    Require(rig.BottleShown is { } bottle && bottle.GlobalBasis.Y.Dot(Vector3.Up) > .98f,
                        "the carried bottle must stay visible and upright while the player braces");
                    Require(!rig.TorchShown && !rig.Flame.IsVisibleInTree() && world.TorchLit,
                        "the torch must free the bracing hand without going out");
                    var palm = rig.Root.Transform * rig.HandPad(true);
                    if (Mathf.Abs(palm.Y - platform.Height) < .045f) braced++;
                }
                return (world.Player - edge).Dot(direction) > 1.02f;
            }, "the player stepping onto the platform with the bottle", 5));
            Require(braced >= 4, "the free hand must plant on the deck for part of the step");
            await Until(() => rig.BottleShown != null && rig.TorchShown, "the torch returning after the step", 2);
        } finally {
            Hosted.WalkingSurfaces.Remove(platform);
            world.WalkingSurfaces.Remove(platform);
            SetHotbarSlot(Hosted, 8, previous);
            Drop(Hosted, Water.Empty, 1);
            if (!lit) {
                Hosted.PutOutTorch();
                Drop(Hosted, World.TorchItem, 1);
            }
            world.SelectHotbar(slot);
            Warp(Hosted, home);
        }
        await Until(() => world.Player.DistanceTo(home) < .01f && world.HotbarItem(8) == previous, "the player and hotbar restored after the crossing", 2);
    }

    private async Task CheckAHandLandingRecoversToTheHeldMovement() {
        var home = Hosted.Player;
        var edge = Terrain.Spawn + new Vector2(9, 14);
        var direction = PlayerControl.KeyDirection(0, -1);
        var start = edge - direction * 1.45f;
        var serverPlatform = new WalkingSurfaceSteps.FlatSurface(edge) { Height = 1.60f };
        var clientPlatform = new WalkingSurfaceSteps.FlatSurface(edge) { Height = 1.60f };
        Hosted.WalkingSurfaces.Add(serverPlatform);
        world.WalkingSurfaces.Add(clientPlatform);
        try {
            foreach (bool movingOn in new[] { false, true }) {
                Warp(Hosted, start);
                await Until(() => world.Player.DistanceTo(start) < .05f, "the player waiting on the high platform", 3);
                await Holding(Key.W, async () => {
                    await Until(() => world.Me.SurfaceCrossing is { Crossing.Tier: SurfaceCrossingTier.HandLanding, MovingOn: true },
                        "the held key committing the player to the tall drop", 3);
                    if (!movingOn) return;
                    await Until(() => world.Me.SurfaceCrossing.Crossing == null, "the hand landing releasing into a stride", 3);
                    var landed = world.Player;
                    await Until(() => {
                        Require(view.PlayerAnimation is ActorAction.Walk or ActorAction.Jog or ActorAction.Run,
                            "keeping the key down must continue into gait without an idle stop");
                        return (world.Player - landed).Dot(direction) > .25f;
                    }, "the player moving on after the drop", 2);
                });
                if (movingOn) continue;
                await Until(() => world.Me.SurfaceCrossing is { Crossing: not null, MovingOn: false },
                    "the committed landing recognizing that the movement key was released", 2);
                await Until(() => world.Me.SurfaceCrossing.Crossing == null && view.PlayerAnimation == ActorAction.Idle,
                    "the player rising to stand on the lower ground after releasing the key", 3);
                var stood = world.Player;
                // Observe the stop over several frames to check that it holds.
                await Frames(4);
                Require(Mathf.Abs(world.WalkingHeight(stood)) < .02f && stood.DistanceTo(world.Player) < .025f,
                    "the player must recover to a stable stop on the lower ground");
            }
        } finally {
            Hosted.WalkingSurfaces.Remove(serverPlatform);
            world.WalkingSurfaces.Remove(clientPlatform);
            Warp(Hosted, home);
        }
        await Until(() => world.Player.DistanceTo(home) < .01f, "the player back where they started", 2);
    }
}
