using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Attended metalworking driven by the fitted Steam engine.</summary>
internal sealed class SteamPresses(World world) {
    internal const string FirstBatch = "steam_press_first_batch";
    internal const float Rate = 3.6f, SupplyPerSecond = 1f / 6;
    internal const float Footprint = 1.42f, StandReach = .24f;
    internal static readonly Vector2 FoundationCenter = new(.10f, -.05f), FoundationSize = new(1.95f, 1.72f);
    internal static readonly Vector2 WorkStand = new(0, 1.22f);
    private static readonly Vector2 FoundationHalf = FoundationSize / 2;

    internal bool Known => world.SteamEngines.Known && world.Reached(SteamEngines.Item);
    internal static Vector2 Stand(Thing press) => press.ToWorld(WorkStand);

    internal static bool Blocks(Thing press, Vector2 at) {
        var offset = Local(press, at).Abs();
        return offset.X < FoundationHalf.X && offset.Y < FoundationHalf.Y;
    }

    // Walk search must clear the same foundation as player movement, including between tile centers.
    internal static bool BlocksSegment(Thing press, Vector2 from, Vector2 to) {
        var a = Local(press, from);
        var b = Local(press, to);
        var normal = (b - a).Orthogonal();
        var min = a.Min(b);
        var max = a.Max(b);
        return min.X < FoundationHalf.X && max.X > -FoundationHalf.X && min.Y < FoundationHalf.Y && max.Y > -FoundationHalf.Y
            && (normal == Vector2.Zero || Math.Abs(a.Dot(normal)) < FoundationHalf.Dot(normal.Abs()));
    }

    private static Vector2 Local(Thing press, Vector2 at) => (at - press.Pos).Rotated(-press.Rotation) - FoundationCenter;

    internal static string? Short(Thing press, bool free) {
        var state = press.SteamPress!;
        if (!state.Engine.Installed) return "Fit a Steam engine";
        if (state.Engine.CoalLeft == 0 && (free ? state.Supplies.Free(SteamEngineSlot.Coal) : state.Supplies[SteamEngineSlot.Coal]) == 0) return "Load Coal";
        if (state.Engine.WaterLeft == 0 && (free ? state.Supplies.Free(Water.Liquid) : state.Supplies[Water.Liquid]) == 0) return "Load water";
        return null;
    }

    internal static string? SupplyItem(string item, Item? unit) => item == SteamEngineSlot.Coal ? SteamEngineSlot.Coal
        : item == Water.Liquid || Vessels.LiquidIn(unit) == Water.Liquid ? Water.Liquid : null;

    internal void SetEngine(Thing press, bool install) {
        if (press.SteamPress is not { } state || !world.Reaches(press) || world.Busy()
            || world.Forwarded(Verb.FitSteamPressEngine, press.Id, count: install ? 1 : 0)) return;
        if (state.Engine.Installed == install) return;
        if (install) {
            if (!state.Engine.Install(world.S.Backpack)) world.Say("Bring a Steam engine in your backpack.");
        } else if (!state.Engine.Remove(world.S.Backpack)) world.Say("Make room for the Steam engine in your backpack.");
        else state.Operator = 0;
    }

    internal void Tick(float dt) {
        foreach (var press in world.ThingsOf(ThingKind.SteamPress)) {
            var state = press.SteamPress!;
            state.StackSupplies();
            state.Operator = 0;
            if (!world.Data.Recipes.TryGetValue(press.Recipe, out var recipe)) continue;
            if (press.Processing && press.Progress >= recipe.Seconds) {
                world.FinishStationBatch(press, recipe);
                continue;
            }
            if (!press.Processing && !world.Stocked(press) || Short(press, free: true) != null) continue;
            var (actor, speed) = Operator(press);
            if (actor == 0) continue;
            float rate = Rate * speed;
            float remaining = recipe.Seconds - (press.Processing ? press.Progress : 0);
            float powered = state.Engine.Run(state.Supplies, Math.Min(dt, remaining / rate), SupplyPerSecond, SupplyPerSecond);
            if (powered <= 0) continue;
            if (!press.Processing) world.StartStationBatch(press);
            state.Operator = actor;
            // Snap to the end when the engine supplied the whole remaining stroke.
            press.Progress = powered >= remaining / rate ? recipe.Seconds : Math.Min(recipe.Seconds, press.Progress + powered * rate);
            if (press.Progress >= recipe.Seconds) world.FinishStationBatch(press, recipe);
        }
    }

    private (int Actor, float Speed) Operator(Thing press) {
        if (world.CrewHammer(press) is Worker { HeavyCarryId: 0 } worker && worker.Pos.DistanceTo(Stand(press)) < StandReach) return (-worker.Id, worker.WorkRate);
        if (!World.PlayersWork(press)) return default;
        foreach (var player in world.Players) {
            using var acting = world.ActAs(player);
            if (!world.Occupied && player.GatherTarget == 0 && world.PlayerHammers(press) && world.CraftRate == 0) return (player.Id, 1);
        }
        return default;
    }
}
