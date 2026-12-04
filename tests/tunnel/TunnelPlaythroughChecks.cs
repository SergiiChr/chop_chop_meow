using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static CaveSteps;
using static Checks;
using static PlumbingSteps;
using static SetupSteps;
using static SteelPipeSteps;
using static WorldSteps;

internal static class TunnelPlaythroughChecks {
    internal static void Run(GameData data) => Test(CheckTheCrewBuildsTheTunnelFromTheSurveyToAnOpenPassage, data, slow: true);

    private static void CheckTheCrewBuildsTheTunnelFromTheSurveyToAnOpenPassage(GameData data) {
        var world = EmptyWorld(data);
        var offer = data.HireOffers[0];
        // Cover all five hires and wages through the day and night shifts in the bounded run.
        Give(world, Inventory.Coins, 5 * (offer.Upfront + 22 * offer.Wage));
        var approach = BadlandsTerrain.Mouth + BadlandsTerrain.Inward * .8f;
        PutInCave(world, new Vector3(approach.X, 0, approach.Y));
        Walk(world, -BadlandsTerrain.Inward, 2);
        Require(!world.Caves.Underground && world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Active,
            "walking out of the natural cave into the Badlands must reveal the tunnel goal");

        world.Player = TunnelProject.Marker;
        var site = world.Construction.Build(ThingKind.Tunnel, world.Player);
        Require(site is { TunnelStage: TunnelStage.UtilityTunnel, Progress: 0 }, "marking the site must begin the utility tunnel at zero");
        var tunnel = site!;
        var sign = world.Add(ThingKind.Signpost, TunnelTerrain.At(-8, -.9f));
        WalkStraightTo(world, TunnelTerrain.At(-8));
        var crew = Enumerable.Range(0, 5).Select(_ => world.Hire(sign, offer)
            ?? throw new InvalidOperationException("the player must hire each tunnel worker from the signpost")).ToArray();
        WalkStraightTo(world, TunnelProject.Marker);
        Tools(world, TunnelTerrain.At(-7, 1.8f), "steel_pick", 2);
        foreach (var worker in crew.Take(2)) world.SetDuty(worker, tunnel, JobKind.TunnelWork, true);
        WaitingFor("the two pickaxe workers to break through");
        var dug = Observe(world, crew, () => tunnel.TunnelStage != TunnelStage.UtilityTunnel,
            w => w.WorkState == WorkerWorkState.Digging && w.Tool == "steel_pick", 4_000);
        Require(dug.Take(2).All(x => x) && dug.Skip(2).All(x => !x) && tunnel.TunnelStage == TunnelStage.RigExplosives,
            $"the two assigned pickaxe workers must dig through from zero: {Workers(crew)}");

        var charges = world.Add(ThingKind.Chest, TunnelTerrain.At(-6, -1.8f));
        int spots = world.ThingsOf(ThingKind.TunnelSpot).Count;
        Require(spots == world.Tunnel.SpotCount && charges.Inventory.Add(Explosives.Item, spots) == spots,
            "breakthrough must expose every spot and the supply chest must hold a charge for each one");
        foreach (var worker in crew) world.SetDuty(worker, tunnel, JobKind.Haul, true);
        WaitingFor("the haulers to fit every wall charge and expose the entrance fuse");
        var planted = Observe(world, crew, () => world.ThingsOf(ThingKind.TunnelFuse).Count > 0,
            w => w.Bag[Explosives.Item] > 0, 2_000);
        Require(planted.All(x => x) && charges.Inventory.Count == 0 && crew.All(w => w.Bag.Count == 0)
            && world.Tunnel.Stage == TunnelStage.RigExplosives && world.ThingsOf(ThingKind.TunnelSpot).All(t => t.Remaining == 1),
            $"all haulers must plant their charges and leave the entrance fuse for the player: {Workers(crew)}");
        foreach (var worker in crew) world.SetDuty(worker, tunnel, JobKind.Haul, false);
        Work(world, 800, () => crew.All(w => TunnelTerrain.Along(w.Pos) < -4));
        Require(crew.All(w => TunnelTerrain.Along(w.Pos) < -4), "the crew should return to the trading post before the player lights the fuse");
        var fuse = world.ThingsOf(ThingKind.TunnelFuse).Single();
        WalkStraightTo(world, TunnelTerrain.At(-4, .8f));
        Require(world.Explosives.Light(fuse), "the player must be able to strike the entrance fuse");
        Work(world, World.KindleSeconds + .25f, () => tunnel.TunnelStage == TunnelStage.Blasting);
        Require(tunnel.TunnelStage == TunnelStage.Blasting && world.Backpack[Explosives.Item] == 0, "all charges must be spent and the entrance fuse lit");
        Walk(world, -TunnelTerrain.Inward, 6);
        Work(world, 15, () => tunnel.TunnelStage == TunnelStage.ClearRubble);
        Require(tunnel.TunnelStage == TunnelStage.ClearRubble && tunnel.Progress == 0 && tunnel.TunnelRubble == 0
            && world.Tunnel.BlastedSpots == spots, "every spot must blast before the crew starts clearing");

        Tools(world, TunnelTerrain.At(-8, -1.8f), "steel_shovel", 3);
        var piles = Enumerable.Range(0, 4).Select(i => world.Add(ThingKind.Pile, TunnelTerrain.At(-11 - i * 2, 1.6f))).ToArray();
        foreach (var pile in piles) world.SetFilter(pile, "stone", false, true);
        foreach (var worker in crew) world.SetDuty(worker, tunnel, JobKind.TunnelWork, true);
        WaitingFor("five workers to clear and haul the paid rubble");
        var cleared = Observe(world, crew, () => tunnel.TunnelStage != TunnelStage.ClearRubble,
            w => w.WorkState is WorkerWorkState.TunnelPicking or WorkerWorkState.TunnelShoveling, 8_000);
        int expectedStone = (int)(world.Tunnel.StageSeconds / data.HourSeconds) * TunnelJobs.RubbleStack;
        Require(cleared.All(x => x) && tunnel.TunnelStage == TunnelStage.SupplyMaterials && tunnel.TunnelRubble == 0
            && crew.All(w => !w.TunnelStone) && piles.Sum(p => p.Inventory["stone"]) == expectedStone,
            $"all five workers must clear the face and store all {expectedStone} stone, got {piles.Sum(p => p.Inventory["stone"])} at {tunnel.Progress}: {Workers(crew)}");

        foreach (var worker in crew) world.SetDuty(worker, tunnel, JobKind.TunnelWork, false);
        var bricks = Material(world, "stone_brick", TunnelTerrain.At(-6, 2.6f));
        var sand = Material(world, Beach.Sand, TunnelTerrain.At(-9, 2.6f));
        var socket = Terrain.TileAt(tunnel.Pos);
        var pumpAt = socket + Vector2I.Left;
        var pump = world.Add(ThingKind.Pump, pumpAt);
        LayPipe(world, pumpAt);
        LayPipe(world, socket);
        InstallPlumbing(world, tunnel);
        foreach (var worker in crew.Take(4)) world.SetDuty(worker, tunnel, JobKind.Haul, true);
        world.Assign(crew[4], pump);
        WaitingFor("haulers and the pump to deliver the lining supplies");
        Work(world, 1_600, () => tunnel.TunnelStage != TunnelStage.SupplyMaterials);
        Require(tunnel.TunnelStage == TunnelStage.BuildLining && tunnel.Progress == 0
            && bricks.Inventory.Count == 0 && sand.Inventory.Count == 0 && tunnel.Inventory.Count == 0,
            $"haulers and the pump must supply all the lining material from outside the site: {tunnel.Inventory.Count} units, {Workers(crew)}");

        foreach (var worker in crew.Take(4)) world.SetDuty(worker, tunnel, JobKind.Haul, false);
        world.Assign(crew[4], null);
        Tools(world, TunnelTerrain.At(-7, .9f), "steel_hammer", 4);
        Tools(world, TunnelTerrain.At(-10, -.9f), "steel_hammer", 1);
        foreach (var worker in crew) world.SetDuty(worker, tunnel, JobKind.TunnelWork, true);
        WaitingFor("the five hammer workers to finish lining");
        var lined = Observe(world, crew, () => tunnel.TunnelStage != TunnelStage.BuildLining,
            w => w.WorkState == WorkerWorkState.Hammering && w.Tool == "steel_hammer", 4_000);
        Require(lined.All(x => x) && tunnel.TunnelStage == TunnelStage.Complete && world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Completed,
            $"all five hammer workers must build the lining and complete the tunnel goal: {Workers(crew)}");
        WalkStraightTo(world, TunnelTerrain.At(-2));
        WalkStraightTo(world, TunnelTerrain.At(TunnelTerrain.Length + .9f));
        Require(!world.Caves.Underground && world.CanStand(world.Player),
            "the finished valley tunnel must be walkable all the way into the Badlands");
    }

    private static bool[] Observe(World world, Worker[] crew, Func<bool> finished, Func<Worker, bool> worked, int seconds) {
        var observed = new bool[crew.Length];
        Work(world, seconds, () => {
            for (int i = 0; i < crew.Length; i++) observed[i] |= worked(crew[i]);
            return finished();
        });
        return observed;
    }

    private static string Workers(Worker[] crew) => string.Join(", ", crew.Select(w => $"{w.Name}: {w.Status} at {w.Pos}"));

    private static void Tools(World world, Vector2 at, string tool, int count) {
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, at));
        Require(rack.Inventory.Add(tool, count) == count, $"the tool rack must hold {count} {tool}");
    }

    private static Thing Material(World world, string item, Vector2 at) {
        var pile = world.Add(ThingKind.Pile, at);
        world.SetFilter(pile, item, false, true);
        int count = TunnelProject.Materials[item];
        Require(pile.Inventory.Add(item, count) == count, $"the pile must hold {count} {item}");
        return pile;
    }
}
