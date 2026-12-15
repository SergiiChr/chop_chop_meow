using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Attended metalworking driven by the fitted Steam engine.</summary>
internal sealed class SteamPresses(World world) {
    internal const string FirstBatch = "steam_press_first_batch";
    internal const float Rate = 3.6f, SupplyPerSecond = 1f / 6;
    internal const float Footprint = 1.2f, StandReach = .24f;
    internal static readonly Vector2 WorkStand = new(0, 1.22f);
    internal static readonly Vector3 EngineMount = new(.48f, .31f, -.07f);
    // The engine's feet bound the exposed cylinder and flywheel in plan view.
    internal static readonly Rect2 Drive = new(EngineMount.X - SteamEngines.HalfFootprintWidth, EngineMount.Z - SteamEngines.HalfFootprintLength,
        SteamEngines.HalfFootprintWidth * 2, SteamEngines.FootLength);

    internal bool Known => world.SteamEngines.Known && world.HadItself(SteamEngines.Item);
    internal static Vector2 Stand(Thing press) => press.ToWorld(WorkStand);

    internal static string? Short(Thing press, bool free) {
        if (MachineryCondition.StopReason(press) is string stop) return stop;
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

    internal void TickWeather(float dt) {
        var presses = world.ThingsOf(ThingKind.SteamPress);
        if (presses.Count == 0 || dt <= 0) return;
        var rain = world.Weather.Rain;
        double hours = dt / (double)world.Data.HourSeconds;
        foreach (var press in presses) {
            var state = press.SteamPress!;
            if (state.Wetness == 0 && (rain == Precipitation.None || !state.Engine.Installed)) continue;
            var atDrive = state.Engine.Installed ? world.Weather.RainAt(press, Drive) : Precipitation.None;
            state.Wetness = MachineryCondition.UpdateWetness(state.Wetness, rain, atDrive, hours);
            if (state.Wetness == 1) MachineryCondition.Break(press);
        }
    }

    internal void Tick(float dt) {
        foreach (var press in world.ThingsOf(ThingKind.SteamPress)) {
            var state = press.SteamPress!;
            state.Operator = 0;
            float powered = MachineryCondition.StopReason(press) == null ? Run(press, state, dt) : 0;
            if (MachineryCondition.UpdateTemperature(press, powered, dt)) state.Operator = 0;
        }
    }

    private float Run(Thing press, SteamPressState state, float dt) {
        if (!world.Data.Recipes.TryGetValue(press.Recipe, out var recipe)) return 0;
        if (press.Processing && press.Progress >= recipe.Seconds) {
            world.FinishStationBatch(press, recipe);
            return 0;
        }
        if (!press.Processing && !world.Stocked(press) || Short(press, free: true) != null) return 0;
        var (actor, speed) = Operator(press);
        if (actor == 0) return 0;
        float rate = Rate * speed;
        float remaining = recipe.Seconds - (press.Processing ? press.Progress : 0);
        float powered = state.Engine.Run(state.Supplies, Math.Min(MachineryCondition.PowerTime(press, dt), remaining / rate), SupplyPerSecond, SupplyPerSecond);
        if (powered <= 0) return 0;
        if (!press.Processing) world.StartStationBatch(press, recipe, wasBurning: false);
        state.Operator = actor;
        // Snap to the end when the engine supplied the whole remaining stroke.
        press.Progress = powered >= remaining / rate ? recipe.Seconds : Math.Min(recipe.Seconds, press.Progress + powered * rate);
        if (press.Progress >= recipe.Seconds) world.FinishStationBatch(press, recipe);
        return powered;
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
