using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Reviews the living crater and its approach using the real terrain and Sulfur deposits.</summary>
internal static class VolcanoCraterReview {
    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", scene == "built" ? .50f : scene == "quarry" ? QuarryDayPhase() : .25f);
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
        if (scene == "quarry") {
            panel.Close();
            StageQuarry(world, panel);
            if (Launch.Has("--hide-ui") && !Launch.Has("--quarry-haul") && !Launch.Has("--quarry-delivery")) {
                view.CameraOn = VolcanoCrater.Center.Round();
                view.CameraPitch = 68;
            }
        }
        if (Launch.Has("--stairway-to-heaven")) {
            world.S.Milestones.Add(Goals.StairwayToHeavenReview);
            world.Notify?.Invoke("Stairway to heaven review fixture");
        }
        world.Look();
        view.Zoom = Launch.Number("--zoom", scene == "built" ? .119f : 1);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (scene == "built" || Launch.Has("--camera-pitch")) view.CameraPitch = Launch.Number("--camera-pitch", 51);
        if (scene != "quarry") {
            if (site != null && Launch.Has("--panel")) panel.Select(site); else panel.Close();
        }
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

    private static float QuarryDayPhase() {
        if (Launch.Has("--quarry-solo")) return .014f;
        return Launch.Has("--quarry-delivery") || Launch.Has("--quarry-haul") ? .08f : .32f;
    }

    /// <summary>Sets up a crew and an empty settlement chest. The miners produce and deliver the Sulfur during the review.</summary>
    private static void StageQuarry(World world, SidePanel panel) {
        world.Player = VolcanoCrater.Center.Round() + new Vector2(2.85f, 1.45f);
        var quarry = world.Construction.Build(ThingKind.SulfurQuarry, VolcanoCrater.Center.Round())
            ?? throw new InvalidOperationException("The crater floor could not take the Sulfur quarry.");
        var valley = VolcanoCrater.StairFoot + Vector2.Right * 3;
        var chest = world.Add(ThingKind.Chest, valley);
        world.SetFilter(chest, SulfurDeposit.Item, false, true);
        bool solo = Launch.Has("--quarry-solo");
        int crew = solo ? 1 : SulfurQuarry.Workers;
        for (int i = 0; i < crew; i++) {
            var worker = new Worker {
                Id = world.S.NextId++,
                Name = $"Quarry worker {i + 1}",
                Pos = solo ? valley : quarry.Pos + new Vector2((i - 1) * .45f, 2.35f + i * .25f),
                Tool = "steel_pick",
            };
            world.S.Workers.Add(worker);
            world.SetDuty(worker, quarry, JobKind.Mine, true);
        }
        if (Launch.Has("--gather-sulfur")) GatherDeposits(world);
        if (Launch.Has("--quarry-recipe")) {
            world.S.Backpack.Add(Saltpeter.Item, 1);
            panel.Map.OpenAt(Explosives.Powder);
        } else if (Launch.Has("--quarry-haul")) {
            var landing = VolcanoCrater.Approach[13].Landing;
            for (int step = 0; step < 3600; step++) {
                world.Tick(.1f, true);
                if (world.Workers.Any(w => w.Bag[SulfurDeposit.Item] > 0 && w.Pos.DistanceSquaredTo(landing) < 4)) {
                    world.Player = landing;
                    return;
                }
            }
            throw new InvalidOperationException("A loaded quarry worker did not reach the middle traverse.");
        } else if (Launch.Has("--quarry-delivery")) {
            int expected = solo ? 24 : 36;
            if (solo) world.S.Backpack.Add(Inventory.Coins, 60);
            int limit = solo ? 14000 : 5000;
            for (int step = 0; step < limit && chest.Inventory[SulfurDeposit.Item] < expected; step++) world.Tick(.1f, true);
            int stored = chest.Inventory[SulfurDeposit.Item];
            if (stored < expected) {
                var jobs = string.Join(", ", world.Workers.Select(w => $"{w.Name} at {w.Pos} with {w.Bag[SulfurDeposit.Item]}: {w.Status}"));
                throw new InvalidOperationException($"The quarry crew delivered only {stored} Sulfur, with {quarry.Output![SulfurDeposit.Item]} on the pallet. {jobs}");
            }
            GD.Print($"Quarry review: {stored} Sulfur in valley storage from staffed production.");
            world.Player = valley + Vector2.Right;
            panel.Select(chest);
        } else if (Launch.Has("--panel")) panel.Select(quarry);
    }

    private static void GatherDeposits(World world) {
        var at = world.Player;
        foreach (var deposit in world.ThingsOf(ThingKind.SulfurDeposit)) {
            world.Player = deposit.Pos;
            for (int i = 0; i < SulfurDeposit.Stock && deposit.Remaining > 0; i++) world.Gather(deposit, 3);
            world.ResetGather();
            if (deposit.Remaining != 0) throw new InvalidOperationException("The hand deposit was not depleted.");
        }
        world.Player = at;
    }

}
