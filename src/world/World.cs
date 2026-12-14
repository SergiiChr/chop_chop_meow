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
    /// <summary>A building's turn in radians from its original direction, positive from X toward Y on the ground.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Rotation { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public BoatState? Boat { get; set; }
    public int Remaining { get; set; }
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
    public Inventory Inventory { get; set; } = new();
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
    /// <summary>The recipe a player selected between batches, cleared when the station starts or is given work.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? PickedRecipe { get; set; }
    private string? making, keep, asked;
    // Saves and updates carry these only when set, so a tree or a rock carries none of them.
    [JsonInclude, JsonPropertyName("Recipe"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] internal string? SavedMaking { get => making; set => Making = value ?? ""; }
    [JsonInclude, JsonPropertyName("Keep"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] internal string? SavedKeep { get => keep; set => Keep = value ?? ""; }
    [JsonInclude, JsonPropertyName("Asked"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] internal string? SavedAsked { get => asked; set => Asked = value ?? ""; }
    public float Progress { get; set; }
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
    public float Burn { get; set; }
    /// <summary>World time when this straw bed was laid.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BedBuiltAt { get; init; }
    /// <summary>When a berry bush fruits again or a leaf spot replaces an acorn, or zero while full.</summary>
    public float Regrow { get; set; }
    /// <summary>Acorns still missing from a leaf spot after gathering.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LeafAcornsTaken { get; set; }
    /// <summary>The tree that left this stump or leaf spot. Stumps use its species and size to match the trunk.</summary>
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
    /// <summary>How many quarter-metre steps of rock have been excavated beyond the entrance.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int MineExcavated { get; set; }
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
    /// <summary>Growth seconds left in the liter already in use by the plot.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float FarmWaterLeft { get; set; }
    /// <summary>A pile turned into compost: it takes leaves, grass and food and slowly turns them into fertilizer.</summary>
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
}
/// <summary>
/// Reads and writes the hand's queue as an array of its entries with a plain loop.
/// Every player's entry in a world update carries a queue, and the generic list writer allocates on each call.
/// </summary>
public sealed class QueueJson : JsonConverter<List<Queued>> {
    private static readonly JsonEncodedText RecipeName = JsonEncodedText.Encode(nameof(Queued.Recipe)), CountName = JsonEncodedText.Encode(nameof(Queued.Count));

    public override List<Queued> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("A queue is an array.");
        var queue = new List<Queued>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) {
            if (reader.TokenType != JsonTokenType.StartObject) throw new JsonException("A queue entry is an object.");
            var q = new Queued();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject) {
                if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("A queue entry holds names and values.");
                bool recipe = reader.ValueTextEquals(RecipeName.EncodedUtf8Bytes), count = reader.ValueTextEquals(CountName.EncodedUtf8Bytes);
                reader.Read();
                if (recipe) q.Recipe = reader.GetString() ?? "";
                else if (count) q.Count = reader.GetInt32();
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
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }
}
public enum WorkerWorkState { Idle, Gathering, Pumping, Hammering, Blocked, Resting, Digging, Perching, Blowing, Boatbuilding, TunnelShoveling, TunnelPicking, TunnelStepping, LoadingCokeOven }
