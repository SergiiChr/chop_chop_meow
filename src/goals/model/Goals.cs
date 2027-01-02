using System;
using System.Collections.Generic;
using System.Linq;

namespace ChopChopMeow;

public enum GoalId { Campfire, Cabin, Bench, Furnace, Worker, Profit, Trade, SteelBar, SteelTools, SteelParts, Mines, Diary, Lantern, BuildTunnel, PrivateProperty, WinterFood, StairwayToHeaven, AccommodateGeologist, Metalworking, SteelSupports, InsulatePipes }

public enum GoalStatus { Hidden, Active, Completed }

/// <summary>
/// A goal and the buildings and items its text names, buildings first, shown as icons that open the recipe map.
/// </summary>
public sealed record Goal(GoalId Id, string Title, string Description, params string[] Items) {
    internal SchematicGoal? Schematic { get; init; }
}

/// <summary>The log of settlement goals and the goals each player pursues on their own.</summary>
public sealed class Goals(World world) {
    internal const string OreSeen = "ore_seen";
    public const int WinterFoodTargetDays = SeasonCalendar.DaysPerSeason;
    internal const string StairwayToHeavenReview = "review_stairway_to_heaven";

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
        new(GoalId.StairwayToHeaven, "Stairway to heaven", "Find the dry clearing at the foot of the valley's western rock face. Build Mountain stairs from one landing to the next until you reach the opening in the volcano's rim. Obtain Sulfur. The yellow deposits on the crater floor can be gathered by hand.", ThingKind.MountainStairs.Id(), SulfurDeposit.Item),
        new(GoalId.BuildTunnel, "Build a tunnel", "Establish presence in a new area and connect it to your base via a tunnel.", ThingKind.Tunnel.Id()),
        new(GoalId.PrivateProperty, "Private property", "Can't just build stuff wherever you please. Buy new land to expand your build area."),
        new(GoalId.WinterFood, "Winter is coming", $"Stock up on food to last you the whole winter ({WinterFoodTargetDays} days)."),
        new(GoalId.InsulatePipes, "Insulate pipes", "Keep water flowing through winter. Grow cotton, make cloth and pipe insulation at the crafting bench, then cover every pipe with the Insulated pipe plan. The plan can also lay new pipes.", ThingKind.InsulatedPipe.Id(), "cotton_seeds", "cloth", "pipe_insulation"),
        new(GoalId.AccommodateGeologist, "Accommodate the geologist", "The geologist arrives the day after you order a survey. Open a cabin with a free place to offer it. Otherwise the geologist pitches a tent near the starting camp. Protect the geologist from wolves through the night.", ThingKind.Hut.Id()),
        new(GoalId.Metalworking, "Metalworking", "Advanced metalworking knowledge is required to assemble more complex machinery. Unfortunately your general knowledge does not cover that.") {
            Schematic = new(Schematics.MetalworkingBook, Schematics.TimberLimitMilestone, "Build a Beehive coke oven", ThingKind.BeehiveCokeOven.Id()),
        },
        new(GoalId.SteelSupports, "Steel supports", "Miners warn you that mining further without steel supports is too dangerous. \nProvide them with steel supports to continue.", ThingKind.Mine.Id(), ThingKind.SteelSupport.Id(), ThingKind.IndustrialCokeFurnace.Id(), IndustrialCokeFurnace.Beam),
    ];
    private static readonly Dictionary<GoalId, SchematicGoal> schematicGoals = entries
        .Where(goal => goal.Schematic != null).ToDictionary(goal => goal.Id, goal => goal.Schematic!);
    public static ReadOnlySpan<Goal> Entries => entries;

    /// <summary>A hidden goal stays out of the log until its trigger has been reached.</summary>
    public GoalStatus Status(GoalId id) {
        if (schematicGoals.TryGetValue(id, out var schematic)) {
            if (!world.Reached(schematic.RevealMilestone)) return GoalStatus.Hidden;
            return world.Reached(schematic.FirstStepMilestone) && world.Schematics.HasRead(schematic.Book)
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
            GoalId.StairwayToHeaven => world.Reached(StairwayToHeavenReview),
            GoalId.BuildTunnel => world.Reached(TunnelProject.Discovery),
            GoalId.PrivateProperty => world.Reached(LandClaims.PrivateProperty),
            GoalId.WinterFood or GoalId.InsulatePipes => world.Day >= SeasonCalendar.FirstDayOf(Season.Autumn),
            GoalId.AccommodateGeologist => world.GeologicalSurveys.Pending != null || world.GeologicalSurveys.HasReport,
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
            GoalId.StairwayToHeaven => world.HadItself(SulfurDeposit.Item),
            GoalId.BuildTunnel => world.Tunnel.Stage == TunnelStage.Complete,
            GoalId.PrivateProperty => false,
            GoalId.InsulatePipes => world.SteelPipes.Tiles.Count > 0 && world.SteelPipes.InsulatedCount == world.SteelPipes.Tiles.Count,
            GoalId.WinterFood => CannedFoodDays >= WinterFoodTargetDays,
            GoalId.AccommodateGeologist => world.GeologicalSurveys.Pending == null && world.GeologicalSurveys.HasReport,
            GoalId.SteelSupports => world.Reached(MineSteelSupports.FirstFitted),
            _ => throw new ArgumentOutOfRangeException(nameof(id)),
        };
        return completed ? GoalStatus.Completed : GoalStatus.Active;
    }

    /// <summary>Days of normal hunger drain covered by the local player's canned food, including cans in carried crates.</summary>
    public double CannedFoodDays => CannedFoodHunger(world.Me.Backpack) / (world.Data.HungerPerSecond * world.Data.DaySeconds);

    private double CannedFoodHunger(Inventory supply) {
        double hunger = 0;
        foreach (var (item, count) in supply.Items) {
            if (world.Data.Items.TryGetValue(item, out var food) && food.Canned) hunger += count * (double)FoodEffects.HungerRestoredFromEmpty(food);
            else if (World.IsPacked(item) && supply.Object(item)?.Contents is Inventory crate) hunger += CannedFoodHunger(crate);
        }
        return hunger;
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
