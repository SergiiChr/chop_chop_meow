using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Reviews the living crater and its approach using the real terrain and Sulfur deposits.</summary>
internal static class VolcanoCraterReview {
    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", scene == "built" ? .34f : .25f);
        var start = VolcanoCrater.StairFoot + Vector2.Right;
        world.Player = start;
        world.S.Backpack.Add("steel_pick", 1);
        world.S.Backpack.Add("wood_hammer", 1);
        foreach (var (item, amount) in world.Data.MountainStairMaterials)
            world.S.Backpack.Add(item, amount * VolcanoCrater.Approach.Length);
        Thing? site = null;
        if (scene != "approach") site = PrepareRoute(world, scene, start);
        if (scene == "built") {
            view.EnvironmentCenter = view.CameraOn = VolcanoCrater.Center.Lerp(VolcanoCrater.StairFoot, .38f);
            view.EnvironmentCameraDistance = 135;
            view.ReviewCameraLift = 8.5f;
        }
        world.Look();
        view.Zoom = Launch.Number("--zoom", scene == "built" ? .51f : 1);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        if (scene == "built" || Launch.Has("--camera-pitch")) view.CameraPitch = Launch.Number("--camera-pitch", 68);
        if (site != null && Launch.Has("--panel")) panel.Select(site); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    private static Thing? PrepareRoute(World world, string scene, Vector2 start) {
        foreach (var segment in VolcanoCrater.Approach) {
            var site = world.Construction.Build(ThingKind.MountainStairs, segment.Base, segment.Rotation)
                ?? throw new InvalidOperationException($"Could not mark the crater route at {segment.Base}.");
            if (scene == "marked") return site;
            world.Gather(site, MountainStairs.CarvingWork);
            world.ResetGather();
            if (scene == "carved") return site;
            foreach (var (item, amount) in world.Data.MountainStairMaterials) world.MountainStairs.Supply(site, item, amount);
            world.MountainStairs.Tick(site);
            if (scene == "supplied") return site;
            world.Gather(site, MountainStairs.FittingWork);
            world.ResetGather();
            if (site.MountainStairStage != MountainStairStage.Built) throw new InvalidOperationException($"Could not fit the crater route at {segment.Base}.");
            if (scene == "fitted") return site;
            world.Player = segment.Landing;
        }
        world.Player = scene == "route" ? start : VolcanoCrater.Center + VolcanoCrater.TowardValley * 2;
        return null;
    }
}
