using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A fixed camera at a bend in two segments for comparing the stair construction stages.</summary>
internal static class MountainStairsReview {
    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string stage) {
        var foot = new Vector2(136, 83);
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", .33f);
        world.S.Things.RemoveAll(t => !t.IsPage && t.Pos.DistanceSquaredTo(foot - new Vector2(4, 3)) < 65);
        world.S.Workers.Clear();
        world.Player = foot + Vector2.Right * .6f;
        world.S.Backpack.Add("steel_pick", 1);
        var site = world.Construction.Build(ThingKind.MountainStairs, foot, 15 * MountainStairSegment.Turn) ?? throw new InvalidOperationException("Could not mark the rock face.");
        if (stage is "carved" or "supplied" or "built") {
            world.Gather(site, MountainStairs.CarvingWork);
            world.ResetGather();
        }
        if (stage is "supplied" or "built") Supply(site);
        var segment = MountainStairSegment.Of(site);
        if (stage == "built") {
            Fit(site);
            world.Player = segment.Landing;
            var next = world.Construction.Build(ThingKind.MountainStairs, segment.Landing, 14 * MountainStairSegment.Turn)
                ?? throw new InvalidOperationException("Could not mark the second segment.");
            world.Gather(next, MountainStairs.CarvingWork);
            world.ResetGather();
            Supply(next);
            Fit(next);
            world.Player = segment.Landing + MountainStairSegment.Of(next).Up * 3.2f;
            var worker = new Worker { Id = world.S.NextId++, Pos = foot + segment.Up * 3.2f, WageDebt = 1 };
            worker.Bag.Add(Vessels.Holding(Barrel.Item, world.S.NextId++, Barrel.Capacity, Water.Liquid, Barrel.Capacity));
            world.S.Workers.Add(worker);
        }
        world.Look();
        view.CameraOn = segment.Landing;
        view.ReviewCameraLift = 2.1f - world.WalkingHeight(segment.Landing);
        view.CameraTurn = Launch.Number("--camera-turn", -39);
        view.CameraPitch = Launch.Number("--camera-pitch", 48);
        view.Zoom = Launch.Number("--zoom", 1.05f);
        if (Launch.Has("--panel")) panel.Select(site); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;

        void Supply(Thing at) {
            foreach (var (item, amount) in world.Data.MountainStairMaterials) {
                world.S.Backpack.Add(item, amount);
                world.MountainStairs.Supply(at, item, amount);
            }
            world.MountainStairs.Tick(at);
            if (at.MountainStairStage != MountainStairStage.Supplied) throw new InvalidOperationException("Could not supply the steps.");
        }

        void Fit(Thing at) {
            if (world.Backpack["wood_hammer"] == 0) world.S.Backpack.Add("wood_hammer", 1);
            world.Gather(at, MountainStairs.FittingWork);
            world.ResetGather();
            if (at.MountainStairStage != MountainStairStage.Built) throw new InvalidOperationException("Could not fit the steps.");
        }
    }
}
