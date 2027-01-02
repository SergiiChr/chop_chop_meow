using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

public sealed class Thing {
    public Thing() : this(new Inventory()) { }

    internal Thing(Inventory inventory) => Inventory = inventory;

    /// <summary>A stable variation between things, from zero up to one.</summary>
    internal static float Variation(int id, int salt) {
        uint h = (uint)(id * 73856093) ^ (uint)(salt * 19349663);
        h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
        return (h & 0xffff) / 65536f;
    }

    public int Id { get; init; }
    public ThingKind Kind { get; init; }
    /// <summary>The height of the cave floor this lies on against the valley floor, or null for anything on the surface.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float? CaveFloor { get; set; }
    /// <summary>The appearance, fall and lifetime of a person killed in combat.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public HumanCorpse? HumanCorpse { get; set; }
    /// <summary>A recovery box's combat body, so the box need not be drawn through it while it falls.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int HumanCorpseId { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    /// <summary>The thing's turn in radians from its original direction, positive from X toward Y on the ground.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Rotation { get; internal set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public BoatState? Boat { get; set; }
    public int Remaining { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public SawingState Sawing { get; set; }
    /// <summary>Whether both carriers have lifted this load off the ground.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool HeavyCarried { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int HeavyOrderBy { get; set; }
    /// <summary>What a shot from close by took off a wolf's carcass or tore open in it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public Wound Wound { get; set; }
    /// <summary>Seconds an explosive charge's lit fuse still burns, or zero while it is not lit.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Fuse { get; set; }
    /// <summary>A placed lantern's own item, with the firebugs in its jar, which goes back into a backpack when lifted.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Item? Lantern { get; set; }
    /// <summary>One plus a tree's age in days, or zero at the starting adult size. Stumps and leaf spots keep their tree's stage.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int TreeStage { get; set; }
    /// <summary>World time of the next growth stage, or zero for an acorn waiting for water.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float NextTreeStageAt { get; set; }
    public Inventory Inventory { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public WorkshopWork? WorkshopWork { get; set; }
    /// <summary>A station's recipe now: the batch in progress, else <see cref="Asked"/> while batches of it wait, else <see cref="Keep"/>; empty when it has nothing to make.</summary>
    [JsonIgnore] public string Recipe => Making != "" ? Making : NextRecipe;
    /// <summary>The next batch whose ingredients can still be supplied.</summary>
    internal string NextRecipe => Batches > 0 ? Asked : Keep;
    /// <summary>The recipe of a station's batch in progress, or empty between batches.</summary>
    [JsonIgnore] public string Making { get => making ?? ""; set => making = value == "" ? null : value; }
    /// <summary>The recipe workers keep a station producing once the batches asked of it are done, or empty for Nothing; asking for batches leaves it as it is.</summary>
    [JsonIgnore] public string Keep { get => keep ?? ""; set => keep = value == "" ? null : value; }
    /// <summary>The one recipe a player asked a station for batches of last, or the one it produced before it was set to Nothing; a station with nothing to make stays on it.</summary>
    [JsonIgnore] public string Asked { get => asked ?? ""; set => asked = value == "" ? null : value; }
    /// <summary>How many batches of <see cref="Asked"/> still wait; a batch leaves the count as it starts.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Batches { get; set; }
    /// <summary>Whether a batch is in progress and whether it took an order off the waiting queue.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public BatchFor Batch { get; set; }
    /// <summary>The number of the last batch begun here, so a late cancellation cannot discard the next batch.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int BatchNumber { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public CokeOvenLoading? CokeOvenLoading { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public CokeOvenRaking? CokeOvenRaking { get; set; }
    /// <summary>Steel in the melting pot, measured in whole bars, including any waiting to melt.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PotBars { get; set; }
    /// <summary>New ingots within PotBars. Cooling steel already melted does not turn it back into ingots.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int UnmeltedBars { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float CokeSeconds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float MeltSeconds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public CastingRun? Casting { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? CastingMold { get; set; }
    /// <summary>The recipe a player selected between batches, cleared when the station starts or is given work.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PickedRecipe { get; set; }
    private string? making, keep, asked;
    // Saves and updates carry these only when set, so a tree or a rock carries none of them.
    [JsonInclude, JsonPropertyName("Recipe"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] internal string? SavedMaking { get => making; set => Making = value ?? ""; }
    [JsonInclude, JsonPropertyName("Keep"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] internal string? SavedKeep { get => keep; set => Keep = value ?? ""; }
    [JsonInclude, JsonPropertyName("Asked"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] internal string? SavedAsked { get => asked; set => Asked = value ?? ""; }
    public float Progress { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public MountainStairStage MountainStairStage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float MountainStairBaseHeight { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MountainStairBend { get; set; }
    /// <summary>Whether a batch is in progress; setting it starts one for what the station produces unless one is already going, as a packing station packs.</summary>
    [JsonIgnore] public bool Processing { get => Batch != BatchFor.None; set => Batch = !value ? BatchFor.None : Batch == BatchFor.None ? BatchFor.Mark : Batch; }
    /// <summary>Rounds of work ended here since the world loaded; a worker reads their job list again after each.</summary>
    [JsonIgnore] public int Rounds { get; set; }
    public float Heat { get; set; }
    /// <summary>The actor holding the glass blowing pipe, a player by positive id or a worker by negative id.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int GlassBlower { get; set; }
    /// <summary>How long glass on the pipe has stayed above its working range without cooling.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float GlassOverheat { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public GlassResult GlassResult { get; set; }
    /// <summary>Time left in the end of the blowing action, after finishing or losing the batch.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float GlassResultLeft { get; set; }
    /// <summary>Pressure built up at a water pump, from empty at zero to full at 100.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Pressure { get; set; }
    /// <summary>Water the pump can supply at its current pressure, in liters per second.</summary>
    [JsonIgnore] public float FlowRate => Pressure * .05f;
    /// <summary>Seconds remaining in the stroke before the handle stops and pressure begins to drop.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float PumpStrokeLeft { get; set; }
    /// <summary>Whether the plumbing network is supplying water to this thing.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool ReceivingWater { get; set; }
    /// <summary>Liters supplied through connected plumbing below one whole liter, carried until the next delivery.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float PipedWaterRemainder { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float PipedJamRemainder { get; set; }
    /// <summary>The liquid last sent from this barrel into its pipe line, to stop the line draining straight back.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PipeOutletLiquid { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double PipeFeedCredit { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double PipeBalanceCredit { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PipeBalanceTarget { get; set; }
    /// <summary>The work remaining on a thing that offers Repair duty.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public RepairWork? Repair { get; set; }
    /// <summary>Seconds of fire left on a campfire or on the unit burning at a crafting station.</summary>
    public float Burn { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? BurningFuel { get; set; }
    /// <summary>World time when continuous exposed heavy rain puts this campfire out. Zero while no exposure is being timed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float RainDousesAt { get; set; }
    /// <summary>World time when this straw bed was laid.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BedBuiltAt { get; init; }
    /// <summary>When a berry bush fruits again or a leaf spot replaces an acorn, or zero while full.</summary>
    public float Regrow { get; set; }
    /// <summary>When a newly planted berry bush is due to fruit, or zero for a mature bush.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float FirstBerryFruitAt { get; set; }
    /// <summary>Acorns still missing from a leaf spot after gathering.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LeafAcornsTaken { get; set; }
    /// <summary>The tree that left this stump, fallen trunk, Log or leaf spot. Stumps use its species and size to match the trunk.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int OfTree { get; set; }
    /// <summary>The way a stump's tree fell across the ground, away from whoever landed the last blow on it, in radians from the x axis toward y.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float FellToward { get; set; }
    /// <summary>A signpost's market output: bought goods arrive here with the returning cart.</summary>
    public Inventory? Output { get; set; }
    /// <summary>A signpost's coins for wages, with no limit: sale coins land here, and dawn wages come out of it before any backpack.</summary>
    public Inventory? Wages { get; set; }
    /// <summary>A fuel-burning station's one stack of fuel, apart from what it smelts or cooks; what it holds is what it burns.</summary>
    public Inventory? Burner { get; set; }
    /// <summary>Tools fitted to a workstation, such as the anvil’s hammer or the cooking table’s mortar.</summary>
    public Inventory? Tools { get; set; }
    /// <summary>The pipes fitted to a building that takes water from underground.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Inventory? PlumbingSlot {
        get => Plumbing.HasPlumbing(Kind) ? field ??= new Inventory { Slots = 1, StackSize = Plumbing.InstallCost, Capacity = Plumbing.InstallCost } : field;
        set;
    }
    /// <summary>The input, work and output slots for servicing weapons at this station.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public WeaponServiceState? WeaponService {
        get => Kind == ThingKind.WeaponStation ? field ??= new WeaponServiceState() : field;
        set;
    }
    [JsonIgnore] public bool PlumbingInstalled => PlumbingSlot?[Plumbing.InstallMaterial] == Plumbing.InstallCost;
    /// <summary>Installed plumbing last seen on an explored building, without remembering its inventory or live flow.</summary>
    [JsonInclude, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] internal bool RememberedPlumbing { get; set; }
    internal bool ShowsPlumbing => RememberedPlumbing || PlumbingInstalled;
    /// <summary>A cabin's door locked from inside with its key, which keeps out players and wolves; only a cabin with someone inside is locked.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Locked { get; set; }
    /// <summary>Rubble a tunnel worker dropped when they left, which another worker can collect.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool TunnelStone { get; set; }
    /// <summary>How far the tunnel is built.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public TunnelStage TunnelStage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int TunnelBlasts { get; set; }
    /// <summary>Stone waiting in the clearing crew's piles and where it was produced.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int TunnelRubble { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int TunnelRubbleSecond { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float TunnelRubbleAt { get; set; }
    /// <summary>Stone in each pile when several hourly loads are on the ground together.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int[]? TunnelPiles { get; set; }
    /// <summary>How far a mine is built.</summary>
    public MineStage MineStage { get; set; }
    /// <summary>How many quarter-metre steps of rock have ever been excavated beyond the entrance.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineExcavated { get; set; }
    /// <summary>How many quarter-metre steps of the passage are closed by rubble.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineRubble { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineLastIncidentDay { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public MineSafety MineSafety { get; set; }
    /// <summary>One bit per timber support point from the mouth inward.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineTimberSupports { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineSteelSupports { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineFittingBeam { get; set; }
    /// <summary>The mine in whose passage this deposit was exposed, or zero for surface resources.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineDepositOf { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public PierStage PierStage { get; set; }
    /// <summary>The boat recipe's hard hat on a finished Pier.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool BoatMarked { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public BoatStage BoatStage { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BoatProgress { get; set; }
    /// <summary>The person in the shed, as a positive player id or a negative worker id.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int BoatBuilder { get; set; }
    /// <summary>The hull's reserved berth, one-based while under construction and zero with no hull.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int BoatBerth { get; set; }
    /// <summary>Where a farm plot is in its growing cycle.</summary>
    public FarmStage FarmStage { get; set; }
    /// <summary>The crop this plot grows and its haulers stock, including between harvests.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public FarmCrop FarmCrop { get; set; }
    /// <summary>World time when the last boar raid's hoofprints fade.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BoarHoofprintsUntil { get; set; }
    /// <summary>The boar's heading in radians when it uprooted the crop.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BoarHoofprintsFacing { get; set; }
    /// <summary>The crop spot the last hoofprints lead to, or null for the centre.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int? BoarHoofprintsSpot { get; set; }
    /// <summary>The fractional part of the soil water reserve. The plot's water slot holds the whole liters.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double FarmWaterFraction { get; set; }
    /// <summary>The part of one second of crop growth not yet stored in progress.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double FarmGrowthFraction { get; set; }
    /// <summary>How long the current crop has been continuously soaked.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double FarmSoakedSeconds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool FarmValveClosed { get; set; }
    /// <summary>A pile turned into compost: it takes leaves, grass, Organic waste and food and slowly turns them into fertilizer.</summary>
    public bool Compost { get; set; }
    /// <summary>A compost that workers bring no food to; food put in by hand still rots into fertilizer.</summary>
    public bool SkipFood { get; set; }
    /// <summary>The good a packing station packs into crates, or empty until one is chosen.</summary>
    public string Packs { get; set; } = "";
    /// <summary>A trading post that sends the cart by itself once every market slot holds a crate.</summary>
    public bool AutoSell { get; set; }
    [JsonIgnore] public Vector2 Pos { get => new(X, Y); set { X = value.X; Y = value.Y; } }
    /// <summary>Where a point measured from the middle of this thing lies on the ground.</summary>
    public Vector2 ToWorld(Vector2 offset) => Pos + offset.Rotated(Rotation);
    [JsonIgnore] public bool IsResource => GatherRules.Of(Kind) != null;
    /// <summary>Ore at a cliff or inside its mine, mined with a pickaxe.</summary>
    [JsonIgnore] public bool IsDeposit => GatherRules.Of(Kind)?.Shape == GatherShape.Deposit;
    /// <summary>Loose pieces are picked up whole in one go and vanish, instead of being worked down like a deposit.</summary>
    [JsonIgnore] public bool IsLoose => GatherRules.Of(Kind)?.Shape == GatherShape.Loose;
    /// <summary>A stump or a bush: digging adds up in <see cref="Progress"/> until it comes out of the ground whole.</summary>
    [JsonIgnore] public bool IsDug => GatherRules.Of(Kind)?.Shape == GatherShape.Dug;
    /// <summary>A creature that moves about in the air: it takes no ground, so anything is built, laid or dug where it is, and no player remembers where one was.</summary>
    [JsonIgnore] public bool Roams => GatherRules.Of(Kind)?.Roams == true;
    /// <summary>Whether it is a page of the diary lying in the world.</summary>
    [JsonIgnore] public bool IsPage => Diary.IsPage(Kind);
    /// <summary>
    /// Whether it marks the ground and takes up space for building, laying and growing.
    /// Ore deposits in a mine leave the floor clear.
    /// </summary>
    [JsonIgnore] public bool TakesGround => MineDepositOf == 0 && !Roams && !IsPage && Kind is not (ThingKind.Boat or ThingKind.HumanCorpse);
    /// <summary>Whether a player takes it in one go once they reach it: a loose piece or a page.</summary>
    [JsonIgnore] public bool TakenWhole => IsLoose || IsPage;
    [JsonIgnore] public bool IsStorage => Kind is ThingKind.Chest or ThingKind.Grave or ThingKind.Crate or ThingKind.Toolstation or ThingKind.Pile or ThingKind.Barrel;
}
/// <summary>Batches of one recipe waiting in the hand's queue.</summary>
public sealed class Queued {
    public string Recipe { get; set; } = "";
    public int Count { get; set; }
    /// <summary>Waiting Black powder batches that paid for Sulfur, after any waiting batches that paid the earlier recipe.</summary>
    public int SulfurPaidBatches { get; set; }
}
/// <summary>
/// Reads and writes the hand's queue as an array of its entries with a plain loop.
/// Every player's entry in a world update carries a queue, and the generic list writer allocates on each call.
/// </summary>
public sealed class QueueJson : JsonConverter<List<Queued>> {
    private static readonly JsonEncodedText RecipeName = JsonEncodedText.Encode(nameof(Queued.Recipe)), CountName = JsonEncodedText.Encode(nameof(Queued.Count));
    private static readonly JsonEncodedText SulfurPaidBatchesName = JsonEncodedText.Encode(nameof(Queued.SulfurPaidBatches));

    public override List<Queued> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("A queue is an array.");
        var queue = new List<Queued>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) {
            if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("A queue entry is an object.");
            var q = new Queued();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject) {
                if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("A queue entry holds names and values.");
                bool recipe = reader.ValueTextEquals(RecipeName.EncodedUtf8Bytes), count = reader.ValueTextEquals(CountName.EncodedUtf8Bytes);
                bool sulfurPaidBatches = reader.ValueTextEquals(SulfurPaidBatchesName.EncodedUtf8Bytes);
                reader.Read();
                if (recipe) q.Recipe = reader.GetString() ?? "";
                else if (count) q.Count = reader.GetInt32();
                else if (sulfurPaidBatches) q.SulfurPaidBatches = reader.GetInt32();
                else reader.Skip();
            }
            queue.Add(q);
        }
        return queue;
    }

    public override void Write(Utf8JsonWriter writer, List<Queued> value, JsonSerializerOptions options) {
        writer.WriteStartArray();
        for (int i = 0; i < value.Count; i++) {
            writer.WriteStartObject();
            writer.WriteString(RecipeName, value[i].Recipe); writer.WriteNumber(CountName, value[i].Count);
            if (value[i].SulfurPaidBatches != 0) writer.WriteNumber(SulfurPaidBatchesName, value[i].SulfurPaidBatches);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }
}
public enum WorkerWorkState { Idle, Gathering, Pumping, Hammering, Blocked, Resting, Digging, Perching, Blowing, Boatbuilding, TunnelShoveling, TunnelPicking, TunnelStepping, Repairing, QuarryCollecting, Sawing, LoadingCokeOven, OperatingCokeFurnace, RakingCoke, Fleeing }

public sealed class Worker : ITraveller {
    internal CrossingMotion SurfaceCrossing;
    public int Id { get; set; }
    public string Name { get; set; } = "";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public WorkerTier Tier { get; init; }
    [JsonIgnore] public float WorkRate => Tier == WorkerTier.Motivated ? 1.25f : 1f;
    [JsonIgnore] public float WalkSpeed => World.WorkerSpeed * WorkRate;
    [JsonIgnore] public Strength Strength => Strength.Ordinary;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int HeavyCarryId { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public const float FullHealth = 100;
    /// <summary>Health lost to injuries. Omitted from saves and updates at full health.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float HealthLost { get; set; }
    [JsonIgnore] public float Health => FullHealth - HealthLost;
    /// <summary>A blow knocking the worker off their feet, or null while they stand.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Shove? Shove { get; set; }
    /// <summary>The day they can take the ferry back from medical leave, or zero while not on leave.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MedicalLeaveReturnDay { get; set; }
    [JsonIgnore] public bool OnMedicalLeave => MedicalLeaveReturnDay != 0;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool MedicalDuty { get; set; }
    internal float RescueRetry;
    /// <summary>The place of the job in hand, or of their first job while none can be done.</summary>
    public int Assignment { get; set; }
    /// <summary>The map index of the pipe the worker is digging up, repairing or covering.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int? RepairPipeIndex { get; set; }
    /// <summary>The job in hand at <see cref="Assignment"/>, or null while none can be done.</summary>
    [JsonIgnore] public JobKind? Doing { get; set; }
    /// <summary>The worker's jobs and haul groups in the order they come first: the first that can be done is the one in hand.</summary>
    public List<JobEntry> Jobs { get; set; } = new();
    /// <summary>Every job in <see cref="Jobs"/>, the hauls of each group included.</summary>
    [JsonIgnore] public DutyList Duties => new(Jobs);
    public string Status { get; set; } = "Available";
    /// <summary>Items a worker carries in all, as many as a wood crate holds.</summary>
    public const int BagStack = 12;
    /// <summary>A worker's hands hold <see cref="BagStack"/> items like a crate: one stack of them or that many different items.</summary>
    public Inventory Bag { get; set; } = new() { Slots = BagStack, StackSize = BagStack, Capacity = BagStack, CarriedBy = Inventory.Carrier.Worker };
    /// <summary>Still filling their hands at a gathering spot or a water source, so what they hold is not carried off yet.</summary>
    [JsonIgnore] public bool Loading { get; set; }
    /// <summary>The entry the worker keeps to until its round ends, a delivery, a crafted batch or another unit of its work; null while they keep to none.</summary>
    [JsonIgnore] public JobEntry? InHand { get; set; }
    /// <summary>The rounds the place of the job in hand had counted when the worker took the job up.</summary>
    [JsonIgnore] public int Mark { get; set; }
    /// <summary>The carry a hauler is on the way to pick up.</summary>
    internal Carry Plan;
    /// <summary>The stand chosen for a water haul and, when filling a vessel, its source.</summary>
    internal (Thing Target, Thing? Source, Vector2 Stand)? WaterWalk;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public WorkerWaterAction WaterAction { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int WaterTarget { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float WaterProgress { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FarmWaterStop { get; set; }

    /// <summary>What the first job lacked when the worker last found nothing to do, and when on the world's clock they read their list again; a change to the list reads it at once.</summary>
    [JsonIgnore] public string? Lacking { get; set; }
    [JsonIgnore] public float ReadAgain { get; set; }
    /// <summary>The bag holds fuel for the destination's burner rather than ingredients.</summary>
    public bool Fueling { get; set; }
    /// <summary>The slot for the one tool a worker holds: taken from a tool station for the job in hand, or put there by a player.</summary>
    public Inventory ToolSlot { get; set; } = new() { Slots = 1, StackSize = 1 };
    /// <summary>The tool in <see cref="ToolSlot"/>, or empty; it goes back to a tool station when the job in hand has no use for it.</summary>
    [JsonIgnore] public string Tool { get => ToolSlot.First() ?? ""; set { ToolSlot.Clear(); if (value != "") ToolSlot.Add(value, 1); } }
    /// <summary>The tool kind the worker last reported missing, so the message is said once rather than every tick.</summary>
    public string Missing { get; set; } = "";
    /// <summary>The kind of resource the worker last said they know no more of.</summary>
    [JsonIgnore] public ThingKind? Exhausted { get; set; }
    public int Destination { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public BoatFishingTrip? FishingTrip { get; set; }
    [JsonIgnore] internal float FishingRetry;
    /// <summary>Stone from the tunnel must reach settlement storage even if the worker's assignments change.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool TunnelStone { get; set; }
    /// <summary>The liquid a hauler fetched vessels to fill at the current destination, or null for a delivery.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? DrainingLiquid { get; set; }
    /// <summary>The Canning station the worker borrowed a bucket for, kept until the bucket is put away.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int CanningHaulTarget { get; set; }
    /// <summary>When on the world's clock a load with nowhere to go looks for a place to take it again.</summary>
    [JsonIgnore] public float LookAgain { get; set; }
    /// <summary>Seconds into a tunnel worker's pickaxe or hammer swing, shovel stroke or stone pickup.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float TunnelWorkClock { get; set; }
    /// <summary>The pile the clearing worker tosses to or picks up from, or zero while they do neither.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int TunnelPile { get; set; }
    /// <summary>Whether the clearing clock is for a pickup rather than a shovel stroke.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool TunnelPickup { get; set; }
    public float Timer { get; set; }
    public float WageDebt { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool UnsafeMineWage { get; set; }
    [JsonIgnore] public int WageDue => UnsafeMineWage ? 2 * Wage : Wage;
    /// <summary>The mine whose timber support this worker is carrying from Supply.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineSupportFor { get; set; }
    /// <summary>Coins due at each dawn, fixed by the hiring offer.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public int Wage { get; set; } = 8;
    /// <summary>
    /// Where the worker is on a trip to Town: they take the ferry there at dusk and back at dawn, still holding their
    /// assignment and anything carried, and there and back for fresh prices.
    /// </summary>
    public Passage Passage { get; set; }
    public int Ferry { get; set; }
    public int Spot { get; set; }
    public int PassageStep { get; set; }
    /// <summary>The errand to Town for fresh prices the worker is on.</summary>
    public PriceErrand Errand { get; set; }
    bool ITraveller.Stuck => WorkState == WorkerWorkState.Blocked;
    bool ITraveller.TownBound(bool night) => OnMedicalLeave || Errand == PriceErrand.Going || night && Errand == PriceErrand.None;
    bool ITraveller.ArriveInTown(bool night) {
        if (Errand == PriceErrand.Going) Errand = PriceErrand.Returning;
        return OnMedicalLeave || night && Errand == PriceErrand.None;
    }
    [JsonIgnore] public List<Vector2> Route { get; } = new();
    [JsonIgnore] public Vector2 RouteTarget { get; set; } = new(-100, -100);
    [JsonIgnore] public float RouteRetry { get; set; }
    [JsonIgnore] public WorkerWorkState WorkState { get; set; }
    /// <summary>Whether the worker's assigned jobs are blocked on their shift.</summary>
    [JsonIgnore] internal bool JobsBlocked { get; set; }
    /// <summary>The live work update carries the pose, using its bitwise complement when jobs are blocked.</summary>
    [JsonIgnore]
    internal int WorkUpdate {
        get => JobsBlocked ? ~(int)WorkState : (int)WorkState;
        set {
            JobsBlocked = value < 0;
            WorkState = (WorkerWorkState)(JobsBlocked ? ~value : value);
        }
    }
    /// <summary>A worker taking a step up to the advancing tunnel face.</summary>
    [JsonIgnore] internal bool TunnelRepositioning { get; set; }
    /// <summary>The recovery box of tunnel rubble a clearing worker is walking to, which no other worker goes for.</summary>
    [JsonIgnore] internal int TunnelBox { get; set; }
    /// <summary>The direction the worker faces while sitting at lunch, in radians.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float LunchHeading { get; set; }
    [JsonIgnore] public Vector2 Pos { get => new(X, Y); set { X = value.X; Y = value.Y; } }
}
public sealed class TradeOrder : ITraveller {
    public Dictionary<string, int> Goods { get; set; } = new();
    public bool Buying { get; set; }
    public float Value { get; set; }
    /// <summary>Seconds since the cart set out.</summary>
    public float Elapsed { get; set; }
    /// <summary>Where the cart is.</summary>
    public float X { get; set; }
    public float Y { get; set; }
    [JsonIgnore] public Vector2 Pos { get => new(X, Y); set { X = value.X; Y = value.Y; } }
    public Passage Passage { get; set; }
    public int Ferry { get; set; }
    public int Spot { get; set; }
    public int PassageStep { get; set; }
    /// <summary>Whether the cart has been to Town and is on its way home with the payment or the goods.</summary>
    public bool Back { get; set; }
    /// <summary>The cart has no way to where it is going and waits for one.</summary>
    [JsonIgnore] public bool Stuck { get; set; }
    [JsonIgnore] public List<Vector2> Route { get; } = new();
    [JsonIgnore] public Vector2 RouteTarget { get; set; } = new(-100, -100);
    [JsonIgnore] public float RouteRetry { get; set; }
    bool ITraveller.TownBound(bool night) => !Back;
    bool ITraveller.ArriveInTown(bool night) { Back = true; Cargo = null; return false; }
    public int Signpost { get; set; }
    /// <summary>Crates on the cart: sold crates on the way out, bought boxes on the way back.</summary>
    public int Crates { get; set; }
    /// <summary>The sold crates themselves until the cart reaches Town, so they can be picked up again if it never does.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Inventory? Cargo { get; set; }
    /// <summary>The health of the courier who pulls the cart.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Health { get; set; } = Worker.FullHealth;
    /// <summary>The courier's fall under a tree's branches, which holds the cart up.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Shove? Shove { get; set; }
    /// <summary>Tells carts apart for other machines; zero until <see cref="World.NumberWolvesAndOrders"/>.</summary>
    public int Id { get; set; }
}
/// <summary>
/// Everything a save holds. The player properties read and write <see cref="Actor"/>, the player whose action or turn the simulation is running.
/// A save keeps every player in <see cref="Party"/> and leaves those properties out.
/// </summary>
public sealed class SaveState {
    /// <summary>Everyone playing now; a new world starts with one player not yet claimed by any machine.</summary>
    [JsonIgnore] public List<PlayerState> Players { get; set; }
    /// <summary>Players of this world who are not playing now, by the key of the machine they play from.</summary>
    [JsonIgnore] public Dictionary<string, PlayerState> Absent { get; set; } = new();
    [JsonIgnore] public PlayerState Actor { get; set; }
    public SaveState() : this(new byte[Terrain.Size * Terrain.Size]) { }
    /// <summary>A save holding the given fog map; a guest reads an update's state into one with an empty map, which it never looks at.</summary>
    internal SaveState(byte[] explored) { Players = new() { new PlayerState() }; Actor = Players[0]; Explored = explored; }
    /// <summary>Every player of this world, playing or not, by machine key; the empty key is a player no machine has claimed yet.</summary>
    public Dictionary<string, PlayerState> Party {
        get => Players.Concat(Absent.Values).ToDictionary(p => p.Key);
        set { Absent = value; foreach (var (key, p) in value) p.Key = key; }
    }
    /// <summary>The key of the machine that last started this world, whose player follows the save to another computer.</summary>
    public string Owner { get; set; } = "";
    /// <summary>
    /// Raised when different builds cannot safely read and write the same save.
    /// Saves from any other version are refused, never converted.
    /// </summary>
    public int Version { get; set; } = 76;
    public ThingList Things { get; set; } = new();
    public List<FishNet> FishNets { get; set; } = new();
    public List<Worker> Workers { get; set; } = new();
    public List<TradeOrder> Orders { get; set; } = new();
    public List<GeologicalSurveyOrder> GeologicalSurveyOrders { get; set; } = new();
    public GeologistVisit GeologistVisit { get; set; }
    /// <summary>The ferries to Town: one for each finished Pier, or one off the open shore.</summary>
    public List<FerryState> Ferries { get; set; } = new();
    public List<Wolf> Wolves { get; set; } = new();
    public List<ValleyDeer> ValleyDeer { get; set; } = new(DeerHabitat.RouteCount);
    public List<DeerHoofprints> DeerHoofprints { get; set; } = new(24);
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int NextDeerRoute { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float NextDeerVisit { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LastDeerFeedingNight { get; set; }
    /// <summary>Consecutive nights without a deer meal, counted at dawn for today's patrols.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MissedDeerNights { get; set; }
    public List<RatBurrow> RatBurrows { get; set; } = new();
    public List<Owl> Owls { get; set; } = new();
    /// <summary>The day whose rats are out this night, or zero between nights.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int RatNight { get; set; }
    /// <summary>
    /// The wolves inside the dens: each den's pack lying at its back by day, and its guard, which always stays at the den.
    /// A wolf leaves this list as it comes out and joins it again as it goes back in.
    /// </summary>
    public List<Wolf> DenWolves { get; set; } = new();
    public List<BadlandsBoar> Boars { get; set; } = new();
    /// <summary>The explosions of the last few seconds, which every window shows once.</summary>
    public List<Blast> Blasts { get; set; } = new();
    /// <summary>Felled trees still coming down.</summary>
    public List<FallingTree> FallingTrees { get; set; } = new();
    /// <summary>Small and Badlands animals a tree killed within the last day.</summary>
    public List<CrushedAnimal> CrushedAnimals { get; set; } = new();
    /// <summary>Animals with no health of their own that a tree's branches have hurt.</summary>
    public List<StruckAnimal> StruckAnimals { get; set; } = new();
    internal readonly List<LogSplit> LogSplits = new();
    /// <summary>One bit for each of <see cref="WolfPatrols.Dens"/> that has used its own departure slot today.</summary>
    public int DensOut { get; set; }
    /// <summary>One bit for each of <see cref="WolfPatrols.Dens"/> a blast has brought down: no wolf comes out of it again.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int DensDestroyed { get; set; }
    /// <summary>The latest extra departure slot used today, or zero before any.</summary>
    public int ExtraDepartureSlot { get; set; }
    /// <summary>Tonight's nettles have come up; cleared by day.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool NettlesUp { get; set; }
    /// <summary>Clusters of firebugs let out tonight, caught or not, back to none by day.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FirebugsOut { get; set; }
    /// <summary>A wolf has howled tonight.</summary>
    public bool Howled { get; set; }
    /// <summary>How many times players have come to a cabin's door, which numbers each arrival.</summary>
    public int DoorArrivals { get; set; }
    /// <summary>The next position in the shuffled set of cave deposit sites, numbered from one. Zero means the caves were not furnished.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int NextSaltpeterSite { get; set; }
    /// <summary>Renewal sites that have already held a saltpeter deposit, numbered from one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public HashSet<int>? UsedSaltpeterSites { get; set; }
    /// <summary>Bats in each habitat at the last dawn.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public int[]? BatPopulations { get; set; }
    /// <summary>The tiles of open ice holes, cleared at dawn.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public HashSet<int>? LakeIceHoles { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int, IceCrack>? IceCracks { get; set; }
    /// <summary>Winter day when each closed ice hole started freezing from its rim.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int, int>? RefreezingIce { get; set; }
    [JsonIgnore] public Inventory Backpack { get => Actor.Backpack; set => Actor.Backpack = value; }
    public Dictionary<string, float> Demand { get; set; } = new();
    /// <summary>Sale prices as last reported by someone arriving from Town, and when that was.</summary>
    public Dictionary<string, float> Prices { get; set; } = new();
    public float PricesTime { get; set; }
    public HashSet<string> Milestones { get; set; } = new();
    /// <summary>One bit for each claim bought by the settlement, by its land claim ID.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PurchasedLandClaims { get; set; }
    /// <summary>Every item the settlement has gathered, grown, bought or started with; with what it made, in <see cref="Milestones"/>, the recipe map shows these as known.</summary>
    public HashSet<string> Obtained { get; set; } = new();
    [JsonIgnore] public float PlayerX { get => Actor.PlayerX; set => Actor.PlayerX = value; }
    [JsonIgnore] public float PlayerY { get => Actor.PlayerY; set => Actor.PlayerY = value; }
    private double time = 55;
    /// <summary>World seconds as stored in a save or sent in an update.</summary>
    public float Time { get => (float)time; set => time = value; }
    /// <summary>Keeps small steps from losing part of their elapsed time in an old settlement.</summary>
    internal void AdvanceTime(float seconds) => time += seconds;
    /// <summary>The world-specific seed for each day's precipitation roll.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int WeatherSeed { get; set; }
    [JsonIgnore] public float Health { get => Actor.Health; set => Actor.Health = value; }
    [JsonIgnore] public float Hunger { get => Actor.Hunger; set => Actor.Hunger = value; }
    [JsonIgnore] public float Thirst { get => Actor.Thirst; set => Actor.Thirst = value; }
    public int NextId { get; set; } = 1;
    public int WageDay { get; set; } = 1;
    [JsonIgnore] public List<string> HotbarSlots { get => Actor.HotbarSlots; set => Actor.HotbarSlots = value; }
    [JsonIgnore] public List<Queued> Crafting { get => Actor.Crafting; set => Actor.Crafting = value; }
    [JsonIgnore] public string Making { get => Actor.Making; set => Actor.Making = value; }
    [JsonIgnore] public float CraftTime { get => Actor.CraftTime; set => Actor.CraftTime = value; }
    [JsonIgnore] public float Torch { get => Actor.Torch; set => Actor.Torch = value; }
    [JsonIgnore] public bool TorchLit { get => Actor.TorchLit; set => Actor.TorchLit = value; }
    [JsonIgnore] public float TorchKindling { get => Actor.TorchKindling; set => Actor.TorchKindling = value; }
    [JsonIgnore] public int ActiveHotbar { get => Actor.ActiveHotbar; set => Actor.ActiveHotbar = value; }
    [JsonIgnore] public string InHand { get => Actor.InHand; set => Actor.InHand = value; }
    [JsonIgnore] public float RespawnIn { get => Actor.RespawnIn; set => Actor.RespawnIn = value; }
    [JsonIgnore] public bool Mauled { get => Actor.Mauled; set => Actor.Mauled = value; }
    [JsonIgnore] public int Sheltered { get => Actor.Sheltered; set => Actor.Sheltered = value; }
    public float PlaySeconds { get; set; }
    public bool EndingShown { get; set; }
    /// <summary>Coins from sales that came back today; wages are taken off at dawn to give the day's profit.</summary>
    public int DayRevenue { get; set; }
    /// <summary>Profit of each finished day, oldest first.</summary>
    public List<int> Profits { get; set; } = new();
    /// <summary>One byte per map tile, 255 once the player has seen it; serialized as base64.</summary>
    public byte[] Explored { get; set; }
    /// <summary>Explored Badlands tiles, stored as a bit map once any player comes within sight of the region.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public byte[]? BadlandsExplored { get; set; }
    /// <summary>Things as last seen, kept so the fog shows them unchanged until the player looks again.</summary>
    public Dictionary<int, Thing> Remembered { get; set; } = new();
    /// <summary>Every tile with a gravel path laid on it, as its place in the map's rows, <c>y * Terrain.Size + x</c>.</summary>
    public List<int> GravelPaths { get; set; } = new();
    /// <summary>Beach squares whose sand was dug up, keyed by their tile index.</summary>
    public HashSet<int> StrippedSand { get; set; } = new();
    /// <summary>The latest move of each disturbed fish school, keyed by its starting spot.</summary>
    public Dictionary<int, FishSchoolRelocation> FishSchoolRelocations { get; set; } = new();
    /// <summary>The shape, rotation and insulation of each steel pipe, keyed by the tile's place in the map's rows.</summary>
    public Dictionary<int, PipeTile> SteelPipes { get; set; } = new();
    /// <summary>The repair work remaining on burst steel pipes, keyed by tile index.</summary>
    public Dictionary<int, RepairWork> PipeRepairs { get; set; } = new();
    /// <summary>Liters in each wet steel pipe, keyed by its index in the map's rows.</summary>
    public Dictionary<int, double> PipeWater { get; set; } = new();
    public Dictionary<int, double> PipeJam { get; set; } = new();
}

/// <summary>Authoritative simulation, independent of rendering and UI; the host runs it for every player.</summary>
public sealed partial class World {
    public readonly GameData Data;
    public SaveState S { get; private set; } = new();
    public Action<string>? Notify;
    public Action<ActorAction, Vector2>? PlayerActed;
    internal Action<CombatImpact>? CombatImpacted;
    /// <summary>A shotgun went off: every window draws its flash, smoke and pellets.</summary>
    public Action<Shot>? ShotFired;
    /// <summary>The server takes its newest movement report for the acting player as a wolf's bite lands.</summary>
    internal Action<PlayerState>? PlaceBiteTarget;
    /// <summary>Raised once the whole state has been replaced by a new game, a load or a guest's copy of the host's world; what belonged to the old world resets itself on it.</summary>
    public Action? Replaced;
    /// <summary>A named sound effect and where it happens; the simulation only names it.</summary>
    public Action<string, Vector2>? Sound;
    /// <summary>How fast a worker walks, in tiles a second.</summary>
    public const float WorkerSpeed = 2.25f;
    public const float LeapSeconds = .4f;
    internal const float LeapRange = 3.5f;
    /// <summary>Minimum reinforced furnace heat: steel only progresses at or above it.</summary>
    public const float SteelHeat = 80;
    /// <summary>Heat as degrees Celsius for display: the steel line sits where steel forms, 1450 °C.</summary>
    public static int Celsius(float heat) => (int)MathF.Round(heat * 1450 / SteelHeat / 10) * 10;
    /// <summary>Degrees Celsius converted to the furnace's internal heat scale without display rounding.</summary>
    internal static float FurnaceHeat(float celsius) => celsius * SteelHeat / 1450;
    private float gatherClock { get => S.Actor.GatherClock; set => S.Actor.GatherClock = value; }
    private float attackClock { get => S.Actor.AttackClock; set => S.Actor.AttackClock = value; }
    // Set by walking, gathering or pumping and cleared at the end of each tick: a busy player is not hammering.
    private bool playerBusy { get => S.Actor.Busy; set => S.Actor.Busy = value; }
    private readonly GlassBlowing glassBlowing;
    public World(GameData data, bool generate = true) {
        Data = data;
        sunShade = new SunShade(this);
        TemperatureCollapse = new TemperatureCollapse(this, sunShade);
        Doorways = new Doorways(this); DoorTug = new DoorTug(this); DoorCheck = new DoorCheck(this); WolfBodies = new WolfBodies(this); WolfJumps = new WolfJumps(this); WolfTurns = new WolfTurns(this); WolfFeeding = new WolfFeeding(this);
        WolfPatrols = new WolfPatrols(this); WolfHunt = new WolfHunt(this); WolfSnap = new WolfSnap(this);
        WolfCounter = new WolfCounter(this); WolfFollow = new WolfFollow(this); WolfMeals = new WolfMeals(this); WolfDeer = new WolfDeer(this); Swings = new Swings(this); Shotguns = new Shotguns(this); WeaponService = new WeaponService(this);
        CombatCorpses = new CombatCorpses(this); Footing = new Footing(this);
        Caves = new Caves(this); Deaths = new Deaths(this); CaveDens = new CaveDens(this); Explosives = new Explosives(this); TreeFalls = new TreeFalls(this); Replaced += TreeFalls.Escape.Reset;
        Bats = new BatColonies(this);
        Construction = new Construction(this); GravelPaths = new GravelPaths(this); Mines = new Mines(this); Piers = new Piers(this); Workshops = new Workshops(this); Tunnel = new TunnelProject(this);
        SulfurQuarry = new SulfurQuarry(this);
        LandClaims = new LandClaims(this);
        GeologicalSurveys = new GeologicalSurveys(this);
        MountainStairs = new MountainStairs(this);
        SteamEngines = new SteamEngines(this); Replaced += SteamEngines.ResetOperators;
        WalkingSurfaces.Add(Piers); WalkingSurfaces.Add(MountainStairs); WalkingSurfaces.Add(new VolcanoCrater(SulfurQuarry));
        Boats = new Boats(this); Ferries = new Ferries(this); Carts = new Carts(this);
        Farms = new Farms(this); SeasonChanged += Farms.ApplySeason;
        SteelPipes = new SteelPipes(this);
        Holes = new GroundHoles(this); Replaced += Holes.Reset;
        BucketPours = new BucketPouring(this); Replaced += BucketPours.Reset;
        Beach = new Beach(this);
        FishSchools = new FishSchools(this);
        Weather = new Weather(this);
        Repairs = new Repairs(this);
        FishingRod = new FishingRod(this);
        FishNets = new FishNets(this);
        BoatFishing = new BoatFishing(this);
        Trees = new TreePlanting(this); Replaced += Trees.Reset;
        Nettles = new Nettles(this);
        RatBurrows = new RatBurrows(this);
        Owls = new Owls(this);
        Firebugs = new Firebugs(this); Replaced += Firebugs.Reset;
        Deer = new DeerHabitat(this); Replaced += Deer.Reset;
        LakeIce = new LakeIce(this);
        Diary = new Diary(this); Replaced += Diary.Reset;
        Lanterns = new Lanterns(this);
        LeafSpots = new LeafSpots(this); Replaced += LeafSpots.Reset;
        BadlandsBoars = new BadlandsBoars(this); Replaced += BadlandsBoars.Reset;
        Goals = new Goals(this); glassBlowing = new GlassBlowing(this);
        breakSeats = new BreakSeats(this); Replaced += breakSeats.Reset; Replaced += CampfireMusic.Reset;
        medicalLeave = new MedicalLeave(this);
        WorkerSafety = new WorkerSafety(this);
        Schematics = new Schematics(this);
        CokeOven = new BeehiveCokeOven(this);
        CokeOven.RegisterWarning();
        CokeFurnace = new IndustrialCokeFurnace(this);
        CokeFurnace.RegisterWarning();
        walkSearch = new WalkSearch(this);
        barrels = new Barrels(this); plumbing = new Plumbing(this, barrels); tunnelJobs = new TunnelJobs(this);
        barrelHaul = new BarrelHaul(this, barrels); BedtimeWater = new BedtimeWater(this); Sleep = new SleepCycle(this); FoodEffects = new FoodEffects(this);
        SawingStation = new SawingStation(this);
        HeavyCarry = new HeavyCarry(this); Replaced += HeavyCarry.Reset;
        Rescue = new TemperatureRescue(this); Replaced += Rescue.Reset;
        hauling = new Hauling(this, barrelHaul); takeBack = new TakeBack(this); gathering = new Gathering(this); waterGathering = new WaterGathering(this); crafting = new Crafting(this); packCraft = new PackCraft(this);
        stationKinds = Data.Recipes.Values.Select(r => r.Station).OfType<ThingKind>().Distinct().Append(ThingKind.IndustrialCokeFurnace).ToArray();
        isStation = Array.ConvertAll(Kinds.All, kind => Array.IndexOf(stationKinds, kind) >= 0);
        MapDiscovery = new MapDiscovery(this);
        // A world made without a map still has the wolves in its dens.
        if (generate) NewGame();
        else { WolfPatrols.Stock(); BadlandsBoars.Reset(); }
    }
    /// <summary>The kinds of station some recipe is made at.</summary>
    private readonly ThingKind[] stationKinds;
    /// <summary>Whether each kind, by its number, is one of <see cref="stationKinds"/>, for checks that run on every scan of storage.</summary>
    private readonly bool[] isStation;
    public ReadOnlySpan<ThingKind> StationKinds => stationKinds;
    public Vector2 Player { get => new(S.PlayerX, S.PlayerY); set { S.PlayerX = value.X; S.PlayerY = value.Y; } }
    /// <summary>Putting buildings, yards and crates up and taking buildings down.</summary>
    public Construction Construction { get; }
    public LandClaims LandClaims { get; }
    public GeologicalSurveys GeologicalSurveys { get; }
    public HeavyCarry HeavyCarry { get; }
    public SawingStation SawingStation { get; }
    public TemperatureRescue Rescue { get; }
    public Explosives Explosives { get; }
    public TreeFalls TreeFalls { get; }
    internal CombatCorpses CombatCorpses { get; }
    /// <summary>Wolves eating the bodies left by combat.</summary>
    internal WolfMeals WolfMeals { get; }
    internal WolfDeer WolfDeer { get; }
    public Farms Farms { get; }
    public Weather Weather { get; }
    internal Repairs Repairs { get; }
    public GroundHoles Holes { get; }
    public BucketPouring BucketPours { get; }
    public TreePlanting Trees { get; }
    public LeafSpots LeafSpots { get; }
    internal BadlandsBoars BadlandsBoars { get; }
    public Nettles Nettles { get; }
    public RatBurrows RatBurrows { get; }
    public Owls Owls { get; }
    public Firebugs Firebugs { get; }
    public DeerHabitat Deer { get; }
    public Diary Diary { get; }
    public Lanterns Lanterns { get; }
    /// <summary>
    /// While set, no nettle comes up and no firebug comes out at night.
    /// A check session sets it, since each thing takes its look from its id and things that come by themselves would
    /// change which tree, stump or rock a later check is given.
    /// </summary>
    public bool QuietNights { get; set; }
    public Goals Goals { get; }
    /// <summary>
    /// Which recipe map entries the settlement has made, the player can see but nobody has made, or are still to
    /// discover.
    /// </summary>
    public MapDiscovery MapDiscovery { get; }
    /// <summary>What idle workers play when they sit together at a campfire.</summary>
    public CampfireMusic CampfireMusic { get; } = new();
    private readonly Barrels barrels;
    internal Barrels Barrels => barrels;

    private readonly BarrelHaul barrelHaul;
    // The jobs several kinds of place offer, and the places' own versions of them: the lake's gathering and the packing station's crafting.
    private readonly Hauling hauling;
    private readonly TakeBack takeBack;
    private readonly Gathering gathering, waterGathering;
    private readonly Crafting crafting, packCraft;
    internal BedtimeWater BedtimeWater { get; }
    public SleepCycle Sleep { get; }
    public FoodEffects FoodEffects { get; }
    private readonly BreakSeats breakSeats;
    private readonly MedicalLeave medicalLeave;
    internal WorkerSafety WorkerSafety { get; }
    internal Schematics Schematics { get; }
    internal BeehiveCokeOven CokeOven { get; }
    internal IndustrialCokeFurnace CokeFurnace { get; }
    /// <summary>Gravel path tiles: laying them, taking them up and how much faster walkers are on them.</summary>
    public GravelPaths GravelPaths { get; }
    /// <summary>Beach sand, shovel work on sand, and the tide that refills stripped squares.</summary>
    public Beach Beach { get; }
    public FishSchools FishSchools { get; }
    public FishingRod FishingRod { get; }
    public FishNets FishNets { get; }
    internal BoatFishing BoatFishing { get; }
    public SteelPipes SteelPipes { get; }
    private readonly Plumbing plumbing;
    private readonly TunnelJobs tunnelJobs;
    /// <summary>Standing liters in a pipe and the highest flow rate in liters per second available from its connected sources.</summary>
    public (float Liters, float FlowRate) PipeReading(Vector2I tile) => plumbing.Reading(tile);
    public string? PipeLiquid(Vector2I tile) => Terrain.OnMap(tile) ? SteelPipes.LiquidAt(Terrain.TileIndex(tile)) : null;
    internal bool PipesWouldMix(Vector2I tile, int connections) => plumbing.WouldMix(tile, connections);
    /// <summary>Mines: marking one at a cliff, building it in stages and working it underground.</summary>
    public Boats Boats { get; }
    /// <summary>The ferries to Town and everyone's trips on them.</summary>
    public Ferries Ferries { get; }
    /// <summary>The trade carts on their way between a trading post and Town.</summary>
    public Carts Carts { get; }
    public Mines Mines { get; }
    public Piers Piers { get; }
    internal Workshops Workshops { get; }
    internal SteamEngines SteamEngines { get; }
    public TunnelProject Tunnel { get; }
    public MountainStairs MountainStairs { get; }
    internal SulfurQuarry SulfurQuarry { get; }
    internal WalkingSurfaces WalkingSurfaces { get; } = new();
    internal Dictionary<int, CrossingRange> ReportedCrossings { get; } = new();
    /// <summary>Cabin doors: stepping in and out, the queue at the door and knocking.</summary>
    public Doorways Doorways { get; }
    /// <summary>Wolves tugging players back out of cabin doorways.</summary>
    public DoorTug DoorTug { get; }
    /// <summary>Wolves at the doors of cabins with someone inside: scratching, forcing an unlocked door and taking a player out.</summary>
    public DoorCheck DoorCheck { get; }
    /// <summary>How wolves at a player keep their distance from them and from each other.</summary>
    public WolfBodies WolfBodies { get; }
    public WolfJumps WolfJumps { get; }
    /// <summary>How high each actor's feet are, where blows, shots and bites meet it.</summary>
    public Footing Footing { get; }
    public WolfTurns WolfTurns { get; }
    public WolfFeeding WolfFeeding { get; }
    /// <summary>Wolves leaving their dens to patrol and returning before dawn.</summary>
    public WolfPatrols WolfPatrols { get; }
    /// <summary>Wolves hunting a player: howling, closing in, leaping, biting and pinning.</summary>
    public WolfHunt WolfHunt { get; }
    /// <summary>A wolf's bite: its last stride, leaping and snapping at where the player is heading.</summary>
    public WolfSnap WolfSnap { get; }
    public WolfCounter WolfCounter { get; }
    /// <summary>Follow mode: wolves scared by a torch circling a player, bracing, running or standing their ground.</summary>
    public WolfFollow WolfFollow { get; }
    /// <summary>Players' swings at wolves: when each lands and which wolves it touches.</summary>
    public Swings Swings { get; }
    public Shotguns Shotguns { get; }
    public WeaponService WeaponService { get; }
    public Caves Caves { get; }
    public BatColonies Bats { get; }
    public Deaths Deaths { get; }
    public CaveDens CaveDens { get; }
    /// <summary>At this much health or less, a wolf's attack takes a player down rather than biting.</summary>
    public const float TakedownHealth = 50;
    public int Day => DayAt(S.Time);
    private int DayAt(float time) => (int)(time / Data.DaySeconds) + 1;
    public Season Season => SeasonCalendar.OnDay(Day);
    public LakeIce LakeIce { get; }
    public int DayInSeason => SeasonCalendar.DayInSeason(Day);
    /// <summary>Raised by the simulation at the first dawn of a season, before the new day's work.</summary>
    public event Action<Season>? SeasonChanged;
    public float DayPhase => DayPhaseAt(S.Time);
    /// <summary>How far through its day the world's clock is at <paramref name="time"/>, from 0 at dawn to 1 at the next.</summary>
    public float DayPhaseAt(float time) => time % Data.DaySeconds / Data.DaySeconds;
    public bool Night => DayPhase >= Data.NightStarts;
    /// <summary>Whether the moon rather than the sun is in the sky, from sunset until dawn.</summary>
    public bool MoonUp => MoonUpAt(S.Time);
    public bool MoonUpAt(float time) => DayPhaseAt(time) >= Data.Sunset;
    /// <summary>How far the sun, or the moon after sunset, has crossed the sky, from 0 where it rises to 1 where it sets.</summary>
    public float SkyArc => SkyArcAt(S.Time);
    public float SkyArcAt(float time) => SkyLight.ArcAt(DayPhaseAt(time), Data.Sunset);
    /// <summary>Whether the lit part of the moon is growing on its way from new moon to full moon.</summary>
    public bool MoonWaxing => MoonPhaseAt(S.Time) > .5f;
    /// <summary>How much of the moon is lit, from 0 at new moon to 1 at full; a new game starts near full moon so the first night is not the darkest.</summary>
    public float Moonlight => MoonlightAt(S.Time);
    public float MoonlightAt(float time) => (1 + MathF.Cos(MathF.Tau * MoonPhaseAt(time))) / 2;
    internal float MoonPhaseAt(float time) => time / (Data.DaySeconds * Data.MoonCycleDays) % 1;
    /// <summary>Clock hour, with the day starting at 06:00.</summary>
    public float Hour => (DayPhase * 24 + 6) % 24;
    /// <summary>From the first fading light until dawn; workers are off duty.</summary>
    public bool Dusk => DayPhase >= Data.DuskStarts;
    public bool Lunch => Hour >= Data.LunchHour && Hour < Data.LunchHour + 1;
    /// <summary>Not in Town, on medical leave, signed out or at lunch; one on the morning ferry in already counts.</summary>
    public bool OnDuty(Worker w) => w.Passage != Passage.Town && !w.OnMedicalLeave && !Dusk && !Lunch;
    /// <summary>A worker in sight on the map, excluding ferry passengers.</summary>
    public bool Sees(Worker w) => !Ferries.Hides(w) && Sees(w.Pos);
    public bool Dead => S.RespawnIn > 0;
    /// <summary>Dead, pinned by a wolf or unconscious from temperature: the player cannot move or act.</summary>
    public bool Downed => Dead || S.Mauled || S.Actor.TemperatureCollapsed || S.Actor.IceFall.HasValue;
    /// <summary>Whether the acting player is taken up by something else, downed or at a cabin door, so they can do nothing else.</summary>
    /// <summary>What the acting player is doing at a cabin's door.</summary>
    public Doorway Door => S.Actor.Door;
    public bool Occupied => S.Actor.HeavyCarryId != 0 || Rescue.PatientOf(S.Actor) != null || S.Actor.BoatId != 0 || Downed || S.Actor.Shove.HasValue || S.Actor.Door != Doorway.None || Sleep.SleepingAt != 0 || S.Actor.DiaryFinding != DiaryFind.None || S.Actor.PierShed != 0 || Workshops.Building(S.Actor);
    public bool Sees(Vector2 p) => !Caves.Underground && p.DistanceTo(Player) <= Data.SightRadius;
    /// <summary>Whether no player in the valley can see a spot.</summary>
    internal bool Unseen(Vector2 p) {
        // A player in the caves sees nothing of the valley over them.
        foreach (var player in S.Players) if (player.CaveFloor == null && player.Pos.DistanceTo(p) <= Data.SightRadius) return false;
        return true;
    }
    /// <summary>Random spots tried for something that comes up by itself before it goes without one.</summary>
    private const int SpotTries = 400;
    /// <summary>A random spot of the valley that no player sees and that <paramref name="fits"/>, or null when the tries find none.</summary>
    internal Vector2? UnseenSpot(Random random, Predicate<Vector2> fits) {
        for (int i = 0; i < SpotTries; i++) {
            var p = new Vector2(random.Next(3, Terrain.Size - 3), random.Next(3, Terrain.Size - 3));
            if (Unseen(p) && fits(p)) return p;
        }
        return null;
    }
    /// <summary>Raised whenever newly seen tiles join the explored map.</summary>
    public int ExploredRevision { get; private set; }
    internal int BadlandsExploredRevision { get; private set; }
    /// <summary>Fills <paramref name="known"/> with things as the player knows them: live within sight, as last seen elsewhere, and absent if never seen.</summary>
    public void CollectKnown(List<Thing> known) {
        known.Clear();
        var me = Me;
        foreach (var t in S.Things) if ((t.CaveFloor != null ? Caves.Sees(t) : Sees(Diary.At(t))) && Diary.ShowsTo(me, t)) known.Add(t);
        // From the caves nothing of the valley shows, so nothing remembered of it can be pointed at.
        if (!Caves.Underground) foreach (var t in S.Remembered.Values) if (!Sees(t.Pos)) known.Add(t);
    }
    /// <summary>From inside a cabin only that cabin is within reach.</summary>
    public Vector2 GatherAt(Thing t, Vector2 from) => t.Kind switch {
        ThingKind.Water => Terrain.WaterPoint(from),
        ThingKind.Mine => Mines.WorkSpot(t, from),
        ThingKind.Tunnel when t.TunnelStage == TunnelStage.UtilityTunnel => Tunnel.DigFace,
        ThingKind.Pier => PierSite.Approach(t),
        ThingKind.LeafSpot => t.Pos + (from - t.Pos).LimitLength(LeafSpots.Radius(t.TreeStage)),
        ThingKind.FallenTrunk or ThingKind.Log => FallenTrunk.WorkFrom(this, t, from),
        ThingKind.FloatingPage => Diary.At(t),
        _ => t.Pos
    };
    /// <summary>How far, in metres, the player reaches to move items in and out of storage and stations.</summary>
    public const float ItemReach = 15;
    /// <summary>Whether the player can move items to or from a thing.</summary>
    public bool Reaches(Thing t) => Near(t, ItemReach, t.Kind is ThingKind.Tunnel or ThingKind.Mine ? t.Pos : null);
    /// <summary>Whether the player can take from a worker's hands or put something in them: the worker is in sight and within the reach of a building's slots.</summary>
    public bool Reaches(Worker w) => Sees(w) && w.Passage is Passage.None or Passage.ToLanding && Reaches(w.Pos);
    /// <summary>Whether a spot on the ground is within the player's reach, which nothing is while they are down or in a cabin.</summary>
    public bool Reaches(Vector2 spot) => !Caves.Underground && !Downed && S.Sheltered == 0 && Player.DistanceTo(spot) <= ItemReach;
    public bool Near(Thing t, float radius = 3.2f, Vector2? at = null) => !Downed
        && (t.CaveFloor != null ? Caves.Sees(t) && Player.DistanceTo(t.Pos) <= radius
            : !Caves.Underground && (S.Sheltered == 0 || S.Sheltered == t.Id) && Player.DistanceTo(at ?? GatherAt(t, Player)) <= radius
                && !Mines.CaveIns.Buried(t)
                && (t.MineDepositOf == 0 || Mines.DepositPassage(t) is MinePassage passage && passage.Contains(Player)));
    public int Coins => S.Backpack[Inventory.Coins];
    /// <summary>What every worker's wage comes to each dawn.</summary>
    public int DailyWages {
        get {
            int wages = 0;
            foreach (var w in S.Workers) wages += w.WageDue;
            return wages;
        }
    }
    public InventoryView Backpack => new(S.Backpack);
    public float Time => S.Time;
    /// <summary>Where one of the Badlands' deer or boars is now.</summary>
    internal BadlandsAnimal BadlandsAnimalAt(int index) => BadlandsBoars.AnimalAt(index, Time);
    public float Health => S.Health;
    public PlayerTemperature Temperature => S.Actor.TemperatureReading;
    public TemperatureCollapse TemperatureCollapse { get; }
    internal void PrepareSunShade() => sunShade.Prepare();
    public float BonusHealth => S.Actor.BonusHealth;
    public float Hunger => S.Hunger;
    public float Thirst => S.Thirst;
    public float Torch => S.Torch;
    public bool TorchLit => S.TorchLit;
    public float TorchKindling => S.TorchKindling;
    public float RespawnIn => S.RespawnIn;
    public bool Mauled => S.Mauled;
    public int Sheltered => S.Sheltered;
    public int ActiveHotbar => S.ActiveHotbar;
    /// <summary>The tool selected in hand without a hotbar slot, or empty.</summary>
    public string InHand => S.InHand;
    public ListView<string> HotbarSlots => new(S.HotbarSlots);
    /// <summary>Hand recipes waiting to be made, one entry per recipe.</summary>
    public ListView<Queued> Crafting => new(S.Crafting);
    /// <summary>The hand recipe being made now, or empty.</summary>
    public string Making => S.Making;
    public float CraftTime => S.CraftTime;
    public ListView<Thing> Things => S.Things.View;
    public ListView<Thing> ThingsOf(ThingKind kind) => S.Things.Of(kind);
    public ListView<Worker> Workers => new(S.Workers);
    public ListView<Wolf> Wolves => new(S.Wolves);
    /// <summary>The wolves inside the dens.</summary>
    public ListView<Wolf> DenWolves => new(S.DenWolves);
    public ListView<TradeOrder> Orders => new(S.Orders);
    public ListView<PlayerState> Players => new(S.Players);
    public bool Reached(string milestone) => S.Milestones.Contains(milestone);
    /// <summary>
    /// Whether the settlement has ever made, gathered, bought or started with an item, or with anything the item ends up in:
    /// whoever has had an iron bar counts as having had the ore. A filled vessel also reveals the liquid it holds.
    /// </summary>
    public bool Had(string item) {
        if (HadItself(item)) return true;
        foreach (string product in Data.EndsUpIn(item)) if (HadItself(product)) return true;
        if (Data.VesselFor(item) == null) return false;
        foreach (var (id, def) in Data.Items) if (def.FullOf == item && HadItself(id)) return true;
        return false;
    }
    /// <summary>Whether the settlement has had this item itself.</summary>
    internal bool HadItself(string item) => S.Obtained.Contains(item) || S.Milestones.Contains(item);
    internal void Got(string item) => S.Obtained.Add(item);
    public int DayRevenue => S.DayRevenue;
    public ListView<int> Profits => new(S.Profits);
    public bool EndingShown => S.EndingShown;
    public float PlaySeconds => S.PlaySeconds;
    /// <summary>The player whose action or turn is running.</summary>
    public int ActorId => S.Actor.Id;
    public bool Priced(string item) => S.Prices.ContainsKey(item);
    public Thing? Remembered(int id) => S.Remembered.GetValueOrDefault(id);
    /// <summary>Spends carried coins; coins stored elsewhere do not count.</summary>
    public bool Pay(int amount) => amount <= Coins && S.Backpack.Remove(Inventory.Coins, amount) == amount;
    public Thing? Find(int id) => S.Things.Find(id);
    internal ListView<LogSplit> RecentLogSplits => new(S.LogSplits);
    /// <summary>Tells the acting player, or everyone while the tick runs the shared world.</summary>
    public void Say(string message) {
        if (everyone || S.Actor.Id == LocalId) Notify?.Invoke(message);
        if (everyone || S.Actor.Id != LocalId) Relay?.Invoke(everyone ? null : S.Actor, message);
    }
    // Extra sleep steps stay silent so ordinary sounds do not pile up at the accelerated rate.
    internal void Play(string sound, Vector2 at) { if (!Sleep.AdvancingTime) Sound?.Invoke(sound, at); }
    public Thing Add(ThingKind kind, Vector2 pos, int remaining = 0, float rotation = 0) => Add(kind, pos, remaining, rotation, null);

    internal Thing Add(ThingKind kind, Vector2 pos, int remaining, float rotation, Inventory? inventory) {
        var t = new Thing(inventory ?? new Inventory()) {
            Id = S.NextId++,
            Kind = kind,
            Pos = pos,
            Rotation = rotation,
            Remaining = remaining,
            BedBuiltAt = kind == ThingKind.StrawBed ? Time : 0
        };
        if (kind == ThingKind.Boat) t.Boat = new BoatState();
        if (kind == ThingKind.BeehiveCokeOven) t.Keep = BeehiveCokeOven.Coke;
        if (kind == ThingKind.Signpost) { t.Inventory.Slots = MarketSlots; t.Output = new() { Slots = MarketSlots }; t.Wages = NewWageSlot(); }
        if (SlotRules(kind).Length > 0) t.Tools = new() { Slots = SlotRules(kind).Length, StackSize = 1 };
        if (Burns(kind)) t.Burner = NewBurner();
        if (kind == ThingKind.Crate) t.Inventory = NewCrate();
        if (kind == ThingKind.Barrel) t.Inventory = Barrels.NewTank();
        if (kind == ThingKind.Hut) { t.Inventory.Slots = 1; t.Inventory.StackSize = 1; }
        if (kind == ThingKind.Packer) { t.Inventory.Slots = Data.CrateCapacity + 1; t.Output = new() { Slots = 1 }; }
        if (kind == ThingKind.Tunnel) t.TunnelStage = TunnelStage.UtilityTunnel;
        if (kind == ThingKind.Pier) t.Inventory.Slots = 4;
        if (kind == ThingKind.Workshop) t.Inventory.Slots = Workshops.ShelfSlots;
        if (kind == ThingKind.SulfurQuarry) t.Output = new() { Slots = 1, StackSize = Worker.BagStack };
        if (kind == ThingKind.Mine) { t.Inventory.Slots = Data.Mine.Materials.Values.Sum(n => (n + t.Inventory.StackSize - 1) / t.Inventory.StackSize); t.Output = new() { Slots = 1 }; }
        if (kind == ThingKind.Toolstation) { t.Inventory.Slots = ToolSlots; WatchTools(t); }
        if (kind == ThingKind.Pile) t.Inventory.Slots = PileStacks;
        if (kind == ThingKind.Chest) t.Inventory.Slots = ChestStacks;
        if (kind == ThingKind.Hole) t.Inventory = new Inventory { Slots = 1, StackSize = 1, Capacity = 1 };
        if (kind == ThingKind.Farm) { t.Inventory.Slots = Farms.Crop(t).Sow.Count + 1; t.Output = new() { Slots = Farms.Crop(t).Yield.Count }; }
        // Storage takes nothing from workers until its filter names something; a chest, crate or tool station lets everything out.
        if (kind is ThingKind.Chest or ThingKind.Toolstation) t.Inventory.GateNew();
        if (kind is ThingKind.Pile or ThingKind.Barrel or ThingKind.Signpost) t.Inventory.Gated = true;
        S.Things.Add(t); return t;
    }
    public void NewGame() {
        S = new SaveState { WeatherSeed = Random.Shared.Next() }; toolsChanged = true; emptied.Clear();
        S.Backpack.Add("steel_axe", 1); S.Backpack.Add("berries", 10); S.Backpack.Add("wood", 6);
        S.Backpack.Add(Water.Empty, 1);
        foreach (var pair in S.Backpack.Items) Got(pair.Key);
        var rng = new Random(4271);
        foreach (var cliff in Cliff.All) {
            foreach (float side in new[] { -1f, 1f }) Add(cliff.Ore, MineOre.SurfacePosition(cliff, side), MineOre.SurfaceDeposit);
            if (cliff != Cliff.Of(cliff.Ore) || cliff.Ore != ThingKind.Coal) continue;
            // Loose coal rolls well out past the deposits of the nearer coal cliff, so collecting it takes a search.
            // Iron has no loose pieces: the first pickaxe is bought with berry money.
            for (int placed = 0; placed < 6;) {
                var p = cliff.Center + cliff.Face * (4.2f + (float)rng.NextDouble() * 6.5f) + cliff.Along * ((float)rng.NextDouble() * 2 - 1) * (cliff.HalfLength + 4);
                if (!CanStand(p) || S.Things.Any(t => t.Pos.DistanceTo(p) < 2)) continue;
                Add(ThingKind.LooseCoal, p, 2); placed++;
            }
        }
        // Rocks and berry bushes stand alone on the plains, far from the clearing and each other, so more of them means exploring.
        Scatter(rng, ThingKind.Stone, 30, StonePile, 15, 9, _ => 1, 2000);
        Scatter(rng, ThingKind.Berries, 24, BushBerries, 14, 10, _ => 1, 2000);
        var shore = Terrain.Spawn - Terrain.Lake;
        Add(ThingKind.Water, Terrain.Lake + shore.Normalized() * (Terrain.Shore(MathF.Atan2(shore.Y, shore.X)) + .2f), 9999);
        Add(ThingKind.Tree, Terrain.Spawn + new Vector2(5, 0), TreeWood);
        // Trees are occasional on the plains and thicken into woods toward the mountains.
        // Full-size trees need room for their crowns, so even the woods stay walkable and readable.
        Scatter(rng, ThingKind.Tree, int.MaxValue, TreeWood, 3.4f, 9, p => Math.Clamp(1.15f - Terrain.FromMountains(p) / 16, .015f, 1), 60000);
        LeafSpots.Scatter();
        ScatterLoose();
        GrowBushes();
        // Last, so every other thing keeps the id its look comes from.
        Diary.Float();
        Caves.Furnish();
        WolfPatrols.Stock();
        BadlandsGrowth.Sow(this);
        Bats.Initialize();
        VolcanoCrater.PlaceDeposits(this);
        Look();
        Replaced?.Invoke();
    }
    /// <summary>Leaves in a full leaf spot under an oak.</summary>
    public const int LeavesPerSpot = 12;
    /// <summary>Berries on a full bush, at the start and each time it fruits again.</summary>
    public const int BushBerries = 24;
    /// <summary>Stone in a full boulder.</summary>
    public const int StonePile = 64;
    /// <summary>Meat on a fresh wolf carcass.</summary>
    public const int WolfMeat = 4;
    public static readonly Vector2 LeafOffset = new(.9f, .9f);
    /// <summary>Places resources on open ground away from the clearing, at least <paramref name="spacing"/> apart from their own kind.</summary>
    /// <param name="chance">How likely a spot is kept, so density can follow the landscape.</param>
    /// <param name="tries">Random spots to consider; with a low chance this, not the count, sets how many are placed.</param>
    private void Scatter(Random rng, ThingKind kind, int count, int remaining, float spacing, float clearing, Func<Vector2, float> chance, int tries) {
        // A coarse grid of what is already placed keeps the spacing checks cheap on the large map.
        var near = new Dictionary<Vector2I, List<Thing>>();
        static Vector2I Cell(Vector2 p) => new((int)(p.X / 16), (int)(p.Y / 16));
        foreach (var t in S.Things) { if (!near.TryGetValue(Cell(t.Pos), out var list)) near[Cell(t.Pos)] = list = new(); list.Add(t); }
        bool Crowded(Vector2 p) {
            var cell = Cell(p);
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (near.TryGetValue(cell + new Vector2I(x, y), out var list) && list.Any(t => t.Pos.DistanceTo(p) < (t.Kind == kind ? spacing : 2))) return true;
            return false;
        }
        for (int placed = 0, tried = 0; placed < count && tried < tries; tried++) {
            var p = new Vector2(rng.Next(3, Terrain.Size - 3), rng.Next(3, Terrain.Size - 3));
            if (p.DistanceTo(Terrain.Spawn) < clearing || !Terrain.Open(p) || Terrain.Beach(p) || Terrain.InLake(p, 3.5f) || Cliff.All.Any(c => c.DistanceTo(p) < Cliff.Depth + 2.5f) || InOutcrop(p, 2.5f) || WolfPatrols.NearDen(p, 5)) continue;
            if (rng.NextDouble() > chance(p) || Crowded(p) || Caves.InMouth(p) || TunnelTerrain.InApproach(p) || VolcanoCrater.StairApproach(p)) continue;
            var t = Add(kind, p, remaining); placed++;
            if (!near.TryGetValue(Cell(p), out var cellList)) near[Cell(p)] = cellList = new();
            cellList.Add(t);
        }
    }
    /// <summary>Where a step of <paramref name="delta"/> from <paramref name="from"/> ends on ground a player can stand on, sliding along whatever blocks it.</summary>
    public Vector2 Slide(Vector2 from, Vector2 delta) {
        if (CanStand(from + delta, null, from)) return from + delta;
        var p = from;
        if (CanStand(p + new Vector2(delta.X, 0), null, p)) p += new Vector2(delta.X, 0);
        if (CanStand(p + new Vector2(0, delta.Y), null, p)) p += new Vector2(0, delta.Y);
        return p;
    }
    /// <summary>Whether a player, worker or wolf can stand on a spot: walkable ground with nothing built in the way.</summary>
    public bool CanStand(Vector2 p) => CanStand(p, null);
    /// <summary>
    /// A spot to stand on <paramref name="near"/> to <paramref name="far"/> metres from <paramref name="at"/>, in a direction and at a
    /// distance drawn from <paramref name="rolls"/>, or null when eight tries find none.
    /// </summary>
    internal Vector2? StandSpotNear(Random rolls, Vector2 at, float near, float far) {
        for (int tries = 0; tries < 8; tries++) {
            float angle = (float)(rolls.NextDouble() * Math.Tau), distance = near + (far - near) * (float)rolls.NextDouble();
            var spot = at + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
            if (CanStand(spot)) return spot;
        }
        return null;
    }
    /// <summary>Ground to stand on out of the lake's shallows, as the spots a building is worked from need.</summary>
    public bool CanStandDry(Vector2 p) => CanStand(p) && !Terrain.InLake(p) && !BadlandsTerrain.InWater(p);

    internal bool CanStand(Vector2 p, Thing? except, Vector2? leaving = null) {
        if (!GroundOpen(p)) return false;
        foreach (var kind in Blockers)
            foreach (var t in S.Things.Of(kind))
                if (t.CaveFloor == null && t != except && Blocks(t, p, leaving) && !WalkingSurfaces.BelongsTo(t, p)) return false;
        return true;
    }
    internal bool GroundOpen(Vector2 p) => !Tunnel.RubbleBlocks(p)
        && (LakeIce.Frozen && Terrain.InLake(p) ? LakeIce.Walkable(p) && Open(p, frozenLake: true)
            : Tunnel.Stands(p) || Open(p) || Mines.PassageAt(p) != null || WalkingSurfaces.HeightAt(p, out _) != null);

    /// <summary>The walkable surface at a foot. A foot hanging past an edge keeps its supported height over unwalkable water.</summary>
    internal float WalkingHeight(Vector2 p, float? offEdge = null) => WalkingHeight(p, out _, offEdge);

    internal float WalkingHeight(Vector2 p, out bool nearSteps, float? offEdge = null) {
        if (Tunnel.Stands(p)) { nearSteps = false; return TunnelTerrain.Floor; }
        if (Mines.PassageAt(p) != null) { nearSteps = false; return 0; }
        if (LakeIce.Frozen && Terrain.InLake(p)) {
            nearSteps = true;
            return LakeIce.Covered(p) ? LakeIce.Level : offEdge ?? -Terrain.BedDepth(p);
        }
        var built = WalkingSurfaces.HeightAt(p, out bool nearBuilt);
        float straw = StrawBed.Height(this, p, out bool nearBed);
        bool badlands = BadlandsTerrain.Contains(p);
        bool levelGround = !badlands && Terrain.LevelGroundAround(p);
        nearSteps = nearBuilt || nearBed || !levelGround;
        if (built is float top) return top + straw;
        if (badlands) return BadlandsTerrain.Height(p) + straw;
        float ground = straw - (levelGround ? 0 : Terrain.BedDepth(p));
        return offEdge is float support && ground != support && !Open(p) ? support : ground;
    }
    /// <summary>Metres of water over the ground a walker stands on at a point: the lake, a Badlands river or the sea at this tide, and none on built decking.</summary>
    public float WaterDepth(Vector2 p) {
        if (BadlandsTerrain.Contains(p)) return Math.Max(0, BadlandsTerrain.WaterLevel - BadlandsTerrain.Height(p));
        if (Terrain.InLake(p)) return LakeIce.Covered(p) ? 0 : Terrain.LakeLevel + Terrain.FloorDepth(p);
        float sea = Beach.Depth(p);
        return sea > 0 && WalkingSurfaces.HeightAt(p, out _) == null ? sea : 0;
    }
    /// <summary>The share of their pace a walker keeps at a point: less the deeper the water they wade through.</summary>
    public float WadingPace(Vector2 p) => Wading.Pace(WaterDepth(p));
    /// <summary>Walkable ground ignoring buildings: inside the valley, off the water but for the lake's shallows, and clear of cliff walls and their outcrops.</summary>
    internal static bool Open(Vector2 p, bool frozenLake = false) {
        if (BadlandsTerrain.Contains(p)) return BadlandsTerrain.Open(p);
        if (!Terrain.Open(p, frozenLake)) return false;
        foreach (var c in Cliff.All) if (c.DistanceTo(p) < Cliff.Depth) return false;
        return !InOutcrop(p);
    }
    /// <summary>Whether a point lies within a cliff's or a den's outcrop of solid rock.</summary>
    internal static bool InOutcrop(Vector2 p, float margin = 0) => Mines.InOutcrop(p, margin) || WolfPatrols.InOutcrop(p, margin);
    /// <summary>The kinds that are not resources: buildings, yards and what is left on the ground, such as graves.</summary>
    public static readonly ThingKind[] Structures = Array.FindAll(Kinds.All,
        kind => kind != ThingKind.HumanCorpse && HeavyLoad.Of(kind) == null && GatherRules.Of(kind) == null && !Diary.IsPage(kind));
    /// <summary>The kinds that stand in the way; resources, yards, campfires, graves, signposts and mines are walked past.</summary>
    private static readonly ThingKind[] Blockers = Array.FindAll(Structures, kind => !Construction.IsZone(kind) && kind != ThingKind.Boat && kind is not (ThingKind.Campfire or ThingKind.StrawBed or ThingKind.Grave or ThingKind.Signpost or ThingKind.Mine or ThingKind.Pier or ThingKind.Tunnel or ThingKind.TunnelSpot or ThingKind.TunnelFuse or ThingKind.Hole or ThingKind.Lantern or ThingKind.MountainStairs));
    internal static ReadOnlySpan<ThingKind> WalkBlockers => Blockers;
    /// <summary>Whether a thing of one of the <see cref="Blockers"/> kinds stands on a spot.</summary>
    private static bool Blocks(Thing t, Vector2 p, Vector2? leaving) {
        if (t.Kind == ThingKind.Workshop) return WorkshopSite.Blocks(t, p);
        if (t.Kind == ThingKind.Tent) return Tent.NearPost(p - t.Pos);
        if (t.Kind == ThingKind.SulfurQuarry) return ChopChopMeow.SulfurQuarry.Blocks(t, p, leaving);
        if (t.Kind == ThingKind.SawingStation) return SawingStation.Blocks(t, p, leaving);
        // A walker saved next to a smaller oven can still step out of the enlarged footprint.
        if (t.Kind == ThingKind.BeehiveCokeOven && leaving is Vector2 start && t.Pos.DistanceSquaredTo(start) < t.Pos.DistanceSquaredTo(p)) return false;
        if (t.Kind == ThingKind.IndustrialCokeFurnace) return IndustrialCokeFurnace.Blocks(t, p);
        if (t.Pos.DistanceTo(p) < Footprint(t.Kind)) return true;
        if (t.Kind != ThingKind.Reinforced) return false;
        var center = t.ToWorld(BellowsFootprintOffset);
        float distance = center.DistanceSquaredTo(p);
        // Someone saved inside the bellows can step farther from their center until they are out.
        return distance < BellowsFootprintRadius * BellowsFootprintRadius
            && (leaving is not Vector2 from || center.DistanceSquaredTo(from) >= distance);
    }
    public const int TreeWood = 42;
    public const int TreeSpecies = 3;
    public const int PileStacks = 14;
    /// <summary>A third of a pile, rounded to the nearest stack.</summary>
    public const int ChestStacks = (PileStacks + 1) / 3;
    /// <summary>Where a bellows operator stands: past the handle end of the bellows, behind the forge.</summary>
    public static readonly Vector2 BellowsStand = new(0, -2.1f);
    /// <summary>The reinforced furnace's second walking blocker covers the bellows out to 1.75 m behind its center.</summary>
    internal static readonly Vector2 BellowsFootprintOffset = new(0, -1.23f);
    internal const float BellowsFootprintRadius = .52f;
    /// <summary>Where a packer stands: behind the packing table, facing the camera, between the open crate and the heap of goods.</summary>
    public static readonly Vector2 PackStand = new(-.3f, -.8f);
    public static float Footprint(ThingKind kind) => kind switch { ThingKind.Tent => Tent.HalfSize, ThingKind.Pile => 1.5f, ThingKind.SulfurQuarry => ChopChopMeow.SulfurQuarry.Footprint, ThingKind.Farm => Farms.HalfSize, ThingKind.Cooktable => .6f, ThingKind.Packer => .7f, ThingKind.SawingStation => SawingStation.FrameHalfLength, ThingKind.Cannery => .5f, ThingKind.Hut => 1.55f, ThingKind.StrawBed => StrawBed.HalfLength, ThingKind.Workshop => WorkshopSite.HalfWidth, ThingKind.Reinforced => .8f, ThingKind.BeehiveCokeOven => BeehiveCokeOven.Footprint, ThingKind.IndustrialCokeFurnace => IndustrialCokeFurnace.Footprint, ThingKind.Furnace => .65f, ThingKind.Bench or ThingKind.WeaponStation => .6f, ThingKind.Chest or ThingKind.Anvil or ThingKind.Toolstation => .45f, ThingKind.Lantern or ThingKind.ExplosiveCharge or ThingKind.Saltpeter => .15f, _ => .35f };
    /// <summary>A word with "a" or "an" before it, built once.</summary>
    public string A(string word) => Phrase("aeiou".Contains(word[0]) ? "an " : "a ", word);
    private string Task(Thing t) => t.Kind switch {
        ThingKind.Tree => "chop wood",
        ThingKind.FallenTrunk => "cut the fallen trunk into Logs",
        ThingKind.Log => "split the Log into Wood",
        ThingKind.LeafSpot => "rake leaves",
        ThingKind.Stump => "dig up the stump",
        ThingKind.Bush => "dig up the bush",
        ThingKind.Nettle => "pick nettles",
        ThingKind.Firebug => "catch firebugs",
        _ when t.IsLoose => Phrase("pick up ", Lower(Data.Name(t.Kind))),
        ThingKind.Mine => Mines.Task(t),
        ThingKind.Tunnel => TunnelJobs.Task(Tunnel.Stage),
        ThingKind.Pier => "build the Pier",
        ThingKind.MountainStairs => t.MountainStairStage == MountainStairStage.Marked ? "trim the rock for the stairs" : "fit the steps",
        ThingKind.Boat => "fish from the boat",
        _ => Phrase("mine ", t.Kind.Id())
    };
    // Status lines are made of a few phrases, names and small numbers, so each line is built once and reused rather than on every tick.
    private readonly Dictionary<(string, string, string, string), string> phrases = new();
    private readonly Dictionary<string, string> lowered = new();
    private static readonly string[] Numbers = Enumerable.Range(0, 1000).Select(n => n.ToString()).ToArray();
    internal string Phrase(string a, string b, string c = "", string d = "") {
        if (!phrases.TryGetValue((a, b, c, d), out var text)) phrases[(a, b, c, d)] = text = a + b + c + d;
        return text;
    }
    /// <summary>Text in lower case, built once.</summary>
    public string Lower(string text) {
        if (!lowered.TryGetValue(text, out var lower)) lowered[text] = lower = text.ToLowerInvariant();
        return lower;
    }
    /// <summary>A whole number as text, rounded like a <c>0</c> format; small ones come from a table.</summary>
    private static string Number(float value) {
        int n = (int)MathF.Round(value, MidpointRounding.AwayFromZero);
        return n >= 0 && n < Numbers.Length ? Numbers[n] : n.ToString();
    }
    /// <summary>The kind of tool an item counts as in a worker's slot and on the tool rack.</summary>
    public string ToolKind(string item) => Water.IsBottle(item) ? Water.BottleTool : Data.ItemDefinition(item)?.Tool ?? "";

    /// <summary>The fastest carried tool of a kind at or above <paramref name="tier"/>, or null when none is carried.</summary>
    public string? BestTool(string tool, Inventory? from = null, int tier = 0) => BestTool(tool, from ?? S.Backpack, tier, requireFree: false);
    /// <summary>The fastest carried tool a recipe can be made with, or null when none is carried.</summary>
    public string? BestTool(RecipeDef r, Inventory? from = null) => BestTool(r.Tool, from ?? S.Backpack, r.Tier, requireFree: false, r.MaxTier);

    private string? BestTool(string tool, Inventory from, int tier, bool requireFree, int maxTier = int.MaxValue) {
        string? best = null; float speed = 0;
        foreach (var (item, _) in from.Items) {
            if (!Data.Items.TryGetValue(item, out var def) || def.Tool != tool || def.Tier < tier || def.Tier > maxTier || best != null && def.Speed <= speed) continue;
            if (requireFree && from.Free(item) == 0) continue;
            best = item; speed = def.Speed;
        }
        return best;
    }
    /// <summary>Health a second that gathering a kind takes from the acting player: its sting, or zero when it does not sting or a tool they carry spares them.</summary>
    private float StingOf(ThingKind kind) => GatherRules.Of(kind) is { Sting: > 0 } rule && (rule.Spares == null || BestTool(rule.Spares) == null) ? rule.Sting : 0;
    public float Speed(string? tool) => tool == null ? 1 : Data.Items[tool].Speed;
    /// <summary>How many times faster than a recipe's own seconds work goes: a bench's speed, or 1 elsewhere and by hand, times the tool's.</summary>
    public float WorkRate(ThingKind? station, string? tool) => (station == ThingKind.Bench ? Data.BenchSpeed : 1) * Speed(tool);
    public bool CanSprint => S.Actor.HeavyCarryId == 0 && Barrel.In(S.Backpack) == null && !Caves.Low;
    private bool Sprinting => S.Actor.Sprinting && CanSprint;
    internal float NeedsDrain => Sleep.SleepingAt == 0 && Sprinting ? Data.SprintDrain : 1;
    /// <summary>Tiles a second the acting player moves where they stand: walking or sprinting, faster on gravel and slower in water.</summary>
    public float PlayerSpeed => Caves.Underground ? DryPlayerSpeed : DryPlayerSpeed * WadingPace(Player);
    /// <summary>The acting player's speed with no water to slow them, which a chasing wolf matches before its own water slows it.</summary>
    internal float DryPlayerSpeed {
        get {
            if (Caves.Low) return Caves.LowSpeed;
            bool sprint = Sprinting;
            float speed = Barrel.FilledIn(S.Backpack) is string barrel ? Data.WalkSpeed * Barrel.Speed(Vessels.LitersIn(S.Backpack.Object(barrel))) : Data.MoveSpeed(sprint);
            return speed * (sprint ? FoodEffects.SprintMultiplier : 1) * GravelPaths.SpeedAt(Player);
        }
    }
    public void MovePlayer(Vector2 delta, float? seconds = null, Vector2? destination = null) {
        // Inside a cabin the player stays put until they step outside on purpose.
        ref var crossing = ref S.Actor.SurfaceCrossing;
        if (Occupied || S.Sheltered != 0) { crossing = default; return; }
        if (delta == Vector2.Zero && crossing.Crossing == null) { crossing = default; return; }
        playerBusy = true;
        if (Caves.Underground) { crossing = default; Caves.Move(delta); } else if (crossing.Crossing != null || !Caves.Enter(Player + delta)) {
            float dt = seconds ?? delta.Length() / PlayerSpeed;
            bool pressingOn = delta != Vector2.Zero;
            bool toldHandsFull = crossing.HandsFull;
            Player = crossing.Advance(this, Player, pressingOn ? Slide(Player, delta) : Player, dt,
                SurfaceCrossing.LedgesFor(S.Backpack), destination,
                movingOn: crossing.Crossing != null ? pressingOn : null);
            // Said once on reaching the ledge, not on every frame the player keeps pushing into it.
            if (crossing.HandsFull && !toldHandsFull) Say(SurfaceCrossing.HandsFullText);
        }
    }
    public string? GatherBlock(Thing t, bool worker = false, int iceOrder = 0) {
        if (t.Kind == ThingKind.Water && !worker && LakeIce.Frozen) {
            int site = LakeIce.SiteOfOrder(iceOrder);
            if (iceOrder < 0 && LakeIce.ValidSite(site)) return LakeIce.BreakBlock(site);
            if (!LakeIce.Open(site)) return "Collect water through an open ice hole.";
        }
        if (t.Kind == ThingKind.Water && !worker && Water.FindBottle(S.Backpack) == null && Vessels.Count(S.Backpack, Water.Empty, Water.Liquid, Water.Capacity) > 0 && !Water.HasBucketRoom(S.Backpack)) return "Your bottles are filled.";
        if (t.Kind == ThingKind.FallenTrunk && TreeFalls.Find(t.OfTree) != null) return "Wait for the tree to fall.";
        if (t.Kind == ThingKind.MountainStairs) return MountainStairs.BuildBlock(t);
        if (t.Kind == ThingKind.Mine) return Mines.WorkBlock(t);
        if (t.Kind == ThingKind.Tunnel) return t.TunnelStage != TunnelStage.UtilityTunnel ? "The utility tunnel is already dug."
            : BestTool(Mines.DiggingTool) == null ? "A pickaxe is required to dig the utility tunnel." : null;
        if (t.Kind == ThingKind.Pier) return Piers.ConstructionBlock(t);
        if (t.Kind == ThingKind.Farm) return t.FarmStage switch {
            FarmStage.Ripe => null,
            FarmStage.Growing => "The crop is not ripe yet.",
            _ when Farms.Damaged(t.FarmStage) => "Assign a worker to Farm to clear the damaged crops.",
            _ when Season == Season.Winter => Farms.WinterSowing,
            _ => "Nothing grows here yet. Sow the plot with seeds and fertilizer."
        };
        if (worker && TreePlanting.IsYoung(t)) return "Woodcutters wait for adult trees.";
        if (t.Kind == ThingKind.Tree && t.TreeStage == 1)
            return TreePlanting.NeedsWater(t) ? "Water the planted acorn first." : "Wait for the first day of growth.";
        if (t.Kind == ThingKind.Log && (t.HeavyOrderBy != 0 || t.HeavyCarried)) return "Put the Log down before working it.";
        if (!t.IsResource) return "Select a natural resource.";
        if (t.FirstBerryFruitAt > 0)
            return !BerriesCanRegrow && Time >= t.FirstBerryFruitAt ? "The bush bears its first berries in spring." : "The berry bush is still growing.";
        if (t.MineDepositOf != 0 && Mines.DepositPassage(t) == null) return "This deposit is covered by mine rubble.";
        if (t.Remaining <= 0) return t.Kind switch {
            ThingKind.Berries when !BerriesCanRegrow => "Picked clean. Berries grow again in spring.",
            ThingKind.Berries => Phrase("Picked clean. The bush fruits again within ", Number(Data.BerryRegrowHours), " hours."),
            ThingKind.LeafSpot => LeafSpots.HasLiveTree(t) ? "Raked clean. More leaves fall by tomorrow." : "Raked clean.",
            _ => "Depleted. Look for another deposit."
        };
        // Workers fetch their tools from a tool station instead of needing them carried, and carry off whatever they dig up.
        if (!worker) {
            if (HandheldSaw.Selected(t, S.Actor.Selected)) return S.Backpack[HandheldSaw.Item] == 0 ? "A handheld saw is required to saw a Log." : null;
            if (GatherRules.Of(t.Kind)?.Needs is string kind && BestTool(kind) == null) return kind switch {
                "axe" => t.Kind switch {
                    ThingKind.FallenTrunk => "An axe is required to cut a fallen trunk.",
                    ThingKind.Log => S.Backpack[HandheldSaw.Item] > 0 ? "Select the handheld saw on the hotbar to saw this Log." : "Use an axe to split this Log, or select a handheld saw to saw it.",
                    _ => "An axe is required to chop a tree."
                },
                "shovel" => Phrase("A shovel is required to dig up the ", Lower(Data.Name(t.Kind)), "."),
                "net" => "A bug net is required to catch a firebug.",
                _ => "A pickaxe is required to mine."
            };
            if (t.Kind == ThingKind.Firebug) return "Swing the bug net at the firebug to catch it.";
            // A stump, a bush or a nettle comes out whole, so all of it has to fit.
            if (GatherRules.Of(t.Kind)?.Shape is GatherShape.Dug or GatherShape.Plucked && S.Backpack.Room(ResourceItem(t)) < t.Remaining) return Phrase(Phrase("No room in your backpack for ", Number(t.Remaining), " "), Lower(Data.Name(ResourceItem(t))), ".");
        }
        return t.Kind == ThingKind.FallenTrunk ? FallenTrunk.CutBlock(this, t) : null;
    }
    /// <summary>Whether the season allows bushes to grow new berries.</summary>
    public bool BerriesCanRegrow => Season != Season.Winter;
    public static string ResourceItem(Thing t) => ResourceItem(t.Kind);
    public static string ResourceItem(ThingKind kind) => GatherRules.Of(kind)?.Item ?? kind.Id();
    /// <summary>Seconds to gather one piece of a kind with a tool, or by hand with none.</summary>
    internal float GatherTime(ThingKind kind, string? tool) => Data.GatherSeconds / Speed(tool) * (tool == null ? GatherRules.Of(kind)?.ByHand ?? 1 : 1);
    public void Gather(Thing t, float dt, int iceOrder = 0) {
        // A loose piece is a single pick-up; anything else the host works on for as long as the player holds on to it.
        if (Busy()) { ResetGather(); return; }
        int iceSite = LakeIce.SiteOfOrder(iceOrder);
        int shoreSite = t.Kind == ThingKind.Water && LakeIce.Frozen && LakeIce.ValidSite(iceSite) ? iceOrder : 0;
        if (S.Actor.LakeIceGatherOrder != shoreSite) gatherClock = 0;
        S.Actor.LakeIceGatherOrder = shoreSite;
        if (t.TakenWhole ? Forwarded(Verb.PickUp, t.Id) : Remote) { S.Actor.GatherTarget = t.TakenWhole ? 0 : t.Id; return; }
        // Set again below only while this gather stings.
        S.Actor.Stung = false;
        // A felled tree or a dug up bush is no longer there to work on.
        if (Find(t.Id) != t) { ResetGather(); return; }
        S.Actor.GatherTarget = t.Id;
        playerBusy = true;
        bool sawing = HandheldSaw.Selected(t, S.Actor.Selected);
        if (!sawing) S.Actor.Sawing = default;
        if (!sawing && !(shoreSite == 0 ? Near(t) : Near(t, shoreSite < 0 ? LakeIce.PickReach : LakeIce.Reach, LakeIce.Center(iceSite)))) { gatherClock = 0; return; }
        if (t.IsPage) { Diary.PickUp(t); return; }
        var blocked = GatherBlock(t, iceOrder: shoreSite);
        if (blocked != null) { gatherClock = 0; S.Actor.Sawing = default; return; }
        if (shoreSite < 0) {
            gatherClock += dt * Speed(BestTool(Mines.DiggingTool));
            if (gatherClock >= Data.GatherSeconds) { gatherClock = 0; LakeIce.Break(iceSite); }
            return;
        }
        if (sawing) {
            gatherClock = 0;
            HandheldSaw.Work(this, t, dt);
            return;
        }
        if (t.IsLoose) { PickUp(t); return; }
        if (t.Kind == ThingKind.MountainStairs) { MountainStairs.Work(t, dt); return; }
        if (t.Kind == ThingKind.Mine) { Mines.Work(t, dt); return; }
        if (t.Kind == ThingKind.Tunnel) {
            if (Tunnel.AtDigFace(Player)) Tunnel.Work(t, dt);
            return;
        }
        if (t.Kind == ThingKind.Pier) { Piers.Construct(t, dt); return; }
        if (t.Kind == ThingKind.Farm) { Farms.Harvest(t, dt); if (t.FarmStage == FarmStage.Fallow) Say("Harvested. Take the crop, seeds and grass from the plot, and put seeds back in to sow again."); return; }
        gatherClock += dt;
        var rule = GatherRules.Of(t.Kind);
        string? tool = (rule?.Needs ?? rule?.Helps) is string kind ? BestTool(kind) : null;
        float sting = StingOf(t.Kind);
        S.Actor.Stung = sting > 0;
        HurtPlayer(dt * sting);
        if (t.IsDug) {
            t.Progress += dt * Speed(tool);
            if (DugOut(t) && Unearth(t, S.Backpack)) FishingRod.FindWorm();
            return;
        }
        if (gatherClock < GatherTime(t.Kind, tool)) return;
        gatherClock = 0;
        if (t.Kind == ThingKind.Water) {
            var result = Water.CollectWater(this, t);
            if (result != WaterCollectResult.NoChange) { Got(Water.Full); Play("gather_water", shoreSite == 0 ? Player : LakeIce.Center(iceSite)); }
            return;
        }
        if (t.Kind == ThingKind.Tree) {
            Diary.Roll(DiaryFind.Tree, t.Pos);
            ChopTree(t, Player, tool);
            return;
        }
        if (t.Kind == ThingKind.FallenTrunk) { FallenTrunk.Cut(this, t); return; }
        int amount = Math.Min(t.Remaining, GatherYield(t.Kind));
        string item = ResourceItem(t);
        amount = S.Backpack.Add(item, amount); t.Remaining -= amount;
        if (CaveBlockage.Is(t) && amount > 0 && t.Remaining == 0) t.Progress = Time;
        if (amount == 0) { Say("Backpack full. Store or sell some supplies."); return; }
        if (t.Remaining <= 0 && rule?.GoneWhenSpent == true) FinishGatheredThing(t, ActorId);
        Chip(t, tool);
        if (t.Kind == ThingKind.LeafSpot) { LeafSpots.Gather(t, S.Backpack); FishingRod.FindWorm(); }
        Got(item);
        if (Diary.HiddenIn(t.Kind) is var find and not DiaryFind.None) Diary.Roll(find, t.Pos);
    }

    internal void FinishGatheredThing(Thing thing, int cutter) {
        if (S.Things.Remove(thing) && thing.Kind == ThingKind.Log) S.LogSplits.Add(new(thing.Id, cutter, Time));
    }

    private void PickUp(Thing t) {
        string item = ResourceItem(t);
        int amount = S.Backpack.Add(item, t.Remaining); t.Remaining -= amount;
        if (amount == 0) { Say("Backpack full. Store or sell some supplies."); return; }
        if (t.Remaining <= 0) S.Things.Remove(t);
        Got(item); Play("wood_rocks_inventory", t.Pos); PlayerActed?.Invoke(ActorAction.PickUp, t.Pos);
    }
    /// <summary>Stops the acting player's gather; only the host clears their sting, which a guest's copy shows as the host sends it.</summary>
    public void ResetGather() {
        gatherClock = 0; S.Actor.GatherTarget = 0; S.Actor.LakeIceGatherOrder = 0;
        S.Actor.Sawing = default;
        if (!Remote) S.Actor.Stung = false;
    }
    /// <summary>The player hammers an anvil while standing by it with nothing else to do.</summary>
    /// <remarks>Input calls <see cref="MovePlayer"/> and <see cref="Gather"/> before each tick, so a tick without them counts as standing still.</remarks>
    public bool PlayerHammers(Thing anvil) => S.Actor.HeavyCarryId == 0 && Rescue.PatientOf(S.Actor) == null && !playerBusy && AtStation(anvil) && !SawingStation.HoldingEnd(S.Actor);
    /// <summary>How far, in metres from a station's edge, the player stands to work it: hammering, crafting or packing at it, or pumping its bellows.</summary>
    public const float WorkReach = 1;
    /// <summary>Whether the player stands within <see cref="WorkReach"/> of a station's edge.</summary>
    public bool AtStation(Thing t) => Near(t, Footprint(t.Kind) + WorkReach)
        || t.Kind == ThingKind.Pump && Near(t, WorkReach, t.ToWorld(BellowsStand))
        || t.Kind == ThingKind.Reinforced && GlassBlowing.AtPump(this, t);
    /// <summary>Where on the way out from a station's middle a player walks to work it: halfway into <see cref="WorkReach"/>.</summary>
    private const float WorkSpotDepth = WorkReach / 2;
    /// <summary>Turns, each way, tried round a station for open ground when the side the player comes from is taken.</summary>
    private const int WorkSpotTurns = 8;
    /// <summary>
    /// Where the player walks to work a recipe at an anvil, a bench, a cooking table or a glass furnace, or null elsewhere and when the recipe needs nobody there.
    /// Glass is blown from the spot in front of the furnace. At other stations it is the nearest open ground on the side the player comes from.
    /// </summary>
    public Vector2? WorkSpot(Thing t, string recipe) {
        if (t.Kind == ThingKind.Reinforced) return recipe == GlassBlowing.Item ? t.ToWorld(GlassBlowing.BlowStand) : null;
        if (t.Kind is not (ThingKind.Anvil or ThingKind.Bench or ThingKind.Cooktable or ThingKind.WeaponStation) || t.Kind == ThingKind.Cooktable && !Data.Recipes[recipe].Worked) return null;
        float away = Footprint(t.Kind) + WorkSpotDepth;
        var toward = Player.DistanceSquaredTo(t.Pos) > .0001f ? t.Pos.DirectionTo(Player) : Vector2.Down;
        for (int turn = 0; turn <= WorkSpotTurns; turn++)
            foreach (int way in (ReadOnlySpan<int>)[1, -1]) {
                if (turn == 0 && way < 0) continue;
                var spot = t.Pos + toward.Rotated(way * turn * Mathf.Pi / WorkSpotTurns) * away;
                if (CanStand(spot)) return spot;
            }
        return t.Pos + toward * away;
    }
    /// <summary>Whether a worker or another player is already at the work spot the local player would walk to.</summary>
    internal bool WorkSpotOccupied(Thing station) {
        bool glass = GlassBlowing.IsRecipe(station);
        var me = Me;
        if (glass && station.GlassBlower != 0 && station.GlassBlower != me.Id) return true;
        if (glass ? glassBlowing.CrewBlower(station) != 0 : CrewHammers(station)) return true;
        foreach (var player in S.Players) {
            if (player == me) continue;
            using var acting = ActAs(player);
            if (!Occupied && (glass ? glassBlowing.AtBlowStand(station) : AtStation(station))) return true;
        }
        return false;
    }
    /// <summary>Stations that can need someone working at them.</summary>
    public static bool Worked(ThingKind kind) => kind is ThingKind.Anvil or ThingKind.Bench or ThingKind.Cooktable or ThingKind.Packer or ThingKind.WeaponStation;
    public static readonly ThingKind[] WorkedKinds = Array.FindAll(Kinds.All, Worked);
    /// <summary>Whether the station's current recipe only advances while someone works at it; at the cooking table, a recipe marked <see cref="RecipeDef.Worked"/>.</summary>
    public bool Worked(Thing t) => Worked(t.Kind) && (t.Kind != ThingKind.Cooktable || Data.Recipes.TryGetValue(t.Recipe, out var r) && r.Worked);
    /// <summary>
    /// Whether a paid worker is hammering here, or a player is standing still within reach of a batch they can work.
    /// </summary>
    public bool Hammered(Thing t) => HammeringRate(t) > 0;

    /// <summary>The pace of the worker or player operating the station, or zero when no one is working here.</summary>
    internal float HammeringRate(Thing t) {
        if (CrewHammer(t) is Worker worker) return worker.WorkRate;
        if (!PlayersWork(t)) return 0;
        foreach (var p in S.Players) using (ActAs(p)) if (PlayerHammers(t)) return 1;
        return 0;
    }
    /// <summary>
    /// Whether players can work here: packing, a batch already in progress, or the next one waiting in the queue.
    /// An unqueued hard-hat batch needs a worker to start it.
    /// </summary>
    public static bool PlayersWork(Thing t) => t.Kind == ThingKind.Packer || t.Processing || t.Batches > 0 || ChopChopMeow.WeaponService.Active(t);
    /// <summary>Whether a paid worker is hammering at a station right now.</summary>
    public bool CrewHammers(Thing station) => CrewHammer(station) != null;

    private Worker? CrewHammer(Thing station) {
        foreach (var w in S.Workers)
            if (w.Assignment == station.Id && w.WageDebt <= 0 && !w.OnMedicalLeave && w.WorkState == WorkerWorkState.Hammering && HasDuty(w, station.Id, JobKind.Produce))
                return w;
        return null;
    }
    public void Consume(string item) => Consume(S.Backpack, item);
    /// <summary>
    /// Eats or drinks one of an item from the backpack or a box in reach, such as a station's output: one food, or one liter
    /// of a liquid lying loose or held in a bottle, bucket or barrel, which stays in its cell, emptier.
    /// </summary>
    public void Consume(Inventory box, string item) {
        int at = Locate(box);
        if (at < 0 || !Data.HasItem(item) || Data.Items.GetValueOrDefault(item)?.FullOf != null || Busy() || Forwarded(Verb.Consume, at, item: item, count: box.PreferredSlot)) return;
        if (!InReach(at)) { Say("Walk closer first."); return; }
        if (BarrelHaul.Vessel(item) || Barrel.Is(item)) { EatFromVessel(box, item); return; }
        if (Data.VesselFor(item) is VesselDef loose) {
            if (box.Remove(item, 1) == 1) EatLiter(item, loose);
            return;
        }
        // A key of another object, such as a lantern sent by a guest, names nothing eaten.
        if (!Data.Items.TryGetValue(item, out var def)) return;
        if (def.Hunger <= 0 && def.Thirst <= 0) { Say($"{def.Name} needs cooking first."); return; }
        if (box.Remove(item, 1) == 0) { Say(box == S.Backpack ? $"No {def.Name} in your backpack." : HeldByAnother); return; }
        FoodEffects.Eat(def);
        S.Thirst = Math.Min(100, S.Thirst + def.Thirst);
        if (def.Food) Play("eat_berry", Player);
    }
    /// <summary>Drinks or eats one liter of what a bottle, bucket or barrel holds, which stays in its cell, emptier.</summary>
    private void EatFromVessel(Inventory box, string vessel) {
        var unit = box.Object(vessel);
        if (Vessels.LiquidIn(unit) is not string liquid || LiterFrom(vessel, liquid) is not VesselDef v || v.Hunger <= 0 && v.Thirst <= 0) {
            Say($"Your {(Water.IsBottle(vessel) ? "bottle" : Lower(Data.Name(Item.KindOf(vessel))))} is empty. Collect water at the lake to refill it.");
            return;
        }
        if (box.Free(vessel) == 0) { Say(HeldByAnother); return; }
        if (SetFill(box, vessel, liquid, Vessels.LitersIn(unit) - 1) == null) return;
        EatLiter(liquid, v);
    }
    /// <summary>What one liter of a liquid restores, as the vessel <paramref name="v"/> gives it.</summary>
    private void EatLiter(string liquid, VesselDef v) {
        if (v.Hunger > 0) FoodEffects.Eat(v.Hunger, Data.Items[liquid].FoodEffects);
        S.Thirst = Math.Min(100, S.Thirst + v.Thirst);
        if (v.Hunger > 0) Play("eat_berry", Player);
    }
    public void Pump(Thing t) {
        if (t.Kind is not (ThingKind.Reinforced or ThingKind.Pump) || !AtStation(t) || Busy() || Forwarded(Verb.Pump, t.Id)) return;
        if (t.Kind == ThingKind.Reinforced && Selected(t) == GlassBlowing.Item && !GlassBlowing.AtPump(this, t)) { Say("Stand behind the furnace to pump the bellows."); return; }
        playerBusy = true;
        if (t.Kind == ThingKind.Pump) WaterPumps.Stroke(t);
        else t.Heat = Math.Min(100, t.Heat + FurnaceHeat(145));
        PlayerActed?.Invoke(ActorAction.Pump, t.Pos);
    }
    internal const string CampfireFuel = "wood";
    public void FuelFire(Thing t) {
        if (Caves.PageOn(t) != null || !Reaches(t) || Busy() || Forwarded(Verb.FuelFire, t.Id)) return;
        if (Weather.KeepsFireOut(t)) { Say("Heavy rain is keeping the campfire out."); return; }
        int n = S.Backpack.Remove(CampfireFuel, 1);
        if (n == 0) { Say("You need wood to feed the fire."); return; }
        if (t.Burn <= 0) Play("start_fire", t.Pos);
        t.Burn += Data.CampfireSeconds; Say($"Campfire fed: +{Data.CampfireHours:0} hours of light.");
    }
    /// <summary>
    /// Sets the recipe workers keep a station producing once the batches asked of it are done; an empty one is Nothing.
    /// The station finishes its batch and the batches that wait first, and starts the new recipe once haulers or a player have taken out what another recipe left in its slots.
    /// A recipe whose only tool there is too hard for it is refused in the recipe's own words (<see cref="TooHardBlock"/>).
    /// </summary>
    public void SetRecipe(Thing t, string recipe) {
        if (t.Kind == ThingKind.BeehiveCokeOven || recipe != "" && !Makes(t, recipe)) return;
        if (Busy() || Forwarded(Verb.SetRecipe, t.Id, item: recipe)) return;
        // Only the server knows the recipe as it is now: a window's copy can still show the one from before its last pick.
        if (recipe == t.Keep) return;
        if (recipe != "" && TooHardBlock(t, Data.Recipes[recipe]) is string tooHard) { Say(tooHard); return; }
        if (recipe != "" && !t.Processing && t.Batches == 0 && !PrepareFuel(t, Data.Recipes[recipe])) return;
        // A station set to produce Nothing with no batches waiting stays on the recipe it was producing.
        if (recipe == "" && t.Batches == 0) t.Asked = t.Keep;
        t.PickedRecipe = null;
        t.Keep = recipe;
    }
    private string Busy(Thing t) => $"The {Lower(Data.Name(t.Kind))} has to finish its batch first.";
    // The default recipe for each kind of station, found once.
    private readonly Dictionary<ThingKind, string> firstRecipes = new();
    /// <summary>A guest's recipe pick while the server's answer is on its way.</summary>
    internal (int Station, string Recipe)? PendingRecipePick;
    /// <summary>Asks the open station page to shake its slots after a recipe pick was blocked on the server.</summary>
    internal Action<int, bool>? RecipePickRefused;
    private string? PlayerRecipe(Thing t) => !t.Processing && PendingRecipePick is { } pick && pick.Station == t.Id ? pick.Recipe : t.PickedRecipe;
    /// <summary>
    /// The recipe a station's slots show: a player's pick, the recipe it makes now, the last one asked of it, or its default recipe.
    /// A station is always on one and a thing that makes nothing is on none.
    /// </summary>
    public string Selected(Thing t) => PlayerRecipe(t) ?? (t.Recipe != "" ? t.Recipe : t.Asked != "" ? t.Asked : firstRecipes.TryGetValue(t.Kind, out string? first) ? first : FirstRecipe(t.Kind));

    /// <summary>Whether changing recipes has to wait for the current batch or the station's slots to clear.</summary>
    internal bool PickRecipeBlocked(Thing t, string recipe) => Data.Recipes.TryGetValue(recipe, out var next)
        && next.Station == t.Kind && recipe != Selected(t)
        && (t.Processing || t.Inventory.Count > 0 || FuelBlocksPick(t, next));

    internal static bool FuelBlocksPick(Thing t, RecipeDef next) =>
        t.BurningFuel is string lit && !next.Fuels.Contains(lit) || t.Burner?.First() is string spare && !next.Fuels.Contains(spare);

    /// <summary>Return incompatible stock before the next unit can light. The current unit must burn out.</summary>
    private bool PrepareFuel(Thing t, RecipeDef next) {
        if (t.Burner?.First() is string spare && !next.Fuels.Contains(spare)) {
            if (!Reaches(t)) { Say("Walk closer to take out the fuel."); return false; }
            Carry(t.Burner, S.Backpack, null, spare, t.Burner[spare]);
            if (t.Burner.Count > 0) { Say("Clear the fuel slot first."); return false; }
        }
        if (t.BurningFuel is not string lit || next.Fuels.Contains(lit)) return true;
        Say($"Wait for the {Lower(Data.Name(lit))} to burn out.");
        return false;
    }

    /// <summary>Selects a recipe's slots between batches and leaves the recipe set for workers to produce.</summary>
    internal void PickRecipe(Thing t, string recipe) {
        if (!Makes(t, recipe)) return;
        if (Busy() || Forwarded(Verb.PickRecipe, t.Id, item: recipe)) return;
        if (recipe == Selected(t) || t.Processing || t.Inventory.Count > 0 || !PrepareFuel(t, Data.Recipes[recipe])) return;
        t.Batches = 0;
        t.PickedRecipe = recipe;
    }
    // Apart from Selected, which the tick calls: a lambda that reads its kind would allocate there on every call.
    private string FirstRecipe(ThingKind kind) =>
        firstRecipes[kind] = Data.Recipes.Where(p => p.Value.Station == kind).OrderBy(p => p.Value.Group).Select(p => p.Key).FirstOrDefault("");
    /// <summary>Most batches of one recipe that wait at a station or in the hand's queue.</summary>
    public const int MaxQueued = 99;
    private bool Makes(Thing t, string recipe) => Data.Recipes.TryGetValue(recipe, out var r) && r.Station == t.Kind;
    /// <summary>Takes waiting batches of a recipe off a station's count; a batch in progress stays.</summary>
    public void Unqueue(Thing t, string recipe, int count) {
        if (count <= 0 || !Makes(t, recipe) || Busy() || Forwarded(Verb.Unqueue, t.Id, item: recipe, count: count)) return;
        if (t.Asked == recipe) Ask(t, recipe, t.Batches - count);
    }
    /// <summary>Whether a station's batch is still being made, so the X can discard it; a made batch waiting for output room is not.</summary>
    public bool Cancellable(Thing t) => t.Kind != ThingKind.BeehiveCokeOven && t.Processing && Data.Recipes.TryGetValue(t.Making, out var r) && r.Station == t.Kind && t.Progress < r.Seconds;
    /// <summary>
    /// Discards the batch with the given number while it is still being made, without returning its ingredients or fuel.
    /// Inputs waiting in the slots and products already made stay.
    /// </summary>
    public void CancelBatch(Thing t, int batchNumber) {
        if (t.BatchNumber != batchNumber || !Cancellable(t)) return;
        if (!Reaches(t)) { Say("Walk closer to cancel this batch."); return; }
        if (Busy() || Forwarded(Verb.CancelBatch, t.Id, count: batchNumber)) return;
        EndStationBatch(t);
        if (t.Kind == ThingKind.Reinforced) GlassBlowing.ClearBatch(t);
    }
    /// <summary>Sets the recipe asked of a station and how many batches of it wait, between none and <see cref="MaxQueued"/>.</summary>
    private static void Ask(Thing t, string recipe, int batches) { t.Asked = recipe; t.Batches = Math.Clamp(batches, 0, MaxQueued); }
    /// <summary>Changes a hand recipe's waiting count up to <see cref="MaxQueued"/> and returns its entry and how many batches moved.</summary>
    private static (Queued? Entry, int Moved) Requeue(List<Queued> queue, string recipe, int count) {
        int at = queue.Count - 1;
        while (at >= 0 && queue[at].Recipe != recipe) at--;
        if (at < 0) { if (count <= 0) return default; queue.Add(new Queued { Recipe = recipe }); at = queue.Count - 1; }
        var entry = queue[at];
        int before = entry.Count;
        entry.Count = Math.Clamp(before + count, 0, MaxQueued);
        if (entry.Count == 0) queue.RemoveAt(at);
        return (entry, Math.Abs(entry.Count - before));
    }
    /// <summary>A number that changes with the recipes in a hand's queue and their order, built without allocating.</summary>
    public static int QueueCode(ListView<Queued> queue) {
        int code = queue.Count;
        for (int i = 0; i < queue.Count; i++) code = code * 31 + queue[i].Recipe.GetHashCode();
        return code;
    }
    /// <summary>Batches of a recipe waiting at a station, or with none in the acting player's hand crafting.</summary>
    public int Waiting(Thing? station, string recipe) => station == null ? Waiting(Crafting, recipe) : station.Asked == recipe ? station.Batches : 0;
    /// <summary>The recipes a station makes, or with none those made by hand.</summary>
    public IEnumerable<string> RecipesAt(Thing? station) => station == null ? HandRecipes : Data.Recipes.Where(p => p.Value.Station == station.Kind).Select(p => p.Key);
    /// <summary>The tool the acting player works a recipe with: the faster of the one slotted at a station and the best one carried; null when there is none or none is needed.</summary>
    public string? ToolInUse(Thing? station, string tool, int tier) => tool == "" ? null : Faster(station == null ? null : BenchTool(station, tool, tier), BestTool(tool, null, tier));
    /// <summary>The tool the acting player works a recipe with, as <see cref="ToolInUse(Thing?, string, int)"/> finds it among the tools the recipe can be made with.</summary>
    public string? ToolInUse(Thing? station, RecipeDef r) => r.Tool == "" ? null : Faster(station == null ? null : BenchTool(station, r), BestTool(r));
    /// <summary>
    /// Whether the acting player has the tool a recipe needs, slotted at the station or carried, or it needs none.
    /// </summary>
    public bool HasToolFor(Thing? station, RecipeDef r) => r.Tool == "" || ToolInUse(station, r) != null;
    /// <summary>
    /// Whether the acting player works a station's recipe with the tool slotted there rather than one they carry: one
    /// is slotted, and they carry none faster.
    /// </summary>
    public bool WorksWithSlotted(Thing station, string tool) => BenchTool(station, tool) is string slotted && Faster(slotted, BestTool(tool, null, 0)) == slotted;
    /// <summary>Whether the acting player works a station's recipe with the tool slotted there for it rather than one they carry.</summary>
    public bool WorksWithSlotted(Thing station, RecipeDef r) => BenchTool(station, r) is string slotted && Faster(slotted, BestTool(r)) == slotted;
    /// <summary>
    /// What a recipe says to a player whose every tool of its kind, slotted at the station or carried, is too hard for
    /// it; null when one will do, or when they have none at all.
    /// </summary>
    public string? TooHardBlock(Thing? station, RecipeDef r) =>
        r.TooHard != "" && !HasToolFor(station, r) && (station != null && BenchTool(station, r.Tool, r.Tier) != null || BestTool(r.Tool, null, r.Tier) != null) ? r.TooHard : null;
    /// <summary>
    /// The fastest tool for the recipe among the one slotted and those carried by players working at the station.
    /// A carried tool counts for a batch already under way or one the player can start from the queue.
    /// A worker brings none, so a station worked only by its crew works with the slotted tool and waits when there is none.
    /// </summary>
    private string? StationTool(Thing t, RecipeDef r) {
        if (r.Tool == "") return null;
        string? best = BenchTool(t, r);
        if (!PlayersWork(t)) return best;
        foreach (var p in S.Players)
            using (ActAs(p))
                if (PlayerHammers(t)) best = Faster(best, BestTool(r));
        return best;
    }
    /// <summary>The faster of two tools, the first when they are as fast; null when there is neither.</summary>
    private string? Faster(string? first, string? second) => first == null || second != null && Speed(second) > Speed(first) ? second : first;
    /// <summary>Batches of a recipe waiting in a hand's queue.</summary>
    public static int Waiting(ListView<Queued> queue, string recipe) {
        for (int i = 0; i < queue.Count; i++) if (queue[i].Recipe == recipe) return queue[i].Count;
        return 0;
    }
    /// <summary>
    /// Asks a station for batches of a recipe and loads their inputs and enough fuel for each batch from the backpack, on top of what the station holds.
    /// A station counts batches of one recipe at a time.
    /// What workers produce there stays as it is: once the batches are done, the station goes back to it.
    /// Turning from the recipe it is on to another drops the batches still waiting and keeps in its slots the inputs the new recipe uses and the fuel it burns;
    /// the rest goes into the backpack. Each new batch brings its own fuel.
    /// A recipe whose only tool there is too hard for it is refused in the recipe's own words (<see cref="TooHardBlock"/>).
    /// <see cref="SwitchBlock"/> says when it cannot.
    /// Orders from the Craft button apply only while the station still shows their recipe.
    /// </summary>
    public void QueueBatch(Thing t, string recipe, int batches = 1, bool selectedOnly = false) {
        if (t.Kind == ThingKind.BeehiveCokeOven || batches <= 0 || !Makes(t, recipe) || selectedOnly && recipe != Selected(t)) return;
        if (!Reaches(t)) { Say("Walk closer to load this building."); return; }
        if (Busy() || Forwarded(Verb.QueueBatch, t.Id, other: selectedOnly ? 1 : 0, item: recipe, count: batches)) return;
        var r = Data.Recipes[recipe];
        if (TooHardBlock(t, r) is string tooHard) { Say(tooHard); return; }
        if (!t.Processing && recipe != Selected(t) && t.BurningFuel is string lit && !r.Fuels.Contains(lit)) {
            PrepareFuel(t, r);
            return;
        }
        if (SwitchBlock(t, recipe) is string blocked) { Say(blocked); return; }
        int waiting = Waiting(t, recipe);
        if (waiting >= MaxQueued) { Say($"{MaxQueued} batches are the most a station queues."); return; }
        string? missing = BatchShort(t, recipe);
        bool switching = recipe != Selected(t);
        if (switching) Unload(t, SelectedRecipe(t), r);
        t.PickedRecipe = null;
        Ask(t, recipe, waiting + batches);
        batches = t.Batches - waiting;
        // What loads, loads; one message names all that is still missing for the first batch, or else why the fuel slot takes no fuel.
        // A turn tops up what stayed in the slots; more of the same recipe loads on top of what they hold.
        foreach (var (item, amount) in r.Inputs) if (amount * batches - (switching ? t.Inventory[item] : 0) is > 0 and int lack) Load(t, item, lack);
        if (r.Burns && t.Burner != null && FuelFromBackpack(t, r, NoCost, say: missing == null && !StationFuel.Usable(t, r)) is string fuel && S.Backpack[fuel] > 0)
            LoadFuel(t, fuel, StationFuel.Units(r, fuel) * batches);
        if (missing != null) Say(missing);
    }
    /// <summary>
    /// What a station would still lack for one batch of a recipe once the backpack's share is loaded, as a message, or null for nothing.
    /// Turning from another recipe counts what the station holds as there, either kept in its slots or sent to the backpack first; fuel the new recipe burns stays in the fuel slot.
    /// </summary>
    public string? BatchShort(Thing t, string recipe) {
        if (!Data.Recipes.TryGetValue(recipe, out var r)) return null;
        bool switching = recipe != Selected(t);
        var previous = SelectedRecipe(t);
        // A turn sends what the new recipe has no use for to the backpack first, where it counts as carried.
        var leaving = switching ? Leaving(t, previous, r) : NoCost;
        int Kept(string item) => !switching || Stays(previous, r, false, item) ? t.Inventory[item] : 0;
        int Have(string item) => Carried(item) + Kept(item) + leaving.GetValueOrDefault(item);
        var missing = new List<string>();
        foreach (var (item, needed) in r.Inputs)
            if (needed - Have(item) is > 0 and int lack) missing.Add($"{lack}{(Data.VesselFor(item) != null ? "L of" : "")} {Lower(Data.Name(item))}");
        // Fuel burns only from the fuel slot: what it holds now, or carried fuel left once a batch's inputs are loaded in the input slots.
        // A turn loads only what the slots lack, so an input kept there takes none from the backpack.
        int Loads(string item) => Math.Max(0, r.Inputs.GetValueOrDefault(item) - (switching ? Kept(item) : 0));
        int Spare(string fuel) => Carried(fuel) + leaving.GetValueOrDefault(fuel) - Loads(fuel);
        bool fuelled = !r.Burns || StationFuel.Usable(t, r) || t.Burner?.First() is string held && r.Fuels.Contains(held) || r.Fuels.Exists(f => Spare(f) > 0);
        if (!fuelled) missing.Add($"fuel ({FuelWords(r.Fuels)})");
        return missing.Count == 0 ? null : $"Missing {Listed(missing, "and")}.";
    }
    /// <summary>
    /// Why a station cannot turn from the recipe it is on to another now, or null: a batch is being worked, or the backpack has no room for what leaves the station's boxes and fuel slot.
    /// More batches of the recipe it is on are never blocked.
    /// </summary>
    public string? SwitchBlock(Thing t, string recipe) {
        if (recipe == Selected(t) || !Data.Recipes.TryGetValue(recipe, out var r)) return null;
        if (t.Processing) return Busy(t);
        if (t.BurningFuel is string lit && !r.Fuels.Contains(lit)) return $"Wait for the {Lower(Data.Name(lit))} to burn out.";
        var leaving = Leaving(t, SelectedRecipe(t), r);
        if (NoVesselRoom(leaving) is string dry) return dry;
        foreach (string item in leaving.Keys) if (Data.VesselFor(item) != null) leaving.Remove(item);
        return S.Backpack.Fits(leaving) ? null : $"No room in your backpack for what the {Lower(Data.Name(t.Kind))} holds.";
    }
    /// <summary>
    /// Whether an item stays at a station turning from <paramref name="previous"/> to another: an input of the new recipe in its slots,
    /// other than a product of the old recipe, or a fuel the new recipe burns in its fuel slot. Everything else goes to the backpack, the old products even where the new recipe uses them.
    /// </summary>
    private static bool Stays(RecipeDef? previous, RecipeDef next, bool fuelSlot, string item) =>
        fuelSlot ? next.Burns && next.Fuels.Contains(item) : previous?.Makes(item) != true && next.Inputs.ContainsKey(item);
    /// <summary>What leaves a station's slots and fuel slot for the backpack as it turns from <paramref name="previous"/> to another, by item.</summary>
    private static Dictionary<string, int> Leaving(Thing t, RecipeDef? previous, RecipeDef next) {
        var leaving = new Dictionary<string, int>();
        foreach (var (item, count) in t.Inventory.Items) if (!Stays(previous, next, false, item)) leaving[item] = count;
        if (t.Burner != null) foreach (var (item, count) in t.Burner.Items) if (!Stays(previous, next, true, item)) leaving[item] = leaving.GetValueOrDefault(item) + count;
        return leaving;
    }
    /// <summary>Moves what a station turning from <paramref name="previous"/> to another has no use for into the backpack, as far as it fits; a liquid goes into the backpack's vessels.</summary>
    private void Unload(Thing t, RecipeDef? previous, RecipeDef next) {
        Unload(t.Inventory, item => !Stays(previous, next, false, item));
        if (t.Burner != null) Unload(t.Burner, item => !Stays(previous, next, true, item));
    }
    /// <summary>The recipe a station is on, or null for a thing that makes nothing.</summary>
    internal RecipeDef? SelectedRecipe(Thing t) => Data.Recipes.GetValueOrDefault(Selected(t));
    private void Unload(Inventory box, Func<string, bool> leaves) { foreach (string item in box.Items.Keys.ToArray()) if (leaves(item)) Carry(box, S.Backpack, null, item, box[item]); }
    private static readonly Dictionary<string, int> NoCost = new();
    /// <summary>
    /// The fuel loading a recipe burns: what the fuel slot holds, or for an empty slot the first fuel the recipe burns
    /// that covers the batch after reserving <paramref name="inputs"/>. A smaller supply can start a batch too.
    /// </summary>
    private string? FuelFromBackpack(Thing t, RecipeDef r, Dictionary<string, int> inputs, bool say = true) {
        if (t.Burner?.First() is string held) {
            if (r.Fuels.Contains(held)) return held;
            if (say) Say($"The fuel slot holds {Lower(Data.Name(held))}, which the {r.Name} recipe cannot use as fuel. Take it out first.");
            return null;
        }
        // Prefer a full batch in recipe order. A partial supply can still start work while more is on its way.
        string? partial = null;
        foreach (string fuel in r.Fuels) {
            int spare = S.Backpack.Free(fuel) - inputs.GetValueOrDefault(fuel);
            if (spare >= StationFuel.Units(r, fuel)) return fuel;
            if (spare > 0) partial ??= fuel;
        }
        if (partial != null) return partial;
        if (say) Say(Phrase("Needs ", FuelWords(r.Fuels), " in your backpack for the fire."));
        return null;
    }
    private static readonly List<string> NoFuels = new();
    /// <summary>The fuels the station's recipe burns, in the order workers look for them; empty when it burns none.</summary>
    public List<string> Fuels(Thing t) => Data.Recipes.TryGetValue(t.Recipe, out var r) ? r.Fuels : NoFuels;
    /// <summary>Compatible fuel waiting in the slot, excluding the burning unit.</summary>
    public string? FuelOf(Thing t) => t.Burner?.First() is string held && Fuels(t).Contains(held) ? held : null;
    /// <summary>The fuel a station shows: what its fuel slot holds, else the first its recipe burns, else the first any of its recipes burns.</summary>
    public static string ShownFuel(Thing t, GameData data) =>
        t.Burner?.First() ?? t.BurningFuel ?? (data.Recipes.TryGetValue(t.PickedRecipe ?? t.Recipe, out var r) && r.Burns ? r.Fuels[0] : FirstFuel(t.Kind, data));
    // A plain loop, since the view asks every frame and a lambda would allocate its closure.
    private static string FirstFuel(ThingKind station, GameData data) {
        foreach (var r in data.Recipes.Values) if (r.Station == station && r.Burns) return r.Fuels[0];
        throw new InvalidOperationException($"No recipe at {station.Id()} burns fuel.");
    }
    /// <summary>The fuels a recipe burns as words, such as "coal or charcoal".</summary>
    public string FuelWords(List<string> fuels) => Listed(fuels.Select(f => Lower(Data.Name(f))).ToList(), "or");
    /// <summary>Words as a list read aloud: "a", "a or b", "a, b or c", with <paramref name="last"/> before the last one.</summary>
    private static string Listed(List<string> words, string last) =>
        words.Count <= 1 ? string.Concat(words) : $"{string.Join(", ", words.Take(words.Count - 1))} {last} {words[^1]}";
    // A batch's cost depends only on its recipe, so each is built once.
    private readonly Dictionary<string, Dictionary<string, int>> batchCosts = new();
    /// <summary>One batch's inputs, without the fuel, which has a slot of its own. Shared between stations, so read it without changing it.</summary>
    public Dictionary<string, int> BatchCost(Thing t) => BatchCost(t.Recipe);
    private Dictionary<string, int> BatchCost(string recipe) {
        if (!batchCosts.TryGetValue(recipe, out var cost)) batchCosts[recipe] = cost = Data.Recipes.TryGetValue(recipe, out var r) ? new(r.Inputs) : new();
        return cost;
    }
    /// <summary>Whether the recipe a station is on or the one it keeps to takes an item as an input.</summary>
    internal bool Pending(Thing t, string item) => t.Kind == ThingKind.IndustrialCokeFurnace ? IndustrialCokeFurnace.Takes(item)
        : BatchCost(Selected(t)).ContainsKey(item) || BatchCost(t.Keep).ContainsKey(item);
    /// <summary>
    /// Whether a station's slots hold something left by another recipe: neither an input of the recipe it is on or keeps to, nor what its recipe makes.
    /// It starts no batch until a hauler or a player takes that out.
    /// </summary>
    private bool Blocked(Thing t, RecipeDef r) {
        foreach (var pair in t.Inventory.Items)
            if (!Pending(t, pair.Key) && !r.Makes(pair.Key)) return true;
        return false;
    }
    /// <summary>The refusal for an item a station's recipe neither uses nor makes.</summary>
    private string NotUsedHere(string item) => $"{Data.Name(item)} is not used by what this station makes.";
    /// <summary>Whether a station's input slots take an item: an input of the recipe it is on or keeps to, or a vessel holding a liquid input.</summary>
    private bool LoadsInto(Thing t, string item) => Pending(t, item) || PoursInto(t, t.Inventory, item, S.Backpack.Object(item)) != null;
    /// <summary>Whether a hand move puts an item into a station's slots: what its input slots take, or what its recipe makes.</summary>
    private bool SlotsTake(Thing t, string item) => LoadsInto(t, item) || SelectedRecipe(t)?.Makes(item) == true;
    /// <summary>Whether a station takes an item from the player: what its input slots take, or a fuel it burns.</summary>
    public bool Takes(Thing t, string item) => LoadsInto(t, item) || t.Burner != null && FuelFits(t, item);
    /// <summary>Whether a crew can start work with the current fire or the fuel waiting in the slot.</summary>
    internal bool Stocked(Thing t) => Data.Recipes.TryGetValue(t.Recipe, out var recipe)
        ? InputsReady(t, recipe) && (!recipe.Burns || StationFuel.Usable(t, recipe) || FuelOf(t) != null)
        : !HeldAt(t) && t.Inventory.Has(BatchCost(t));

    internal bool InputsReady(Thing t, RecipeDef recipe) => !HeldAt(t) && t.Inventory.Has(BatchCost(t)) && !Blocked(t, recipe);
    /// <summary>Loads batches of the station's current recipe's inputs and enough fuel for each full batch from the backpack.</summary>
    public void LoadBatch(Thing t, int batches = 1) {
        if (!Reaches(t)) { Say("Walk closer to load this building."); return; }
        if (Busy() || Forwarded(Verb.LoadBatch, t.Id, count: batches)) return;
        string recipe = t.Recipe;
        var cost = BatchCost(recipe);
        if (cost.Count == 0) { Say("Choose a recipe first."); return; }
        var r = Data.Recipes[recipe];
        if (TooHardBlock(t, r) is string tooHard) { Say(tooHard); return; }
        string? fuel = null;
        if (r.Burns && (fuel = FuelFromBackpack(t, r, cost)) == null) return;
        int units = fuel == null ? 0 : StationFuel.Units(r, fuel);
        for (int i = 0; i < batches; i++) {
            if (!CarriesBatch(cost) || fuel != null && S.Backpack[fuel] < cost.GetValueOrDefault(fuel) + units) { if (i == 0) Say("Missing batch ingredients or fuel in backpack."); break; }
            if (cost.Any(pair => t.Inventory.SlotRoom(pair.Key) < pair.Value) || fuel != null && (t.Burner!.Room(fuel) < units || !FuelTakes(t, fuel))) { Say("Input slots are full."); break; }
            foreach (var pair in cost) Load(t, pair.Key, pair.Value);
            if (fuel != null) S.Backpack.TransferTo(t.Burner!, fuel, units);
        }
    }
    /// <summary>Manual loading of one input slot, which holds at most one stack.</summary>
    public int LoadInput(Thing t, string item, int quantity) {
        if (!Reaches(t)) { Say("Walk closer to load this building."); return 0; }
        // Fuel nothing smelts goes to the fuel slot; coal at the reinforced furnace fills the input slot, and its fuel slot is filled by putting coal on it.
        if (!Pending(t, item) && t.Burner != null && FuelFits(t, item)) return LoadFuel(t, item, quantity);
        if ((t.Kind == ThingKind.Packer || Barrel.Is(item)) && HoldBlock(t, item) is string refused) { Say(refused); return 0; }
        // A vessel pours what it holds into the station's input slot for its liquid.
        var vessel = PoursInto(t, t.Inventory, item, S.Backpack.Object(item));
        string lands = vessel?.Liquid ?? item;
        if (t.Kind != ThingKind.Packer && !Pending(t, lands)) { Say(NotUsedHere(item)); return 0; }
        if (Busy() || Forwarded(Verb.LoadInput, t.Id, item: item, count: quantity)) return 0;
        int moved = Load(t, item, quantity);
        if (moved == 0) Say(Carried(item) == 0 ? $"No {Data.Name(item)} in your backpack." : FullInput(lands));
        return moved;
    }
    private string FullInput(string item) => $"The {Data.Name(item)} slot is full.";

    /// <summary>
    /// Loads units of a station input from the backpack while its input slot has room, and says nothing.
    /// A vessel pours what it holds, and a liquid asked for by name, as when a batch is queued, pours from the backpack's vessels.
    /// </summary>
    private int Load(Thing t, string item, int quantity) =>
        Carry(S.Backpack, t.Inventory, t, item, quantity, t.Inventory.SlotRoom(PoursInto(t, t.Inventory, item, S.Backpack.Object(item))?.Liquid ?? item));
    /// <summary>Manual loading of the fuel slot, which holds one kind of fuel at a time.</summary>
    public int LoadFuel(Thing t, string item, int quantity) {
        if (!Reaches(t)) { Say("Walk closer to load this building."); return 0; }
        if (t.Burner == null) return 0;
        if (FuelBlock(t, item) is string refused) { Say(refused); return 0; }
        if (Busy() || Forwarded(Verb.LoadFuel, t.Id, item: item, count: quantity)) return 0;
        int moved = S.Backpack.TransferTo(t.Burner, item, Math.Min(quantity, t.Burner.StackOf(item) - t.Burner[item]));
        if (moved == 0) Say(S.Backpack[item] == 0 ? $"No {Data.Name(item)} in your backpack." : "The fuel slot is full.");
        return moved;
    }
    public void Collect(Thing t, int count = int.MaxValue) {
        if (t.Kind == ThingKind.BeehiveCokeOven) { CokeOven.Window.Collect(t, count); return; }
        if (!Reaches(t)) { Say("Walk closer to collect items."); return; }
        if (Busy() || Forwarded(Verb.Collect, t.Id)) return;
        foreach (var item in Leftovers(t).ToArray()) { Carry(t.Inventory, S.Backpack, null, item, 999); SayHeldBehind(t.Inventory, item); }
    }
    /// <summary>Finished goods plus anything neither the recipe the station is on nor the kept one takes.</summary>
    public IEnumerable<string> Leftovers(Thing t) => t.Inventory.Items.Keys.Where(item => !Pending(t, item));
    /// <summary>Radius of a burning campfire's light, for drawing and wolf behavior.</summary>
    public const float FireReach = 5.3f;
    public bool Protected(Vector2 p) => FireLighting(p) != null;
    /// <summary>The nearest burning campfire lighting this point, or none outside the light.</summary>
    internal Thing? FireLighting(Vector2 p) {
        Thing? fire = null;
        float nearest = FireReach * FireReach;
        foreach (var t in S.Things.Of(ThingKind.Campfire)) {
            float distance = t.Pos.DistanceSquaredTo(p);
            if (t.Burn > 0 && t.CaveFloor == null && distance < nearest) { fire = t; nearest = distance; }
        }
        return fire;
    }
    /// <summary>Wolves scared by a torch circle the player about this far off, in follow mode, until enough gather to attack together.</summary>
    public const float StalkDistance = 4.5f;
    public const int PackSize = 5;
    public const float KindleSeconds = 2, ScareRange = 9, FleeSeconds = 2.5f;
    /// <summary>
    /// This many torch swings within <see cref="WildWindow"/> seconds put the torch out.
    /// The swing cooldown allows at most four in two seconds, so four is the fastest non-stop swinging.
    /// </summary>
    public const int WildSwings = 4;
    public const float WildWindow = 2;
    private List<float> torchSwings => S.Actor.TorchSwings;
    /// <summary>Seconds left of the brighter flare that follows a torch swing.</summary>
    public float TorchFlare { get => S.Actor.TorchFlare; private set => S.Actor.TorchFlare = value; }
    /// <summary>Whether enough wolves are near this point to attack through a torch or campfire.</summary>
    internal bool FullPackAt(Vector2 at) {
        const float range = StalkDistance * 2;
        int around = 0;
        foreach (var w in S.Wolves)
            if (w.CaveFloor == null && w.Pos.DistanceSquaredTo(at) < range * range && ++around == PackSize) return true;
        return false;
    }
    /// <summary>Campfire light deters a wary hunter until enough wolves are near its prey.</summary>
    internal bool FireDeters(Wolf wolf, Vector2 prey) => !wolf.IgnoresFire && FireLighting(prey) is Thing fire && !FullPackAt(fire.Pos);
    /// <summary>A burning torch in hand, with the player out in the open, sets how wolves behave.</summary>
    internal bool Torchlit => S.TorchLit && !Downed && S.Sheltered == 0 && !Protected(Player);
    internal const string TorchItem = "torch";

    /// <summary>
    /// Lights a torch from the backpack, which stays there while it burns, or swings it once it burns.
    /// A torch put out before, by wild swinging, lights again with the burn time it had left.
    /// </summary>
    public void UseTorch(Vector2 aim) {
        if (S.Sheltered != 0 || Busy()) return;
        if ((!S.TorchLit && Sprinting) || Forwarded(Verb.Torch, at: aim)) return;
        if (S.TorchKindling > 0) return;
        if (S.TorchLit) { SwingTorch(aim); return; }
        if (S.Backpack[TorchItem] == 0) { Say("No torch in your backpack."); return; }
        if (S.Torch <= 0) S.Torch = Data.CampfireSeconds;
        S.Actor.TorchStowed = false;
        S.TorchKindling = KindleSeconds;
    }
    /// <summary>Stops lighting the torch even if the sprint ends before its next movement report.</summary>
    internal void CancelTorchKindling() {
        if (!Forwarded(Verb.CancelTorchKindling)) S.TorchKindling = 0;
    }

    /// <summary>Puts the burning torch back into the backpack with its remaining burn time.</summary>
    public void StowTorch() {
        if (!S.TorchLit || Busy()) return;
        // The window owns its hotbar selection, while the server owns the flame and its remaining fuel.
        if (S.InHand == TorchItem || S.InHand == "" && HotbarItem(S.ActiveHotbar) == TorchItem) {
            S.ActiveHotbar = -1; S.InHand = "";
        }
        if (Forwarded(Verb.StowTorch)) return;
        PutOutTorch();
        S.Actor.TorchStowed = true;
    }

    private void SwingTorch(Vector2 aim) {
        if (attackClock > 0) return;
        torchSwings.RemoveAll(t => S.Time - t > WildWindow); torchSwings.Add(S.Time);
        Vector2 direction = StartSwing(ActorAction.TorchSwing, aim);
        if (torchSwings.Count >= WildSwings) { PutOutTorch(); Say("Torch went off due to wild swinging."); return; }
        TorchFlare = .5f;
        Swings.Start(ActorAction.TorchSwing, direction);
        WolfFollow.Scare(direction);
    }
    /// <summary>
    /// The acting player begins a swing along <paramref name="aim"/>, south when none is given: it shows and whooshes,
    /// and the next has to wait. Returns the way it goes, a unit vector.
    /// </summary>
    private Vector2 StartSwing(ActorAction action, Vector2 aim) {
        attackClock = WeaponSwing.Of(action) is WeaponSwing weapon ? weapon.Duration : Swings.Cooldown;
        Vector2 direction = aim == Vector2.Zero ? Vector2.Down : aim.Normalized();
        PlayerActed?.Invoke(action, direction); Play("tool_air_swing", Player);
        return direction;
    }
    public const float StaggerSeconds = .45f;
    /// <summary>
    /// How far a blow throws a wolf back, and the seconds that takes: a short hop clear, made at an even pace while it is in
    /// the air, as the wolf starts to reel (<see cref="WolfHunt.RecoverFromHit"/>).
    /// </summary>
    public const float KnockBackDistance = .5f, KnockBackSeconds = .24f;
    /// <summary>Seconds the bodies by a blow hold still as it lands, so it reads as heavy, and how near it they stand.</summary>
    public const float HitStopSeconds = .07f, HitStopReach = 1.7f;
    /// <summary>Where blows have just landed, and the seconds the wolves by each still hold still for.</summary>
    private readonly List<(Vector2 At, float Left)> hitStops = new(4);

    /// <summary>
    /// The seconds a wolf at <paramref name="at"/> still holds still for a blow that has just landed by it, or zero: its
    /// clock stops for them, as its pose does.
    /// </summary>
    internal float HitStopLeft(Vector2 at) {
        float left = 0;
        foreach (var stop in hitStops)
            if (stop.At.DistanceSquaredTo(at) < HitStopReach * HitStopReach) left = Math.Max(left, stop.Left);
        return left;
    }

    private void TickHitStops(float dt) {
        for (int i = hitStops.Count - 1; i >= 0; i--)
            if ((hitStops[i] = (hitStops[i].At, hitStops[i].Left - dt)).Left <= 0) hitStops.RemoveAt(i);
    }
    /// <summary>
    /// Applies a blow, interrupts the wolf's attack and starts its reaction, or drops it if the blow kills it.
    /// </summary>
    internal void Strike(Wolf wolf, float damage, bool burnt = false, Wound wound = Wound.None, Vector2? from = null) {
        float health = wolf.Health;
        wolf.Health -= damage;
        ReportCombatImpact(CombatantKind.Wolf, wolf.Id, wolf.Pos, Math.Max(.22f, WolfBodies.Top(wolf) - .18f),
            wolf.CaveFloor, from ?? Player, health, wolf.Health, wound: wound);
        // One lying on the ground is already off its feet.
        if (wolf.Toppled && wolf.Health > 0) { Play("wolf_hit", wolf.Pos); return; }
        // A den's guard fighting in the caves reels where it stands, and keeps to its fight.
        if (wolf.DenHunt != null) {
            wolf.Stagger = CaveDens.StaggerSeconds;
            Play("wolf_hit", wolf.Pos);
            if (wolf.Health <= 0) KillWolf(wolf, wound);
            return;
        }
        wolf.Jump = null;
        wolf.Snap = wolf.Leap = wolf.Recover = wolf.Skid = wolf.Threaten = wolf.Circle = 0;
        wolf.Route.Clear(); WolfCounter.Clear(wolf);
        if (wolf.Health > 0 && WolfHunt.ReactToHit(wolf, burnt)) {
            Play("wolf_hit", wolf.Pos);
            return;
        }
        KnockBack(wolf, from ?? Player);
        if (wolf.Health <= 0) KillWolf(wolf, wound);
    }
    /// <summary>A falling trunk kills a wolf and leaves it flattened where it was.</summary>
    internal void Crush(Wolf wolf) {
        ReportCombatImpact(CombatantKind.Wolf, wolf.Id, wolf.Pos, .22f, wolf.CaveFloor, wolf.Pos, wolf.Health, 0, wound: Wound.Crushed);
        wolf.Health = 0;
        KillWolf(wolf, Wound.Crushed);
    }
    /// <summary>A falling crown takes a share of a wolf's full health and knocks it down. One with its jaws in somebody keeps its hold.</summary>
    internal void HurtByCrown(Wolf wolf, Vector2 away, float share) {
        float health = wolf.Health;
        wolf.Health -= Data.WolfHealth * share;
        ReportCombatImpact(CombatantKind.Wolf, wolf.Id, wolf.Pos, Math.Max(.22f, WolfBodies.Top(wolf) - .18f), wolf.CaveFloor, wolf.Pos - away, health, wolf.Health);
        if (wolf.Health <= 0) { KillWolf(wolf, Wound.None); return; }
        Play("wolf_hit", wolf.Pos);
        if (wolf.Toppled || wolf.Pinning || wolf.Tugging || wolf.Side != 0) return;
        wolf.Jump = null;
        wolf.Snap = wolf.Leap = wolf.Recover = wolf.Skid = wolf.Threaten = wolf.Circle = wolf.Howl = wolf.HowlIn = 0;
        wolf.Route.Clear(); WolfCounter.Clear(wolf);
        wolf.Toppled = true;
        wolf.Stagger = ChopChopMeow.Shove.KnockdownSeconds;
    }
    /// <summary>Throws a wolf back from a blow struck at <paramref name="from"/> and leaves it reeling, which stops a snap it had begun.</summary>
    private void KnockBack(Wolf wolf, Vector2 from) {
        var away = WolfHunt.AwayFrom(wolf, from);
        // A killed wolf falls where the blow throws it; a living one hops there as it reels.
        if (wolf.Health <= 0) wolf.Pos = Slide(wolf.Pos, away * KnockBackDistance);
        wolf.Heading = (-away).Angle();
        wolf.Stagger = StaggerSeconds;
        wolf.Toppled = false;
    }
    /// <summary>Leaves a carcass where a struck wolf fell, with the wound a shot from close by left.</summary>
    private void KillWolf(Wolf wolf, Wound wound) {
        S.Wolves.Remove(wolf);
        var carcass = Add(ThingKind.WolfCorpse, wolf.Pos, WolfMeat);
        carcass.Wound = wound;
        if (wolf.CaveFloor is float floor) Caves.Rest(carcass, floor);
        Say(WolfFalls);
    }
    internal const string WolfFalls = "The wolf falls. Butcher the carcass for meat and cook it in a furnace.";
    internal void PutOutTorch() {
        if (S.TorchLit) Play("torch_out", Player);
        S.TorchLit = false; S.TorchKindling = 0; torchSwings.Clear();
        WolfFollow.Stop();
    }
    private const string AttackTool = "axe";

    /// <summary>Whether a carried item's kind has a swing that can strike a wolf.</summary>
    internal bool IsWeapon(string item) => item == TorchItem || WeaponSwing.ForItem(item) != null || ToolKind(item) == AttackTool;

    /// <summary>
    /// Swings the carried weapon named by the player. With none selected, swings the best axe or a bare fist.
    /// Axe swings take turns: the overhead chop, then the sideways sweep.
    /// </summary>
    public void Attack(Vector2 aim = default, string? selected = null) {
        if (selected == TorchItem) { UseTorch(aim); return; }
        if (attackClock > 0 || S.Sheltered != 0 || Busy() || Forwarded(Verb.Attack, item: selected ?? "", at: aim)) return;
        if (selected != null && S.Backpack.Free(selected) == 0) return;
        if (selected != null && WeaponSwing.ForItem(selected) is WeaponSwing weapon) {
            Swings.Start(weapon.Action, StartSwing(weapon.Action, aim));
            return;
        }
        if (selected != null && ToolKind(selected) != AttackTool) return;
        string? axe = selected ?? BestTool(AttackTool);
        bool sweep = axe != null && S.Actor.SweepNext;
        S.Actor.SweepNext = axe != null && !sweep;
        ActorAction action = (axe, sweep) switch {
            (null, _) => ActorAction.Attack,
            ("steel_axe", true) => ActorAction.SteelAxeSweep,
            (_, true) => ActorAction.AxeSweep,
            ("steel_axe", false) => ActorAction.SteelAxeSwing,
            _ => ActorAction.AxeSwing
        };
        Swings.Start(action, StartSwing(action, aim), axe == null ? 1 : Speed(axe));
    }
    /// <summary>Swings a carried bug net along <paramref name="aim"/>, south when none is given; it catches firebugs as it lands.</summary>
    public void SwingNet(Vector2 aim = default) {
        if (attackClock > 0 || S.Sheltered != 0 || Busy() || Forwarded(Verb.SwingNet, at: aim)) return;
        if (BestTool("net") == null) { Say("No bug net in your backpack."); return; }
        Swings.Start(ActorAction.NetSwing, StartSwing(ActorAction.NetSwing, aim));
    }
    /// <summary>Damage spends bonus health before normal health.</summary>
    internal void HurtPlayer(float damage) {
        var p = S.Actor;
        p.BonusHealth = Math.Max(0, p.BonusHealth - damage);
        p.Health = Math.Min(FoodEffects.NormalLimit + p.BonusHealth, p.Health - damage);
    }

    /// <summary>
    /// Where a player's body is, as it is drawn: at a cabin's door on its way in, out, knocking or waiting, along a tug
    /// out of the doorway, or stepping back down off the step after knocking; otherwise where they stand. Blows, bites and shots go by it.
    /// </summary>
    internal Vector2 BodyOf(PlayerState p) => DoorwayPath.UsesBody(p.Door) ? p.DoorBody
        : p.Door is Doorway.Tugged or Doorway.TuggedOff ? DoorTug.BodyAt(p)
        : p.SteppingDown > 0 ? Doorways.SteppingDown(p) : p.Pos;

    /// <summary>
    /// The spots along the body of a player lying on their back that a blow can land on: their feet, middle and head, where
    /// they lie (<see cref="WolfFeeding.Lying"/>); for anyone else the one spot where their body is.
    /// </summary>
    internal Vector2 BodyPart(PlayerState p, int part) {
        if (!p.Mauled || p.DownedToward == Vector2.Zero) return BodyOf(p);
        var (feet, length) = WolfFeeding.Lying(p.Pos, p.DownedToward);
        return feet + length * (part / (float)(BodyParts - 1));
    }
    internal const int BodyParts = 3;

    /// <summary>Reports only damage actually taken, before a reaction moves or removes the target.</summary>
    internal void ReportCombatImpact(CombatantKind kind, int id, Vector2 at, float aboveFeet, float? floor,
        Vector2 from, float before, float after, bool canKill = true, Wound wound = Wound.None, bool boarCharge = false, bool blood = true, bool braced = false) {
        float loss = Math.Max(0, before) - Math.Max(0, after);
        if (loss <= 0) return;
        hitStops.Add((at, HitStopSeconds));
        if (CombatImpacted == null) return;
        float height = (floor ?? WalkingHeight(at)) + aboveFeet;
        bool fatal = canKill && after <= 0;
        // A braced operator flinches but stays at the controls. Fatal impacts keep their fall direction.
        var direction = braced && !fatal ? Vector2.Zero : FallAway(from, at);
        CombatImpacted(new(kind, id, at, height, floor, direction, loss, fatal, fatal ? wound : Wound.None, boarCharge, blood));
    }

    private static Vector2 FallAway(Vector2 from, Vector2 at) => from == at ? Vector2.Down : from.DirectionTo(at);

    private static float HitHeight(PlayerState player) => player.Prone ? .32f : Caves.StanceOf(player) switch {
        CaveStance.Crawling => .32f,
        CaveStance.Bent => .78f,
        _ => 1.07f
    };

    internal void HurtByPlayer(PlayerState victim, float damage, Wound wound = Wound.None) =>
        HurtInCombat(victim, Player, damage, wound);

    internal void HurtByDeer(PlayerState victim, Vector2 from, float damage, int impalingStag = 0) =>
        HurtInCombat(victim, from, damage, cause: DeathCause.Deer, contact: BodyOf(victim), impalingStag: impalingStag);

    /// <summary>A falling trunk kills a player outright and leaves their body flattened under it.</summary>
    internal void Crush(PlayerState victim, Vector2 way) =>
        HurtInCombat(victim, BodyOf(victim) - way, victim.Health + victim.BonusHealth + FoodEffects.NormalLimit, Wound.Crushed, cause: DeathCause.FallingTree);

    /// <summary>A falling crown takes a share of a player's full health and knocks them over.</summary>
    internal void HurtByCrown(PlayerState victim, Vector2 away, float share) {
        HurtInCombat(victim, BodyOf(victim) - away, FoodEffects.NormalLimit * share, cause: DeathCause.FallingTree);
        if (victim.Health <= 0 || victim.RespawnIn > 0 || victim.BoatId != 0 || victim.CaveFloor != null || victim.Mauled || victim.TemperatureCollapsed || victim.RescueCarrier != 0
            || victim.Sheltered != 0 || victim.PierShed != 0 || victim.Door != Doorway.None || victim.IceFall.HasValue) return;
        KnockOver(victim, victim.Pos - away, away, knockdown: true);
    }

    internal void Crush(Worker worker, Vector2 way) => HurtByTree(worker, Worker.FullHealth, way, Wound.Crushed);

    /// <summary>Damages a worker or the geologist under a tree and tells everyone of a worker it killed.</summary>
    private void HurtByTree(Worker worker, float damage, Vector2 away, Wound wound) {
        bool crew = worker != GeologicalSurveys.Visit.Geologist;
        DamageWorker(worker, damage, worker.Pos - away, blood: true, wound);
        // The failed survey already tells of the geologist's death.
        if (crew && worker.Health <= 0) SayToAll($"{worker.Name} was {(wound == Wound.Crushed ? "crushed" : "struck down")} by a falling tree.");
    }

    /// <summary>A falling crown takes a share of a worker's or the geologist's full health and knocks them over.</summary>
    internal void HurtByCrown(Worker worker, Vector2 away, float share) {
        HurtByTree(worker, Worker.FullHealth * share, away, Wound.None);
        if (worker.Health <= 0 || worker.Shove.HasValue || worker.FishingTrip != null || BarrelHaul.IsOffGround(this, worker)
            || worker == GeologicalSurveys.Visit.Geologist && !GeologicalSurveys.LeaveRound()) return;
        worker.SurfaceCrossing = default;
        worker.Shove = new(worker.Pos.X, worker.Pos.Y, away.Angle(), ShoveRoom(worker.Pos, away, ChopChopMeow.Shove.MaxTravel), Left: (worker.Id & 1) == 0, Knockdown: true);
        worker.Route.Clear();
    }

    /// <summary>Damages a player, bringing them down with their belongings intact on a killing blow.</summary>
    internal void HurtInCombat(PlayerState victim, Vector2 from, float damage, Wound wound = Wound.None,
        Vector2? boarHeading = null, DeathCause cause = DeathCause.FriendlyFire, Vector2? contact = null, int impalingStag = 0) {
        using var acting = ActAs(victim);
        float health = S.Health, height = boarHeading.HasValue ? .55f : HitHeight(victim);
        var at = contact ?? Player;
        HurtPlayer(damage);
        ReportCombatImpact(CombatantKind.Player, victim.Id, at, height, victim.CaveFloor, from, health, S.Health,
            wound: wound, boarCharge: boarHeading.HasValue);
        if (S.Health <= 0) Deaths.Die(boarHeading.HasValue ? DeathCause.BoarCharge : cause, FallAway(from, at), wound, impalingStag);
        else {
            if (Sleep.SleepingAt != 0) Sleep.WakeActor("A hit wakes you.");
            if (boarHeading is Vector2 away && S.Health < health) KnockOver(victim, from, away, knockdown: victim.Health < FoodEffects.NormalLimit * .5f);
        }
    }

    /// <summary>Pushes a player off balance from <paramref name="from"/>, or off their feet with a <paramref name="knockdown"/>.</summary>
    private void KnockOver(PlayerState victim, Vector2 from, Vector2 away, bool knockdown) {
        if (victim.Shove is { } active && (active.Knockdown || !knockdown)) return;
        var at = victim.Pos;
        float travel = ShoveRoom(at, away, knockdown ? Shove.MaxTravel : .54f);
        victim.Shove = new(at.X, at.Y, away.Angle(), travel, BodySide.Of(at, -away, from) == BodySide.Left, knockdown);
        victim.Warp++;
        victim.SurfaceCrossing = default;
        victim.Swing = null;
        victim.Sprinting = false;
        victim.Step = MoveStep.None;
        victim.GatherTarget = 0;
        victim.TorchKindling = 0;
        victim.FuseKindling = 0;
        GroundHoles.Clear(victim);
        BucketPouring.Clear(victim);
    }

    /// <summary>How far a push carries a body along dry ground, up to <paramref name="max"/>: it stops at the first ledge, obstacle or water.</summary>
    private float ShoveRoom(Vector2 at, Vector2 away, float max) {
        const int probes = 8;
        bool badlands = BadlandsTerrain.Contains(at);
        float travel = 0;
        for (int i = 1; i <= probes; i++) {
            float distance = max * i / probes;
            var next = at + away * distance;
            if (BadlandsTerrain.Contains(next) != badlands || !CanStandDry(next)) break;
            travel = distance;
        }
        return travel;
    }

    /// <summary>Carries a worker through a knockdown and back to their feet, and returns whether they were in one.</summary>
    internal static bool MoveFromShove(Worker worker, float dt) {
        if (worker.Shove is not { } hit) return false;
        float age = hit.Age + dt;
        worker.Pos = hit.At(age);
        worker.Shove = age < hit.Duration ? hit with { Age = age } : null;
        return true;
    }

    private void MoveFromShove(float dt) {
        var victim = S.Actor;
        if (victim.Shove is not { } hit) return;
        float age = hit.Age + dt;
        Player = hit.At(age);
        if (age < hit.Duration) victim.Shove = hit with { Age = age };
        else { victim.Shove = null; victim.Warp++; }
    }

    /// <summary>A wolf's bite damages the acting player and records the hit at the body, including on a doorstep.</summary>
    internal void HurtByWolf(Vector2 from, Vector2 contact, float damage, float height, bool canKill = true, bool show = true) {
        var player = S.Actor;
        float health = S.Health;
        HurtPlayer(damage);
        if (!canKill) S.Health = Math.Max(1, S.Health);
        if (S.Health <= 0) player.FatalWolfBlow = (FallAway(from, contact), player.Mauled || player.SleepingAt != 0);
        if (show || S.Health <= 0)
            ReportCombatImpact(CombatantKind.Player, player.Id, contact, height, player.CaveFloor, from, health, S.Health);
    }

    internal void BurnByStation(PlayerState victim, Vector2 from, float damage, bool braced) {
        using var acting = ActAs(victim);
        float health = S.Health;
        HurtPlayer(damage);
        ReportCombatImpact(CombatantKind.Player, victim.Id, BodyOf(victim), HitHeight(victim), null, from, health, S.Health, blood: false, braced: braced);
        if (S.Health <= 0) Deaths.Die(DeathCause.Burn, FallAway(from, Player));
        else if (Sleep.SleepingAt != 0) Sleep.WakeActor("A burn wakes you.");
        else Say("You were burned.");
    }

    // Only sales move demand, and purchases always cost more than the best sale price, so a buy-then-sell round trip never profits.
    public float UnitPrice(string item, bool buying) => Data.Market.Goods[item].Price * (buying ? 1.25f : Math.Min(1, Demand(item)));
    // Demand runs above 1 by the steady amount's worth, so those units sell at the full price; past it, each unit takes a share of a crate's drop.
    private float DemandStep(string item) => Data.Market.Sells[item].Drop / Data.CrateCapacity;
    private float FullDemand(string item) => Data.Market.Sells.TryGetValue(item, out var demand) ? 1 + demand.Steady * DemandStep(item) : 1;
    public float Demand(string item) => S.Demand.TryGetValue(item, out float demand) ? demand : FullDemand(item);
    /// <summary>Units in one purchase of a good Town sells; more than one arrive packed in a crate.</summary>
    public int Lot(string item) => Data.Market.Buys.GetValueOrDefault(item, 1);
    /// <summary>The whole coins one purchase costs, crate included for boxed goods.</summary>
    public int LotPrice(string item) => (int)MathF.Ceiling(1.25f * (Data.Market.Goods[item].Price * Lot(item) + (Lot(item) > 1 ? Data.Market.CratePrice : 0)));
    public const int MarketSlots = 6;
    /// <summary>Tools a tool station holds, one in each slot and any kind in any of them.</summary>
    public const int ToolSlots = 4;
    private static Inventory NewBurner() => new() { Slots = 1 };
    // Stations with a recipe that burns fuel, worked out once from the data.
    private HashSet<ThingKind?>? burning;
    public const int MaxWorkers = 40;
    /// <summary>Whether a kind of building has a fuel slot.</summary>
    public bool Burns(ThingKind kind) => (burning ??= Data.Recipes.Values.Where(r => r.Burns).Select(r => r.Station).ToHashSet()).Contains(kind);
    /// <summary>Whether a station's fuel slot takes an item: what its recipe burns, or without one what any of its recipes burns.</summary>
    public bool FuelFits(Thing t, string item) => Data.Recipes.TryGetValue(PlayerRecipe(t) ?? t.Recipe, out var r) ? r.Fuels.Contains(item) : AnyRecipeBurns(t.Kind, item);
    // A plain loop, so a check of a station without a recipe allocates no closure.
    private bool AnyRecipeBurns(ThingKind station, string item) {
        foreach (var r in Data.Recipes.Values) if (r.Station == station && r.Fuels.Contains(item)) return true;
        return false;
    }
    private static Inventory NewWageSlot() => new() { Slots = 1, CoinStack = Inventory.UnlimitedCoins, InputFilter = { Inventory.Coins }, OutputFilter = { Inventory.Coins } };
    /// <summary>Why an item cannot go into this box by hand: a wage slot only holds coins, and a tool slot only the tools its rules take.</summary>
    public string? BoxBlock(Thing t, Inventory box, string item) =>
        box == t.PlumbingSlot ? (item == Plumbing.InstallMaterial ? null : "The Plumbing slot only takes steel pipes.") :
        Barrel.Is(item) && box != t.Inventory && BoxIndex(t, box) >= 0 ? $"Barrel does not fit in {Lower(Data.Name(t.Kind))}." :
        box == t.Wages && item != Inventory.Coins ? "The wage slot only holds coins." :
        box == t.Burner ? FuelBlock(t, item) :
        box == t.Output ? "Things only come out of here." :
        box == t.Inventory && t.Kind == ThingKind.MountainStairs ? "Deliver supplies through the mountain stairs panel." :
        box == t.Inventory && t is { Kind: ThingKind.Mine, MineStage: MineStage.Open } ? "Use the mine's Supply slot." :
        box == t.Inventory ? HoldBlock(t, item) :
        box == t.Tools ? SlotBlock(t, item) :
        box == t.WeaponService?.Output ? "Things only come out of here." :
        box == t.WeaponService?.Input && !IsWeapon(item) ? "The Service input only takes weapons." : null;
    /// <summary>Whether the recipe in production burns this fuel and the fuel slot can hold it alongside what is there.</summary>
    internal bool FuelTakes(Thing t, string item) => Fuels(t).Contains(item) && (t.Burner?.First() is not string held || held == item);
    /// <summary>Why the fuel slot will not take an item from the player.</summary>
    public string? FuelBlock(Thing t, string item) {
        if (FuelFits(t, item))
            return t.Burner?.First() is string held && held != item ? $"The fuel slot holds {Data.Name(held).ToLowerInvariant()}. Take it out first." : null;
        if (!Data.Recipes.TryGetValue(PlayerRecipe(t) ?? t.Recipe, out var r)) return "The fuel slot only takes fuel.";
        return r.Burns ? $"The {r.Name} recipe burns {FuelWords(r.Fuels)}." : $"The {r.Name} recipe uses no fuel.";
    }
    /// <summary>Coins kept in every trading post's wage slot.</summary>
    public long WageCoins => BankCoins(availableOnly: false);
    internal long SpendableBankCoins => BankCoins(availableOnly: true);
    internal int SpendableBackpackCoins => SpendableCoins(S.Backpack);
    private long BankCoins(bool availableOnly) {
        long coins = 0;
        foreach (var post in S.Things.Of(ThingKind.Signpost))
            if (post.Wages is Inventory wages) coins += availableOnly ? SpendableCoins(wages) : wages[Inventory.Coins];
        return coins;
    }
    private int SpendableCoins(Inventory box) {
        if (!Remote) return box.Free(Inventory.Coins);
        // The window receives held counts on each slot, without the server's inventory-wide count.
        int coins = box[Inventory.Coins];
        if (coins != 0) foreach (var slot in box.Layout) if (slot.Item == Inventory.Coins) coins -= slot.Held;
        return coins;
    }
    /// <summary>Pays from the bank first, then the acting player's backpack, or spends nothing if together they fall short.</summary>
    internal bool PayFromBankAndBackpack(int amount) {
        if (amount > SpendableBankCoins + SpendableBackpackCoins) return false;
        foreach (var t in S.Things.Of(ThingKind.Signpost)) if (t.Wages != null) amount -= t.Wages.Remove(Inventory.Coins, amount);
        return Pay(amount);
    }
    /// <summary>Town takes any packed crate that holds something; goods it does not buy go as donations.</summary>
    public static bool CanSell(string item) => IsPacked(item);
    private bool TownBuys(string item) => Data.Market.Sells.ContainsKey(item);
    /// <summary>The sale price as last reported from Town; it goes stale until someone arrives with news.</summary>
    public float KnownPrice(string item) => S.Prices.TryGetValue(item, out float price) ? price : Data.Market.Goods[item].Price;
    public int PriceAge => Day - (int)(S.PricesTime / Data.DaySeconds) - 1;
    private void UpdatePrices() {
        S.Prices = Data.Market.Sells.Keys.ToDictionary(item => item, item => UnitPrice(item, false)); S.PricesTime = S.Time;
    }
    private string? CartBlock(Thing sign) => !Near(sign) || sign.Kind != ThingKind.Signpost ? "Walk closer to the trading post." : S.Orders.Count >= Carts.Count ? "All three Town carts are busy." : null;
    /// <summary>Sends every acceptable crate in the market input on one cart; the coins come back into the market output.</summary>
    public bool Sell(Thing sign) {
        if (CartBlock(sign) is string blocked) { Say(blocked); return false; }
        if (Busy() || Forwarded(Verb.Sell, sign.Id)) return true;
        if (Ship(sign)) return true;
        Say(sign.Inventory.Count > 0 ? "Town only takes packed crates." : "Put a packed crate in the market first."); return false;
    }
    /// <summary>Sends the cart once every market slot holds a crate, for a post set to sell on its own.</summary>
    private void AutoSell(Thing sign) {
        if (sign.AutoSell && sign.Inventory.Room(AnyPacked) == 0 && S.Orders.Count < Carts.Count) Ship(sign);
    }
    /// <summary>Crates with goods that can still be sent to Town.</summary>
    internal int OutboundCrates(Thing sign) {
        int count = 0;
        foreach (string item in sign.Inventory.Items.Keys) if (CanSell(item)) count++;
        return count;
    }
    /// <summary>Sets whether the post sends the cart by itself once its market slots are full.</summary>
    public void SetAutoSell(Thing sign, bool on) {
        if (sign.Kind != ThingKind.Signpost || Busy() || Forwarded(Verb.AutoSell, sign.Id, count: on ? 1 : 0)) return;
        sign.AutoSell = on;
    }
    /// <summary>The goods packed in these crates of a box, added up by kind.</summary>
    public static Dictionary<string, int> Contents(Inventory box, IEnumerable<string> crates) {
        var goods = new Dictionary<string, int>();
        foreach (var crate in crates)
            if (box.Object(crate)?.Contents is Inventory packed) foreach (var (item, quantity) in packed.Items) goods[item] = goods.GetValueOrDefault(item) + quantity;
        return goods;
    }
    /// <summary>What a sale pays at the given unit prices: every unit of a good Town takes, plus the crates, which go with the goods.</summary>
    public float SaleValue(Dictionary<string, int> goods, int crates, Func<string, float> price) =>
        crates * Data.Market.CratePrice + goods.Where(p => TownBuys(p.Key)).Sum(p => p.Value * price(p.Key));
    /// <summary>
    /// Sends the post's crates on a cart.
    /// An empty crate, left once the firebugs packed in it have died, goes along as a donation and pays nothing.
    /// </summary>
    private bool Ship(Thing sign) {
        var crates = sign.Inventory.Items.Keys.Where(CanSell).ToList();
        int empty = sign.Inventory["crate"];
        if (crates.Count == 0 && empty == 0) return false;
        var goods = Contents(sign.Inventory, crates);
        if (empty > 0) { goods["crate"] = goods.GetValueOrDefault("crate") + empty; sign.Inventory.Remove("crate", empty); }
        // The whole sale is paid at the pre-sale price, so selling in bulk loses nothing; demand drops after it.
        float price = SaleValue(goods, crates.Count, item => UnitPrice(item, false));
        foreach (var (item, quantity) in goods) if (TownBuys(item)) S.Demand[item] = Math.Max(.25f, Demand(item) - quantity * DemandStep(item));
        var cargo = new Inventory { Slots = crates.Count + Math.Min(empty, 1) };
        if (empty > 0) cargo.Add(Crate, empty);
        foreach (var crate in crates) if (sign.Inventory.TakeObject(crate) is Item sold) cargo.Add(sold);
        // Coins are whole: sales round down and purchases round up, so a round trip never profits.
        S.Orders.Add(new TradeOrder { Goods = goods, Value = MathF.Floor(price), Signpost = sign.Id, Crates = crates.Count + empty, Cargo = cargo, Pos = sign.Pos + Carts.Stand });
        Say($"Goods sent: {string.Join(", ", GoodsByKind(goods).Select(p => $"{Data.Name(p.Key)} x {p.Value}"))}."); return true;
    }
    internal string Goods(IEnumerable<KeyValuePair<string, int>> goods) => string.Join(", ", GoodsByKind(goods).Select(p => $"{p.Value} {Data.Name(p.Key)}"));
    /// <summary>Counts individual lanterns together, and shotguns, when describing a load, without changing the items it contains.</summary>
    private static IEnumerable<KeyValuePair<string, int>> GoodsByKind(IEnumerable<KeyValuePair<string, int>> goods) {
        var objects = new int[Item.Keyed.Length];
        foreach (var pair in goods) {
            int kind = Item.IsKey(pair.Key) ? Array.IndexOf(Item.Keyed, Item.KindOf(pair.Key)) : -1;
            if (kind >= 0) objects[kind] += pair.Value;
            else yield return pair;
        }
        for (int kind = 0; kind < objects.Length; kind++) if (objects[kind] > 0) yield return new(Item.Keyed[kind], objects[kind]);
    }
    /// <summary>Whether Town sells this item now, after any goal for its schematic listing has been revealed.</summary>
    public bool CanBuy(string item) => Data.Market.Goods.TryGetValue(item, out var trade) && trade.Buys.HasValue
        && (trade.SchematicGoal is not GoalId goal || Goals.Status(goal) != GoalStatus.Hidden);

    /// <summary>Orders <paramref name="lots"/> purchases of an item Town sells, each loose or in a crate according to its lot size.</summary>
    public bool Buy(Thing sign, string item, int lots) {
        if (lots <= 0 || !CanBuy(item)) return false;
        if (CartBlock(sign) is string blocked) { Say(blocked); return false; }
        if (Busy() || Forwarded(Verb.Buy, sign.Id, item: item, count: lots)) return false;
        int pricePerLot = LotPrice(item);
        int lot = Lot(item);
        if (lots > Coins / pricePerLot || lots > int.MaxValue / lot || !Pay(pricePerLot * lots)) {
            Say("Not enough coins in your backpack."); return false;
        }
        int price = pricePerLot * lots, units = lot * lots;
        Play("buy_coins", sign.Pos);
        S.Orders.Add(new TradeOrder { Goods = new() { [item] = units }, Buying = true, Value = price, Signpost = sign.Id, Crates = lot > 1 ? lots : 0, Pos = sign.Pos + Carts.Stand });
        Say($"Ordered {(lot > 1 ? $"{lots} {(lots == 1 ? "crate" : "crates")} of " : "")}{units} {Data.Name(item)} for {price} coins."); return true;
    }
    // ---------- Crates ----------
    /// <summary>An empty crate, a plain item; a crate holding goods is an <see cref="Item"/> object found by its key, such as <c>crate#17</c>.</summary>
    public const string Crate = "crate";
    /// <summary>A packed crate's key as a check of room sees it: one takes a cell of its own, and both of a worker's arms.</summary>
    internal static readonly string AnyPacked = Item.KeyOf(Crate, 0);
    /// <summary>What filter entries for packed crates start with: <see cref="CrateOf"/> a good, or <see cref="MixedCrate"/>.</summary>
    public const string PackedPrefix = "crate_";
    public static bool IsCrate(string item) => item == Crate || IsPacked(item);
    /// <summary>Whether an item is a packed crate, one with goods in it.</summary>
    public static bool IsPacked(string item) => Item.IsKey(item) && Item.IsKind(item, Crate);
    /// <summary>Whether an item or filter entry is a crate, empty or packed, going into a placed crate: no worker carries one there and no filter names one.</summary>
    public static bool Nests(Thing t, string item) => t.Kind == ThingKind.Crate && (IsCrate(item) || item.StartsWith(PackedPrefix, StringComparison.Ordinal));
    /// <summary>The number in a packed crate's key, or 0 for any other item.</summary>
    public static int PackedId(string item) => IsPacked(item) ? Item.IdOf(item) : 0;
    /// <summary>The filter entry that stands for any packed crate of one good, such as <c>crate_bread</c>.</summary>
    public static string CrateOf(string item) => PackedPrefix + item;
    /// <summary>The filter entry that stands for any packed crate of mixed goods; only a pile's filter names it.</summary>
    public const string MixedCrate = PackedPrefix;
    /// <summary>The one good a packed crate holds, the empty string for mixed goods, or null for anything but a packed crate.</summary>
    internal static string? PackedGood(Item? unit) => unit?.Kind == Crate ? unit.SoleKind() : null;
    /// <summary>Whether a filter entry from <see cref="CrateOf"/> or <see cref="MixedCrate"/> stands for crates of this good, compared without building the entry.</summary>
    internal static bool NamesCrateOf(string entry, string good) =>
        entry.Length == PackedPrefix.Length + good.Length && entry.StartsWith(PackedPrefix, StringComparison.Ordinal) && entry.EndsWith(good, StringComparison.Ordinal);
    /// <summary>The filter entry that stands for a bottle, bucket or barrel holding a liquid at any fill, such as <c>steel_bucket+fresh_water</c>.</summary>
    public static string HoldingOf(string container, string liquid) => container + HoldingMark + liquid;
    private const char HoldingMark = '+';
    /// <summary>The container and liquid an entry from <see cref="HoldingOf"/> names, or null for any other entry.</summary>
    public (string Container, string Liquid)? HoldingIn(string entry) {
        int at = entry.IndexOf(HoldingMark);
        if (at <= 0) return null;
        string container = entry[..at], liquid = entry[(at + 1)..];
        return IsContainer(container) && Data.VesselFor(liquid) != null ? (container, liquid) : null;
    }
    /// <summary>Whether an item id is a bottle, bucket or barrel, which holds a liquid as an object and is plain when empty.</summary>
    public static bool IsContainer(string kind) => kind != Crate && Item.IsHolder(kind);
    /// <summary>The container an object is and the liquid it holds, for a bottle, bucket or barrel holding some; null for anything else.</summary>
    internal static (string Container, string Liquid)? Holding(Item? unit) =>
        unit != null && IsContainer(unit.Kind) && Vessels.LiquidIn(unit) is string liquid ? (unit.Kind, liquid) : null;
    /// <summary>Whether a filter entry from <see cref="HoldingOf"/> stands for this container holding this liquid, compared without building the entry.</summary>
    internal static bool NamesHolding(string entry, string container, string liquid) =>
        entry.Length == container.Length + 1 + liquid.Length && entry[container.Length] == HoldingMark
        && entry.StartsWith(container, StringComparison.Ordinal) && entry.EndsWith(liquid, StringComparison.Ordinal);
    /// <summary>Whether storage takes a container holding the liquid an entry from <see cref="HoldingOf"/> names, such as compost a bottle of jam.</summary>
    public bool HoldsHolding(Thing t, string entry) =>
        HoldingIn(entry) is var (container, liquid) && FullVessel(container, liquid) is { } full && Holds(t, full.Key, full) && !Nests(t, container);
    /// <summary>Every <see cref="HoldingOf"/> entry: each bottle and bucket with each liquid it can hold, and barrels with every liquid.</summary>
    public List<string> HoldingEntries => holdingEntries ??= Data.Vessels.Select(v => HoldingOf(v.Empty, v.Liquid))
        .Concat(Data.Vessels.Select(v => v.Liquid).Distinct().Select(liquid => HoldingOf(Barrel.Item, liquid))).Distinct().ToList();
    private List<string>? holdingEntries;
    /// <summary>The good a filter entry from <see cref="CrateOf"/> asks crates of, or null for any other entry.</summary>
    public string? CrateGood(string entry) => entry.StartsWith(PackedPrefix) && Data.Items.ContainsKey(entry[PackedPrefix.Length..]) ? entry[PackedPrefix.Length..] : null;
    /// <summary>
    /// What a pile's filter names for an item: the kind of crate for a packed crate, the kind of an object such as a lantern or a
    /// filled bucket, or the item itself, a <see cref="CrateOf"/> entry included.
    /// </summary>
    /// <param name="unit">The object the item's key finds, for a packed crate.</param>
    public string PileEntry(string item, Item? unit = null) => Item.KindOf(FilterEntry(item, unit));
    /// <summary>The <see cref="PileEntry"/> a pile's filter names, or null while it names none.</summary>
    public string? PileFilter(Thing pile) {
        foreach (string item in pile.Inventory.InputFilter) return PileEntry(item);
        return null;
    }
    /// <summary>Whether a pile is a plain one, whose filter names one resource, rather than compost.</summary>
    public static bool IsPlainPile(Thing t) => t.Kind == ThingKind.Pile && !t.Compost;
    public static bool IsSingleResourceStore(Thing t) => IsPlainPile(t) || t.Kind == ThingKind.Barrel;
    /// <summary>The filter entry an item stands under: the kind of crate for a packed crate, or the item itself.</summary>
    /// <param name="unit">The object the item's key finds, for a packed crate.</param>
    public static string FilterEntry(string item, Item? unit) =>
        PackedGood(unit) is string good ? good == "" ? MixedCrate : CrateOf(good) : Holding(unit) is var (container, liquid) ? HoldingOf(container, liquid) : item;
    /// <summary>What a filter entry names: an item, a crate of a good, or a crate of mixed goods.</summary>
    public string FilterName(string entry) => entry == Inventory.Everything ? "Everything" : entry == MixedCrate ? "Mixed crate" : CrateGood(entry) is string good ? Phrase("Crate of ", Lower(Data.Name(good)))
        : HoldingIn(entry) is var (container, liquid) ? Phrase(Data.NameOnMap(container), " of ", Lower(Data.Name(liquid)))
        : IsContainer(entry) && !Data.Name(entry).StartsWith("Empty", StringComparison.Ordinal) ? Phrase("Empty ", Lower(Data.Name(entry))) : Data.Name(entry);
    /// <summary>
    /// The goods in a packed crate, wherever in the world it is, or null for anything else.
    /// It looks through every box, so code that knows the box holding the crate asks that box instead.
    /// </summary>
    public Inventory? Packed(string item) => IsPacked(item) ? FindObject(item)?.Contents : null;
    /// <summary>The filter entry a packed crate stands under, wherever in the world it is, or the item itself.</summary>
    public string FilterEntryOf(string item) => FilterEntry(item, FindObject(item));
    /// <summary>The object a key finds, looked for in every box, the acting player's backpack first.</summary>
    private Item? FindObject(string item) {
        if (!Item.IsKey(item)) return null;
        if (S.Backpack.Object(item) is { } carried) return carried;
        foreach (var player in S.Players) if (player.Backpack.Object(item) is { } unit) return unit;
        foreach (var player in S.Absent.Values) if (player.Backpack.Object(item) is { } unit) return unit;
        foreach (var w in S.Workers) if ((w.Bag.Object(item) ?? w.ToolSlot.Object(item)) is { } unit) return unit;
        foreach (var t in S.Things) for (int i = 0; i < BoxCodes - 1; i++) if (Box(t, i)?.Object(item) is { } unit) return unit;
        return null;
    }
    /// <summary>A crate's contents, empty, with a new chest's filters: nothing in, everything out.</summary>
    public Inventory NewCrate() {
        var crate = new Inventory { Slots = Data.CrateCapacity, StackSize = Data.CrateCapacity, Capacity = Data.CrateCapacity };
        crate.GateNew();
        return crate;
    }
    /// <summary>A new packed crate holding these goods, for a box to take.</summary>
    internal Item Pack(Inventory contents) => new() { Kind = Crate, Id = S.NextId++, Contents = contents };
    /// <summary>An item's name, with what a packed crate holds.</summary>
    /// <param name="box">The box holding it, where an object such as a crate or a lantern keeps what it says of itself.</param>
    public string Describe(string item, Inventory? box = null) => Describe(item, box?.Object(item));
    /// <summary>An item's name, with what a packed crate holds.</summary>
    /// <param name="unit">The object the item's key finds in its box, which keeps what it says of itself.</param>
    public string Describe(string item, Item? unit) {
        if (IsPacked(item) && (unit?.Contents ?? Packed(item)) is Inventory contents) return $"{Data.Name(Crate)} of {Goods(contents.Items)}";
        if (Lanterns.IsItem(item)) return Lanterns.Name(Lanterns.BugCount(unit));
        if (Shotguns.Is(item) && unit != null) return Shotguns.Name(Data, unit);
        if (Vessels.LiquidIn(unit) is string liquid)
            return Barrel.Is(item) ? Barrel.Name(Vessels.LitersIn(unit), liquid, Data) : Data.VesselOf(item, liquid)?.Name(Vessels.LitersIn(unit), Data) ?? Data.Name(item);
        return Data.Name(item);
    }
    /// <summary>An item's name for a status line, made once: a vessel's with its fill, otherwise its kind's, a packed crate's included.</summary>
    internal string NameIn(Inventory box, string item) =>
        Holding(box.Object(item)) != null ? Describe(item, box) : Data.Name(item);
    /// <summary>The packed crate with this number in the acting player's backpack, or null once it has gone or been emptied.</summary>
    public string? CarriedCrate(int id) {
        if (id == 0) return null;
        foreach (var pair in S.Backpack.Items) if (PackedId(pair.Key) == id) return pair.Key;
        return null;
    }
    /// <summary>
    /// Moves items between a packed crate in the backpack and the backpack itself; the crate keeps its number.
    /// An emptied crate becomes a plain empty crate.
    /// </summary>
    public int MoveInCrate(int id, string item, int quantity, bool packing) {
        if (Downed) return 0;
        if (packing && Barrel.Is(item)) { Say("Barrel does not fit in wood crate."); return 0; }
        if (packing && IsCrate(item)) { Say("Never put a crate in a crate."); return 0; }
        if (id == 0) return packing ? PackEmptyCrate(item, quantity) : 0;
        if (CarriedCrate(id) is not string crate || S.Backpack.Object(crate)?.Contents is not Inventory contents) return 0;
        if (Busy() || Forwarded(Verb.MoveInCrate, id, packing ? 1 : 0, item, quantity)) return 0;
        int moved = packing ? S.Backpack.TransferTo(contents, item, quantity) : contents.TransferTo(S.Backpack, item, quantity);
        if (moved == 0) { Say(packing ? "The crate is full." : "Your backpack is full."); return 0; }
        S.Backpack.Unpack(crate);
        return moved;
    }
    /// <summary>Packs goods from the backpack into one of its empty crates, which becomes a packed crate; what <see cref="MoveInCrate"/> does with crate number 0.</summary>
    private int PackEmptyCrate(string item, int quantity) {
        if (S.Backpack[Crate] == 0) { Say("No empty crate in your backpack."); return 0; }
        if (Busy() || Forwarded(Verb.MoveInCrate, 0, 1, item, quantity)) return 0;
        var contents = NewCrate();
        int moved = S.Backpack.TransferTo(contents, item, quantity);
        if (moved == 0) return 0;
        S.Backpack.Remove(Crate, 1);
        if (S.Backpack.Add(Pack(contents))) return moved;
        S.Backpack.Add(Crate, 1); contents.TransferTo(S.Backpack, item, moved);
        Say("Your backpack is full.");
        return 0;
    }
    /// <summary>Puts a crate from the backpack, or the held crate, down, still holding whatever it was packed with.</summary>
    public Thing? PlaceCrate(string item, Vector2 p, float rotation = 0) {
        if (!IsCrate(item)) return null;
        if (Construction.PlacementBlock(ThingKind.Crate, p, item, rotation) is string blocked) { Say(blocked); return null; }
        if (Busy() || Forwarded(Verb.PlaceCrate, item: item, count: S.Backpack.PreferredSlot, at: p, rotation: rotation)) return null;
        // A crate put down from the held stack comes from wherever it is held, such as a chest; any other from the backpack.
        var source = MarkedSource ?? S.Backpack;
        Inventory? contents = null;
        if (IsPacked(item)) {
            if (source.TakeObject(item) is not { } unit) return null;
            contents = unit.Contents;
        } else if (source.Remove(Crate, 1) == 0) return null;
        var crate = Add(ThingKind.Crate, p, rotation: rotation); Settle(crate);
        if (contents != null) { ReleaseIn(contents); crate.Inventory = contents; }
        Play("close_chest", p); return crate;
    }
    /// <summary>Lifts a placed crate into the backpack; anything inside stays packed in it.</summary>
    public bool PickUpCrate(Thing crate) {
        if (crate.Kind != ThingKind.Crate || !Near(crate)) return false;
        bool empty = crate.Inventory.Count == 0;
        if (S.Backpack.Room(empty ? Crate : AnyPacked) == 0) { Say("Backpack full. Make room for the crate."); return false; }
        if (Busy() || Forwarded(Verb.PickUpCrate, crate.Id)) return true;
        if (HeldByOthers(crate)) return false;
        if (empty) S.Backpack.Add(Crate, 1); else S.Backpack.Add(Pack(crate.Inventory));
        S.Things.Remove(crate);
        Play("wood_rocks_inventory", crate.Pos); PlayerActed?.Invoke(ActorAction.PickUp, crate.Pos); return true;
    }
    // ---------- Crafting ----------
    /// <summary>Hand recipes for the personal crafting menu.</summary>
    public IEnumerable<string> HandRecipes => Data.Recipes.Where(p => p.Value.Hand).Select(p => p.Key);
    public Thing? PlaceBarrel(string item, Vector2 at, float rotation = 0) {
        if (!Barrel.Is(item)) return null;
        if (Construction.PlacementBlock(ThingKind.Barrel, at, item, rotation) is string blocked) { Say(blocked); return null; }
        if (Busy() || Forwarded(Verb.PlaceBarrel, item: item, count: S.Backpack.PreferredSlot, at: at, rotation: rotation)) return null;
        return barrels.Place(item, at, MarkedSource ?? S.Backpack, rotation);
    }

    /// <summary>A filled barrel's key as checks of room and of the one filled barrel a player carries see it.</summary>
    private static readonly string AnyFilledBarrel = Item.KeyOf(Barrel.Item, 0);
    private static string? CarryBarrelBlock(Inventory backpack, string item) =>
        Barrel.IsFilled(item) && Barrel.FilledIn(backpack) != null ? "You can only carry one filled barrel." : null;

    public bool PickUpBarrel(Thing barrel) {
        if (barrel.Kind != ThingKind.Barrel || !Near(barrel) || Find(barrel.Id) != barrel) return false;
        string liquid = Barrels.LiquidIn(barrel);
        int liters = barrel.Inventory[liquid];
        string item = liters > 0 ? AnyFilledBarrel : Barrel.Item;
        if (CarryBarrelBlock(S.Backpack, item) is string blocked) { Say(blocked); return false; }
        if (S.Backpack.Room(item) == 0) { Say("Backpack full. Make room for the barrel."); return false; }
        if (Busy() || Forwarded(Verb.PickUpBarrel, barrel.Id)) return true;
        if (HeldByOthers(barrel)) return false;
        if (liters > 0) S.Backpack.Add(Vessels.Holding(Barrel.Item, S.NextId++, Barrel.Capacity, liquid, liters));
        else S.Backpack.Add(Barrel.Item, 1);
        if (barrel.PlumbingSlot is Inventory plumbingSlot && plumbingSlot.Count > 0)
            Construction.GiveBack(new Dictionary<string, int> { [Plumbing.InstallMaterial] = plumbingSlot[Plumbing.InstallMaterial] }, barrel.Pos);
        S.Things.Remove(barrel);
        Play("wood_rocks_inventory", barrel.Pos);
        PlayerActed?.Invoke(ActorAction.PickUp, barrel.Pos);
        return true;
    }

    /// <summary>Pours into one barrel in the named backpack cell, or draws water into carried vessels.</summary>
    public int MoveInBarrel(string barrelItem, string item, int quantity, bool puttingIn, int barrelSlot = -1) {
        var backpack = S.Backpack;
        if (!Barrel.Is(barrelItem) || quantity <= 0) return 0;
        var held = backpack.Object(barrelItem);
        int before = Vessels.LitersIn(held);
        if (barrelSlot == -1) barrelSlot = backpack.Layout.FindIndex(cell => cell.Item == barrelItem && cell.Held == 0);
        if ((uint)barrelSlot >= (uint)Math.Min(backpack.Layout.Count, backpack.Slots)) return 0;
        var barrel = backpack.Layout[barrelSlot];
        if (barrel.Item != barrelItem || barrel.Held > 0) return 0;
        string? liquid = puttingIn ? Barrels.PouredLiquid(Data, item, backpack.Object(item)) : item;
        if (liquid == null || Data.VesselFor(liquid) == null) return 0;
        if (before > 0 && Barrel.LiquidOf(held) != liquid) {
            Say("Different liquids cannot share a barrel.");
            return 0;
        }
        if (puttingIn && before == 0) {
            if (CarryBarrelBlock(backpack, AnyFilledBarrel) is string blocked) { Say(blocked); return 0; }
            if (!backpack.RoomForRest(barrelSlot)) { Say("Make room in your backpack to fill a barrel."); return 0; }
        }
        if (Busy() || Forwarded(Verb.MoveInBarrel, Item.IdOf(barrelItem), puttingIn ? 1 : 0, item, quantity, new Vector2(backpack.PreferredSlot, barrelSlot))) return 0;
        var tank = Barrels.NewTank();
        tank.Add(liquid, before);
        if (puttingIn) {
            if (Data.VesselOf(item, liquid) is not VesselDef vessel) return 0;
            PourVessel(S.Backpack, item, tank, vessel, tank.Room(liquid));
        } else {
            if (FillBlock(tank, S.Backpack, item) is string dry) { Say(dry); return 0; }
            Carry(tank, S.Backpack, null, item, quantity);
        }
        int after = tank[liquid];
        if (before != after) {
            SetFill(backpack, barrelItem, liquid, after, barrelSlot);
        }
        if (before == after && puttingIn && tank.Room(liquid) == 0) Say("The barrel is full.");
        return Math.Abs(after - before);
    }

    private enum CraftRefusal { None, StationOnly, Busy, NoTool, NoInputs, QueueFull }
    /// <summary>The one place the hand-crafting rules live; <see cref="CanCraft"/> and <see cref="CraftBlock"/> both read it.</summary>
    private CraftRefusal CraftCheck(string recipe) {
        if (!Data.Recipes.TryGetValue(recipe, out var r) || !r.Hand) return CraftRefusal.StationOnly;
        if (Occupied) return CraftRefusal.Busy;
        if (r.Tool != "" && BestTool(r) == null) return CraftRefusal.NoTool;
        if (!S.Backpack.Has(r.Inputs)) return CraftRefusal.NoInputs;
        return Waiting(Crafting, recipe) >= MaxQueued ? CraftRefusal.QueueFull : CraftRefusal.None;
    }
    /// <summary>Whether a hand recipe can be queued now, without building the reason; the crafting page asks on every refresh.</summary>
    public bool CanCraft(string recipe) => CraftCheck(recipe) == CraftRefusal.None;
    /// <summary>Why a recipe cannot be queued from the backpack now, or null.</summary>
    public string? CraftBlock(string recipe) => CraftCheck(recipe) switch {
        CraftRefusal.StationOnly => "This can only be made at a station.",
        CraftRefusal.Busy => "You are busy.",
        CraftRefusal.NoTool => $"Needs a {Data.ToolName(Data.Recipes[recipe])} in your backpack.",
        CraftRefusal.NoInputs => $"Needs {Goods(Data.Recipes[recipe].Inputs)} in your backpack.",
        CraftRefusal.QueueFull => $"{MaxQueued} of these are already queued.",
        _ => null
    };
    /// <summary>Queues batches of a hand recipe while the backpack holds their inputs, which leave it now so they cannot be spent twice; false when none queued.</summary>
    public bool Craft(string recipe, int count = 1) {
        if (CraftBlock(recipe) is string blocked) { Say(blocked); return false; }
        if (Busy() || Forwarded(Verb.Craft, item: recipe, count: count)) return false;
        var inputs = Data.Recipes[recipe].Inputs;
        bool paysSulfur = recipe == Explosives.Powder && inputs.ContainsKey(SulfurDeposit.Item);
        for (int i = 0; i < count && CanCraft(recipe); i++) {
            S.Backpack.Spend(inputs);
            var (entry, added) = Requeue(S.Crafting, recipe, 1);
            if (paysSulfur) entry!.SulfurPaidBatches += added;
        }
        return true;
    }
    /// <summary>Takes up to <paramref name="count"/> waiting batches of a hand recipe off the queue and returns their inputs; the one being made stays.</summary>
    public void CancelCraft(string recipe, int count = 1) {
        if (count <= 0 || Waiting(Crafting, recipe) == 0 || Busy() || Forwarded(Verb.CancelCraft, item: recipe, count: count)) return;
        var (entry, removed) = Requeue(S.Crafting, recipe, -count);
        if (entry == null) return;
        // Cancel the newest waiting batches first. Earlier Black powder batches paid Coal and Saltpeter.
        int sulfurPaid = Math.Min(entry.SulfurPaidBatches, removed);
        entry.SulfurPaidBatches -= sulfurPaid;
        foreach (var (item, quantity) in Data.Recipes[recipe].Inputs) {
            int refund = recipe == Explosives.Powder && item == SulfurDeposit.Item ? sulfurPaid : removed;
            if (refund > 0) Give(item, quantity * refund);
        }
    }
    private void Give(string item, int quantity) {
        int left = quantity - S.Backpack.Add(item, quantity);
        if (left <= 0) return;
        var box = Deaths.RecoveryBox(Player); box.Inventory.Slots = left / box.Inventory.StackOf(item) + 1; box.Inventory.Add(item, left);
    }
    /// <summary>The hand recipe being made, else the first waiting, or null.</summary>
    private RecipeDef? NextCraft => S.Making != "" ? Data.Recipes[S.Making] : S.Crafting.Count > 0 ? Data.Recipes[S.Crafting[0].Recipe] : null;
    /// <summary>How fast hand crafting progresses: the carried tool's speed, or zero while its tool is missing or nothing is queued.</summary>
    public float CraftRate => NextCraft is not RecipeDef r || S.Actor.HeavyCarryId != 0 || Rescue.PatientOf(S.Actor) != null || SawingStation.HoldingEnd(S.Actor) || Downed || S.Actor.Shove.HasValue || Sleep.SleepingAt != 0 || S.Actor.PierShed != 0 || S.Actor.BoatId != 0 || Workshops.Building(S.Actor) ? 0 : r.Tool != "" ? BestTool(r) is string held ? Speed(held) : 0 : 1;
    /// <summary>Seconds a player stands still before hand crafting goes on, so walking never crafts between steps.</summary>
    public const float CraftSettle = .25f;
    private void CraftTick(float dt) {
        float rate = CraftRate;
        if (rate <= 0 || playerBusy || S.Actor.Still < CraftSettle) return;
        // Work starts on the first waiting recipe, which then leaves the queue and can no longer be taken off.
        if (S.Making == "") {
            var entry = S.Crafting[0];
            S.Making = entry.Recipe;
            Requeue(S.Crafting, S.Making, -1);
            entry.SulfurPaidBatches = Math.Min(entry.SulfurPaidBatches, entry.Count);
            S.CraftTime = 0;
        }
        var r = Data.Recipes[S.Making];
        S.CraftTime = Math.Min(r.Seconds, S.CraftTime + dt * rate);
        // A full backpack holds the finished item back rather than losing it.
        if (S.CraftTime < r.Seconds || S.Backpack.Room(r.Output) < r.Amount) return;
        S.Backpack.Add(r.Output, r.Amount); S.Making = ""; S.CraftTime = 0;
        S.Milestones.Add(r.Output); Play(Sounds.ForItem(r.Output), Player);
    }
    /// <summary>The tool slots a station has, each with the tool it takes; none for anything that is not a building.</summary>
    public ToolSlotRule[] SlotRules(ThingKind kind) => Data.Buildings.TryGetValue(kind, out var building) ? building.ToolSlots : [];
    /// <summary>The tool of a kind slotted in a station, or null when its slot is empty or holds a tool below <paramref name="tier"/>.</summary>
    public string? BenchTool(Thing bench, string tool, int tier = 0, int maxTier = int.MaxValue) {
        if (bench.Tools == null) return null;
        return Data.FixedTool(bench.Kind, tool) is string item ? (bench.Tools[item] == 1 ? item : null)
            : BestTool(tool, bench.Tools, tier, requireFree: false, maxTier);
    }
    /// <summary>The tool slotted in a station that a recipe can be made with, or null.</summary>
    public string? BenchTool(Thing bench, RecipeDef r) => BenchTool(bench, r.Tool, r.Tier, r.MaxTier);
    /// <summary>
    /// Why a station's tool slots will not take an item: no slot takes it, or the slot that does already holds a tool;
    /// null when it goes in.
    /// </summary>
    public string? SlotBlock(Thing station, string item) {
        var def = Data.Items.GetValueOrDefault(item);
        var slots = SlotRules(station.Kind);
        int at = def == null ? -1 : Array.FindIndex(slots, slot => slot.Takes(item, def));
        if (at < 0) {
            if (slots is [{ Item: string accepted } fixedSlot])
                return $"The {fixedSlot.Tool} slot takes {A(Lower(Data.Name(accepted)))}.";
            return $"The {Lower(Data.Name(station.Kind))} has slots for {Listed(slots.Select(slot => A(Data.ToolName(slot.Tool, slot.Tier))).ToList(), "and")}.";
        }
        string tool = slots[at].Tool;
        if (BenchTool(station, tool) == null) return null;
        string fitted = slots[at].Item == null ? tool : Lower(Data.Name(item));
        return $"The {tool} slot is taken. Take that {fitted} out first.";
    }
    /// <summary>
    /// Puts a tool from the backpack into the station's empty slot for its kind, when <see cref="SlotBlock"/> allows it.
    /// A tool too plain for its kind's slot just stays in the backpack, with nothing said.
    /// </summary>
    public bool SlotTool(Thing bench, string item) {
        if (bench.Tools == null || !Reaches(bench)) { Say($"Walk closer to the {Lower(Data.Name(bench.Kind))}."); return false; }
        if (Data.Items.GetValueOrDefault(item) is ItemDef def && Array.Exists(SlotRules(bench.Kind), slot => slot.Matches(item, def) && !slot.Takes(item, def))) return false;
        if (SlotBlock(bench, item) is string block) { Say(block); return false; }
        if (Busy() || Forwarded(Verb.SlotTool, bench.Id, item: item)) return false;
        return S.Backpack.TransferTo(bench.Tools, item, 1) == 1;
    }
    public void UnslotTool(Thing bench, string item) {
        if (bench.Tools == null || !Reaches(bench)) { Say($"Walk closer to the {Data.Name(bench.Kind).ToLowerInvariant()}."); return; }
        if (Busy() || Forwarded(Verb.UnslotTool, bench.Id, item: item)) return;
        if (bench.Tools.TransferTo(S.Backpack, item, 1) == 0 && bench.Tools[item] > 0) Say("Backpack full.");
    }
    public string? FetchBlock(Thing sign) {
        bool assigned = false, available = false, paid = false;
        foreach (var w in S.Workers) {
            if (!HasDuty(w, sign.Id, JobKind.Deliveries)) continue;
            assigned = true;
            if (w.OnMedicalLeave) continue;
            available = true;
            paid |= w.WageDebt <= 0;
        }
        if (!assigned) return "No worker assigned.";
        if (Dusk) return "Your workers have signed out until morning.";
        if (Lunch) return "Your workers are at lunch.";
        if (!available) return "The assigned worker is on medical leave.";
        foreach (var w in S.Workers) if (!w.OnMedicalLeave && HasDuty(w, sign.Id, JobKind.Deliveries) && w.Errand != PriceErrand.None) return Phrase(w.Name, " is already on the way.");
        return paid ? null : "The assigned worker is on strike.";
    }
    /// <summary>Sends the post's worker to Town; the price sheet refreshes when they return.</summary>
    public bool FetchPrices(Thing sign) {
        if (FetchBlock(sign) is string blocked) { Say(blocked); return false; }
        if (Busy() || Forwarded(Verb.FetchPrices, sign.Id)) return false;
        var w = S.Workers.First(w => !w.OnMedicalLeave && HasDuty(w, sign.Id, JobKind.Deliveries) && w.WageDebt <= 0);
        // One still in Town, such as a new hire waiting for the ferry, brings the prices when they come.
        w.Assignment = sign.Id; w.Errand = w.Passage == Passage.Town ? PriceErrand.Returning : PriceErrand.Going;
        Say($"{w.Name} set off to Town for fresh prices."); return true;
    }
    private static readonly string[] WorkerNames = {
        "Rowan", "Hazel", "Milo", "Fern", "Jasper", "Willow", "Clover", "Ash", "Bramble", "Linden", "Sorrel", "Tansy", "Alder", "Juniper",
        "Basil", "Briar", "Cedar", "Dahlia", "Elm", "Flint", "Heath", "Iris", "Laurel", "Moss", "Nettle", "Oakley", "Pip", "Quill",
        "Reed", "Sage", "Thistle", "Wren", "Yarrow", "Birch", "Cress", "Marigold", "Rue", "Teasel", "Holly", "Bryony" };
    public Worker? Hire(Thing sign, WorkerTier tier = WorkerTier.Base) {
        if (!Near(sign) || sign.Kind != ThingKind.Signpost || !Data.HireOffers.TryGetValue(tier, out var offer) || Busy()
            || Forwarded(Verb.Hire, sign.Id, (int)tier)) return null;
        if (S.Workers.Count >= MaxWorkers) { Say("The POC supports forty workers."); return null; }
        // Hiring is paid from the bank first, like wages.
        if (!PayFromBankAndBackpack(offer.Upfront)) { Say($"This offer needs {offer.Upfront:0} coins up front from the bank or your backpack."); return null; }
        string name = WorkerNames.FirstOrDefault(n => S.Workers.All(w => w.Name != n)) ?? "Neighbor";
        // A new worker starts in Town and comes on the next ferry: at once by day, at dawn otherwise.
        var w = new Worker { Id = S.NextId++, Name = name, Tier = tier, Pos = sign.Pos + new Vector2(1, 0), Wage = offer.Wage, Passage = Passage.Town };
        S.Workers.Add(w); Play("hire_sign", sign.Pos);
        Say(Dusk ? $"New worker {name} comes on the morning ferry." : $"New worker {name} is coming on the ferry.");
        Made?.Invoke(S.Actor.Id, w.Id); return w;
    }
    /// <summary>Counts workers assigned to a particular job at a place.</summary>
    private int Crew(Thing t, JobKind job) {
        int crew = 0;
        foreach (var w in S.Workers) if (HasDuty(w, t.Id, job)) crew++;
        return crew;
    }
    /// <summary>The place a worker's job is at: the place itself, or for a gather job whose spot is gone, a stand-in of its kind.</summary>
    public Thing? DutyPlace(Worker w, int place) {
        if (Find(place) is Thing t) return t;
        foreach (var d in w.Duties) if (d.Thing == place && d.Kind is ThingKind kind) return new Thing { Id = place, Kind = kind };
        return null;
    }
    private void Started(Worker w, Thing? target) {
        // Reassigning calls off a price errand: one already on the ferry rides back without the prices.
        w.Assignment = target?.Id ?? 0; w.Errand = PriceErrand.None; w.WorkState = WorkerWorkState.Idle; w.DrainingLiquid = null;
        w.Destination = 0; w.Timer = 0; w.Status = target == null ? "Available" : "Starting work";
    }
    public bool Fire(Worker w) {
        if (Busy()) return false;
        if (w.FishingTrip != null) {
            Say("Remove Net fishing and wait for the worker to step ashore before dismissing them.");
            return false;
        }
        if (Forwarded(Verb.Fire, other: w.Id)) return true;
        RemoveWorker(w, leavesItems: true);
        Say($"{w.Name} has left. Carried items were left in a recovery box.");
        return true;
    }

    /// <summary>Damages a worker struck by a player and reports a fatal hit as friendly fire.</summary>
    internal void HurtByPlayer(Worker w, float damage, Wound wound = Wound.None) {
        DamageWorker(w, damage, Player, true, wound);
        if (w.Health <= 0) SayToAll($"{w.Name} was killed by friendly fire.");
    }

    /// <summary>Damages a worker and leaves a body and their belongings on a fatal injury.</summary>
    internal void DamageWorker(Worker w, float damage, Vector2 from, bool blood, Wound wound, float? hitHeight = null, bool show = true) {
        // The two-hand wound is the player's shotgun misfire pose.
        if (wound == Wound.BothHands) wound = Wound.None;
        float health = w.Health;
        w.HealthLost = Math.Min(Worker.FullHealth, w.HealthLost + damage);
        float height = w.WorkState is WorkerWorkState.Resting or WorkerWorkState.Perching ? .76f : 1.07f;
        if (show || w.Health <= 0) ReportCombatImpact(CombatantKind.Worker, w.Id, w.Pos, hitHeight ?? height, null, from, health, w.Health, wound: wound, blood: blood);
        if (w.Health > 0) return;
        var corpse = CombatCorpses.Leave(w, FallAway(from, w.Pos), wound);
        if (GeologicalSurveys.Visit.Geologist == w) { GeologicalSurveys.Died(w); return; }
        RemoveWorker(w, leavesItems: true, corpseId: corpse.Id, boxAt: wound == Wound.Crushed ? TreeFalls.BoxSpot(w.Pos, w.Pos - from) : null);
        ToolsChanged();
    }

    private void RemoveWorker(Worker w, bool leavesItems, int corpseId = 0, Vector2? boxAt = null) {
        Rescue.Release(w);
        BoatFishing.StopBoat(w);
        ReleaseIn(w.Bag); ReleaseIn(w.ToolSlot);
        if (leavesItems && (w.Bag.Count > 0 || w.Tool != "")) {
            // What a dismissed worker in Town, aboard a ferry or wading to one carried is left by the nearest trading post
            // instead of out at sea. A killed worker's box stays with the body.
            bool atSea = corpseId == 0 && (w.Passage == Passage.Town || !CanStand(w.Pos));
            var box = Add(ThingKind.Grave, atSea ? Nearest(ThingKind.Signpost, Player)?.Pos + Vector2.One ?? Terrain.Spawn : boxAt ?? w.Pos);
            box.TunnelStone = w.TunnelStone;
            box.HumanCorpseId = corpseId;
            box.Inventory = w.Bag;
            box.Inventory.CarriedBy = Inventory.Carrier.None;
            box.Inventory.Capacity = 0;
            box.Inventory.Slots = box.Inventory.UsedSlots + 1;
            if (w.Tool != "") w.ToolSlot.TransferTo(box.Inventory, w.Tool, 1);
        }
        S.Workers.Remove(w);
    }
    /// <summary>A worker is gone for good. Only a tunnel rubble load stays behind for another worker.</summary>
    internal void Lose(Worker w) {
        if (GeologicalSurveys.Visit.Geologist == w) { GeologicalSurveys.Died(w); return; }
        BoatFishing.StopBoat(w);
        ReleaseIn(w.Bag); ReleaseIn(w.ToolSlot);
        if (w.TunnelStone && w.Bag["stone"] > 0) {
            var box = Add(ThingKind.Grave, w.Pos);
            box.TunnelStone = true;
            w.Bag.TransferTo(box.Inventory, "stone", Worker.BagStack);
        }
        S.Workers.Remove(w);
        ToolsChanged();
    }
    private enum HoldRefusal { None, NotUsed, ToolsOnly, FilledTool, CompostOnly, OtherResource, FarmOnly, PackerOnly, SellOnly, WoodOnly, Barrel, LiquidOnly, BarrelOnly, TreeWaterOnly, TreeNoWater, AcornsOnly, TunnelSupplyOnly }
    /// <summary>A station holds by hand only what its recipe uses or makes, a tool station tools, buckets and bottles, a pile one resource, compost what rots and a campfire wood.</summary>
    private HoldRefusal HoldCheck(Thing t, string item, Item? unit) => t.Kind switch {
        ThingKind.Tree => TreePlanting.NeedsWater(t)
            ? (Barrels.CanPourWater(Data, item, unit) ? HoldRefusal.None : HoldRefusal.TreeWaterOnly) : HoldRefusal.TreeNoWater,
        ThingKind.Hole when item != TreePlanting.Acorn => HoldRefusal.AcornsOnly,
        ThingKind.Tunnel => Tunnel.Need(t, PoursInto(t, t.Inventory, item, unit)?.Liquid ?? item) > 0
            ? HoldRefusal.None : HoldRefusal.TunnelSupplyOnly,
        ThingKind.Hut when Barrel.Is(item) && Barrel.LiquidOf(unit) == Water.Liquid || PoursInto(t, t.Inventory, item, unit) != null => HoldRefusal.None,
        // A station's output slot takes back the barrels it makes; nothing else but a pile holds one.
        _ when Barrel.Is(item) && !(IsStation(t.Kind) && SlotsTake(t, item)) && (t.Kind != ThingKind.Pile || t.Compost) => HoldRefusal.Barrel,
        ThingKind.Barrel when Barrels.Accepts(Data, t, item, unit) => HoldRefusal.None,
        ThingKind.Barrel => HoldRefusal.LiquidOnly,
        ThingKind.Hut => HoldRefusal.BarrelOnly,
        ThingKind.Toolstation when ToolKind(item) == "" => HoldRefusal.ToolsOnly,
        ThingKind.Toolstation when Holding(unit) != null => HoldRefusal.FilledTool,
        _ when IsStation(t.Kind) && !SlotsTake(t, item) => HoldRefusal.NotUsed,
        ThingKind.Pile when t.Compost && !Compostable(item, unit) && item != "fertilizer" => HoldRefusal.CompostOnly,
        ThingKind.Pile when !t.Compost && !PileTakes(t.Inventory, item, unit) => HoldRefusal.OtherResource,
        ThingKind.Farm when !Farms.Crop(t).Sow.ContainsKey(item) && !Barrels.CanPourWater(Data, item, unit) => HoldRefusal.FarmOnly,
        ThingKind.Packer when item != "crate" && !Item.IsKind(item, t.Packs) => HoldRefusal.PackerOnly,
        ThingKind.Signpost when !CanSell(item) => HoldRefusal.SellOnly,
        ThingKind.Campfire when item != "wood" => HoldRefusal.WoodOnly,
        _ => HoldRefusal.None
    };
    /// <summary>Whether storage takes an item, without building the reason; workers ask on every tick.</summary>
    /// <param name="unit">The object the item's key finds in the box it comes from, such as a packed crate; without it, a key's object is looked for in every box.</param>
    public bool Holds(Thing t, string item, Item? unit = null) => HoldCheck(t, item, unit ?? FindObject(item)) == HoldRefusal.None;
    /// <summary>Whether a box's input filter lets in an item, a packed crate judged by its goods wherever it is.</summary>
    public bool Accepts(Thing t, string item) => t.Inventory.Accepts(item, FindObject(item));
    /// <summary>Why storage will not take an item, or null.</summary>
    public string? HoldBlock(Thing t, string item) => HoldCheck(t, item, FindObject(item)) switch {
        HoldRefusal.Barrel => $"Barrel does not fit in {Lower(Data.Name(t.Kind))}.",
        HoldRefusal.LiquidOnly => "A barrel can hold only one liquid at a time.",
        HoldRefusal.BarrelOnly => "The cabin slot only holds a steel barrel.",
        HoldRefusal.TreeWaterOnly => "Pour water from a filled bottle or bucket.",
        HoldRefusal.TreeNoWater => "There is nowhere to put that here.",
        HoldRefusal.AcornsOnly => "The hole only takes acorns.",
        HoldRefusal.TunnelSupplyOnly => "The tunnel does not need this supply now.",
        HoldRefusal.ToolsOnly => "The tool station only holds tools, buckets and bottles.",
        HoldRefusal.FilledTool => "The tool station only holds empty buckets and bottles.",
        HoldRefusal.NotUsed => NotUsedHere(item),
        HoldRefusal.CompostOnly => "The compost takes leaves, grass, Organic waste and food.",
        HoldRefusal.OtherResource => Phrase("This is ", A(PileName(t)!), " pile."),
        HoldRefusal.PackerOnly => t.Packs == "" ? "Choose what to pack first." : $"The packing station takes {Data.Name(t.Packs).ToLowerInvariant()} and empty crates.",
        HoldRefusal.SellOnly => "Town only takes packed crates.",
        HoldRefusal.WoodOnly => "The campfire burns only wood.",
        HoldRefusal.FarmOnly => $"A farm plot takes {string.Join(" and ", Farms.Crop(t).Sow.Keys.Select(Data.Name)).ToLowerInvariant()}, and water.",
        _ => null
    };
    /// <summary>Whether a pile takes an item: what its filter names, or with no filter yet, what it holds or anything while empty.</summary>
    private bool PileTakes(Inventory pile, string item, Item? unit) {
        if (pile.InputFilter.Count > 0) return pile.Wants(item, unit);
        return pile.First() is not string held || PileEntry(held, pile.Object(held)) == PileEntry(item, unit);
    }
    private readonly Dictionary<string, string> pileNames = new();
    /// <summary>The resource a plain pile is for, in lower case, as its filter names it or, until the next tick sets the filter, as it holds it.</summary>
    public string? PileName(Thing pile) {
        var entry = PileFilter(pile) ?? (pile.Inventory.First() is string held ? PileEntry(held, pile.Inventory.Object(held)) : null);
        if (entry == null) return null;
        if (!pileNames.TryGetValue(entry, out var name)) pileNames[entry] = name = Lower(FilterName(entry));
        return name;
    }
    /// <summary>The title shared by the pile's panel and the label above it.</summary>
    internal string PileTitle(Thing pile) => pile.Compost ? "Compost" : PileName(pile) is string name ? Phrase("Pile · ", name) : "Pile";
    /// <summary>The first item in a box that rots in compost; ticks look, so it allocates nothing.</summary>
    private string FirstCompostable(Inventory box) {
        foreach (var (item, _) in box.Items) if (Compostable(item, box.Object(item))) return item;
        throw new InvalidOperationException("Compost turned with nothing in it that rots.");
    }
    /// <param name="unit">The object the item's key finds in its box, for a vessel holding something eaten, such as a bottle of jam.</param>
    public bool Compostable(string item, Item? unit = null) => item is "leaves" or "grass" or Farms.OrganicWaste || IsFood(item, unit);
    /// <summary>Turns a pile into compost or back; refused while it holds something the new use would not take.</summary>
    public bool SetCompost(Thing pile, bool on) {
        if (pile.Kind != ThingKind.Pile || pile.Compost == on) return false;
        if (pile.Inventory.Items.Count > (on ? 0 : 1)) { Say(on ? "Empty the pile before composting." : "Empty the compost down to one resource first."); return false; }
        if (on && pile.Inventory.InputFilter.Count > 0) { Say("Take the pile's filter off before composting."); return false; }
        if (Busy() || Forwarded(Verb.SetCompost, pile.Id, count: on ? 1 : 0)) return true;
        pile.Compost = on; pile.Progress = 0;
        // Compost starts out taking everything that rots and giving fertilizer; its filters are then the player's to change.
        pile.Inventory.InputFilter.Clear(); pile.Inventory.OutputFilter.Clear();
        if (on) {
            compostables ??= Data.Items.Keys.Where(id => Compostable(id)).Concat(Data.Vessels.Where(v => v.Hunger > 0).Select(v => HoldingOf(v.Empty, v.Liquid))).ToArray();
            foreach (var item in compostables) pile.Inventory.InputFilter.Add(item);
            pile.Inventory.OutputFilter.Add("fertilizer");
        }
        PileFilters(pile); return true;
    }
    private string[]? compostables;
    /// <summary>The first resource put in an unfiltered pile sets its filters, in and out; they then stay, emptied or not, until the player takes them off. Compost keeps the filters it was given.</summary>
    internal void PileFilters(Thing pile) {
        if (pile.Compost || pile.Inventory.InputFilter.Count > 0 || pile.Inventory.First() is not string item) return;
        SetPileFilter(pile, PileEntry(item, pile.Inventory.Object(item)));
    }
    /// <summary>Makes a pile's filters, in and out, name one <see cref="PileEntry"/>.</summary>
    private static void SetPileFilter(Thing thing, string entry) {
        var pile = thing.Inventory;
        pile.InputFilter.Clear(); pile.OutputFilter.Clear();
        pile.InputFilter.Add(entry); pile.OutputFilter.Add(entry);
        pile.Changed?.Invoke();
    }
    /// <summary>Compost turns 4 units of whatever it holds into 1 fertilizer each in-game hour.</summary>
    public const int CompostBatch = 4;
    private void CompostTick(Thing pile, float dt) {
        int rotting = 0;
        foreach (var slot in pile.Inventory.Layout) if (slot.Item != "" && Compostable(slot.Item, slot.Units?[0])) rotting += slot.Count;
        if (rotting < CompostBatch || pile.Inventory.Room("fertilizer") == 0) { pile.Progress = 0; return; }
        // Like a station, compost holding a stack a player picked up makes nothing until it is let go of.
        if (HeldAt(pile)) return;
        pile.Progress += dt;
        if (pile.Progress < Data.HourSeconds) return;
        pile.Progress = 0;
        for (int left = CompostBatch; left > 0;) left -= SpendContents(pile.Inventory, FirstCompostable(pile.Inventory), left);
        pile.Inventory.Add("fertilizer", 1); Got("fertilizer");
    }
    // Only chests, piles and placed crates take part in automation; recovery boxes hold the player's or a dismissed worker's belongings.
    internal static readonly ThingKind[] Stores = { ThingKind.Chest, ThingKind.Pile, ThingKind.Crate };
    // Trading posts also take deliveries, of the crates they ask for, and packing stations of the good they pack.
    private static readonly ThingKind[] Depots = { ThingKind.Chest, ThingKind.Pile, ThingKind.Crate, ThingKind.Signpost, ThingKind.Packer };
    /// <summary>Where a load of an item goes: the nearest place asking for it, else the nearest storage taking everything, and compost last for food.</summary>
    /// <param name="unit">The object the item's key finds in the box it comes from, such as a packed crate, whose goods decide where it goes; without it, a key's object is looked for in every box.</param>
    public Thing? DepositFor(string item, Vector2 origin, int exclude = 0, Item? unit = null) => Deposit(item, origin, exclude, askersOnly: false, storesTake: true, unit ?? FindObject(item));
    /// <summary>
    /// The nearest place asking for an item that a chest's or crate's hauler carries out to, or null.
    /// Storage taking everything does not count, and other storage only while this one does not ask for the item too, so two that ask never pass it back and forth.
    /// </summary>
    /// <param name="unit">The object the item's key finds in the store.</param>
    internal Thing? AskerFor(string item, Thing store, Item? unit) =>
        Deposit(item, store.Pos, store.Id, askersOnly: true, storesTake: !store.Inventory.Wants(item, unit), unit);
    /// <param name="askersOnly">Only places asking for the item count, not storage taking everything nor compost.</param>
    /// <param name="storesTake">Chests, piles and placed crates count; without them only trading posts, packing stations and places that use the item do.</param>
    private Thing? Deposit(string item, Vector2 origin, int exclude, bool askersOnly, bool storesTake, Item? unit) {
        Thing? best = null; int bestRank = 0; float bestDistance = 0;
        foreach (var kind in Depots) {
            if (!storesTake && Array.IndexOf(Stores, kind) >= 0) continue;
            foreach (var t in S.Things.Of(kind)) {
                if (t.Id == exclude || t.CaveFloor != null) continue;
                // Compost names every food in its filter, but takes food only when nothing else will, so harvests and picked berries are not left to rot.
                int rank = t.Compost && IsFood(item, unit) ? 2 : kind == ThingKind.Packer || t.Inventory.Wants(item, unit) ? 0 : 1;
                if (askersOnly && rank > 0 || Intake(t, item, false, unit) == null) continue;
                float distance = t.Pos.DistanceSquaredTo(origin);
                if (best == null || rank < bestRank || rank == bestRank && distance < bestDistance) { best = t; bestRank = rank; bestDistance = distance; }
            }
        }
        // A station, farm plot or mine site that uses the item takes it as storage asking for it does: its input slots, its fuel slot, the materials it lacks.
        foreach (var kind in stationKinds) Users(kind);
        Users(ThingKind.Farm); Users(ThingKind.Mine); Users(ThingKind.Pier); Users(ThingKind.Workshop); Users(ThingKind.Tunnel); Users(ThingKind.MountainStairs);
        if (Barrels.PouredLiquid(Data, item, unit) == BerryJam.Liquid) Users(ThingKind.Barrel);
        return best;

        void Users(ThingKind kind) {
            foreach (var t in S.Things.Of(kind)) {
                // Distance first: asking a station what it takes costs more than a nearer place already found saves.
                float distance = t.Pos.DistanceSquaredTo(origin);
                if (t.Id == exclude || t.CaveFloor != null || best != null && bestRank == 0 && distance >= bestDistance || Intake(t, item, false, unit) == null) continue;
                best = t; bestRank = 0; bestDistance = distance;
            }
        }
    }
    /// <summary>The nearest chest, pile or placed crate that gives out an item, or station holding it as a finished good, or null.</summary>
    public Thing? SourceFor(string item, Vector2 origin, int exclude = 0) => SourceForItem(item, origin, exclude)?.Source;
    /// <summary>
    /// The nearest source of an item and the item carried from it: for a kind whose every unit is an object, such as a
    /// lantern, the key of one free to take. A station kind limits the search to that kind.
    /// </summary>
    internal (Thing Source, string Item)? SourceForItem(string item, Vector2 origin, int exclude, ThingKind? stationKind = null) {
        Thing? best = null; string? bestItem = null; float bestDistance = 0;
        if (stationKind is ThingKind station) Nearer(station, true);
        else {
            foreach (var kind in Stores) Nearer(kind, false);
            foreach (var kind in stationKinds) Nearer(kind, true);
        }
        return best != null && bestItem != null ? (best, bestItem) : null;

        void Nearer(ThingKind kind, bool station) {
            foreach (var t in S.Things.Of(kind)) {
                if (t.Id == exclude || t.CaveFloor != null) continue;
                string? stocked = Item.IsObject(item) ? t.Inventory.FirstOfKind(item, free: true, withdrawal: true) : item;
                if (stocked == null || t.Inventory.Free(stocked) <= 0 || !t.Inventory.AllowsWithdrawal(stocked) || station && Pending(t, stocked)) continue;
                float distance = t.Pos.DistanceSquaredTo(origin);
                if (best == null || distance < bestDistance) { best = t; bestItem = stocked; bestDistance = distance; }
            }
        }
    }
    /// <summary>The nearest thing of a kind in the valley, or null.</summary>
    public Thing? Nearest(ThingKind kind, Vector2 origin) => Nearest(new ReadOnlySpan<ThingKind>(in kind), origin);
    /// <summary>The nearest thing of any of these kinds in the valley, or null. What stands in the caves is passed over.</summary>
    internal Thing? Nearest(ReadOnlySpan<ThingKind> kinds, Vector2 origin) {
        Thing? best = null; float bestDistance = 0;
        foreach (var kind in kinds)
            foreach (var t in S.Things.Of(kind)) {
                float distance = t.Pos.DistanceSquaredTo(origin);
                if (t.CaveFloor == null && (best == null || distance < bestDistance)) { best = t; bestDistance = distance; }
            }
        return best;
    }
    private readonly WalkSearch walkSearch;
    private const float RouteRetrySeconds = 1;
    private static readonly float[] Swerves = { MathF.PI / 4, -MathF.PI / 4, MathF.PI / 2, -MathF.PI / 2 };
    /// <summary>
    /// A step toward <paramref name="to"/> on ground a player can stand on.
    /// A route runs between open tiles, so its straight legs can clip the shore or something built: the step then swerves round it, or holds still.
    /// A walker already on blocked ground, such as one built over, may step anywhere to get out.
    /// </summary>
    private Vector2 StepAround(Vector2 from, Vector2 to, float step) {
        var ahead = from.MoveToward(to, step);
        if (ahead == from || CanStand(ahead) || !CanStand(from)) return ahead;
        var heading = ahead - from;
        foreach (float swerve in Swerves) if (CanStand(from + heading.Rotated(swerve))) return from + heading.Rotated(swerve);
        return from;
    }
    /// <summary>How near a worker counts as at a place: the reach of a walk, and how near a closer spot they cannot get to counts as there.</summary>
    internal const float WalkReach = 1.2f;
    internal const string BlockedPath = "Path blocked · clear a route";
    /// <summary>
    /// Moves a worker toward a destination and reports arrival within <paramref name="reach"/>.
    /// The usual reach counts as arrival when the closer spot is inaccessible, unless the job needs that exact spot.
    /// </summary>
    internal bool Walk(Worker w, Vector2 destination, float dt, float reach = WalkReach, bool exact = false) {
        // A job outside a mine first leads back through the doorway, even when its destination is around the cliff.
        if (Mines.PassageAt(w.Pos) is MinePassage passage && !passage.Contains(destination) && destination != passage.Door)
            return Walk(w, passage.Door, dt, .18f, exact: true) && w.Pos.DistanceTo(destination) < reach;
        float distance = w.Pos.DistanceTo(destination);
        var delta = destination - w.Pos;
        bool acrossLip = distance < reach && Mathf.Abs(WalkingHeight(destination) - WalkingHeight(w.Pos)) >= .09f &&
            SurfaceLip.TryFind(this, w.Pos, delta.Normalized(), 0, distance, out _);
        if (distance < reach && !acrossLip) return true;
        // Stop at arrival range rather than overshooting into the target's footprint, where the step would be refused.
        float step = dt * w.WalkSpeed * GravelPaths.SpeedAt(w.Pos) * WadingPace(w.Pos) * (Barrel.In(w.Bag) is string barrel ? Barrel.Speed(Vessels.LitersIn(w.Bag.Object(barrel))) : 1);
        float direct = acrossLip ? step : Math.Min(step, distance - reach + .05f);
        if (Travel(w, destination, direct, step, exact: exact, walkingSeconds: dt)) return false;
        if (!exact && distance < WalkReach && !acrossLip) return true;
        w.Status = BlockedPath; w.WorkState = WorkerWorkState.Blocked;
        return false;
    }
    /// <summary>
    /// Moves a walker toward <paramref name="destination"/> over ground a player can stand on: up to <paramref name="direct"/> straight at it while that way is clear,
    /// otherwise <paramref name="step"/> along a route around what blocks it, found again once the destination has moved more than <paramref name="repath"/>.
    /// False when no way leads there.
    /// </summary>
    internal bool Travel(IWalker walker, Vector2 destination, float direct, float step, float repath = .2f, bool exact = false, float walkingSeconds = 0) {
        if (walker.RouteTarget.DistanceTo(destination) > repath) { walker.Route.Clear(); walker.RouteTarget = destination; walker.RouteRetry = 0; }
        var next = walker.Pos.MoveToward(destination, direct);
        var worker = walker as Worker;
        // A cart rolls only where someone with their hands full could walk; a wolf also takes the ledges it can jump.
        var ledges = walker switch { Worker w => SurfaceCrossing.LedgesFor(w.Bag), TradeOrder => LedgeRule.HandsFull, _ => LedgeRule.Wolf };
        bool open = walker switch { Worker => true, TradeOrder => SurfaceCrossing.RouteOpen(this, walker.Pos, next, ledges), _ => WolfJumps.WayOpen(walker.Pos, next) };
        if (worker is { Assignment: > 0, Doing: JobKind.OperateCokeFurnace or null } && Find(worker.Assignment) is { Kind: ThingKind.IndustrialCokeFurnace } furnace
            && IndustrialCokeFurnace.Approach(furnace, worker.Pos, destination)
            && IndustrialCokeFurnace.Blocks(furnace, worker.Pos, destination, working: true)) {
            if (worker.Doing == null && CanStand(destination)) exact = true;
            if (exact) open = false;
        }
        if (walker.Route.Count == 0 && CanStand(next) && open) {
            walker.Pos = worker == null ? next : worker.SurfaceCrossing.Advance(this, walker.Pos, next, walkingSeconds,
                SurfaceCrossing.LedgesFor(worker.Bag), destination);
            if (worker == null || !worker.SurfaceCrossing.Blocked) return true;
        }
        if (walker.Route.Count > 0 && !CanStand(walker.Route[0])) walker.Route.Clear();
        // A search covers the whole map when no way leads there, so a failed one waits a while before the next.
        if (walker.Route.Count == 0 && S.Time >= walker.RouteRetry) {
            if (walkSearch.Begin(walker.Pos, destination, walker.Route, exact, ledges) ==
                WalkSearch.Result.Searching)
                walkSearch.Continue(walker.Route, int.MaxValue);
            if (walker.Route.Count == 0) walker.RouteRetry = S.Time + RouteRetrySeconds;
        }
        if (walker.Route.Count == 0) return false;
        var waypoint = walker.Route[0];
        var along = StepAround(walker.Pos, waypoint, step);
        bool exactWaypoint = exact && worker != null;
        if (exact && along == walker.Pos && step > 0 && !ReachedWaypoint(walker.Pos, waypoint, exactWaypoint)) {
            walker.Route.Clear(); walker.RouteRetry = S.Time + RouteRetrySeconds;
            return false;
        }
        walker.Pos = worker == null ? along : worker.SurfaceCrossing.Advance(this, walker.Pos, along, walkingSeconds,
            SurfaceCrossing.LedgesFor(worker.Bag), waypoint);
        if (worker?.SurfaceCrossing.Blocked == true) { walker.Route.Clear(); return false; }
        // A crossing carries a worker past a waypoint on the lip rather than stopping with a boot on the edge.
        bool carriesPast = exactWaypoint && worker?.SurfaceCrossing.Crossing is SurfaceCrossing crossing && crossing.CarriesPast(waypoint);
        if (carriesPast || ReachedWaypoint(walker.Pos, waypoint, exactWaypoint)) walker.Route.RemoveAt(0);
        return true;
    }
    // An exact route may turn along a surface boundary. Turning just short can leave the worker on the wrong side.
    private static bool ReachedWaypoint(Vector2 at, Vector2 waypoint, bool exact) =>
        exact ? at == waypoint : at.DistanceSquaredTo(waypoint) < WalkSearch.WaypointReach * WalkSearch.WaypointReach;

    private void WorkerTick(Worker w, float dt) {
        w.JobsBlocked = false;
        if (MoveFromShove(w, dt)) { w.WorkState = WorkerWorkState.Idle; return; }
        if (w.HeavyCarryId != 0 || Rescue.IsRescuing(w)) return;
        w.WorkState = WorkerWorkState.Idle;
        w.RepairPipeIndex = null;
        w.LunchHeading = 0;
        if (w.FishingTrip is BoatFishingTrip trip) { BoatFishing.Tick(w, trip, dt); return; }
        if (w.SurfaceCrossing.Crossing != null) {
            w.Pos = w.SurfaceCrossing.Advance(this, w.Pos, w.Pos, dt, SurfaceCrossing.LedgesFor(w.Bag),
                movingOn: w.SurfaceCrossing.MovingOn);
            return;
        }
        if (TreeFalls.Escape.Run(w, dt)) return;
        if (barrelHaul.FinishAction(w, dt)) return;
        if (TownTrip(w, dt)) return;
        if (w.WageDebt > 0) { w.Status = "On strike · wages owed"; w.JobsBlocked = w.Jobs.Count > 0; return; }
        if (Lunch) { breakSeats.Sit(w, dt); return; }
        TidyDuties(w);
        WorkJobs(w, dt);
        if (w.WorkState == WorkerWorkState.Blocked && w.Jobs.Count > 0) w.JobsBlocked = true;
    }
    internal const string CutOff = "Cut off from the ferry";
    /// <summary>
    /// A worker's trips to Town: home on the ferry as dusk falls and back at dawn, and there and back for fresh prices.
    /// Assignments and loads are kept. One with no way to the ferry stays where they are.
    /// Returns whether the worker is taken up with a trip.
    /// </summary>
    private bool TownTrip(Worker w, float dt) {
        // A runner whose ferry was lost with its Pier is in Town with the prices, or already ashore with them.
        if (w.Errand == PriceErrand.Going && w.Passage == Passage.Town) w.Errand = PriceErrand.Returning;
        if (w.Errand == PriceErrand.Returning && w.Passage == Passage.None) BringPrices(w);
        bool townBound = ((ITraveller)w).TownBound(Dusk);
        switch (w.Passage) {
            case Passage.Town:
                if (townBound) { w.Status = w.OnMedicalLeave ? "Recovering in Town" : "Signed out · back in the morning"; return true; }
                w.Status = "Waiting in Town for the ferry";
                Ferries.ComeBack(w, (Find(w.Assignment) ?? Nearest(ThingKind.Signpost, w.Pos))?.Pos ?? Terrain.Spawn);
                return true;
            case Passage.None:
                if (!townBound) return false;
                Ferries.Depart(w);
                goto case Passage.ToLanding;
            case Passage.ToLanding:
                // Dawn broke, or the errand was called off, before they were aboard.
                if (!townBound) { w.Passage = Passage.None; w.Ferry = 0; w.Route.Clear(); return false; }
                w.Status = w.Errand == PriceErrand.Going ? "Fetching Town prices · heading for the ferry" : "Heading home to Town";
                if (w.Errand == PriceErrand.None && w.Tool != "" && !ReturnTool(w, dt)) return true;
                Ferries.Advance(w, dt);
                if (w.WorkState == WorkerWorkState.Blocked) w.Status = CutOff;
                return true;
            default:
                Ferries.Advance(w, dt);
                w.Status = w.Passage switch {
                    Passage.Boarding => "Boarding the ferry",
                    Passage.Aboard => townBound ? "On the ferry to Town" : "On the ferry from Town",
                    _ => "Coming ashore"
                };
                if (w.Passage == Passage.None && w.Errand == PriceErrand.Returning) BringPrices(w);
                return true;
        }
    }
    /// <summary>A runner back from Town refreshes the price sheet and says so.</summary>
    private void BringPrices(Worker w) {
        w.Errand = PriceErrand.None; UpdatePrices(); Say($"{w.Name} is back with fresh prices from Town.");
    }
    /// <summary>
    /// A post's runner fetches prices on request and carries what the cart delivered, other than coins, to storage.
    /// </summary>
    private bool ManageDeliveries(Worker w, Thing sign, float dt) {
        if (sign.Output != null)
            foreach (var pair in sign.Output.Items) {
                if (pair.Key == Inventory.Coins || DepositFor(pair.Key, sign.Pos, unit: sign.Output.Object(pair.Key)) is not Thing dest) continue;
                if (!HandsFree(w, dt)) return true;
                w.Status = Phrase("Carrying in ", Data.Name(pair.Key));
                if (Walk(w, sign.Pos + Vector2.One, dt)) { sign.Output.TransferTo(w.Bag, pair.Key, Worker.BagStack); w.Destination = dest.Id; }
                return true;
            }
        w.Status = "Minding the trading post"; return false;
    }
    /// <summary>A rack's stocker brings tools it takes from storage until none are left there or the rack is full.</summary>
    private bool StockTools(Worker w, Thing rack, float dt) {
        foreach (var kind in Stores)
            foreach (var t in S.Things.Of(kind))
                foreach (var pair in t.Inventory.Items) {
                    // A bucket holding something is a tool too, found by its key.
                    if (t.CaveFloor != null || Data.ItemDefinition(pair.Key) is not { Tool: not "" } def) continue;
                    var unit = t.Inventory.Object(pair.Key);
                    if (!t.Inventory.AllowsWithdrawal(pair.Key, unit) || !rack.Inventory.Accepts(pair.Key, unit) || rack.Inventory.Room(pair.Key) == 0) continue;
                    if (!HandsFree(w, dt)) return true;
                    w.Status = Phrase("Fetching ", A(Lower(def.Name)), " for the rack");
                    if (Walk(w, t.Pos, dt)) { t.Inventory.TransferTo(w.Bag, pair.Key, 1, true); w.Destination = rack.Id; }
                    return true;
                }
        w.Status = "Rack stocked"; return false;
    }
    /// <summary>A compost's tender carries its fertilizer to storage and brings what it takes from storage, food only when it allows food deliveries.</summary>
    private bool TendCompost(Worker w, Thing pile, float dt) {
        if (!pile.Compost) { w.Status = "Nothing to tend"; return false; }
        if (pile.Inventory["fertilizer"] > 0 && pile.Inventory.AllowsWithdrawal("fertilizer") && DepositFor("fertilizer", pile.Pos, pile.Id) is Thing store) {
            if (!HandsFree(w, dt)) return true;
            w.Status = "Carrying out fertilizer";
            if (Walk(w, pile.Pos, dt)) { pile.Inventory.TransferTo(w.Bag, "fertilizer", w.Bag.StackSize, true); w.Destination = store.Id; }
            return true;
        }
        foreach (var kind in Stores)
            foreach (var t in S.Things.Of(kind)) {
                if (t == pile || t.Compost || t.CaveFloor != null) continue;
                foreach (var pair in t.Inventory.Items) {
                    var unit = t.Inventory.Object(pair.Key);
                    if (!Compostable(pair.Key, unit) || pile.SkipFood && IsFood(pair.Key, unit) || !t.Inventory.AllowsWithdrawal(pair.Key, unit) || !pile.Inventory.Accepts(pair.Key, unit) || pile.Inventory.Room(pair.Key) == 0) continue;
                    if (!HandsFree(w, dt)) return true;
                    w.Status = Phrase("Fetching ", Data.Name(pair.Key), " for the compost");
                    if (Walk(w, t.Pos, dt)) { t.Inventory.TransferTo(w.Bag, pair.Key, w.Bag.StackSize, true); w.Destination = pile.Id; }
                    return true;
                }
            }
        w.Status = "Compost tended"; return false;
    }
    /// <summary>
    /// Finds the nearest known spot for an order that has none or whose spot is spent or gone.
    /// A worker who runs out of known spots announces it.
    /// </summary>
    internal bool NextSpot(Worker w, int spent, ThingKind kind, Vector2 from) {
        if (NearestSpot(w, kind, from, startingOrder: spent < 0) is Thing next) { MoveTo(w, spent, next); return true; }
        if (spent > 0 && w.Exhausted != kind) {
            w.Exhausted = kind;
            Say($"{w.Name} knows no other {Lower(Data.Name(kind))} to gather.");
        }
        w.Status = Phrase(spent < 0 ? "No known " : "No other known ", Lower(Data.Name(kind)));
        return false;
    }
    /// <summary>
    /// The nearest known spot with stock left, of the job that gathering <paramref name="of"/> is, which the worker has no duty on.
    /// Spots that need a tool count only while the worker has one or a tool station does, and loose pieces come after every other spot.
    /// </summary>
    private Thing? NearestSpot(Worker w, ThingKind of, Vector2 from, bool startingOrder = false) {
        if (GatherRules.Of(of)?.JobName is not string job) return null;
        Thing? next = null, loose = null; float nearest = 0, nearestLoose = 0;
        foreach (var kind in Kinds.All) {
            if (GatherRules.Of(kind)?.JobName != job || !CanWork(w, kind)) continue;
            foreach (var t in S.Things.Of(kind)) {
                if (t.CaveFloor != null || t.Remaining <= 0 || TreePlanting.IsYoung(t) || kind == ThingKind.Log && t.HeavyOrderBy != 0
                    || t.MineDepositOf != 0 && Mines.DepositPassage(t) == null) continue;
                // Roaming firebugs leave no memory, so a new order needs one in a player's sight to start.
                if ((t.Roams ? startingOrder && Unseen(t.Pos) : !S.Remembered.ContainsKey(t.Id)) || HasDuty(w, t.Id))
                    continue;
                float distance = t.Pos.DistanceSquaredTo(from);
                if (t.IsLoose) { if (loose == null || distance < nearestLoose) { loose = t; nearestLoose = distance; } } else if (next == null || distance < nearest) { next = t; nearest = distance; }
            }
        }
        return next ?? loose;
    }
    /// <summary>Whether a worker can gather a kind of resource: it needs no tool, or one they have in hand or can take from a tool station.</summary>
    internal bool CanWork(Worker w, ThingKind kind) => GatherRules.Of(kind)?.WorkerNeeds is not string tool || HasTool(w, tool);
    /// <summary>Moves a worker's duties on a spent spot to the next one.</summary>
    internal static void MoveTo(Worker w, int spent, Thing next) {
        foreach (var duty in w.Duties) if (duty.Thing == spent) duty.Thing = next.Id;
        w.Assignment = next.Id; w.Timer = 0; w.Exhausted = null;
    }
    private bool Crowds(Worker w) => w.FishingTrip == null && w.HeavyCarryId == 0 && !Rescue.IsRescuing(w) && w.Passage is (Passage.None or Passage.ToLanding) && w.WorkState is not (WorkerWorkState.Resting or WorkerWorkState.Perching or WorkerWorkState.Boatbuilding);
    private void WaitAtPost(Worker w, float dt) => Walk(w, Nearest(ThingKind.Signpost, w.Pos)?.Pos + Vector2.One ?? Terrain.Spawn, dt);
    /// <summary>Walks a tool the job no longer needs to the nearest tool station with room, and reports when it is put back; with no such station the worker keeps it.</summary>
    private bool ReturnTool(Worker w, float dt) {
        Thing? station = null; float nearest = 0;
        var tool = w.ToolSlot.Object(w.Tool);
        foreach (var t in S.Things.Of(ThingKind.Toolstation))
            if (t.CaveFloor == null && Holds(t, w.Tool, tool) && t.Inventory.Room(w.Tool) > 0 && t.Inventory.Accepts(w.Tool, tool) && (station == null || t.Pos.DistanceSquaredTo(w.Pos) < nearest)) { station = t; nearest = t.Pos.DistanceSquaredTo(w.Pos); }
        if (station == null) {
            // A bucket or bottle that still holds something goes with the worker's loads instead, to storage that takes it.
            if (Holding(tool) != null && w.Bag.Count == 0) w.ToolSlot.TransferTo(w.Bag, w.Tool, 1);
            return true;
        }
        w.Status = Phrase("Putting back the ", Lower(Data.Name(w.Tool)));
        if (!Walk(w, station.Pos, dt)) return false;
        // A tool a player holds on their cursor stays in hand until they let go of it.
        return w.ToolSlot.TransferTo(station.Inventory, w.Tool, 1) > 0;
    }
    // The tool kinds tool stations give out; a tool station's contents or filters changing marks it out of date, and it is worked out again when next asked.
    private readonly HashSet<string> stationTools = new();
    private bool toolsChanged = true;
    internal void ToolsChanged() => toolsChanged = true;
    /// <summary>Has a tool station's contents and filters report to the tool kinds stations give out.</summary>
    private void WatchTools(Thing station) { station.Inventory.Changed = ToolsChanged; toolsChanged = true; }
    /// <summary>The rack's best free tool of a kind when its filter lets it out, or null.</summary>
    private string? ToolGivenOut(Thing station, string kind, int tier = 0) {
        var items = station.Inventory;
        if (kind is not (BarrelHaul.WaterTool or Bucket.Item)) return BestTool(kind, items, tier, requireFree: true) is string best && items.AllowsWithdrawal(best) ? best : null;
        string? bottle = null;
        foreach (var (item, _) in items.Items) {
            // Only an empty vessel or one holding water goes out for watering.
            if (!BarrelHaul.Vessel(item)) continue;
            var unit = items.Object(item);
            if (Vessels.LiquidIn(unit) is string held && held != Water.Liquid || !items.AllowsWithdrawal(item, unit) || items.Free(item) == 0) continue;
            if (Bucket.Is(item)) return item;
            bottle ??= item;
        }
        return kind == BarrelHaul.WaterTool ? bottle : null;
    }
    /// <summary>Whether any tool station gives out a tool of a kind.</summary>
    internal bool StationsHold(string kind) {
        if (toolsChanged) {
            stationTools.Clear();
            foreach (var t in S.Things.Of(ThingKind.Toolstation))
                foreach (var (item, _) in t.Inventory.Items) {
                    string role = BarrelHaul.Vessel(item) ? BarrelHaul.WaterTool : ToolKind(item);
                    if (role != "" && t.CaveFloor == null && !stationTools.Contains(role) && ToolGivenOut(t, role) != null) stationTools.Add(role);
                    if (Bucket.Is(item) && !stationTools.Contains(Bucket.Item) && ToolGivenOut(t, Bucket.Item) != null) stationTools.Add(Bucket.Item);
                }
            toolsChanged = false;
        }
        return stationTools.Contains(kind);
    }
    /// <summary>The nearest tool station a worker may take a tool of a kind from, or null.</summary>
    private (Thing Station, string Item)? ToolStationWith(string kind, Vector2 from, int tier = 0) {
        if (!StationsHold(kind)) return null;
        (Thing Station, string Item)? closest = null; float nearest = 0;
        foreach (var t in S.Things.Of(ThingKind.Toolstation))
            if (t.CaveFloor == null && ToolGivenOut(t, kind, tier) is string item && (closest == null || t.Pos.DistanceSquaredTo(from) < nearest)) { closest = (t, item); nearest = t.Pos.DistanceSquaredTo(from); }
        return closest;
    }
    /// <summary>Takes the best tool of a kind from the nearest tool station holding one; without one, the worker says once what they need and waits.</summary>
    private void FetchTool(Worker w, string kind, Thing? target, string? task, float dt, int tier) {
        if (ToolStationWith(kind, w.Pos, tier) is not (Thing station, string item)) {
            string missing = tier > 0 && kind == "hammer" ? "steel hammer" : kind == FishNets.Item ? Data.Name(FishNets.Item) : kind;
            task ??= Task(target!);
            w.Status = Phrase("Needs ", A(missing), " to ", task);
            if (w.Missing != missing) { w.Missing = missing; Say($"{w.Name} needs {A(missing)} to {task}. Put one in a tool station."); }
            return;
        }
        w.Missing = "";
        string tool = kind == BarrelHaul.WaterTool ? Lower(Data.Name(item)) : kind == Bucket.Item ? Lower(Data.Name(Bucket.Item))
            : kind == FishNets.Item ? Data.Name(FishNets.Item) : kind;
        w.Status = Phrase("Fetching ", A(tool), " from the tool station");
        if (!Walk(w, station.Pos, dt)) return;
        station.Inventory.TransferTo(w.ToolSlot, item, 1, true);
    }
    public void PayWages() {
        foreach (var w in S.Workers) {
            // A striking worker does not work, so no further wages are added until the strike is settled.
            int due = w.WageDue;
            w.UnsafeMineWage = false;
            if (w.WageDebt > 0 || PayFromBankAndBackpack(due)) continue;
            w.WageDebt = due;
            Say($"{w.Name} is on strike: {due} coins owed. Pay or dismiss them at the trading post.");
        }
    }
    public void SettleDebt(Worker w) {
        if (Busy() || Forwarded(Verb.Settle, other: w.Id)) return;
        if (!PayFromBankAndBackpack((int)w.WageDebt)) { Say("Not enough coins in the wage slot or your backpack to settle wages."); return; }
        w.WageDebt = 0;
    }
    /// <summary>
    /// Whether a wolf is fighting or hunting within six metres, including one hunting another player.
    /// </summary>
    internal bool WolfNearby(Vector2 at) {
        const float distance = 6;
        foreach (var wolf in S.Wolves)
            if (wolf.Target != 0 && wolf.Pos.DistanceSquaredTo(at) < distance * distance) return true;
        return false;
    }

    /// <summary>Whether a wolf out in the valley hunts the player, including a guard that chased them out of the caves.</summary>
    private bool HuntedOutside(PlayerState player) {
        foreach (var wolf in S.Wolves) if (wolf.Target == player.Id && wolf.CaveFloor == null) return true;
        return false;
    }

    /// <summary>The wolves hunting the acting player.</summary>
    internal IEnumerable<Wolf> Hunters => S.Wolves.Where(w => w.Target == S.Actor.Id);
    private readonly SunShade sunShade;
    // Reused copies of lists the tick walks while it may change them, so ticking allocates nothing.
    private readonly List<Thing> ticking = new();
    private readonly List<PlayerState> acting = new();
    private readonly List<Worker> crew = new();
    private readonly List<Wolf> hunting = new();
    private readonly List<TradeOrder> arriving = new();
    private readonly List<string> demanded = new();
    /// <summary>Puts what a cart bought into <paramref name="output"/>, and what does not fit into boxes at <paramref name="beside"/>.</summary>
    internal void UnloadPurchase(TradeOrder order, Inventory output, Vector2 beside) {
        // Boxed goods come back as packed crates of one purchase each.
        if (order.Crates > 0) {
            foreach (var (item, quantity) in order.Goods) for (int i = 0; i < order.Crates; i++) {
                var box = NewCrate(); box.Add(item, quantity / order.Crates);
                var crate = Pack(box);
                if (output.Add(crate)) continue;
                var delivery = Add(ThingKind.Grave, beside);
                delivery.Inventory.Slots = 1;
                delivery.Inventory.Add(crate);
            }
            return;
        }
        UnloadGoods(order.Goods, output, beside);
    }

    private void UnloadGoods(Dictionary<string, int> goods, Inventory output, Vector2 beside) {
        foreach (var (item, quantity) in goods) {
            string? liquid = Data.Items.GetValueOrDefault(item)?.FullOf;
            var full = liquid == null ? null : Data.VesselFor(liquid);
            if (full != null || Item.IsObject(item)) {
                // The ones that do not fit wait together in one box, as other goods do.
                Thing? spare = null;
                for (int i = 0; i < quantity; i++) {
                    var unit = full == null ? Item.Empty(item, S.NextId++) : Vessels.Holding(full.Empty, S.NextId++, full.Capacity, liquid!, full.Capacity);
                    if (output.Add(unit)) continue;
                    spare ??= Add(ThingKind.Grave, beside);
                    spare.Inventory.Slots = spare.Inventory.UsedSlots + 1;
                    spare.Inventory.Add(unit);
                }
                continue;
            }
            int overflow = quantity - output.Add(item, quantity);
            if (overflow <= 0) continue;
            var delivery = Add(ThingKind.Grave, beside);
            delivery.Inventory.Slots = overflow / delivery.Inventory.StackOf(item) + 1;
            delivery.Inventory.Add(item, overflow);
        }
    }

    /// <summary>Unloads a cart back from Town; kept apart from the tick loop, whose carts on the road must not allocate.</summary>
    internal void Arrive(TradeOrder order) {
        // The cart unloads into the market output; whatever does not fit waits in a box beside the signpost.
        var sign = Find(order.Signpost);
        var output = sign?.Output ?? S.Backpack;
        var beside = sign?.Pos + Vector2.One ?? Terrain.Spawn;
        if (order.Buying) UnloadPurchase(order, output, beside);
        else UnloadGoods(new() { [Inventory.Coins] = (int)order.Value - (sign?.Wages?.Add(Inventory.Coins, (int)order.Value) ?? 0) }, output, beside);
        if (order.Buying) foreach (string item in order.Goods.Keys) Got(item);
        if (!order.Buying) {
            if (order.Goods.Keys.Any(TownBuys)) S.Milestones.Add("sold");
            int payment = (int)order.Value;
            if (payment > 0) Got(Inventory.Coins);
            // Played at the player so the payment is heard wherever the player is.
            Play("payment_from_town_arrives", Player);
            S.DayRevenue += payment;
        }
        S.Orders.Remove(order); UpdatePrices();
        if (order.Buying) { Say($"Cart returned with {Goods(order.Goods)}."); return; }
        var donated = order.Goods.Where(p => !TownBuys(p.Key)).ToList();
        Say($"Cart returned with {(int)order.Value} coins.{(donated.Count > 0 ? $" Donated {Goods(donated)}." : "")}");
    }
    /// <summary>Target rate of the server's ordinary steps and maximum size of an accelerated sleep step.</summary>
    internal const int TicksPerSecond = 60;

    /// <summary>
    /// Advances the world.
    /// It runs as the world's own player, whoever's action started it, such as a guest's skip to dawn from the recovery
    /// screen: wages come out of that player's backpack, and each player's own part runs as that player.
    /// </summary>
    public void Tick(float dt, bool sleeping = false) {
        Step(dt, sleeping);
        if (!sleeping) Sleep.Accelerate(dt);
    }

    /// <summary>Runs one ordinary simulation step of the sleep speed-up, which does not count as time played.</summary>
    internal void TickAcceleratedSleep(float dt) => Step(dt, sleeping: false);

    private void Step(float dt, bool sleeping) {
        using (ActAs(S.Players[0])) {
            int day = Day;
            TickWorld(dt, sleeping, day);
            Sleep.AfterTick(Day != day);
        }
    }
    private void TickWorld(float dt, bool sleeping, int previousDay) {
        bool wasDusk = Dusk, wasLunch = Lunch;
        everyone = true;
        float before = S.Time;
        S.AdvanceTime(dt);
        bool patrolDawn = Day != previousDay;
        for (int i = S.LogSplits.Count - 1; i >= 0; i--)
            if (Time - S.LogSplits[i].At > LogSplit.FreshFor) S.LogSplits.RemoveAt(i);
        Workshops.BeginTick();
        if (patrolDawn) {
            if (SeasonCalendar.OnDay(previousDay) != Season) SeasonChanged?.Invoke(Season);
            else LakeIce.Refreeze();
        }
        Firebugs.Age();
        Beach.Tick(before);
        Boats.Tick(dt);
        if (!sleeping && !Sleep.AdvancingTime && dt > 0) FishSchools.Tick();
        Explosives.Tick(dt);
        // Before anyone moves, so a body under the trunk is struck where every window last saw it.
        TreeFalls.Tick(dt);
        if (!Remote) GeologicalSurveys.Tick(before);
        int day = Day;
        bool dawn = day > S.WageDay;
        bool dusk = Dusk && !wasDusk;
        if (dawn) medicalLeave.AtDawn(day);
        if (dusk) medicalLeave.AtDusk(day);
        // After the blasts, so a ferry whose Pier one of them destroyed is gone within the same tick.
        Ferries.Tick(dt);
        Tunnel.Tick(dt);
        tunnelJobs.FinishClearing();
        if (!sleeping && !Sleep.AdvancingTime) S.PlaySeconds += dt;
        // A wolf whose player left the game goes back to patrolling.
        foreach (var wolf in S.Wolves) if (wolf.Target != 0 && wolf.CaveFloor == null && PlayerById(wolf.Target) == null) WolfPatrols.Patrol(wolf, wolf.Heading);
        LakeIce.Tick(before);
        acting.Clear(); acting.AddRange(S.Players);
        foreach (var p in acting) using (ActAs(p)) NeedsTick(dt);
        KeepHolds();
        BindWaitingHotbars();
        if (dawn) {
            // Workers on strike are not charged, so their wage does not count against the day.
            int wages = 0;
            foreach (var worker in S.Workers) if (worker.WageDebt <= 0) wages += worker.WageDue;
            PayWages(); CloseDay(wages); S.WageDay = day; Say(Phrase("Day ", Number(day), "."));
            LeafSpots.AtDawn();
            Holes.AtDawn();
            Bats.AtDawn();
            Saltpeter.AtDawn(this, Bats.Population(BatHabitats.Valley));
        }
        if (S.Workers.Count > 0 && dusk) Say("Dusk. Workers head to Town.");
        if (S.Workers.Count > 0 && Lunch && !wasLunch) Say("Midday. Your workers take an hour for lunch.");
        // A day restores what selling the daily amount takes, so selling it every day keeps the price steady.
        demanded.Clear(); demanded.AddRange(S.Demand.Keys);
        foreach (var item in demanded) {
            if (!Data.Market.Sells.TryGetValue(item, out var demand)) continue;
            S.Demand[item] = Mathf.MoveToward(S.Demand[item], FullDemand(item), dt * demand.Daily * DemandStep(item) / Data.DaySeconds);
        }
        arriving.Clear(); arriving.AddRange(S.Orders);
        foreach (var order in arriving) Carts.Tick(order, dt);
        Deaths.ClearEmptyBoxes();
        S.Things.RemoveAll(ThingKind.WolfCorpse, t => t.Remaining <= 0);
        CombatCorpses.Tick();
        Trees.Tick();
        LeafSpots.Tick();
        BadlandsBoars.Tick(dt, before);
        Nettles.Tick();
        Firebugs.Tick(dt);
        RatBurrows.Tick(before);
        Owls.Tick(before, dt);
        StrawBed.Expire(this);
        // Only kinds that change by themselves tick; a tick that can add or remove things walks a copy.
        // A carcass keeps its age so the death animation plays once and not again after loading.
        foreach (var t in S.Things.Of(ThingKind.WolfCorpse)) t.Progress = Math.Min(60, t.Progress + dt);
        foreach (var t in Ticking(ThingKind.Mine)) Mines.Tick(t);
        foreach (var t in Ticking(ThingKind.Pier)) Piers.Tick(t);
        foreach (var t in S.Things.Of(ThingKind.MountainStairs)) MountainStairs.Tick(t);
        foreach (var t in Ticking(ThingKind.Barrel)) PileFilters(t);
        foreach (var t in Ticking(ThingKind.Pile)) { PileFilters(t); if (t.Compost) CompostTick(t, dt); }
        foreach (var t in Ticking(ThingKind.Farm)) Farms.Tick(t, dt);
        foreach (var t in Ticking(ThingKind.Packer)) PackTick(t, dt);
        plumbing.Tick(dt);
        foreach (var t in Ticking(ThingKind.Signpost)) AutoSell(t);
        BerryPlanting.Tick(this);
        float? heavyRainStartedAt = Weather.HeavyRainStartedAt;
        foreach (var t in S.Things.Of(ThingKind.Campfire)) {
            if (Weather.Douses(t, before, heavyRainStartedAt)) { t.Burn = 0; continue; }
            t.Burn = Math.Max(0, t.Burn - dt);
            if (t.Burn < 30 && t.Inventory.Remove("wood", 1) > 0) { if (t.Burn <= 0) Play("start_fire", t.Pos); t.Burn += Data.CampfireSeconds; }
        }
        // Once a working crew has the forge hot, they keep it at or above the clear bar between strokes.
        // A crew that is striking or stuck on a blocked path is not working, so the forge cools.
        // So is a crew that has signed out or is at lunch.
        foreach (var t in S.Things.Of(ThingKind.Reinforced)) t.Heat = Math.Max(!GlassBlowing.IsRecipe(t) && Crewed(t) && t.Heat >= SteelHeat ? SteelHeat : 0, t.Heat - dt * 3.2f);
        foreach (var kind in stationKinds) foreach (var t in Ticking(kind)) StationTick(t, dt);
        acting.Clear(); acting.AddRange(S.Players);
        foreach (var p in acting) using (ActAs(p)) CraftTick(dt);
        breakSeats.Prepare();
        CampfireMusic.Begin();
        HeavyCarry.Tick(dt);
        Rescue.Tick(dt);
        SteamEngines.Tick(dt);
        crew.Clear(); crew.AddRange(S.Workers);
        // An incident in one job can kill a worker whose turn in this copy of the crew is still ahead.
        foreach (var w in crew) if (w.Health > 0) WorkerTick(w, dt);
        Mines.RecordUnsafePresence();
        SawingStation.Tick(dt);
        CokeOven.TickLoading(dt);
        CokeFurnace.Tick(dt);
        CampfireMusic.Finish(S.Time);
        Piers.ReleaseIdleWorkers();
        for (int i = 0; i < S.Workers.Count; i++) for (int j = i + 1; j < S.Workers.Count; j++) {
            var a = S.Workers[i]; var b = S.Workers[j]; var offset = a.Pos - b.Pos;
            // Miners underground are inside the hill, so they never crowd anyone at the entrance; workers getting on or off a ferry keep to their way.
            if (Crowds(a) && Crowds(b) && offset.LengthSquared() < .64f) {
                var push = (offset.LengthSquared() > .001f ? offset.Normalized() : Vector2.Right) * Math.Min(dt, .08f);
                if (CanStand(a.Pos + push)) a.Pos += push;
                if (CanStand(b.Pos - push)) b.Pos -= push;
            }
        }
        // Wolves still hunt and check doors during sleep. A test tick that only skips ahead leaves them where they are.
        if (patrolDawn) WolfPatrols.AtDawn(previousDay);
        bool patrolsOutside = Dusk || WolfPatrols.HasOpened;
        if (!patrolsOutside) WolfPatrols.InsideForTheDay();
        bool wolvesMove = (patrolsOutside || WolfPatrols.AnyOut()) && (!sleeping || Sleep.Recovering);
        if (wolvesMove) {
            WolfJumps.Begin(dt);
            WolfPatrols.TickDens(dt);
            if (GeologicalSurveys.Outside is Worker visitor) {
                hunting.Clear();
                foreach (var wolf in S.Wolves) if (wolf.Mode == WolfMode.Geologist) hunting.Add(wolf);
                WolfHunt.TickGeologist(dt, hunting, visitor);
            }
        }
        if (!sleeping || Sleep.Recovering) CaveDens.Tick(dt);
        Deer.Tick(dt);
        acting.Clear(); acting.AddRange(S.Players);
        foreach (var p in acting)
            using (ActAs(p)) {
                if (!sleeping) Doorways.Tick(dt);
                if (p.CaveFloor != null || p.IceFall.HasValue) {
                    // Valley wolves cannot reach a player in the caves or under the ice.
                } else if ((patrolDawn || !patrolsOutside) && !HuntedOutside(p)) {
                    if (!Dead) S.Mauled = false;
                } else if (!sleeping || Sleep.Recovering && (p.SleepingAt != 0 || Doorways.Indoors(p))) {
                    float health = S.Health;
                    hunting.Clear();
                    foreach (var w in S.Wolves) if (w.Target == p.Id && w.CaveFloor == null) hunting.Add(w);
                    WolfHunt.TickWolves(dt, hunting);
                    if (Sleep.SleepingAt != 0 && (S.Health < health || S.Mauled)) Sleep.WakeActor("A wolf wakes you!");
                }
                if (!Dead && S.Health <= 0) Deaths.Die();
                p.Still = playerBusy ? 0 : p.Still + dt;
                playerBusy = false;
            }
        if (wolvesMove) { WolfJumps.Finish(); WolfTurns.Tick(dt); }
        // A blow that landed this tick holds the wolves by it from this tick on.
        TickHitStops(dt);
        everyone = false;
        if (!Sleep.Recovering) Look();
    }
    /// <summary>Starts, fuels and finishes the batches of a station's recipe.</summary>
    private void StationTick(Thing t, float dt) {
        if (t.Kind == ThingKind.IndustrialCokeFurnace || WeaponService.Tick(t, dt)) return;
        Data.Recipes.TryGetValue(t.Recipe, out var recipe);
        float fire = t.Burner == null ? dt : StationFuel.Tick(this, t, recipe, dt);
        if (t.GlassResult != GlassResult.None && glassBlowing.Resolve(t, dt)) return;
        if (recipe == null) return;
        if (recipe.Burns && t.Progress < recipe.Seconds) {
            if (fire <= 0 && !StationFuel.Usable(t, recipe)) { t.GlassBlower = 0; return; }
            dt = fire;
        }
        if (GlassBlowing.IsRecipe(t)) { glassBlowing.Tick(t, recipe, dt); return; }
        bool hot = t.Kind != ThingKind.Reinforced || t.Heat >= SteelHeat;
        float operatorRate = Worked(t) ? HammeringRate(t) : 1;
        bool atAnvil = operatorRate > 0;
        // A recipe at a station with tool slots needs its tool slotted or carried by a player working there.
        string? tool = atAnvil ? StationTool(t, recipe) : null;
        if (t.Tools != null && recipe.Tool != "" && tool == null) atAnvil = false;
        float rate = WorkRate(t.Kind, tool) * operatorRate;
        if (t.Kind != ThingKind.BeehiveCokeOven && !t.Processing && hot && atAnvil && InputsReady(t, recipe)) StartStationBatch(t);
        if (t.Processing && hot && atAnvil) {
            t.Progress = Math.Min(recipe.Seconds, t.Progress + dt * rate);
            // Counting five seconds down twice and ten seconds up can differ by a fraction of a millisecond.
            if (recipe.Burns && t.Burn == 0 && recipe.Seconds - t.Progress < .001f) t.Progress = recipe.Seconds;
            if (t.Progress >= recipe.Seconds) FinishStationBatch(t, recipe);
        }
    }
    /// <summary>Spends the ingredients for one batch. The fire runs independently of the queue.</summary>
    internal void StartStationBatch(Thing t) {
        t.PickedRecipe = null;
        t.Inventory.Spend(BatchCost(t)); t.Making = t.Recipe; t.Batch = t.Batches > 0 ? BatchFor.Queue : BatchFor.Mark; t.Progress = 0;
        t.BatchNumber++;
        if (t.Batches > 0) t.Batches--;
    }
    /// <summary>Moves a finished batch into its output slots once there is room for every product.</summary>
    internal void FinishStationBatch(Thing t, RecipeDef recipe) {
        if (!recipe.OutputFits(t.Inventory)) return;
        if (Array.IndexOf(Item.Keyed, recipe.Output) >= 0) for (int i = 0; i < recipe.Amount; i++) t.Inventory.Add(Item.Empty(recipe.Output, S.NextId++));
        else t.Inventory.Add(recipe.Output, recipe.Amount);
        EndStationBatch(t);
        S.Milestones.Add(recipe.Output);
        if (recipe.Byproduct is { } extra) {
            t.Inventory.Add(extra.Item, extra.Count);
            S.Milestones.Add(extra.Item);
        }
    }
    /// <summary>Clears the active batch and lets a worker at the station read their job list again.</summary>
    internal static void EndStationBatch(Thing t) { t.Processing = false; t.Making = ""; t.Progress = 0; t.Rounds++; }

    private List<Thing> Ticking(ThingKind kind) {
        ticking.Clear();
        foreach (var t in S.Things.Of(kind)) ticking.Add(t);
        return ticking;
    }
    public PlayerState? PlayerById(int id) {
        foreach (var p in S.Players) if (p.Id == id) return p;
        return null;
    }
    private bool Crewed(Thing t) {
        foreach (var w in S.Workers) if (AtBellows(w, t)) return true;
        return false;
    }
    /// <summary>How many times a stomach has growled by the time its food has fallen this low.</summary>
    private static float GrowlsBy(float hunger) => MathF.Ceiling((GameData.GrowlBelow - hunger) / GameData.GrowlEvery);
    /// <summary>
    /// The acting player's clocks, hunger and thirst, and the torch in hand; a remote player's held gather also runs here.
    /// </summary>
    private void NeedsTick(float dt) {
        Mines.TickPlayerFitting(dt);
        if (S.Actor.IceFall.HasValue) return;
        attackClock = Math.Max(0, attackClock - dt);
        MoveFromShove(dt);
        Lanterns.KeepInHand(S.Actor);
        Swings.Tick(dt);
        Shotguns.Tick(dt);
        FishingRod.Tick();
        FishNets.Tick();
        if (S.Actor.Id != LocalId) {
            // A guest's window sends the gather they hold until word that they are busy, such as with a find's pop-up, reaches it: until then it stops without a word.
            if (!Occupied && Find(S.Actor.GatherTarget) is { IsLoose: false } held) Gather(held, dt, S.Actor.LakeIceGatherOrder);
            else { S.Actor.Stung = false; S.Actor.Sawing = default; }
        }
        Holes.Work(dt);
        BucketPours.Work(dt);
        Piers.PlayerTick(dt);
        if (Dead) {
            Deaths.CountDown(dt);
        } else {
            float drain = NeedsDrain, fed = S.Hunger;
            FoodEffects.Tick(dt, Sleep.HealingSeconds(dt));
            S.Hunger = Math.Max(0, S.Hunger - dt * drain * Data.HungerPerSecond); S.Thirst = Math.Max(0, S.Thirst - dt * drain * Data.ThirstPerSecond);
            if (S.Hunger < GameData.GrowlBelow && GrowlsBy(S.Hunger) > GrowlsBy(fed)) Play("stomach_growl", Player);
            if (S.Hunger <= 0 || S.Thirst <= 0) {
                if (Sleep.SleepingAt != 0) Sleep.WakeActor(S.Hunger <= 0 ? "Hunger wakes you." : "Thirst wakes you.");
                else HurtPlayer(dt * 1.4f);
            }
        }
        TorchFlare = Math.Max(0, TorchFlare - dt);
        if (S.TorchKindling > 0 && Sprinting) S.TorchKindling = 0;
        if (S.TorchKindling > 0 && (S.TorchKindling -= dt) <= 0) {
            S.TorchKindling = 0;
            if (!Downed && S.Torch > 0) { S.TorchLit = true; Play("start_fire", Player); Say($"Torch lit: {S.Torch / Data.DaySeconds * 24:0.#} hours of light left."); }
        }
        Caves.Tick(dt);
        if (!Dead && S.Health > 0) {
            switch (TemperatureCollapse.Tick(S.Actor, dt)) {
                case TemperatureCollapse.Change.Collapsed: StopForFall(); break;
                case TemperatureCollapse.Change.Recovered: Rescue.Release(S.Actor); Say("You regain consciousness."); break;
                case TemperatureCollapse.Change.Died:
                    S.Health = 0;
                    Deaths.Die(DeathCause.Temperature);
                    break;
            }
        }
        // Burning out uses the torch up; moving it out of the backpack puts it out, and it goes as a fresh one.
        if (S.TorchLit && (S.Torch -= dt) <= 0) { S.Torch = 0; PutOutTorch(); S.Backpack.Remove(TorchItem, 1); Say("Your torch burned out."); } else if (S.Torch > 0 && S.Backpack[TorchItem] == 0) { bool lit = S.TorchLit || S.TorchKindling > 0; S.Torch = 0; PutOutTorch(); if (lit) Say("Your torch went out as it left the backpack."); }
    }

    internal void StopForFall() {
        var p = S.Actor;
        var at = BodyOf(p);
        Rescue.Release(p);
        p.Warp++;
        p.Door = Doorway.None;
        p.SteppingDown = 0;
        p.SleepingAt = 0;
        p.Sprinting = false;
        p.Step = MoveStep.None;
        p.SurfaceCrossing = default;
        p.Swing = null;
        p.TorchKindling = p.FuseKindling = 0;
        ResetGather();
        GroundHoles.Clear(p);
        BucketPouring.Clear(p);
        p.FishingCast = null;
        p.FishingCatch = null;
        p.FishNetHandling = null;
        if (p.HeavyCarryId != 0) HeavyCarry.Release(p);
        Piers.Release(p);
        Workshops.Stop(p);
        p.Pos = at;
        Boats.StopRowing(p);
        Release();
    }
    /// <summary>Explores the tiles in every player's sight and replaces the memory of everything there with its current state.</summary>
    public void Look() { foreach (var p in S.Players) using (ActAs(p)) LookAround(); }
    private readonly List<int> forgotten = new();
    private void LookAround() {
        if (Caves.Underground) return;
        if (!Remote && BadlandsTerrain.Contains(Player) && !Reached(TunnelProject.Discovery) && BadlandsTerrain.Open(Player))
            S.Milestones.Add(TunnelProject.Discovery);
        float radius = Data.SightRadius;
        int fromX = Math.Max(0, (int)(Player.X - radius)), toX = Math.Min(Terrain.Size - 1, (int)(Player.X + radius) + 1);
        int fromY = Math.Max(0, (int)(Player.Y - radius)), toY = Math.Min(Terrain.Size - 1, (int)(Player.Y + radius) + 1);
        for (int y = fromY; y <= toY; y++)
            for (int x = fromX; x <= toX; x++)
                if (S.Explored[y * Terrain.Size + x] == 0 && Sees(new Vector2(x, y))) { S.Explored[y * Terrain.Size + x] = 255; ExploredRevision++; }
        if (BadlandsExploration.Look(this, radius)) BadlandsExploredRevision++;
        forgotten.Clear();
        foreach (var pair in S.Remembered) if (pair.Value.Kind == ThingKind.StrawBed && StrawBed.Left(this, pair.Value) <= 0 || Sees(pair.Value.Pos) && Find(pair.Key) == null) forgotten.Add(pair.Key);
        foreach (var id in forgotten) S.Remembered.Remove(id);
        bool seekOre = !Remote && !Reached(Goals.OreSeen);
        // Only the look is remembered: no inventory, and no fire, heat or work, so nothing out of sight smokes or glows.
        foreach (var t in S.Things) {
            // A firebug is never where it was last seen, and a page shows to one player: neither is part of the ground everyone remembers.
            if (t.CaveFloor != null || !Sees(t.Pos) && (t.Kind != ThingKind.Water || S.Remembered.ContainsKey(t.Id)
                || !Sees(Terrain.WaterPoint(Player))) || !t.TakesGround && t.MineDepositOf == 0) continue;
            if (seekOre && t.IsDeposit && t.Remaining > 0) {
                S.Milestones.Add(Goals.OreSeen);
                seekOre = false;
            }
            if (!S.Remembered.TryGetValue(t.Id, out var memory)) S.Remembered[t.Id] = memory = new Thing { Id = t.Id, Kind = t.Kind, Rotation = t.Rotation, BedBuiltAt = t.BedBuiltAt };
            memory.RememberedPlumbing = t.PlumbingInstalled;
            if (t.Kind == ThingKind.MountainStairs) {
                memory.MountainStairBaseHeight = t.MountainStairBaseHeight;
                memory.MountainStairBend = t.MountainStairBend;
                memory.MountainStairStage = t.MountainStairStage;
            }
            memory.Compost = t.Compost;
            memory.FirstBerryFruitAt = t.FirstBerryFruitAt;
            memory.BoarHoofprintsUntil = t.BoarHoofprintsUntil;
            memory.BoarHoofprintsFacing = t.BoarHoofprintsFacing;
            memory.BoarHoofprintsSpot = t.BoarHoofprintsSpot;
            if (HeavyLoad.Of(t.Kind) != null) memory.Rotation = t.Rotation;
            memory.Pos = t.Pos; memory.Remaining = t.Remaining; memory.Keep = t.Keep; memory.Progress = t.Progress; memory.MineStage = t.MineStage; memory.MineExcavated = t.MineExcavated; memory.MineTimberSupports = t.MineTimberSupports; memory.PierStage = t.PierStage; memory.FarmStage = t.FarmStage; memory.FarmCrop = t.FarmCrop; memory.OfTree = t.OfTree; memory.TreeStage = t.TreeStage;
            memory.MineSteelSupports = t.MineSteelSupports;
            memory.MineRubble = t.MineRubble; memory.MineLastIncidentDay = t.MineLastIncidentDay;
            memory.MineDepositOf = t.MineDepositOf;
        }
    }
    public bool Explored(Vector2 p) => p.X >= 0 && p.Y >= 0 && p.X < Terrain.Size && p.Y < Terrain.Size
        ? S.Explored[(int)p.Y * Terrain.Size + (int)p.X] != 0 : BadlandsExploration.Seen(S.BadlandsExplored, p);
    /// <summary>Finished days in a row, up to today, whose profit reached the goal.</summary>
    public int ProfitStreak => S.Profits.AsEnumerable().Reverse().TakeWhile(p => p >= Data.Goals.DailyProfit).Count();
    /// <summary>Once reached, the week of profit stays reached even if later days fall short.</summary>
    public bool ProfitGoalMet => S.Milestones.Contains("profit_week");
    public bool EndGoalsComplete => ProfitGoalMet && Goals.MinesComplete;
    private void CloseDay(int wages) {
        S.Profits.Add(S.DayRevenue - wages); S.DayRevenue = 0;
        if (ProfitStreak >= Data.Goals.ProfitDays) S.Milestones.Add("profit_week");
    }
    public string Serialize() => JsonSerializer.Serialize(S, GameData.Json);
    // ---------- Validation of saves and guests ----------
    /// <summary>Whether the order holds known goods, with individually delivered purchases named by kind and unboxed.</summary>
    private bool ValidOrder(TradeOrder order) {
        if (order.Shove is { Valid: false } || order.Health is not (> 0 and <= Worker.FullHealth)) return false;
        foreach (var (item, count) in order.Goods) {
            if (count <= 0) return false;
            if (order.Buying && (Item.IsObject(item) || Data.Items.GetValueOrDefault(item)?.FullOf != null)) {
                if (order.Crates != 0 || !Data.Market.Buys.ContainsKey(item)) return false;
            } else if (!KnownItem(item, true)) return false;
        }
        return true;
    }
    /// <summary>
    /// Whether an id names a known item or object, or a packed crate where <paramref name="packedCrates"/> allows one.
    /// </summary>
    private bool KnownItem(string item, bool packedCrates) {
        if (IsPacked(item)) return packedCrates && PackedId(item) > 0;
        if (!Item.IsKey(item)) return !Item.IsObject(item) && Data.Items.TryGetValue(item, out var def) && def.FullOf == null;
        string kind = Item.KindOf(item);
        return Item.IdOf(item) > 0 && Data.Items.ContainsKey(kind) && (Item.IsObject(kind) || Item.IsHolder(kind));
    }
    /// <summary>
    /// Whether every entry is a positive count of a known item, or of packed crates where
    /// <paramref name="packedCrates"/> allows them.
    /// </summary>
    private bool ValidCounts(IReadOnlyDictionary<string, int> items, bool packedCrates) {
        foreach (var (item, count) in items) if (count <= 0 || !KnownItem(item, packedCrates)) return false;
        return true;
    }
    /// <summary>
    /// Whether a box exists and holds only positive counts of known items, or of packed crates where
    /// <paramref name="packedCrates"/> allows them.
    /// </summary>
    private bool ValidInventory([NotNullWhen(true)] Inventory? box, bool packedCrates, bool canGrow = false) =>
        box?.Items != null && (!box.UnlimitedSlots || canGrow && box.Capacity == 0 && box.CarriedBy == Inventory.Carrier.None)
        && ValidCounts(box.Items, packedCrates) && box.ValidUnits(ValidObject);
    /// <summary>Whether an object in a box is whole: a lantern whose jar holds only firebugs, or a crate holding goods, no crate or barrel, and no more than it fits.</summary>
    private bool ValidObject(Item unit) => unit.Kind switch {
        Lanterns.Item => Lanterns.Valid(unit),
        Shotguns.Item => Shotguns.Valid(unit),
        ChopChopMeow.FishingRod.Item => ChopChopMeow.FishingRod.Valid(unit),
        Crate => unit.Id > 0 && unit.Contents is { Count: > 0 } goods && ValidInventory(goods, false) && goods.Count <= Data.CrateCapacity && Barrel.In(goods) == null,
        _ => unit.Id > 0 && unit.Contents is { Count: > 0, Items.Count: 1, Slots: 1 } held && held.Layout.Count == 1 && Vessels.LiquidIn(unit) is string liquid
            && Data.CapacityOf(unit.Kind, liquid) is int capacity && held.StackSize == capacity && held.Capacity == capacity && held.Count <= capacity
            && held.ValidUnits(_ => false)
    };
    /// <summary>
    /// Whether a player from a save or a joining guest carries only known items and has needs, torch and respawn timer within their limits.
    /// The crafting queue must hold only recipes made by hand.
    /// </summary>
    private bool ValidPlayer(PlayerState p, float time) {
        if (p.IceFall is { } fall && (!fall.Start.IsFinite() || !Terrain.InLake(fall.Start, -Terrain.Wade)
            || LakeIce.Center(LakeIce.SiteAt(fall.Start)) != p.Pos || !(time - fall.StartedAt is >= 0 and < IceFall.Seconds)
            || p.CaveFloor != null || p.BoatId != 0 || p.Health <= 0 || p.RespawnIn > 0)) return false;
        if (p.HotbarSlots == null || p.Crafting == null || p.Making == null || !ValidInventory(p.Backpack, true) || !p.Backpack.ValidFor(Inventory.Carrier.Player)
            || p.TimberFitting is { Valid: false }
            || p.LakeIceGatherOrder is < -LakeIce.TileLimit or > LakeIce.TileLimit) return false;
        foreach (var q in p.Crafting)
            if (q == null || !Hand(q.Recipe) || q.Count is <= 0 or > MaxQueued || q.SulfurPaidBatches < 0
                || q.SulfurPaidBatches > q.Count || q.SulfurPaidBatches > 0 && q.Recipe != Explosives.Powder) return false;
        if (p.Making != "" && !Hand(p.Making)) return false;
        if (p.CaveFloor is float floor && !Caves.Holds(p.Pos, floor) || !float.IsFinite(p.CaveYaw) || p.CaveBurns < 0) return false;
        if (!float.IsFinite(p.DoorTime) || p.DoorTime < 0 || !p.DoorFrom.IsFinite()
            || !p.DoorBody.IsFinite()) return false;
        if (p.Shove is { } hit && (!hit.Valid || p.Health <= 0 || p.CaveFloor.HasValue || p.BoatId != 0)) return false;
        // A player who left while dead comes back still waiting to respawn.
        return p.TemperatureReading.Valid && TemperatureCollapse.Valid(p) && FoodEffects.Valid(p) && (p.Health > 0 || p.Health <= 0 && p.RespawnIn > 0) && p.Thirst is >= 0 and <= 100
            && p.Torch >= 0 && p.Torch <= Data.CampfireSeconds && p.RespawnIn >= 0 && p.RespawnIn <= Data.RespawnSeconds;
    }
    /// <summary>
    /// Whether every building, worker and cart in a save holds only known items, every worker's tool is a known item,
    /// every building has its boxes, and every station is marked with, makes and counts batches of only recipes it makes.
    /// </summary>
    private bool ValidSettlement(SaveState save) {
        int day = DayAt(save.Time);
        if (!WolfPatrols.Valid(save, day) || !Explosives.Valid(save) || !Tunnel.Valid(save) || !Saltpeter.Valid(save)
            || !FishSchools.ValidRelocations(save.FishSchoolRelocations, save.Time) || !BatColonies.Valid(save.BatPopulations) || !DeerHabitat.Valid(save, day) || !TreeFalls.Valid(save)) return false;
        foreach (var t in save.Things) {
            if (t?.Inventory == null || !StrawBed.Valid(t, save.Time) || !CombatCorpses.Valid(t, save.Time, Data.DaySeconds, Data.HourSeconds)
                || !float.IsFinite(t.RainDousesAt) || t.RainDousesAt < 0 || t.Kind != ThingKind.Campfire && t.RainDousesAt != 0
                || t.CaveFloor is float floor && !Caves.Lies(t.Kind, t.Pos, floor)) return false;
            foreach (var box in Boxes(t))
                if (box != null && !ValidInventory(box, true, t.Kind == ThingKind.Chest && box == t.Inventory)) return false;
            if (t.Kind == ThingKind.Barrel && (t.Inventory.Slots != 1 || t.Inventory.StackSize != Barrel.Capacity
                || t.Inventory.Capacity != Barrel.Capacity || t.Inventory.Count != t.Inventory[Water.Liquid] && t.Inventory.Count != t.Inventory[BerryJam.Liquid]
                || t.Inventory.Count > Barrel.Capacity)) return false;
            if (t.PlumbingSlot is Inventory plumbingSlot && (!Plumbing.HasPlumbing(t.Kind) || plumbingSlot.Slots != 1
                || plumbingSlot.Capacity != Plumbing.InstallCost || plumbingSlot.StackSize != Plumbing.InstallCost
                || plumbingSlot.Count > Plumbing.InstallCost || plumbingSlot.Count != plumbingSlot[Plumbing.InstallMaterial])) return false;
            if (t.Kind == ThingKind.Farm && !Farms.ValidWater(t) || !TreePlanting.ValidGrowth(t) || !LeafSpots.Valid(t)) return false;
            if (!(t.Pressure >= 0 && t.Pressure <= 100 && t.PumpStrokeLeft >= 0 && t.PumpStrokeLeft <= WaterPumps.StrokeSeconds)
                || t.Kind != ThingKind.Pump && (t.Pressure != 0 || t.PumpStrokeLeft != 0)) return false;
            if (t.Kind == ThingKind.Hole && !GroundHoles.Valid(t)) return false;
            if (t.Repair is { } repair && (!repair.Valid || !Data.Buildings.ContainsKey(t.Kind))) return false;
            if (!Plumbing.ValidReceiver(t) || !GlassBlowing.Valid(t) || !BeehiveCokeOven.Valid(t) || !CokeFurnace.Valid(t) || !Lanterns.Valid(t) || !WeaponService.Valid(t)) return false;
            if (t.BurningFuel is string fuel ? !AnyRecipeBurns(t.Kind, fuel) || !(t.Burn > 0 && t.Burn <= StationFuel.Seconds(fuel))
                : t.Burner != null && t.Burn != 0) return false;
            // Only a wolf's carcass carries a wound of its own: a person's is in their corpse.
            if (!Enum.IsDefined(t.Wound) || t.Wound == Wound.BothHands || t.Wound != Wound.None && t.Kind != ThingKind.WolfCorpse) return false;
            if (t.Kind == ThingKind.Hut && (t.Inventory.Slots != 1 || t.Inventory.StackSize != 1 || t.Inventory.Count > 1
                || t.Inventory.Count == 1 && (Barrel.In(t.Inventory) is not string barrel || Barrel.LiquidOf(t.Inventory.Object(barrel)) != Water.Liquid))) return false;
            // A building has the boxes its kind is made with.
            if (SlotRules(t.Kind).Length > 0 && t.Tools == null || Burns(t.Kind) && t.Burner == null || t.Kind == ThingKind.Signpost && t.Wages == null
                || t.Kind is ThingKind.Signpost or ThingKind.Farm or ThingKind.Packer or ThingKind.Mine or ThingKind.SulfurQuarry && t.Output == null) return false;
            if (t.Kind == ThingKind.SulfurQuarry && (t.CaveFloor != null || !ChopChopMeow.SulfurQuarry.OnFloor(t.Pos)
                || t.Output!.Slots != 1 || t.Output.StackSize != Worker.BagStack || t.Output.Count != t.Output[SulfurDeposit.Item])) return false;
            if (t.Keep != "" && !Makes(t, t.Keep) || t.Making != "" && !Makes(t, t.Making)) return false;
            if (t.PickedRecipe is string picked && (!Makes(t, picked) || t.Processing || t.Batches > 0)) return false;
            // Batches wait only for the recipe asked for, which is the one in progress when there is one.
            if (t.Batches is < 0 or > MaxQueued || t.Asked != "" && !Makes(t, t.Asked) || t.Batches > 0 && (t.Asked == "" || t.Making != "" && t.Making != t.Asked)) return false;
        }
        foreach (var w in save.Workers)
            if (w == null || !Enum.IsDefined(w.Tier) || w.HealthLost is not (>= 0 and < Worker.FullHealth)
                || !MedicalLeave.Valid(w, day)
                || w.DrainingLiquid is string liquid && Data.VesselFor(liquid) == null || w.CanningHaulTarget < 0
                || w.FarmWaterStop < 0 || w.FarmWaterStop >= BarrelHaul.FarmStops || !TunnelJobs.ValidWorker(w, Tunnel.PileLimit)
                || !ValidJobs(w.Jobs) || !ValidToolSlot(w.ToolSlot) || !ValidInventory(w.Bag, true)
                || !w.Bag.ValidFor(Inventory.Carrier.Worker) || w.Shove is { Valid: false }) return false;
        foreach (var order in save.Orders) if (order?.Goods == null || !ValidOrder(order) || order.Cargo != null && !ValidInventory(order.Cargo, true)) return false;
        return true;
    }
    /// <summary>Whether a worker's tool slot from a save is one slot holding nothing or one tool.</summary>
    private bool ValidToolSlot(Inventory? slot) =>
        ValidInventory(slot, true) && slot.Slots == 1 && slot.Count <= 1 && (slot.First() is not string item || FitsWorkerToolSlot(item));

    /// <summary>Empties the hotbar slots that name nothing the game knows or the player carries, such as a packed crate since sold.</summary>
    private void TidyHotbar(PlayerState p) {
        p.HotbarSlots = Enumerable.Range(0, 9).Select(i => p.HotbarSlots.ElementAtOrDefault(i) is string id && (Data.Items.ContainsKey(id) || Data.IsBuilding(id) || p.Backpack[id] > 0) ? id : "").ToList();
        p.ActiveHotbar = Math.Clamp(p.ActiveHotbar, -1, 8);
        if (Data.ItemDefinition(p.InHand ?? "")?.Tool is null or "") p.InHand = "";
        Lanterns.KeepInHand(p);
        TidyBindings(p);
    }
    private bool Hand(string recipe) => Data.Recipes.TryGetValue(recipe, out var r) && r.Hand;
    /// <summary>Brings the stacks of every inventory of a freshly parsed save in line with its totals.</summary>
    private static void RebuildAllStacks(SaveState save) {
        foreach (var player in save.Players.Concat(save.Absent.Values)) player?.Backpack?.RebuildStacks();
        foreach (var worker in save.Workers) { worker?.Bag?.RebuildStacks(); worker?.ToolSlot?.RebuildStacks(); }
        foreach (var order in save.Orders) order?.Cargo?.RebuildStacks();
        foreach (var thing in save.Things) RebuildThing(thing);
        foreach (var thing in save.Remembered?.Values ?? Enumerable.Empty<Thing>()) RebuildThing(thing);
        static void RebuildThing(Thing? thing) {
            if (thing == null) return;
            foreach (var box in Boxes(thing)) box?.RebuildStacks();
            thing.Lantern?.Contents?.RebuildStacks();
        }
    }

    /// <summary>
    /// Takes over a save written by this version of the game.
    /// One from any other version is refused rather than converted, and one that is incomplete, names unknown items or recipes or holds values out of range is refused rather than repaired.
    /// </summary>
    public void Deserialize(string json) {
        var loaded = JsonSerializer.Deserialize<SaveState>(json, GameData.Json) ?? throw new InvalidOperationException("Invalid save.");
        if (loaded.Version != new SaveState().Version) throw new InvalidOperationException("This save is from another version of the game and cannot be loaded. Start a new game.");
        if (!LakeIce.ValidSaved(loaded, DayAt(loaded.Time)))
            throw new InvalidOperationException("This save holds invalid ice holes.");
        if (loaded.Things == null || loaded.Workers == null || loaded.Orders == null || loaded.Ferries == null || loaded.Wolves == null || loaded.Demand == null || loaded.Milestones == null || loaded.Obtained == null || loaded.Prices == null
            || loaded.Remembered == null || loaded.GravelPaths == null || loaded.GravelPaths.Exists(tile => (uint)tile >= Terrain.Size * Terrain.Size) || loaded.GravelPaths.Distinct().Count() != loaded.GravelPaths.Count || !Beach.Valid(loaded.StrippedSand)
            || !SteelPipes.ValidLayout(loaded.SteelPipes) || !this.SteelPipes.ValidContents(loaded.PipeWater, loaded.PipeJam, loaded.SteelPipes, loaded.PipeRepairs)
            || loaded.Profits == null || loaded.Explored?.Length != Terrain.Size * Terrain.Size || loaded.BadlandsExplored is { } fog && fog.Length != BadlandsExploration.Bytes || loaded.Absent.Count == 0)
            throw new InvalidOperationException("Unsupported or incomplete save.");
        loaded.Players = new();
        // Until its machines join, the save's world runs as the player no machine has claimed, else the first.
        loaded.Actor = loaded.Absent.GetValueOrDefault("") ?? loaded.Absent.Values.First();
        RebuildAllStacks(loaded);
        int day = DayAt(loaded.Time);
        if (loaded.Things.Concat(loaded.Remembered.Values).Any(t => !Enum.IsDefined(t.Kind) || !FallenTrunk.Valid(t) || !HandheldSaw.Valid(t) || !SawingStation.Valid(t) || !HeavyLoad.Valid(t) || !ChopChopMeow.Mines.Valid(t, day) || !Piers.Valid(t) || !Workshops.Valid(t) || !MountainStairs.Valid(t) || !SulfurDeposit.Valid(t) || !Farms.ValidStage(t) || !TreePlanting.ValidStage(t) || !BerryPlanting.Valid(t) || t.Rotation != 0 && t.Kind is not (ThingKind.Saltpeter or ThingKind.FallenTrunk or ThingKind.LoosePlanks) && HeavyLoad.Of(t.Kind) == null && (t.Kind is not (ThingKind.Crate or ThingKind.Barrel or ThingKind.Lantern or ThingKind.SteamEngine) && !Data.Buildings.ContainsKey(t.Kind) || !Construction.ValidRotation(t.Kind, t.Rotation)))) throw new InvalidOperationException("Unsupported or incomplete save.");
        if (!MineOre.Valid(loaded.Things)) throw new InvalidOperationException("The save has missing or invalid mine ore deposits.");
        if (!ChopChopMeow.GeologicalSurveys.Valid(loaded.GeologicalSurveyOrders, loaded.GeologistVisit, DayAt(loaded.Time), loaded.Things))
            throw new InvalidOperationException("The save has invalid geological survey orders.");
        if (loaded.RatBurrows == null || loaded.RatNight < 0 || loaded.RatNight > (int)(loaded.Time / Data.DaySeconds) + 1
            || loaded.RatBurrows.Any(b => b == null || !b.Valid() || b.Id >= loaded.NextId)
            || loaded.RatBurrows.Select(b => b.Id).Distinct().Count() != loaded.RatBurrows.Count)
            throw new InvalidOperationException("This save holds an invalid rat burrow.");
        if (loaded.Owls == null || loaded.Owls.Any(owl => owl == null || !owl.Valid() || owl.Id >= loaded.NextId || owl.TargetBurrow >= loaded.NextId)
            || loaded.Owls.Select(owl => owl.Id).Distinct().Count() != loaded.Owls.Count)
            throw new InvalidOperationException("This save holds an invalid owl flight.");
        if (loaded.Wolves.Any(w => w == null || !Enum.IsDefined(w.Mode) || (w.Mode == WolfMode.Eat) != (w.Meal > 0) || !WolfDeer.Valid(w) || !WolfCounter.ValidSavedPath(w) || !WolfHunt.ValidSavedReaction(w) || w.Jump is { Valid: false }))
            throw new InvalidOperationException("This save holds an invalid wolf movement.");
        if (loaded.DenWolves == null || loaded.DenWolves.Any(w => w == null || w.CaveFloor == null || w.DenHunt != null)
            || loaded.Wolves.Concat(loaded.DenWolves).Any(w => (uint)w.Den >= (uint)WolfPatrols.Dens.Length || w.CaveFloor is float floor && !float.IsFinite(floor)
                || w.DenHunt is { Valid: false } || w.DenHunt != null && w.CaveFloor == null))
            throw new InvalidOperationException("This save holds an invalid wolf in a den.");
        if (loaded.Boars == null || loaded.Boars.Any(b => b == null || !b.Valid()) || loaded.Boars.Select(b => b.Id).Distinct().Count() != loaded.Boars.Count)
            throw new InvalidOperationException("This save holds an invalid Badlands boar.");
        if (loaded.Absent.Values.Any(p => p == null || !ValidPlayer(p, loaded.Time) || !Diary.Valid(p, loaded)) || !ValidSettlement(loaded) || !Boats.Valid(loaded) || !Ferries.Valid(loaded) || !FishNets.Valid(loaded.FishNets, loaded.NextId) || !BoatFishing.Valid(loaded) || !ChopChopMeow.LandClaims.ValidPurchases(loaded.PurchasedLandClaims)) throw new InvalidOperationException("This save holds unknown items or values out of range and cannot be loaded.");
        if (!BeehiveCokeOven.RestorePlayerLoads(loaded)) throw new InvalidOperationException("This save holds invalid oven operators.");
        // Network peer IDs change when players return. Release their sheds while those IDs still identify each builder.
        S = loaded;
        foreach (var mine in loaded.Things.Of(ThingKind.Mine)) mine.MineFittingBeam = 0;
        Mines.RestoreTimberLimit();
        Farms.ApplySeason(Season);
        Workshops.BeginTick();
        Bats.Initialize();
        foreach (var worker in loaded.Workers) {
            worker.HeavyCarryId = 0;
            SulfurQuarry.Resume(worker);
        }
        foreach (var player in loaded.Absent.Values) player.HeavyCarryId = player.RescueCarrier = 0;
        foreach (var load in loaded.Things.Of(ThingKind.Log)) { load.HeavyCarried = false; load.HeavyOrderBy = 0; }
        foreach (var load in loaded.Things.Of(ThingKind.SteelBeam)) { load.HeavyCarried = false; load.HeavyOrderBy = 0; load.Progress = 0; }
        foreach (var station in loaded.Things.Of(ThingKind.SawingStation)) SawingStation.ResetCrew(station);
        Tunnel.ClearEmbeddedActors();
        CokeOven.ClearEmbeddedActors();
        foreach (var p in loaded.Absent.Values) {
            TidyHotbar(p); Piers.Release(p); p.FishingCast = null; p.FishingCatch = null; p.FishNetHandling = null;
        }
        // A server sends this player away again until each player joins.
        var local = loaded.Actor;
        CokeFurnace.RestoreLocalOperator(local.Id);
        loaded.Absent.Remove(local.Key);
        local.Id = 1; local.SleepingAt = 0; Forget(local); loaded.Players.Add(local);
        CokeOven.ResumePlayerLoad(local);
        emptied.Clear();
        toolsChanged = true;
        foreach (var t in S.Things.Of(ThingKind.Toolstation)) WatchTools(t);
        gatherClock = 0; ExploredRevision++; Look();
        Replaced?.Invoke();
    }
}
