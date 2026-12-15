using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace ChopChopMeow;

public sealed class ItemDef {
    public string Name { get; set; } = "";
    /// <summary>The name on the Recipe map if the inventory name describes a fill state.</summary>
    public string? MapName { get; set; }
    public string Color { get; set; } = "ffffff";
    /// <summary>The kind of tool this item is (axe, pickaxe, shovel, hammer, chisel, rake or mortar), or empty for materials.</summary>
    public string Tool { get; set; } = "";
    /// <summary>How fast the tool works compared with the plainest tool of its kind.</summary>
    public float Speed { get; set; } = 1;
    /// <summary>The tool's material grade: 0 for wood and stone, 1 for iron, 2 for steel.</summary>
    public int Tier { get; set; }
    /// <summary>Wolves eat it, unless it is canned, and compost takes it, cooked or not; only items that restore hunger or thirst can be eaten.</summary>
    public bool Food { get; set; }
    /// <summary>Food sealed in a tin can, which wolves that kill the player leave in the recovery box.</summary>
    public bool Canned { get; set; }
    /// <summary>How much hunger or thirst eating or drinking one restores.</summary>
    public float Hunger { get; set; }
    public float Thirst { get; set; }
    public FoodEffect[] FoodEffects { get; init; } = [];
    /// <summary>What the player says of it, shown under its name; empty for an item with nothing said of it.</summary>
    public string Description { get; set; } = "";
    /// <summary>In-game days each unit lasts from when it is caught, or 0 for one that never expires.</summary>
    public int LifeDays { get; set; }
    /// <summary>
    /// For an id that stands for a vessel full of a liquid, such as the water bottle Town sells: the liquid.
    /// Such an id is bought, waited for on the hotbar and shown on the map, but never lies in a box: it arrives as the vessel holding the liquid.
    /// </summary>
    public string? FullOf { get; set; }
}
public sealed class BuildingDef {
    public string Name { get; set; } = "";
    public Dictionary<string, int> Cost { get; set; } = new();
    public string Description { get; set; } = "";
    /// <summary>The Town book someone must read before the settlement knows the plan.</summary>
    public string? Schematic { get; set; }
    /// <summary>The station's tool slots, each with the tool it takes; empty for a building with none.</summary>
    public ToolSlotRule[] ToolSlots { get; set; } = [];
}
/// <summary>What a recipe's product is for; the recipe boards list recipes under these, in this order.</summary>
public enum RecipeGroup { Tools, Materials, Containers, Food }
public sealed class RecipeDef {
    public string Name { get; set; } = "";
    public required RecipeGroup Group { get; set; }
    /// <summary>The station that makes it, or null for a recipe made only by hand.</summary>
    public ThingKind? Station { get; set; }
    /// <summary>Whether this station can make the recipe, including Anvil work a Steam press can do.</summary>
    internal bool At(ThingKind station) => Station == station || Station == ThingKind.Anvil && station == ThingKind.SteamPress;
    /// <summary>A second route to an existing product that keeps its primary recipe on the recipe map.</summary>
    public bool Alternate { get; init; }
    /// <summary>What a batch takes. The first is the one the product is made out of, which the recipe map hangs it under.</summary>
    public Dictionary<string, int> Inputs { get; set; } = new();
    public string Output { get; set; } = "";
    public int Amount { get; set; } = 1;
    /// <summary>An additional item a station makes in the same batch as its main product.</summary>
    public (string Item, int Count)? Byproduct { get; init; }
    private Dictionary<string, int>? outputs;
    /// <summary>The items one batch makes, main product first.</summary>
    public IEnumerable<string> Products {
        get {
            yield return Output;
            if (Byproduct is { } extra) yield return extra.Item;
        }
    }
    /// <summary>Whether this recipe makes the given item or a distinct object of its kind, such as a lantern.</summary>
    public bool Makes(string item) => Item.IsKind(item, Output) || Byproduct is { } extra && Item.IsKind(item, extra.Item);
    /// <summary>Whether all of one batch fits at once, with at most one stack of each product.</summary>
    public bool OutputFits(Inventory box) {
        if (box.SlotRoom(Output) < Amount) return false;
        if (Byproduct is not { } extra) return true;
        return box.SlotRoom(extra.Item) >= extra.Count && box.Fits(outputs ??= new() { [Output] = Amount, [extra.Item] = extra.Count });
    }
    public float Seconds { get; set; }
    /// <summary>The tool kind the recipe needs: carried for crafting by hand; at a station slotted, or carried by a player working there.</summary>
    public string Tool { get; set; } = "";
    /// <summary>The lowest <see cref="ItemDef.Tier"/> of that tool that will do; a better one always does.</summary>
    public int Tier { get; set; }
    /// <summary>The highest <see cref="ItemDef.Tier"/> of that tool that will do, for work a harder tool spoils; a tool above it is passed over.</summary>
    public int MaxTier { get; set; } = int.MaxValue;
    /// <summary>What a player is told who asks for it with no tool of its kind but one above <see cref="MaxTier"/>; set for a recipe with a highest tier.</summary>
    public string TooHard { get; set; } = "";
    /// <summary>Whether an item is a tool this recipe can be made with.</summary>
    public bool MadeWith(ItemDef item) => item.Tool == Tool && item.Tier >= Tier && item.Tier <= MaxTier;
    /// <summary>At the cooking table, the one station whose recipes differ in this, advances only while someone works at it; the rest cook unattended.</summary>
    public bool Worked { get; set; }
    /// <summary>Also craftable from the backpack through the personal crafting menu.</summary>
    public bool Hand { get; set; }
    /// <summary>
    /// Stays off the recipe map until a player holds it or has found what it is made from, whatever makes it:
    /// the first of <see cref="Inputs"/> has to show first.
    /// </summary>
    public bool Hidden { get; set; }
    /// <summary>The fuels the recipe accepts, in the order workers look for them.</summary>
    public List<string> Fuels { get; set; } = new();
    public bool Burns => Fuels.Count > 0;
    /// <summary>Made by beating fibres and twisting them by hand: whoever works it strikes blows and twists in turn.</summary>
    public bool Twists { get; set; }
    /// <summary>The sound of each blow struck while a batch is made, or empty for the station's own.</summary>
    public string Sound { get; set; } = "";
}
/// <summary>
/// A refillable vessel and the liquid it carries, in liters.
/// A vessel dropped into a station that takes its liquid pours the liters it holds there and stays with whoever carried it, emptier;
/// the liquid leaves a station only into vessels with room for it.
/// </summary>
public sealed class VesselDef {
    /// <summary>The container, as the item id of an empty one; holding some of its liquid, it is an <see cref="Item"/> object of that kind.</summary>
    public string Empty { get; set; } = "";
    /// <summary>What it pours out, a liter at a time, which only stations hold.</summary>
    public string Liquid { get; set; } = "";
    public int Capacity { get; set; }
    /// <summary>The icon and model it shows at each fill, from empty to full, the index being the liters it holds; one picture for every fill when empty.</summary>
    public List<string> Looks { get; set; } = new();
    /// <summary>Its name holding some liters, with <c>{0}</c> for the liters, when <see cref="Names"/> gives none.</summary>
    public string Named { get; set; } = "";
    /// <summary>Its name at each fill, from empty to full, when the liters do not simply fill in <see cref="Named"/>.</summary>
    public List<string> Names { get; set; } = new();
    /// <summary>What eating or drinking a liter from it restores, or 0 for a vessel nobody drinks or eats from.</summary>
    public float Hunger { get; set; }
    public float Thirst { get; set; }
    /// <summary>The icon and model it shows holding so many liters.</summary>
    public string Look(int liters) => Looks.Count == 0 ? Empty : Looks[Math.Clamp(liters, 0, Looks.Count - 1)];
    /// <summary>Its name holding so many liters.</summary>
    public string Name(int liters, GameData data) {
        filled ??= new string[Capacity + 1];
        int at = Math.Clamp(liters, 0, Capacity);
        return filled[at] ??= at == 0 ? data.Items[Empty].Name : at < Names.Count ? Names[at] : string.Format(System.Globalization.CultureInfo.InvariantCulture, Named, at);
    }
    // Each fill's name, made the first time it is asked for, so status lines built every tick allocate nothing.
    private string?[]? filled;
}
/// <summary>How an item that no recipe makes is come by, for the recipe map.</summary>
public sealed class SourceDef {
    /// <summary>The name of an entry that appears only on the map, using the first input's icon.</summary>
    public string? MapName { get; init; }
    /// <summary>Where it comes from, in a few words.</summary>
    public string How { get; set; } = "";
    /// <summary>A shorter source for the map card when the details need more room.</summary>
    public string? CardHow { get; init; }
    /// <summary>Whether the map card shows the source text under its name.</summary>
    public bool ShowHowOnCard { get; init; } = true;
    /// <summary>The items it comes out of, if any; the map hangs it under the first.</summary>
    public List<string> From { get; set; } = new();
    /// <summary>Other items that getting it takes.</summary>
    public List<string> Also { get; set; } = new();
}
/// <summary>One row of the recipe map: a category and the items its chains start from, top to bottom.</summary>
public sealed class MapRowDef {
    public string Title { get; set; } = "";
    public List<string> Roots { get; set; } = new();
}
/// <summary>How Town's appetite for a good it takes moves with sales.</summary>
public sealed class DemandDef {
    /// <summary>Units Town absorbs in a day: a day restores what selling this many takes.</summary>
    public int Daily { get; set; }
    /// <summary>Units of the daily amount that sell at the full price before it starts to fall.</summary>
    public int Steady { get; set; }
    /// <summary>Fraction of the full price each crate's worth sold past the steady amount takes off; small for staples, large for tools.</summary>
    public float Drop { get; set; }
}
/// <summary>A good Town trades: its full price, its demand if Town takes it, and how many units make one purchase if Town sells it.</summary>
public sealed class TradeDef {
    public float Price { get; set; }
    public DemandDef? Sells { get; set; }
    public int? Buys { get; set; }
    /// <summary>The goal that must appear in the Goal Log before Town lists and sells this schematic.</summary>
    public GoalId? SchematicGoal { get; set; }
}
/// <summary>
/// Every good Town trades, each with its price, and the price of the crate goods travel in; nothing else has a price.
/// <see cref="Sells"/> and <see cref="Buys"/> list the goods Town takes and sells, filled from <see cref="Goods"/> when the game starts.
/// </summary>
public sealed class MarketDef {
    public Dictionary<string, TradeDef> Goods { get; set; } = new();
    public float CratePrice { get; set; }
    public Dictionary<string, DemandDef> Sells { get; } = new();
    public Dictionary<string, int> Buys { get; } = new();
}
/// <summary>A worker tier's payment up front and daily wage.</summary>
public sealed record HireOffer(int Upfront, int Wage);
/// <summary>How a mine frame is built and how fast the passage can be excavated.</summary>
public sealed class MineDef {
    /// <summary>Materials the second stage needs delivered to the site.</summary>
    public Dictionary<string, int> Materials { get; set; } = new();
    /// <summary>Working days of one worker that digging the entrance, and later fitting the frame, each take.</summary>
    public float StageWorkdays { get; set; } = 1;
    /// <summary>Seconds one miner takes to excavate one piece of stone.</summary>
    public float Seconds { get; set; } = 2;
    public int Workers { get; set; } = 3;
}
/// <summary>Planting stock and one harvest of the crop selected on a plot.</summary>
public sealed class CropDef(string item, string seeds) {
    public string Item { get; } = item;
    public string Seeds { get; } = seeds;
    public Dictionary<string, int> Sow { get; } = new() { [seeds] = 1, ["fertilizer"] = 1 };
    public Dictionary<string, int> Yield { get; } = new() { [item] = 4, [seeds] = 2, ["grass"] = 1 };
}

/// <summary>Farm plots share watering and harvest times across crops.</summary>
public sealed class FarmDef {
    public Dictionary<FarmCrop, CropDef> Crops { get; init; } = new();
    /// <summary>Days of watered growth, with nights included.</summary>
    public float GrowDays { get; set; } = 3;
    /// <summary>Working days of one worker that a harvest takes; several workers share it.</summary>
    public float HarvestWorkdays { get; set; } = 2;
}
/// <summary>The end goals: a mine on every ore and a week of steady profit.</summary>
public sealed class GoalsDef {
    /// <summary>Sale coins minus wages that a day has to clear.</summary>
    public int DailyProfit { get; set; }
    /// <summary>Consecutive days that have to clear it.</summary>
    public int ProfitDays { get; set; }
}
public sealed partial class GameData {
    internal Dictionary<string, WorkshopProject> WorkshopProjects { get; } = new(StringComparer.Ordinal) {
        [SteamEngines.Item] = SteamEngines.Project
    };

    public const int MinutesPerDay = 1440;
    private const float NormalDaySeconds = 840;
    public float DaySeconds { get; private init; } = NormalDaySeconds;
    public float NightStarts { get; } = .7f;
    /// <summary>Day phase where the light starts to fade, a tenth of a day before night; workers sign out then.</summary>
    public float DuskStarts => NightStarts - .1f;
    /// <summary>Day phase where the sun sets and the moon rises, halfway through the fading light.</summary>
    public float Sunset => (DuskStarts + NightStarts) / 2;
    /// <summary>Clock hour when workers break for an hour of lunch; the day starts at 06:00.</summary>
    public float LunchHour { get; } = 12;
    /// <summary>Days from one full moon to the next; new-moon nights are the darkest.</summary>
    public float MoonCycleDays { get; } = 8;
    /// <summary>Seconds of a morning the ferry in and the walk from it are counted as when a workday's length is worked out.</summary>
    public float MorningFerrySeconds { get; } = 15;
    public float GatherSeconds { get; } = 2;
    /// <summary>Tiles a second the player walks.</summary>
    public float WalkSpeed { get; } = 4.2f;
    /// <summary>How many times faster than its player's pace a wolf can chase. Its usual run is this many times a jog.</summary>
    public float WolfChase { get; } = 1.5f;
    /// <summary>Wolves that come out of each standing den at its scheduled departure.</summary>
    public int WolvesPerDen { get; } = 1;
    /// <summary>A wolf's health: it stands two blows of a steel axe and falls to the third or the fourth, as each lands weaker or stronger.</summary>
    public float WolfHealth { get; } = 160;
    /// <summary>Health one bite takes: the fourth bite, not the third, brings a healthy player to half.</summary>
    public float WolfBite { get; } = 15;
    /// <summary>Metres a second a wolf stalks and backs off at; it patrols at half of it.</summary>
    public float WolfTrot { get; } = 3;
    /// <summary>Metres within which a wolf smells a player out in the open; it howls and goes after them.</summary>
    public float SmellRadius { get; } = 30;
    /// <summary>Metres within which a wolf closing in on a player outside firelight sees them and breaks into a sprint.</summary>
    public float WolfSightRange { get; } = 15;
    /// <summary>Metres a howl carries; patrolling wolves within it run to the howl.</summary>
    public float HowlRadius { get; } = 80;
    /// <summary>Seconds of the night's first howl, a lone wolf; the wolf stands howling as long before it goes after the player it smelled.</summary>
    public float LoneHowlSeconds { get; } = 5.9f;
    /// <summary>Seconds of every later howl, the pack answering.</summary>
    public float PackHowlSeconds { get; } = 7.6f;
    /// <summary>Hours before dawn when every wolf gives up and heads back to its den.</summary>
    public float WolfRetreatHours { get; } = 1;
    /// <summary>Day phase when the wolves head home.</summary>
    public float WolfRetreatStarts => 1 - WolfRetreatHours / 24;
    /// <summary>How many times faster the player moves with Shift held.</summary>
    public float SprintSpeed { get; } = 1.6f;
    /// <summary>Tiles a second the player moves, walking or sprinting.</summary>
    public float MoveSpeed(bool sprinting) => WalkSpeed * (sprinting ? SprintSpeed : 1);
    /// <summary>How many times faster players and workers move on a gravel path: below <see cref="WolfChase"/>, so walking on gravel never outpaces a wolf.</summary>
    public const float GravelSpeed = 1.2f;
    /// <summary>How many times faster food and drink drain while sprinting.</summary>
    public float SprintDrain { get; } = 1.7f;
    /// <summary>Food or drink percentage below which the player is too weak to sprint and the screen edges warn.</summary>
    public const float LowNeed = 15;
    /// <summary>Food percentage below which the stomach growls, and how much more has to go before it growls again.</summary>
    public const float GrowlBelow = 20, GrowlEvery = 5;
    public float RespawnSeconds { get; } = 30;
    /// <summary>In-game hours a picked-clean berry bush takes to fruit again.</summary>
    public float BerryRegrowHours { get; } = 24;
    public float HourSeconds => DaySeconds / 24;
    /// <summary>Seconds of play as whole in-game minutes.</summary>
    public int GameMinutes(float seconds) => (int)(seconds / DaySeconds * MinutesPerDay);
    public float BerryRegrowSeconds => BerryRegrowHours / 24 * DaySeconds;
    /// <summary>In-game hours a full hunger or thirst bar lasts, so the drain follows the day length.</summary>
    public float HungerHours { get; } = 24;
    public float ThirstHours { get; } = 24;
    /// <summary>In-game hours one log keeps a campfire burning.</summary>
    public float CampfireHours { get; } = 4;
    public float CampfireSeconds => CampfireHours / 24 * DaySeconds;
    public float HungerPerSecond => 100 / (HungerHours / 24 * DaySeconds);
    public float ThirstPerSecond => 100 / (ThirstHours / 24 * DaySeconds);
    /// <summary>Radius in tiles of the player's live view; sized to fill a 16:10 screen at full zoom-out.</summary>
    public float SightRadius { get; } = 20;
    /// <summary>Items one crate holds in total, in stacks of one item each.</summary>
    public int CrateCapacity { get; } = 12;
    /// <summary>Seconds a packing station takes to pack one item into a crate.</summary>
    public float PackSeconds { get; } = 1.5f;
    /// <summary>How much faster a crafting bench works than crafting by hand.</summary>
    public float BenchSpeed { get; } = 2;
    /// <summary>A worker's time on duty in a day: dawn to dusk, less lunch and the ferry in.</summary>
    public float WorkdaySeconds => DuskStarts * DaySeconds - HourSeconds - MorningFerrySeconds;
    public static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, WriteIndented = true };
    /// <summary>The game's values, checked to fit together.</summary>
    public static GameData Create(GeologicalSurveySurcharge? surveySurcharge = null, float daySeconds = NormalDaySeconds) => Create(null, surveySurcharge, daySeconds);

    internal static GameData Create(FishPreparationBalance? fishPreparation, GeologicalSurveySurcharge? surveySurcharge = null, float daySeconds = NormalDaySeconds) {
        var data = new GameData { GeologicalSurveySurcharge = surveySurcharge, DaySeconds = daySeconds };
        if (fishPreparation != null) FishPreparation.Register(data, fishPreparation);
        data.Validate();
        Inventory.Unstacked.Clear(); Inventory.Expiring.Clear(); Item.Holders.Clear();
        Item.Holders.Add(World.Crate); Item.Holders.Add(Barrel.Item);
        foreach (var v in data.Vessels) Item.Holders.Add(v.Empty);
        foreach (var (id, item) in data.Items) if (item.LifeDays > 0) Inventory.Expiring.Add(id);
        foreach (var (id, item) in data.Items) if (item.Tool != "" && id != Bucket.Item) Inventory.Unstacked.Add(id);
        // Empty bottles take a cell each, while empty buckets and barrels stack; one holding something is an object, a cell each.
        Inventory.Unstacked.Add(Water.Empty);
        return data;
    }
    private void Validate() {
        if (GeologicalSurveyPrice <= 0) throw new InvalidOperationException("A geological survey must cost coins.");
        if (GeologicalSurveySurcharge is { } surcharge
            && (surcharge.Coins <= 0 || surcharge.Days <= 0 || GeologicalSurveyPrice > int.MaxValue - surcharge.Coins))
            throw new InvalidOperationException("Invalid geological survey surcharge.");
        if (DaySeconds <= 0 || MorningFerrySeconds <= 0 || GatherSeconds <= 0 || DuskStarts <= 0 || NightStarts >= 1 || LunchHour < 6 || LunchHour + 1 > 6 + DuskStarts * 24 || RespawnSeconds < 0 || HungerHours <= 0 || ThirstHours <= 0 || CampfireHours <= 0 || MoonCycleDays <= 0 || BerryRegrowHours <= 0 || SightRadius <= 0 || CrateCapacity <= 0 || PackSeconds <= 0 || BenchSpeed <= 0 || SprintSpeed < 1 || SprintDrain < 1 || WalkSpeed <= 0 || GravelSpeed < 1 || WolfChase <= 1 || WolvesPerDen < 1 || WolfHealth <= 0 || WolfBite <= 0 || WolfTrot <= 0 || WolfSightRange <= 0 || WolfSightRange >= SmellRadius || HowlRadius <= 0 || LoneHowlSeconds <= 0 || PackHowlSeconds <= 0 || WolfRetreatStarts <= NightStarts || !Items.ContainsKey(World.Crate) || !Items.ContainsKey(Water.Empty) || !Items.ContainsKey(Water.Full))
            throw new InvalidOperationException("Invalid time or economy balance in GameData.");
        foreach (var tier in Enum.GetValues<WorkerTier>())
            if (!HireOffers.TryGetValue(tier, out var offer) || offer.Upfront < 0 || offer.Wage < 0)
                throw new InvalidOperationException($"Invalid hiring terms for {tier} workers.");
        foreach (var (id, casting) in Castings)
            if (casting.SteelBars is <= 0 or > IndustrialCokeFurnace.Capacity
                || (casting.HeavyPart is ThingKind part ? HeavyLoad.Of(part) == null || part.Id() != id : !Items.ContainsKey(id)))
                throw new InvalidOperationException($"Invalid casting mold: {id}.");
        foreach (var building in Buildings) {
            if (building.Value.Schematic is string book && (!Market.Goods.TryGetValue(book, out var listing) || listing.SchematicGoal == null))
                throw new InvalidOperationException($"No schematic listing for {building.Key}.");
            foreach (var cost in building.Value.Cost)
                if (!Items.ContainsKey(cost.Key) || cost.Value <= 0) throw new InvalidOperationException($"Invalid cost for {building.Key}: {cost.Key}.");
            // A station with tool slots has one for each tool its recipes need, taking the plainest tool any of them asks for.
            var slots = building.Value.ToolSlots;
            var needs = Recipes.Values.Where(r => r.Station == building.Key && r.Tool != "").ToList();
            if (slots.DistinctBy(s => s.Tool).Count() != slots.Length || needs.Any(r => !slots.Any(s => s.Tool == r.Tool))
                || slots.Any(s => !needs.Any(r => r.Tool == s.Tool) || needs.Where(r => r.Tool == s.Tool).Min(r => r.Tier) != s.Tier
                    || s.Item is string item && (!Items.ContainsKey(item) || s.Tier != 0)))
                throw new InvalidOperationException($"Invalid tool slots for {building.Key}: one a tool its recipes need, at the lowest tier they ask for.");
        }
        foreach (var recipe in Recipes) {
            var r = recipe.Value;
            bool tool = r.Tool == "" || Items.Values.Any(r.MadeWith)
                || !r.Hand && r.Station is ThingKind fitted && FixedTool(fitted, r.Tool) != null;
            if (r.At(ThingKind.SteamPress) && (r.Burns || r.Station == ThingKind.SteamPress && (r.Tool != "" || r.Hand)))
                throw new InvalidOperationException($"{recipe.Key}: the Steam press uses its engine and built-in dies.");
            if (r.Twists && (r.Station != ThingKind.Bench || r.Tool != "hammer")) throw new InvalidOperationException($"{recipe.Key}: only a bench recipe made with a hammer is twisted by hand between blows.");
            if (r.TooHard != "" != r.MaxTier < int.MaxValue) throw new InvalidOperationException($"{recipe.Key}: a recipe with a highest tool tier says why a harder tool will not do, and no other does.");
            if (!(recipe.Value.Station is ThingKind station ? Buildings.ContainsKey(station) : recipe.Value.Hand) || !tool || !Items.ContainsKey(recipe.Value.Output) || recipe.Value.Amount <= 0 || recipe.Value.Seconds <= 0)
                throw new InvalidOperationException($"Invalid recipe: {recipe.Key}.");
            if (r.Byproduct is { } extra && (r.Hand || r.Station == null || !Items.ContainsKey(extra.Item)
                || extra.Count <= 0 || extra.Item == r.Output || r.Inputs.ContainsKey(extra.Item)))
                throw new InvalidOperationException($"Invalid byproduct for {recipe.Key}: {extra.Item}.");
            foreach (var input in recipe.Value.Inputs)
                if (!Items.ContainsKey(input.Key) || input.Value <= 0) throw new InvalidOperationException($"Invalid input for {recipe.Key}: {input.Key}.");
            if (recipe.Value.Fuels.Any(fuel => !Items.ContainsKey(fuel) || StationFuel.Seconds(fuel) == 0) || recipe.Value.Burns && recipe.Value.Station == null)
                throw new InvalidOperationException($"Invalid fuel for {recipe.Key}.");
        }
        if (!ShotgunParts.ValidRecipe(Recipes[Shotguns.Item])) throw new InvalidOperationException("Every ingredient of the makeshift shotgun needs loose parts.");
        foreach (var (id, trade) in Market.Goods) {
            if (trade.SchematicGoal is GoalId goal && (trade.Buys == null || !Enum.IsDefined(goal)))
                throw new InvalidOperationException($"Invalid schematic listing for {id}: it needs a buy lot and a goal.");
            if (trade.Sells is DemandDef demand) Market.Sells.Add(id, demand);
            if (trade.Buys is int lot) Market.Buys.Add(id, lot);
            if (trade.Buys is > 1 && Item.IsObject(id)) throw new InvalidOperationException($"Town sells {id} individually.");
        }
        foreach (var goal in ChopChopMeow.Goals.Entries)
            if (goal.Schematic is { } schematic && (!Market.Goods.TryGetValue(schematic.Book, out var listing) || listing.SchematicGoal != goal.Id))
                throw new InvalidOperationException($"The {goal.Title} goal needs a Town listing for {schematic.Book} linked to that goal.");
        if (Market.CratePrice <= 0 || Market.Goods.Any(p => p.Value.Price <= 0 || p.Value.Sells == null && p.Value.Buys == null))
            throw new InvalidOperationException("Invalid market in GameData: every good it lists has a price and is taken or sold, and the crate has a price.");
        if (Items.Values.Any(i => i.Speed <= 0 || i.LifeDays < 0 || i.Hunger < 0 || i.Thirst < 0 || i.Hunger > 0 && !i.Food || i.Canned && !i.Food) || Market.Goods.Keys.Any(id => !Items.ContainsKey(id) || id == "coins" || id == World.Crate) || Market.Sells.Values.Any(d => d.Daily <= 0 || d.Steady < 0 || d.Steady > d.Daily || d.Drop <= 0 || d.Drop >= .75f) || Market.Buys.Values.Any(n => n <= 0 || n > CrateCapacity))
            throw new InvalidOperationException("Invalid tool speed or market goods in GameData.");
        if (MountainStairMaterials.Count == 0 || MountainStairMaterials.Any(p => !Items.ContainsKey(p.Key) || p.Value <= 0))
            throw new InvalidOperationException("Mountain stairs need valid materials.");
        if (PierMaterials.Concat(BoatMaterials).Any(p => !Items.ContainsKey(p.Key) || p.Value <= 0))
            throw new InvalidOperationException("Invalid Pier or boat materials in GameData.");
        foreach (var (id, project) in WorkshopProjects)
            if (id.Length == 0 || project.Name.Length == 0 || project.Icon.Length == 0 || project.Steps.Length == 0 ||
                !project.WorkStand.IsFinite() || !WorkshopSite.Floor.HasPoint(project.WorkStand) || !project.PushAt.IsFinite() ||
                project.PushAt.Z < -WorkshopSite.MaxAssemblyLength / 2 || project.PushAt.Z > 0 ||
                MathF.Abs(project.PushAt.X) > WorkshopSite.MaxAssemblyWidth / 2 ||
                project.Steps.Any(step => step.Name.Length == 0 || !float.IsFinite(step.Seconds) || step.Seconds <= 0
                    || step.Materials.Any(part => !Items.ContainsKey(part.Key) || part.Value <= 0)
                    || !step.ComponentAt.IsFinite() || step.Component != null && !step.Materials.ContainsKey(step.Component)))
                throw new InvalidOperationException($"Invalid Workshop project: {id}.");
        if (Mine.Materials.Any(p => !Items.ContainsKey(p.Key) || p.Value <= 0) || Mine.StageWorkdays <= 0 || Mine.Seconds <= 0 || Mine.Workers <= 0 || Goals.DailyProfit <= 0 || Goals.ProfitDays <= 0)
            throw new InvalidOperationException("Invalid mine or goals in GameData.");
        if (Farm.GrowDays <= 0 || Farm.HarvestWorkdays <= 0 || Enum.GetValues<FarmCrop>().Any(c => !Farm.Crops.ContainsKey(c))
            || Farm.Crops.Values.Any(c => c.Sow.Concat(c.Yield).Any(p => !Items.ContainsKey(p.Key) || p.Value <= 0)))
            throw new InvalidOperationException("Invalid farm in GameData.");
        if (Recipes.FirstOrDefault(p => p.Value.Worked && p.Value.Station != ThingKind.Cooktable).Key is string misplaced)
            throw new InvalidOperationException($"{misplaced}: only cooking table recipes choose whether they are worked.");
        foreach (var v in Vessels) {
            if (v.Capacity <= 0 || !Items.ContainsKey(v.Empty) || !Items.ContainsKey(v.Liquid) || Items[v.Liquid].Food || Items[v.Liquid].Thirst > 0
                || Market.Sells.ContainsKey(v.Liquid) || Market.Buys.ContainsKey(v.Liquid) || Recipes.Values.Any(r => r.Hand && (r.Makes(v.Liquid) || r.Inputs.ContainsKey(v.Liquid))))
                throw new InvalidOperationException($"Invalid vessel: {v.Empty} of {v.Liquid}. Its liquid is only poured into stations, and no hand recipe takes it.");
            if (v.Looks.Count is not 0 && v.Looks.Count != v.Capacity + 1 || (v.Names.Count == 0 ? v.Named == "" : v.Names.Count != v.Capacity + 1))
                throw new InvalidOperationException($"Invalid vessel: {v.Empty} of {v.Liquid}. It needs a look and a name for every fill.");
            vesselFor.TryAdd(v.Liquid, v);
            if (vesselOf.TryGetValue(v.Empty, out var same) && same.Capacity != v.Capacity)
                throw new InvalidOperationException($"Invalid vessel: {v.Empty} of {v.Liquid}. Shared empty vessels must have the same capacity.");
            vesselOf.TryAdd(v.Empty, v);
            if (!vesselHolding.TryAdd((v.Empty, v.Liquid), v))
                throw new InvalidOperationException($"Invalid vessel: {v.Empty} of {v.Liquid}. A container has one vessel for each liquid.");
        }
        foreach (var (id, item) in Items)
            if (item.FullOf is string liquid && (VesselFor(liquid) == null || Market.Sells.ContainsKey(id) || Recipes.Values.Any(r => r.Makes(id) || r.Inputs.ContainsKey(id))))
                throw new InvalidOperationException($"{id}: a full vessel Town sells needs a vessel for its liquid and is no recipe's input or output.");
        // Every diary day is in exactly one find, and the finds hold as many days as the diary, so none holds a day it lacks.
        int held = 0;
        foreach (var find in DiaryFindDef.All) {
            if (find.Days.Length == 0) throw new InvalidOperationException($"The diary find {find.Find} must hold a day.");
            held += find.Days.Length;
        }
        foreach (var day in DiaryDay.All) {
            int finds = 0;
            foreach (var find in DiaryFindDef.All) if (find.Days.Contains(day.Number)) finds++;
            if (finds != 1) throw new InvalidOperationException($"Diary day {day.Number} must be in exactly one find.");
        }
        if (held != DiaryDay.All.Length) throw new InvalidOperationException("The diary finds must hold only days the diary has.");
        ValidateMap();
    }
    /// <summary>The vessel that carries a liquid, or null for an item that is not one.</summary>
    public VesselDef? VesselFor(string liquid) => vesselFor.GetValueOrDefault(liquid);
    /// <summary>A vessel of the container an item is, empty or holding something, for its capacity, or null for anything else.</summary>
    public VesselDef? VesselOf(string item) => vesselOf.GetValueOrDefault(Item.KindOf(item));
    /// <summary>The vessel a container is while holding a liquid, or null when it cannot hold that liquid.</summary>
    public VesselDef? VesselOf(string container, string liquid) => vesselHolding.GetValueOrDefault((Item.KindOf(container), liquid));
    /// <summary>
    /// The liters a container holds of a liquid when full: a barrel's for any liquid a vessel carries, the vessel's for
    /// a bottle or bucket that can hold it, or null when the container cannot hold it.
    /// </summary>
    public int? CapacityOf(string container, string liquid) =>
        container == Barrel.Item ? VesselFor(liquid) != null ? Barrel.Capacity : null : VesselOf(container, liquid)?.Capacity;
    // Filled by Validate: each liquid's vessel, each container's first vessel and each container's vessel for each liquid.
    private readonly Dictionary<string, VesselDef> vesselFor = new(), vesselOf = new();
    private readonly Dictionary<(string Container, string Liquid), VesselDef> vesselHolding = new();
    // Filled by Validate: the id of the recipe that makes each item, and what the recipe map hangs under each item.
    private readonly Dictionary<string, string> recipeIdOf = new();
    private readonly Dictionary<string, List<string>> madeOutOf = new();
    private readonly Dictionary<string, string[]> endsUpIn = new();
    /// <summary>The groups in the order the recipe board and lists of items show them.</summary>
    internal static ReadOnlySpan<RecipeGroup> RecipeGroups => ListedGroups;
    private static readonly RecipeGroup[] ListedGroups = [RecipeGroup.Materials, RecipeGroup.Tools, RecipeGroup.Containers, RecipeGroup.Food];
    private static readonly List<string> Nothing = new();
    /// <summary>The Recipe map groups packed crates and container fills with their base item.</summary>
    public string MapEntryOf(string item) => World.IsPacked(item) ? World.Crate : Items.GetValueOrDefault(item)?.FullOf is string liquid ? VesselFor(liquid)!.Empty : Item.KindOf(item);
    /// <summary>The item entries on the Recipe map, including alternate forms of inventory items.</summary>
    internal IEnumerable<string> MapItems => Items.Keys.Where(item => MapEntryOf(item) == item)
        .Concat(Sources.Where(pair => pair.Value.MapName != null).Select(pair => pair.Key));
    /// <summary>The name of the item's Recipe map entry.</summary>
    public string NameOnMap(string item) => Items.TryGetValue(item, out var def) ? def.MapName ?? def.Name
        : Sources.TryGetValue(item, out var source) && source.MapName is string name ? name : Name(item);
    /// <summary>The id of the recipe that makes an item, or null for one that is gathered, grown or bought.</summary>
    public string? RecipeIdOf(string item) => recipeIdOf.GetValueOrDefault(item);
    /// <summary>Station recipes that also make this product, keeping its primary recipe on the map.</summary>
    public IEnumerable<KeyValuePair<string, RecipeDef>> AlternateRecipes(string item) =>
        Recipes.Where(pair => pair.Value.Alternate && pair.Value.Output == item);
    /// <summary>Recipes that make an item as a byproduct as well as its own recipe or source.</summary>
    public IEnumerable<RecipeDef> ByproductRecipes(string item) => Recipes.Values.Where(recipe => recipe.Byproduct?.Item == item);
    /// <summary>The recipe that makes an item as its main product, or null for one that is gathered, grown or bought.</summary>
    public RecipeDef? RecipeOf(string item) => recipeIdOf.TryGetValue(item, out var id) ? Recipes[id] : null;
    /// <summary>The item another is made out of, which the recipe map hangs it under; null for one a chain starts from.</summary>
    public string? MadeFrom(string item) => RecipeOf(item) is RecipeDef r ? r.Inputs.Keys.First() : Sources.TryGetValue(item, out var source) && source.From.Count > 0 ? source.From[0] : null;
    /// <summary>The items made out of another, longest chain first.</summary>
    public List<string> MadeOutOf(string item) => madeOutOf.GetValueOrDefault(item, Nothing);
    /// <summary>How many steps the longest chain out of an item runs.</summary>
    public int ChainLength(string item) => MadeOutOf(item).Count == 0 ? 0 : 1 + MadeOutOf(item).Max(ChainLength);
    /// <summary>What an item goes into: the products that take it as an input, then for a tool those made with it.</summary>
    public IEnumerable<string> UsedFor(string item, bool includeMapForms = false) {
        var tools = RecipeItemUse.Of(this, item).Where(use => use.Role == RecipeItemRole.Tool).SelectMany(use => use.Recipe.Products);
        return ProductsOf(item, includeMapForms).Concat(tools).Distinct();
    }
    /// <summary>The products that take an item as an input or come out of it.</summary>
    private IEnumerable<string> ProductsOf(string item, bool includeMapForms) =>
        Recipes.Values.Where(r => r.Inputs.ContainsKey(item)).SelectMany(r => r.Products)
            .Concat(Sources.Where(p => (includeMapForms || p.Value.MapName == null) && (p.Value.From.Contains(item) || p.Value.Also.Contains(item))).Select(p => p.Key));
    /// <summary>Everything an item ends up in: its products, their products and so on down every chain.</summary>
    public string[] EndsUpIn(string item) => endsUpIn.GetValueOrDefault(item) ?? [];
    /// <summary>
    /// Every item in the order a list of items such as the filter window's shows them: what is gathered, grown or bought, then materials, tools, containers and food.
    /// An item no recipe makes goes with the item it comes out of, and containers at every fill go with the base item.
    /// Each group runs from the fewest making steps to the most, in recipe map order where they tie.
    /// </summary>
    public IReadOnlyList<string> ListOrder { get; private set; } = [];
    /// <summary>Works out the recipe map's chains, checks that every item is on the map once, and works out <see cref="ListOrder"/>.</summary>
    private void ValidateMap() {
        foreach (var (id, recipe) in Recipes)
            if (recipe.Inputs.Count == 0 || !recipe.Alternate && !recipeIdOf.TryAdd(recipe.Output, id))
                throw new InvalidOperationException($"{recipe.Output} needs one primary recipe with an input for the recipe map.");
        foreach (var (id, recipe) in Recipes)
            if (recipe.Alternate && (!recipeIdOf.ContainsKey(recipe.Output) || recipe.Hand || recipe.Station == null))
                throw new InvalidOperationException($"{id} needs a primary recipe elsewhere and must be made at a station.");
        foreach (var (item, source) in Sources) {
            bool validEntry = source.MapName == null ? Items.ContainsKey(item)
                : !Items.ContainsKey(item) && source.MapName.Length > 0 && source.From.Count == 1;
            if (!validEntry || recipeIdOf.ContainsKey(item) || source.How == "" || source.From.Concat(source.Also).Any(other => !Items.ContainsKey(other)))
                throw new InvalidOperationException($"Invalid source for {item}.");
        }
        var mapItems = MapItems.ToArray();
        foreach (string item in mapItems) {
            if (!recipeIdOf.ContainsKey(item) && !Sources.ContainsKey(item)) throw new InvalidOperationException($"{item} has neither a recipe nor a source for the recipe map.");
            if (MadeFrom(item) is string parent) { if (!madeOutOf.TryGetValue(parent, out var children)) madeOutOf[parent] = children = new(); children.Add(item); }
        }
        foreach (string item in mapItems) {
            int steps = 0;
            for (string? at = item; at != null; at = MadeFrom(at)) if (++steps > mapItems.Length) throw new InvalidOperationException($"{item} is made out of itself on the recipe map.");
        }
        // A stable sort, so chains of one length keep the tables' order.
        foreach (var (parent, children) in madeOutOf.ToList()) madeOutOf[parent] = children.OrderByDescending(ChainLength).ToList();
        var placed = new Dictionary<string, MapRowDef>(); var mapOrder = new Dictionary<string, int>();
        void Place(string item, MapRowDef row) {
            if (!placed.TryAdd(item, row)) throw new InvalidOperationException($"{item} is on the recipe map twice.");
            mapOrder[item] = mapOrder.Count;
            foreach (string child in MadeOutOf(item)) Place(child, row);
        }
        foreach (var row in MapRows) {
            if (row.Title == "" || row.Roots.Count == 0) throw new InvalidOperationException("A recipe map row needs a title and an item.");
            foreach (string root in row.Roots) {
                if (!Items.ContainsKey(root) || MadeFrom(root) != null) throw new InvalidOperationException($"{root} cannot start a recipe map row.");
                Place(root, row);
            }
        }
        // The map joins the other items something comes out of to it with a line, which it draws inside one row.
        foreach (var (item, source) in Sources)
            foreach (string other in source.From.Skip(1))
                if (!placed.TryGetValue(other, out var row) || row != placed.GetValueOrDefault(item)) throw new InvalidOperationException($"{other} and {item} must share a recipe map row.");
        if (mapItems.FirstOrDefault(item => !placed.ContainsKey(item)) is string missing) throw new InvalidOperationException($"{missing} is not on the recipe map.");
        var fills = Items.Keys.Where(item => MapEntryOf(item) != item).ToLookup(MapEntryOf);
        foreach (string item in Items.Keys) {
            var reached = new HashSet<string>(); var open = new Stack<string>(); open.Push(item);
            while (open.TryPop(out var at))
                foreach (string product in ProductsOf(at, includeMapForms: true).Concat(fills[at])) if (reached.Add(product)) open.Push(product);
            endsUpIn[item] = reached.ToArray();
        }
        SetListOrder(mapOrder);
    }
    /// <summary>Works out <see cref="ListOrder"/> from the recipes and each item's place on the recipe map.</summary>
    private void SetListOrder(Dictionary<string, int> mapOrder) {
        if (Enum.GetValues<RecipeGroup>().Except(ListedGroups).Any()) throw new InvalidOperationException("Every recipe group needs a place in lists of items.");
        // Making steps from items that take no other item: one more than the most any input takes, counting what a source comes out of and also takes.
        var steps = new Dictionary<string, int>();
        int Steps(string item) {
            if (steps.TryGetValue(item, out int known)) return known >= 0 ? known : throw new InvalidOperationException($"{item} is made out of itself.");
            steps[item] = -1;
            // Water for growing a crop is gathered, so it adds no vessel-making steps.
            var inputs = RecipeOf(item)?.Inputs.Keys ?? (Sources.TryGetValue(item, out var source)
                ? source.From.Concat(source.Also.Where(input => input != Water.Liquid)) : []);
            return steps[item] = inputs.Select(input => 1 + Steps(input)).DefaultIfEmpty(0).Max();
        }
        // The group of the recipe that makes an item or the item it comes out of; 0 for what is gathered, grown or bought.
        int Group(string item) => RecipeOf(item) is RecipeDef r ? 1 + Array.IndexOf(ListedGroups, r.Group) : MadeFrom(item) is string from ? Group(from) : 0;
        ListOrder = Items.Keys.Select(item => (Item: item, Entry: MapEntryOf(item)))
            .OrderBy(item => Group(item.Entry)).ThenBy(item => Steps(item.Entry))
            .ThenBy(item => mapOrder.GetValueOrDefault(item.Entry, mapOrder.Count)).Select(item => item.Item).ToArray();
    }
    /// <summary>Eaten from the backpack or hotbar: food and drink, plus raw food, which only says it needs cooking.</summary>
    public bool IsConsumable(string item) => Items.TryGetValue(item, out var def) && def.FullOf == null && (def.Food || def.Thirst > 0);
    public bool IsFood(string item) => Items.TryGetValue(item, out var def) && def.Food;
    public bool IsCanned(string item) => Items.TryGetValue(item, out var def) && def.Canned;
    /// <summary>What the player says of an item, as a tooltip line of its own after the name, or nothing.</summary>
    public string DescriptionLine(string item) => DescriptionOf(item) is { Length: > 0 } description ? "\n" + description : "";
    public string DescriptionOf(string item) => ItemDefinition(item)?.Description ?? "";
    /// <summary>An item's definition, or for an object found by its key, such as a lantern, its kind's.</summary>
    internal ItemDef? ItemDefinition(string item) => Items.GetValueOrDefault(Item.KindOf(item));
    /// <summary>Whether an id names an item, an object of one included.</summary>
    public bool HasItem(string id) => ItemDefinition(id) != null;
    /// <summary>The humblest tool of a kind at or above a tier, whose picture stands for a tool not there yet.</summary>
    public string PlainestTool(string kind, int tier = 0, ThingKind? station = null) =>
        (station is ThingKind at ? FixedTool(at, kind) : null) ?? Items.Where(p => p.Value.Tool == kind && p.Value.Tier >= tier).OrderBy(p => p.Value.Tier).ThenBy(p => p.Value.Speed).First().Key;

    /// <summary>The exact item fitted to a tool slot that takes a part instead of a hand tool.</summary>
    internal string? FixedTool(ThingKind station, string tool) {
        if (!Buildings.TryGetValue(station, out var building)) return null;
        foreach (var slot in building.ToolSlots) if (slot.Tool == tool) return slot.Item;
        return null;
    }

    /// <summary>What a recipe's tool is called.</summary>
    public string ToolName(RecipeDef r) => ToolName(r.Tool, r.Tier, r.MaxTier);

    /// <summary>
    /// The plainest tool of a kind that meets a tier, for naming what a recipe needs: by the kind alone at the lowest
    /// tier, and by its own name at a higher one or when no tool above <paramref name="maxTier"/> will do.
    /// </summary>
    public string ToolName(string tool, int tier, int maxTier = int.MaxValue) {
        if (!toolNames.TryGetValue((tool, tier, maxTier), out var name))
            toolNames[(tool, tier, maxTier)] = name = Items.Values.Where(i => i.Tool == tool && i.Tier >= tier).MinBy(i => i.Tier) is ItemDef def && (tier > 0 || maxTier < int.MaxValue) ? def.Name.ToLowerInvariant() : tool;
        return name;
    }
    // Named once per tool and tiers, since workers ask every tick while a station waits for its tool.
    private readonly Dictionary<(string, int, int), string> toolNames = new();
    /// <summary>Whether an id, such as a hotbar slot's, names a building plan, and which.</summary>
    public bool TryBuilding(string id, out ThingKind kind) => Kinds.TryParse(id, out kind) && Buildings.ContainsKey(kind);
    public bool IsBuilding(string id) => TryBuilding(id, out _);
    /// <summary>An item's name; a container holding something, which only its box can say more of, goes by its kind's name on the map, such as "Bottle".</summary>
    public string Name(string id) => World.IsCrate(id) ? Items[World.Crate].Name
        : Item.IsKey(id) && Item.IsHolder(Item.KindOf(id)) ? NameOnMap(Item.KindOf(id))
        : ItemDefinition(id)?.Name ?? (Kinds.TryParse(id, out var kind) ? Name(kind) : id.Replace('_', ' '));
    public string Name(ThingKind kind) {
        if (Items.TryGetValue(kind.Id(), out var item)) return item.Name;
        if (Buildings.TryGetValue(kind, out var building)) return building.Name;
        return kind switch {
            ThingKind.Barrel => Items[Barrel.Item].Name,
            ThingKind.Boat => "Boat",
            ThingKind.TunnelSpot => "Explosive spot",
            ThingKind.TunnelFuse => "Tunnel fuse",
            ThingKind.Tree => "Tree",
            ThingKind.FallenTrunk => "Fallen trunk",
            ThingKind.Log => "Log",
            ThingKind.LoosePlanks => Name(HandheldSaw.Planks),
            ThingKind.SteelBeam => "Steel beam",
            ThingKind.Hole => "Hole",
            ThingKind.LeafSpot => "Leaf spot",
            ThingKind.Stump => "Stump",
            ThingKind.Bush => "Bush",
            ThingKind.Iron => "Iron deposit",
            ThingKind.Tin => "Tin deposit",
            ThingKind.Saltpeter => "Saltpeter deposit",
            ThingKind.LooseSaltpeter => "Saltpeter",
            ThingKind.SulfurDeposit => "Sulfur deposit",
            ThingKind.ExplosiveCharge => "Explosive charge",
            ThingKind.LooseCoal => "Coal",
            ThingKind.LooseStone => "Loose stone",
            ThingKind.Stick => "Stick",
            ThingKind.IronChip => "Iron ore",
            ThingKind.TinChip => "Tin ore",
            ThingKind.Grave => "Recovery box",
            ThingKind.WolfCorpse => "Wolf carcass",
            ThingKind.HumanCorpse => "Human corpse",
            ThingKind.FloatingPage or ThingKind.FallenPage => "Piece of paper",
            ThingKind.CrumpledPage => "Pile of shit",
            ThingKind.CaveDiary => "Diary",
            ThingKind.CaveAshes => "Old campfire",
            ThingKind.LostPickaxe => "Steel pickaxe",
            ThingKind.LostTorch => "Torch",
            ThingKind.SpentCasing => "Spent casings",
            _ when ShotgunParts.Is(kind) => Name(World.ResourceItem(kind)),
            _ => kind.Id().Replace('_', ' ')
        };
    }
}
