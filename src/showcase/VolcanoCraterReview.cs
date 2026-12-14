using System.Linq;
using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Reviews the living crater and its approach using the real terrain and Sulfur deposits.</summary>
internal static class VolcanoCraterReview {
    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", scene == "built" ? .34f : scene == "quarry" ? .18f : .25f);
        world.S.Backpack.Add("steel_pick", 1);
        var approach = VolcanoCrater.StairFoot + Vector2.Right;
        world.Player = approach;
        if (scene is "built" or "summit" or "quarry" or "stairway-to-heaven") {
            var at = VolcanoCrater.StairFoot;
            foreach (float heading in new[] { Mathf.Pi, 3 * MountainStairSegment.Turn, 3 * MountainStairSegment.Turn }) {
                var site = world.Construction.Build(ThingKind.MountainStairs, at, heading)
                    ?? throw new InvalidOperationException($"Could not mark the crater route at {at}.");
                world.Gather(site, MountainStairs.CarvingWork);
                world.ResetGather();
                if (!world.MountainStairs.BuildSteps(site)) throw new InvalidOperationException($"Could not build the crater route at {at}.");
                at = MountainStairSegment.Of(site).Landing;
                world.Player = at;
            }
            world.Player = scene == "stairway-to-heaven" ? approach : VolcanoCrater.Center + VolcanoCrater.TowardValley * 2;
            if (scene == "built") {
                view.EnvironmentCenter = view.CameraOn = VolcanoCrater.Center.Lerp(VolcanoCrater.StairFoot, .38f);
                view.EnvironmentCameraDistance = 135;
                view.ReviewCameraLift = 8.5f;
            }
        }
        panel.Close();
        if (scene == "quarry") StageQuarry(world, panel);
        if (scene == "stairway-to-heaven") {
            world.S.Milestones.Add(Goals.StairwayToHeavenReview);
            world.Notify?.Invoke("Stairway to heaven review fixture");
        }
        world.Look();
        view.Zoom = Launch.Number("--zoom", scene == "built" ? .51f : 1);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        if (scene == "built" || Launch.Has("--camera-pitch")) view.CameraPitch = Launch.Number("--camera-pitch", 68);
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>Sets up a crew and an empty settlement chest. The miners produce and deliver the Sulfur during the review.</summary>
    private static void StageQuarry(World world, SidePanel panel) {
        var quarry = world.Construction.Build(ThingKind.SulfurQuarry, VolcanoCrater.Center)
            ?? throw new InvalidOperationException("The crater floor could not take the Sulfur quarry.");
        var valley = VolcanoCrater.StairFoot + Vector2.Right * 3;
        var chest = world.Add(ThingKind.Chest, valley);
        world.SetFilter(chest, SulfurDeposit.Item, false, true);
        int crew = Launch.Has("--quarry-solo") ? 1 : SulfurQuarry.Workers;
        for (int i = 0; i < crew; i++) {
            var worker = new Worker {
                Id = world.S.NextId++,
                Name = $"Quarry worker {i + 1}",
                Pos = quarry.Pos + new Vector2(1 - i, 1.9f + i * .22f),
                Tool = "steel_pick",
            };
            world.S.Workers.Add(worker);
            world.SetDuty(worker, quarry, JobKind.Mine, true);
        }
        if (Launch.Has("--quarry-delivery")) {
            for (int step = 0; step < 1200 && chest.Inventory[SulfurDeposit.Item] < 36; step++) world.Tick(.1f, true);
            int stored = chest.Inventory[SulfurDeposit.Item];
            if (stored < 36) {
                var jobs = string.Join(", ", world.Workers.Select(w => $"{w.Name} at {w.Pos} with {w.Bag[SulfurDeposit.Item]}: {w.Status}"));
                throw new InvalidOperationException($"The quarry crew delivered only {stored} Sulfur, with {quarry.Output![SulfurDeposit.Item]} in the bin. {jobs}");
            }
            GD.Print($"Quarry review: {stored} Sulfur in valley storage from staffed production.");
            world.Player = valley + Vector2.Right;
            panel.Select(chest);
        } else if (Launch.Has("--panel")) panel.Select(quarry);
    }
}
