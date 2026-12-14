using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Reviews the living crater and its approach using the real terrain and Sulfur deposits.</summary>
internal static class VolcanoCraterReview {
    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", scene == "built" ? .34f : .25f);
        world.S.Backpack.Add("steel_pick", 1);
        world.Player = VolcanoCrater.StairFoot + Vector2.Right;
        if (scene is "built" or "summit") {
            var at = VolcanoCrater.StairFoot;
            foreach (float heading in new[] { Mathf.Pi, 3 * MountainStairSegment.Turn, 3 * MountainStairSegment.Turn }) {
                var site = world.Construction.Build(ThingKind.MountainStairs, at, heading)
                    ?? throw new InvalidOperationException($"Could not mark the crater route at {at}.");
                world.Gather(site, MountainStairs.CarvingWork);
                world.ResetGather();
                if (!world.MountainStairs.BuildSteps(site)) throw new InvalidOperationException($"Could not build the crater route at {at}.");
                at = MountainStairSegment.Of(site).Landing;
                world.Player = at;
                world.Look();
            }
            world.Player = VolcanoCrater.Center + VolcanoCrater.TowardValley * 2;
            if (scene == "built") {
                view.EnvironmentCenter = view.CameraOn = VolcanoCrater.Center.Lerp(VolcanoCrater.StairFoot, .38f);
                view.EnvironmentCameraDistance = 135;
                view.ReviewCameraLift = 8.5f;
            }
        }
        world.Look();
        view.Zoom = Launch.Number("--zoom", scene == "built" ? .51f : 1);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        if (scene == "built" || Launch.Has("--camera-pitch")) view.CameraPitch = Launch.Number("--camera-pitch", 68);
        panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }
}
