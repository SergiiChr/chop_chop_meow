using System;
using ChopChopMeow;
using static AutomatonUtilityTunnelSteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class AutomatonUtilityTunnelChecks {
    internal static void Run(GameData data) {
        Test(CheckAnAutomatonDigsTheSameUtilityTunnelFaster, data);
        Test(CheckBlockedTunnelTravelUsesNoPower, data);
        Test(CheckTheSavedAutomatonStopsWithoutWaterAndBacksOut, data);
        Test(CheckTheAutomatonBreaksThroughAndCanExitIntoTheBadlands, data);
        Test(CheckAPickaxeCanBreakThroughWhileTheAutomatonApproaches, data);
    }

    private static void CheckAnAutomatonDigsTheSameUtilityTunnelFaster(GameData data) {
        const float work = 12;
        var (world, site, actor) = AtTunnelFace(data, 2.5f);
        float start = site.Progress;
        StartTunnelExcavation(world, site, actor);
        float began = world.Time;
        double poweredBefore = actor.Automaton!.ActiveSeconds;
        SafeTick(world, 12, step: .05f, until: () => site.Progress - start >= work - .01f);
        float elapsed = world.Time - began;
        double powered = actor.Automaton.ActiveSeconds - poweredBefore;

        var (manual, manualSite) = TunnelWorkerSteps.Marked(data);
        manualSite.Progress = start;
        Give(manual, "steel_pick");
        manual.Player = manual.Tunnel.DigStand;
        manual.Gather(manualSite, work);
        Require(Math.Abs(site.Progress - manualSite.Progress) < .11f && world.Tunnel.DigFace.DistanceTo(manual.Tunnel.DigFace) < .01f,
            "The machine and a pickaxe should advance the same utility tunnel face for equal work.");
        Require(elapsed < 7 && powered is >= 5.9 and < 7 && world.Automatons.Condition(actor) < 1
            && actor.Automaton.Engine.CoalLeft is > .65f and < .81f && actor.Automaton.Engine.WaterLeft == actor.Automaton.Engine.CoalLeft
            && actor.Automaton.Supplies[SteamEngineSlot.Coal] == 1 && actor.Automaton.Supplies[Water.Liquid] == 0,
            $"The machine should do twelve seconds of pickaxe work in about six seconds, spending Coal, water and condition. "
            + $"Took {elapsed:0.00}s, used {powered:0.00}s of power, and left {actor.Automaton.Engine.CoalLeft:0.000} Coal and {actor.Automaton.Engine.WaterLeft:0.000} water in the engine.");
    }

    private static void CheckBlockedTunnelTravelUsesNoPower(GameData data) {
        var (world, site, actor) = AtTunnelFace(data, 3, actorDepth: -4.5f);
        var block = world.Add(ThingKind.Chest, TunnelTerrain.At(1, .69f));
        float before = site.Progress;
        world.AutomatonExcavation.Start(actor, site);
        Require(actor.Automaton!.Excavation == null && actor.Automaton.ActiveSeconds == 0 && site.Progress == before,
            "An obstruction beside the center of the route should refuse the order before it spends power.");
        RemoveThings(world, t => t == block);
        StartTunnelExcavation(world, site, actor);
        Require(TunnelTerrain.Along(actor.Pos) > 1 && actor.Automaton.ActiveSeconds > 0,
            "The Automaton should drive through the cleared narrow entrance and spend power reaching the face.");
    }

    private static void CheckTheSavedAutomatonStopsWithoutWaterAndBacksOut(GameData data) {
        var (world, site, actor) = AtTunnelFace(data, 3);
        StartTunnelExcavation(world, site, actor);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var restored = loaded.Find(actor.Id)!;
        var restoredSite = loaded.Find(site.Id)!;
        Require(restored.Pos == actor.Pos && restoredSite.Progress == site.Progress
            && restored.Automaton?.Excavation?.Stage == ExcavationStage.Working, "A save should restore the working machine at its advancing face.");
        SafeTick(loaded, 35, step: .10f, until: () => restored.Automaton!.Excavation == null);
        var state = restored.Automaton!;
        Require(state.Excavation == null && restoredSite.Progress > site.Progress && state.Supplies[SteamEngineSlot.Coal] > 0
            && state.Engine.WaterLeft < .0001f, "The loaded order should resume and stop when its water runs out.");
        var valley = TunnelTerrain.At(-4.5f, .5f);
        float before = restoredSite.Progress;
        loaded.Automatons.OrderMove(restored, valley);
        SafeTick(loaded, 12, step: .05f, until: () => state.Move == null);
        Require(restored.Pos.DistanceTo(valley) < .02f && restoredSite.Progress == before,
            "Move should back the machine along the narrow bed and out to the valley after it runs out of water.");
    }

    private static void CheckTheAutomatonBreaksThroughAndCanExitIntoTheBadlands(GameData data) {
        var (world, site, actor) = AtTunnelFace(data, TunnelTerrain.Length, workRemaining: 3);
        StartTunnelExcavation(world, site, actor);
        SafeTick(world, 4, step: .05f, until: () => world.Tunnel.Stage == TunnelStage.RigExplosives);
        Require(world.Tunnel.Stage == TunnelStage.RigExplosives && actor.Automaton!.Excavation == null
            && world.ThingsOf(ThingKind.TunnelSpot).Count == world.Tunnel.SpotCount
            && world.CanStand(TunnelTerrain.BadlandsEnd), "The machine should open the usual Badlands portal and reveal the normal next stage.");
        var badlands = TunnelTerrain.At(TunnelTerrain.Length + 4.5f);
        world.Automatons.OrderMove(actor, badlands);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var restored = loaded.Find(actor.Id)!;
        Require(restored.Automaton?.Move?.Destination == badlands, "A save should restore the exit order beyond the valley map.");
        SafeTick(loaded, 9, step: .05f, until: () => restored.Automaton!.Move == null);
        Require(restored.Pos.DistanceTo(badlands) < .02f && loaded.Tunnel.Site!.Progress == 0 && restored.Automaton!.Excavation == null,
            "After loading, the machine should leave through the opened mouth without working on the next stage.");
    }

    private static void CheckAPickaxeCanBreakThroughWhileTheAutomatonApproaches(GameData data) {
        var (world, site, actor) = AtTunnelFace(data, TunnelTerrain.Length, actorDepth: TunnelTerrain.Length - 4, workRemaining: .5f);
        world.AutomatonExcavation.Start(actor, site);
        Require(actor.Automaton?.Excavation != null, "The machine should be on its way to the face.");
        Give(world, "steel_pick");
        world.Player = world.Tunnel.DigStand;
        var messages = Told(world);
        world.Gather(site, .5f);
        Require(actor.Automaton!.Excavation == null && actor.Automaton.ActiveSeconds == 0
            && world.Tunnel.Stage == TunnelStage.RigExplosives && world.ThingsOf(ThingKind.TunnelSpot).Count == world.Tunnel.SpotCount,
            "A breakthrough by pickaxe should release the machine immediately and open the usual next stage.");
        Require(messages.Count == 1 && messages[0].StartsWith("The utility tunnel breaks through.", StringComparison.Ordinal),
            "The announcement should report the breakthrough once when the pickaxe completes the work.");
    }
}
