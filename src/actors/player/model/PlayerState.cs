using System.Collections.Generic;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>One player's body and belongings, saved with the world under the key of the machine they play from.</summary>
public sealed class PlayerState {
    internal CrossingMotion SurfaceCrossing;
    internal CrossingRange ReportedCrossing;
    internal int ReportedCrossingWarp;
    /// <summary>The crossing this player's machine last reported, fitted to the ledge here (<see cref="Footing.Reported"/>).</summary>
    internal (Vector2 Start, Vector2 End, SurfaceCrossing? Plan) ReportedPlan;
    /// <summary>The key of the machine this player plays from, which the save stores them under; empty until a machine claims them.</summary>
    [JsonIgnore] public string Key { get; set; } = "";
    /// <summary>Network peer id while playing on a server; 1 in a world this machine runs itself.</summary>
    [JsonIgnore] public Strength Strength => Strength.Ordinary;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int HeavyCarryId { get; set; }
    [JsonIgnore] internal Vector2 CarryDirection { get; set; }
    /// <summary>Who is currently carrying this player: a positive player id or a negated worker id.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int RescueCarrier { get; set; }
    internal Vector2 RescueDirection;
    internal float RescueIntentFor, RescueRetry;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public int Id { get; set; } = 1;
    /// <summary>The oven this saved player is loading, independent of their current network peer ID.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LoadingCokeOvenId { get; set; }
    /// <summary>The oven this saved player is raking, even while disconnected.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int RakingCokeOvenId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public TimberSupportFitting? TimberFitting { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float PlayerX { get; set; } = Terrain.Spawn.X;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float PlayerY { get; set; } = Terrain.Spawn.Y;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Health { get; set; } = 100;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Hunger { get; set; } = 100;
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Thirst { get; set; } = 100;
    public double Temperature { get; set; }
    public SunExposure SunExposure { get; set; }
    public TemperatureExposure TemperatureExposure { get; set; }
    public TemperatureTrend TemperatureTrend { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public TemperatureCollapseCause TemperatureCollapse { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double UninterruptedTemperatureExposure { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public double TemperatureExposureAfterCollapse { get; set; }
    [JsonIgnore] public bool TemperatureCollapsed => TemperatureCollapse != TemperatureCollapseCause.None;
    [JsonIgnore]
    public PlayerTemperature TemperatureReading {
        get => new(Temperature, SunExposure, TemperatureExposure, TemperatureTrend, TemperatureCollapse);
        internal set => (Temperature, SunExposure, TemperatureExposure, TemperatureTrend, TemperatureCollapse) = (value.Level, value.SunExposure, value.Exposure, value.Trend, value.Collapse);
    }
    /// <summary>Seconds left of each timed food effect.</summary>
    public double CarbLoadLeft { get; set; }
    public double ProteinRecoveryLeft { get; set; }
    public double VitaminsLeft { get; set; }
    /// <summary>The part of <see cref="Health"/> that Vitamins lets damage spend first.</summary>
    public float BonusHealth { get; set; }
    public Inventory Backpack { get; set; } = new() { Slots = 24, CarriedBy = Inventory.Carrier.Player };
    public List<string> HotbarSlots { get; set; } = new() { "steel_axe", "steel_pick", "chest", "campfire", "furnace", "anvil", "bench", "berries", Water.Full };
    public int ActiveHotbar { get; set; }
    /// <summary>A tool selected in hand from the backpack without a hotbar slot, or empty; while one is, no hotbar slot is selected.</summary>
    public string InHand { get; set; } = "";
    /// <summary>The lantern taken in hand, independent of tool selection; zero when none is equipped.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LanternInHand { get; set; }
    /// <summary>Recipes waiting in the personal crafting menu, one entry per recipe in the order first queued; their inputs are already taken from the backpack.</summary>
    [JsonConverter(typeof(QueueJson))] public List<Queued> Crafting { get; set; } = new();
    /// <summary>The hand recipe being made now, taken off the queue when work on it started, or empty.</summary>
    public string Making { get; set; } = "";
    /// <summary>Seconds spent on <see cref="Making"/>, at the speed of the tool used.</summary>
    public float CraftTime { get; set; }
    /// <summary>Burn time left on the backpack torch the player has lit, shown in the left hand, or zero for none; it only burns while lit, and goes once the backpack has no torch.</summary>
    public float Torch { get; set; }
    /// <summary>The height of the cave floor the player stands on against the valley floor, or null on the surface.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float? CaveFloor { get; set; }
    /// <summary>The way the player faces underground, in radians on the ground.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float CaveYaw { get; set; }
    /// <summary>Times a lit torch has burned the player in a crawl.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int CaveBurns { get; set; }
    internal CaveTorchHeat CaveHeat;
    /// <summary>Seconds since a torch last burned the player, which their flinch plays from.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float CaveBurnAge { get; set; } = 1;
    internal bool CaveFarMessage;
    public bool TorchLit { get; set; }
    /// <summary>The partly burned torch was put back into the backpack until it is lit again.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool TorchStowed { get; set; }
    /// <summary>Seconds left striking flint and steel before the torch catches.</summary>
    public float TorchKindling { get; set; }
    /// <summary>Seconds left striking flint and steel at a charge's fuse before it catches.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float FuseKindling { get; set; }
    /// <summary>The charge whose fuse this player is striking a light at.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FuseCharge { get; set; }
    public float RespawnIn { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public IceFall? IceFall { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Drowned { get; set; }
    /// <summary>A blast tore this player apart, so on waking they are not told of a box of belongings to recover.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Blown { get; set; }
    /// <summary>A wolf has pinned the player; it stays set through the following death until respawn.</summary>
    public bool Mauled { get; set; }
    /// <summary>A player who collapses in a boat stays in their seat.</summary>
    internal bool Prone => Mauled || SleepingAt != 0 || TemperatureCollapsed && BoatId == 0;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public BoarHit? BoarHit { get; set; }
    /// <summary>
    /// The way a pinned player faced as they went over backward (<see cref="Knockdown"/>): toward the wolf that leapt at
    /// them, or into the cabin they were tugged out of.
    /// </summary>
    [JsonIgnore] public Vector2 DownedToward { get => new(DownedTowardX, DownedTowardY); set { DownedTowardX = value.X; DownedTowardY = value.Y; } }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float DownedTowardX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float DownedTowardY { get; set; }
    /// <summary>Seconds since a wolf pinned the player, which their fall goes by.</summary>
    [JsonIgnore] public float DownedFor { get; set; }
    /// <summary>Id of the cabin the player is inside, or zero; inside, wolves back off and the player is hidden.</summary>
    public int Sheltered { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int BoatId { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int BoatSeat { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float LastLandingX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float LastLandingY { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public BoatStep BoatStep { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BoatStepStarted { get; set; }
    /// <summary>How far a passenger had moved to the oars when they also chose to step ashore.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BoatHandoff { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool BoatStepLeft { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BoatShoreX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float BoatShoreY { get; set; }
    [JsonIgnore] public Vector2 BoatShore { get => new(BoatShoreX, BoatShoreY); set { BoatShoreX = value.X; BoatShoreY = value.Y; } }
    /// <summary>The Pier where this player works or is walking clear of the slip after launch, or zero when free to move.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PierShed { get; set; }
    /// <summary>The cabin or straw bed a player is sleeping in, or zero while awake.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int SleepingAt { get; set; }
    public int CabinEntry { get; set; }
    /// <summary>What the player is doing at a cabin's door, which <see cref="DoorCabin"/> names.</summary>
    public Doorway Door { get; set; }
    public int DoorCabin { get; set; }
    /// <summary>Seconds into <see cref="Door"/>.</summary>
    public float DoorTime { get; set; }
    public float DoorFromX { get; set; }
    public float DoorFromY { get; set; }
    public float DoorBodyX { get; set; }
    public float DoorBodyY { get; set; }
    /// <summary>Where the body began its current doorway step, and where it is along that step now.</summary>
    [JsonIgnore]
    public Vector2 DoorFrom {
        get => new(DoorFromX, DoorFromY);
        set { DoorFromX = value.X; DoorFromY = value.Y; }
    }
    [JsonIgnore]
    public Vector2 DoorBody {
        get => new(DoorBodyX, DoorBodyY);
        set { DoorBodyX = value.X; DoorBodyY = value.Y; }
    }
    /// <summary>
    /// Seconds left of the step back down off a cabin's step once done knocking, from where the body stood on it
    /// (<see cref="DoorFrom"/>) to where the player stands; they can move and swing all the while.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float SteppingDown { get; set; }
    /// <summary>The player sprinted to the door, so they step in at a run and slam it.</summary>
    public bool DoorRush { get; set; }
    /// <summary>When the player came to the door, numbered by <see cref="SaveState.DoorArrivals"/>, which sets who of those tugged back out goes in first.</summary>
    public int DoorQueued { get; set; }
    /// <summary>The parts of the diary this player has taken, in the order taken.</summary>
    public List<DiaryFind> DiaryFinds { get; set; } = new();
    /// <summary>The numbers of the diary days this player has opened to read.</summary>
    public List<int> DiaryRead { get; set; } = new();
    /// <summary>The find whose pop-up waits for this player to take it, or none; until they do, they are busy.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public DiaryFind DiaryFinding { get; set; }
    /// <summary>
    /// The page that fell off a tree for this player, or zero.
    /// Once it is picked up or cleared away, the id names nothing, since no id is used twice.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int FallenPage { get; set; }
    /// <summary>The resource the player is working on, so other machines can show it.</summary>
    public int GatherTarget { get; set; }
    /// <summary>One plus the ice hole tile, negative while breaking ice and zero when idle.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int LakeIceGatherOrder { get; set; }
    /// <summary>A nettle or anything else that stings took health from the player while they picked it this tick; carried so every machine hears them groan.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Stung { get; set; }
    /// <summary>The held dig, numbered by the window that started it, or zero when idle.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int DigAttempt { get; set; }
    /// <summary>The tile being dug, one plus its index in the map's rows.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int DiggingTile { get; set; }
    /// <summary>Whether the server has recorded enough shovel work for the window to finish the dig.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool DigReady { get; set; }
    /// <summary>The held pour of a bucket, numbered by the window that started it, or zero when idle.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PourAttempt { get; set; }
    /// <summary>The farm plot or sapling a pour waters, or zero for one onto open ground.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PourTarget { get; set; }
    /// <summary>The tile a pour lands on, on open ground or under the plot or sapling it waters: one plus its index in the map's rows.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int PouringTile { get; set; }
    /// <summary>The item selected on the hotbar, which shows in the player's hand, so other machines can show it.</summary>
    public string Selected { get; set; } = "";
    /// <summary>The stack this player holds on the cursor, or null, for their own window to show; the server builds it from <see cref="HeldSlot"/> each time it sends the player.</summary>
    public HeldStack? HeldStack { get; set; }
    /// <summary>Moving with Shift held, which drains food and drink faster; carried so other machines show the run.</summary>
    public bool Sprinting { get; set; }
    /// <summary>The step their run is in as the keys change it (<see cref="Momentum"/>); carried so other machines show it.</summary>
    public MoveStep Step { get; set; }
    /// <summary>Seconds left of the brighter flare that follows a torch swing.</summary>
    public float TorchFlare { get; set; }
    /// <summary>The way the player points a selected shotgun, in radians on the ground; carried so other machines show it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Aim { get; set; }
    /// <summary>How steeply up they point it, in radians, to have it on the spot under their aim dot; carried the same way.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float AimPitch { get; set; }
    /// <summary>The shells the reload in progress loads, or zero while none is; and the seconds into it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int ReloadShells { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float ReloadTime { get; set; }
    /// <summary>The shotgun is open with no shell to load, only to throw its spent casings out.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Emptying { get; set; }
    /// <summary>The line in the water while fishing, shared with the other players.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FishingCast? FishingCast { get; set; }
    /// <summary>The fish this player is bringing in, shared with the other players.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FishingCatch? FishingCatch { get; set; }
    /// <summary>The Nettle fish net this player is throwing or collecting, shared with the other players.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public FishNetHandling? FishNetHandling { get; set; }
    /// <summary>Counts moves the simulation made, such as a respawn; a guest only takes its own position from the host when it changes.</summary>
    public int Warp { get; set; }
    /// <summary>Which shirt colour tells this player apart: the first one no other player wears when they join.</summary>
    public int Shirt { get; set; }
    [JsonIgnore] public Vector2 Pos { get => new(PlayerX, PlayerY); set { PlayerX = value.X; PlayerY = value.Y; } }
    // Only the host's simulation uses these.
    internal float GatherClock, AttackClock, DigWork, PourClock;
    internal (int Log, float Seconds) Sawing;
    /// <summary>Seconds until the shotgun can fire again, and until a reload starts by itself after its last shell.</summary>
    internal float ShotClock, ReloadIn;
    /// <summary>The shotgun being reloaded, or about to be, by its key.</summary>
    internal string ReloadGun = "";
    /// <summary>Whether the reload in progress dropped casings, which clink as they reach the ground.</summary>
    internal bool CasingsDropped;
    /// <summary>World time when this sleeper has finished lying down and time can speed up.</summary>
    internal float SleepReadyAt;
    /// <summary>A wolf is within hearing range and this sleeper is not in a locked cabin.</summary>
    internal bool HearsWolves;
    internal Thing? DigSubject;
    /// <summary>Seconds since the player last moved or gathered; hand crafting only goes on while they stand still.</summary>
    internal float Still;
    /// <summary>Where the pack last saw the player, so a wolf starting a bite can lead their run.</summary>
    internal (Vector2 Pos, int Warp)? LastHuntPosition;
    /// <summary>The way the pack last saw the player run, a unit vector or zero, and the seconds they have stood since.</summary>
    internal Vector2 HuntCourse;
    internal float HuntStood;
    internal bool Busy, PackAttack;
    /// <summary>The direction and posture of a fatal wolf blow, until the simulation brings the player down.</summary>
    internal (Vector2 Direction, bool Prone)? FatalWolfBlow;
    /// <summary>World time when a pinning wolf's next bite can show another impact.</summary>
    internal float NextMaulingImpact;
    /// <summary>The swing this player has started that has yet to land.</summary>
    internal Swing? Swing;
    /// <summary>The next axe swing is the sideways sweep: it takes turns with the overhead chop.</summary>
    internal bool SweepNext;
    internal readonly List<float> TorchSwings = new();
    /// <summary>The wolves, workers and players already touched by the working end of this swing.</summary>
    internal readonly List<object> SwingHits = new(16);
    /// <summary>Server: the inventory and slot the held stack lies in; the slot keeps its identity when a swap or a sort moves it.</summary>
    internal Inventory? HeldBox;
    internal Inventory.Slot? HeldSlot;
}
