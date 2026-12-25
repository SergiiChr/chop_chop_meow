using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Reviews the living crater and its approach using the real terrain and Sulfur deposits.</summary>
internal static class VolcanoCraterReview {
    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", scene == "built" ? .50f : .25f);
        var start = VolcanoCrater.StairFoot + Vector2.Right;
        world.Player = start;
        world.S.Backpack.Add("steel_pick", 1);
        world.S.Backpack.Add("wood_hammer", 1);
        foreach (var (item, amount) in world.Data.MountainStairMaterials)
            world.S.Backpack.Add(item, amount * VolcanoCrater.Approach.Length);
        Thing? site = null;
        if (scene != "approach") site = PrepareRoute(world, scene, start);
        if (scene == "built") {
            view.EnvironmentCenter = view.CameraOn = Terrain.Point(145, -86);
            view.EnvironmentCameraDistance = 135;
            view.ReviewCameraLift = 32;
            view.CameraTurn = 96;
        } else if (scene == "route" && Launch.Value("--flight") != null) {
            int index = Math.Clamp((int)Launch.Number("--flight", 1), 1, VolcanoCrater.Approach.Length) - 1;
            world.Player = VolcanoCrater.Approach[index].At(MountainStairSegment.Length / 2);
        }
        if (scene == "route" && Launch.Has("--climb")) Climb(world, view);
        world.Look();
        view.Zoom = Launch.Number("--zoom", scene == "built" ? .119f : 1);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (scene == "built" || Launch.Has("--camera-pitch")) view.CameraPitch = Launch.Number("--camera-pitch", 51);
        if (site != null && Launch.Has("--panel")) panel.Select(site); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>Steer the player through each turn with the regular walking controls in a fixed-rate recording.</summary>
    private static void Climb(World world, WorldView view) {
        int flight = 0;
        var tree = view.GetTree();
        tree.CreateTimer(1).Timeout += () => tree.ProcessFrame += Steer;

        void Steer() {
            var route = VolcanoCrater.Approach;
            var target = flight < route.Length ? route[flight].Landing : VolcanoCrater.Center;
            if (world.Player.DistanceTo(target) < .42f) {
                if (flight == route.Length) {
                    tree.ProcessFrame -= Steer;
                    view.ReviewMovement = null;
                    return;
                }
                flight++;
            }
            view.ReviewMovement = world.Player.DirectionTo(target);
        }
    }

    private static Thing? PrepareRoute(World world, string scene, Vector2 start) {
        var route = VolcanoCrater.Approach;
        int flights = scene == "built" ? Math.Clamp((int)Launch.Number("--flights", route.Length), 0, route.Length) : route.Length;
        foreach (var segment in route[..flights]) {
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
        if (scene == "route") world.Player = start;
        else if (flights == route.Length) world.Player = VolcanoCrater.Center + VolcanoCrater.TowardValley * 2;
        return null;
    }
}
