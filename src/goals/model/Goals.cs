using System;
using System.Collections.Generic;
using System.Linq;

namespace ChopChopMeow;

public enum GoalId { Campfire, Cabin, Bench, Furnace, Worker, Profit, Trade, SteelBar, SteelTools, SteelParts, Mines, Diary, Lantern, BuildTunnel, Metalworking, SteelSupports, SteamTechnology, ForbiddenSteamDiscoveries }

public enum GoalStatus { Hidden, Active, Completed }

/// <summary>
/// A goal and the buildings and items its text names, buildings first, shown as icons that open the recipe map.
/// </summary>
public sealed record Goal(GoalId Id, string Title, string Description, params string[] Items) {
    internal SchematicGoal? Schematic { get; init; }
}

/// <summary>The settlement's goal log, read from what its players have seen, built, made and traded; the diary's goal is each player's own.</summary>
public sealed class Goals(World world) {
    internal const string OreSeen = "ore_seen";

    private static readonly Goal[] entries = [
        new(GoalId.Campfire, "Light in the dark", "Build and light a campfire. Fire keeps wolves back until five or more are near.", ThingKind.Campfire.Id()),
        new(GoalId.Cabin, "Safe place", "Build a cabin for a peace of mind.", ThingKind.Hut.Id()),
        new(GoalId.Bench, "A start", "Build a crafting bench.", ThingKind.Bench.Id()),
        new(GoalId.Furnace, "Stone and embers", "Build a stone furnace.", ThingKind.Furnace.Id()),
        new(GoalId.Worker, "More hands on deck", "Hire a worker at the trading post and assign a job.", ThingKind.Signpost.Id()),
        new(GoalId.Profit, "NEET", "", Inventory.Coins),
        new(GoalId.Trade, "Road to riches", "Build a trading post and sell a crate of goods.", ThingKind.Signpost.Id(), "crate"),
        new(GoalId.SteelBar, "Hotter than fire", "Build a reinforced furnace and produce your first steel bar.", ThingKind.Reinforced.Id(), "steel_bar"),
        new(GoalId.SteelTools, "Steel tools", "Purchase a hammer and a pickaxe from the trading post.", ThingKind.Signpost.Id(), "steel_hammer", "steel_pick"),
        new(GoalId.SteelParts, "Too soft", "Build an anvil and produce your first steel parts.", ThingKind.Anvil.Id(), "steel_parts"),
        new(GoalId.Mines, "Infinite power", "", [ThingKind.Mine.Id(), .. Cliff.Ores.Select(World.ResourceItem)]),
        new(GoalId.Diary, "A success story", "Find all the diary pages."),
        new(GoalId.Lantern, "A safe light", "You burn yourself with a torch in tight spaces. Make a lantern for a safe source of light.", Lanterns.Item),
        new(GoalId.BuildTunnel, "Build a tunnel", "Establish presence in a new area and connect it to your base via a tunnel.", ThingKind.Tunnel.Id()),
        new(GoalId.Metalworking, "Metalworking", "Learn how to make Coke.") {
            Schematic = new(Schematics.MetalworkingBook, Schematics.TimberLimitMilestone, "Build a Beehive coke oven", world => world.Reached(ThingKind.BeehiveCokeOven.Id())),
        },
        new(GoalId.SteelSupports, "Steel supports", "The mine has reached the timber limit. Cast a Steel beam at the Industrial coke furnace. Carry it to Supply and assign a miner to fit it with a second worker. Use Ignore safety in the mine panel to keep digging at a risk of collapse and double wages.", ThingKind.Mine.Id(), ThingKind.IndustrialCokeFurnace.Id(), IndustrialCokeFurnace.Beam),
        new(GoalId.SteamTechnology, "Take inspiration from older times", "Learn how to build a Steam engine.") {
            Schematic = new(Schematics.SteamTechnologyBook, Schematics.SteamTechnologyReveal, "Build a Steam engine", world => world.HadItself(SteamEngines.Item)),
        },
        new(GoalId.ForbiddenSteamDiscoveries, "Forbidden steam discoveries", "Learn how to assemble an Automaton.", Schematics.ForbiddenSteamDiscoveries) {
            Schematic = new(Schematics.ForbiddenSteamDiscoveries, Schematics.ForbiddenSteamDiscoveriesReveal, "Build an Automaton", world => world.HadItself(Automatons.Project)),
        },
    ];
    private static readonly Dictionary<GoalId, SchematicGoal> schematicGoals = entries
        .Where(goal => goal.Schematic != null).ToDictionary(goal => goal.Id, goal => goal.Schematic!);
    public static ReadOnlySpan<Goal> Entries => entries;

    /// <summary>A hidden goal stays out of the log until its trigger has been reached.</summary>
    public GoalStatus Status(GoalId id) {
        if (schematicGoals.TryGetValue(id, out var schematic)) {
            if (!world.Reached(schematic.RevealMilestone)) return GoalStatus.Hidden;
            return schematic.FirstStepComplete(world) && world.Schematics.HasRead(schematic.Book)
                ? GoalStatus.Completed : GoalStatus.Active;
        }
        bool unlocked = id switch {
            GoalId.Trade => world.Reached("bench"),
            GoalId.SteelBar => world.Reached("furnace"),
            GoalId.SteelTools => world.Reached(OreSeen),
            GoalId.SteelParts => world.HadItself("steel_bar"),
            GoalId.Mines => Status(GoalId.SteelParts) == GoalStatus.Completed,
            GoalId.Diary => Diary.Started(world.Me),
            GoalId.Lantern => world.Me.CaveBurns > 0,
            GoalId.BuildTunnel => world.Reached(TunnelProject.Discovery),
            GoalId.SteelSupports => world.Schematics.MetalworkingRevealed,
            _ => true,
        };
        if (!unlocked) return GoalStatus.Hidden;
        bool completed = id switch {
            GoalId.Campfire => world.Reached("campfire"),
            GoalId.Cabin => world.Reached("hut"),
            GoalId.Bench => world.Reached("bench"),
            GoalId.Furnace => world.Reached("furnace"),
            GoalId.Worker => world.Reached("assigned"),
            GoalId.Profit => world.ProfitGoalMet,
            GoalId.Trade => world.Reached("sold"),
            GoalId.SteelBar => world.Reached("steel_bar"),
            GoalId.SteelTools => world.HadItself("steel_hammer") && world.HadItself("steel_pick"),
            GoalId.SteelParts => world.Reached("steel_parts"),
            GoalId.Mines => MinesComplete,
            GoalId.Diary => Diary.FoundDays(world.Me) == DiaryDay.All.Length,
            GoalId.Lantern => world.Reached(Lanterns.Item),
            GoalId.BuildTunnel => world.Tunnel.Stage == TunnelStage.Complete,
            GoalId.SteelSupports => world.Reached(MineSteelSupports.FirstFitted),
            _ => throw new ArgumentOutOfRangeException(nameof(id)),
        };
        return completed ? GoalStatus.Completed : GoalStatus.Active;
    }

    /// <summary>Every kind of ore in the cliffs has an open mine.</summary>
    public bool MinesComplete {
        get {
            foreach (var ore in Cliff.Ores) if (!world.Mines.Working(ore)) return false;
            return true;
        }
    }

    public string Description(Goal goal) {
        if (goal.Id != GoalId.Profit) return goal.Description;
        var target = world.Data.Goals;
        return FormattableString.Invariant(
            $"Earn at least {target.DailyProfit:#,0} coins in profit each day for {target.ProfitDays} days in a row.\nProfit is the sale coins minus the wages for that day.");
    }
}
