using System.Collections.Generic;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>What a wolf is doing in the valley, alongside any player it is fighting.</summary>
public enum WolfMode { Patrol, Called, Home, Eat, HuntDeer, EatDeer, Geologist }

/// <summary>A wolf: where it is and what it is doing, saved with the world.</summary>
public sealed class Wolf : IWalker {
    public float X { get; set; }
    public float Y { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)] public float Health { get; set; } = 160;
    /// <summary>Seconds until the wolf may start its next snap at a player.</summary>
    public float Attack { get; set; }
    /// <summary>
    /// Seconds left in a snap at a player (<see cref="WolfSnap"/>): the wolf takes its last stride, then leaps and bites as it
    /// lands; zero while it is not snapping.
    /// </summary>
    public float Snap { get; set; }
    /// <summary>Seconds left of what a miss costs the wolf: a bound on past where it bit, then a stagger where it stands, facing along its leap.</summary>
    public float Recover { get; set; }
    /// <summary>Seconds left of the skid along its leap that follows a bite that landed.</summary>
    public float Skid { get; set; }
    /// <summary>Where the wolf aims to land: the spot it picked as it snarled, moved only along its leap.</summary>
    [JsonIgnore] public Vector2 SnapTo { get => new(SnapToX, SnapToY); set { SnapToX = value.X; SnapToY = value.Y; } }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float SnapToX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float SnapToY { get; set; }
    /// <summary>Where the wolf reckoned its player would be as its jaws close.</summary>
    [JsonIgnore] public Vector2 SnapAim { get; set; }
    /// <summary>
    /// The way its player ran as the wolf picked its landing, as long as the metres it can land further or shorter along
    /// that way; zero for a player who stood.
    /// </summary>
    [JsonIgnore] public Vector2 SnapGive { get; set; }
    /// <summary>The metres further along its leap than it first picked that the wolf now aims to land; negative for shorter.</summary>
    [JsonIgnore] public float SnapStretch { get; set; }
    /// <summary>Seconds left in the approach and flight of a throat leap, or zero.</summary>
    public float Leap { get; set; }
    /// <summary>True once the wolf has reached a downed player or a carcass and is feeding.</summary>
    public bool Feeding { get; set; }
    /// <summary>The wolf whose leap landed; it holds the player's throat.</summary>
    public bool Pinning { get; set; }
    /// <summary>The wolf tugging its player out of a cabin's doorway by the waist.</summary>
    public bool Tugging { get; set; }
    /// <summary>
    /// The side of the player another wolf tugs that this wolf holds by the arm: 1 for their left, -1 for their right, 0 for neither.
    /// </summary>
    public int Side { get; set; }
    /// <summary>The wolf holding an arm has bitten it: it bites once as it takes hold, or as soon after as its last bite is a second behind it.</summary>
    public bool SideBitten { get; set; }
    /// <summary>What the wolf is doing at the door of the cabin <see cref="DoorCheckCabin"/>, and for how many seconds.</summary>
    public DoorCheckStage DoorCheck { get; set; }
    public int DoorCheckCabin { get; set; }
    public float DoorCheckTime { get; set; }
    /// <summary>The cabins whose doors this wolf gave up on, locked or out of its reach; it leaves each alone until it is out of smell range of it.</summary>
    public List<int> Tried { get; set; } = new(TriedRoom);
    /// <summary>How many cabins a wolf has room to remember from the start, so giving up on one mid-game makes no new list.</summary>
    private const int TriedRoom = 4;
    /// <summary>The way from a player's throat to where a wolf that tugged them out lunges onto it from, or zero for one that pins them standing over them.</summary>
    [JsonIgnore] public Vector2 LungeFrom { get => new(LungeFromX, LungeFromY); set { LungeFromX = value.X; LungeFromY = value.Y; } }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float LungeFromX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float LungeFromY { get; set; }
    /// <summary>The wolf has growled at the player while closing in; it growls only once.</summary>
    [JsonIgnore] public bool Growled { get; set; }
    /// <summary>The wolf has broken from a walk into a sprint at the player; it growls once as it does.</summary>
    [JsonIgnore] public bool Sprinted { get; set; }
    /// <summary>Whether the wolf is galloping after its player.</summary>
    public bool Galloping { get; set; }
    /// <summary>What a torch has made of this wolf while it hunts a player: in follow mode, turned on them, or running from them.</summary>
    public FollowStage Follow { get; set; }
    /// <summary>
    /// A torch swing toward this wolf made it keep its distance, in follow mode (<see cref="WolfFollow"/>): it circles its
    /// player at the edge of the torchlight while the torch burns, walks back out to that circle first, or stands braced
    /// when they walk up to it.
    /// </summary>
    [JsonIgnore] public bool Following => Follow is FollowStage.BackingOff or FollowStage.Circling or FollowStage.Braced;
    /// <summary>Where its player stood when a wolf backing off last looked, which tells it whether they come after it.</summary>
    public Vector2 Watched { get; set; }
    /// <summary>
    /// The way a following wolf circles its player: 1 for clockwise on the map, -1 for the other way, and 0 until it is
    /// given one at random.
    /// </summary>
    public int Round { get; set; }
    /// <summary>The players this wolf ran from; it leaves each alone until it has been out of smell range of them.</summary>
    public List<int> Shunned { get; set; } = new();
    /// <summary>Seconds until a wolf standing its ground growls again.</summary>
    [JsonIgnore] public float GrowlIn { get; set; }
    /// <summary>Seconds left running away, after a torch burnt it or from a player who walked at it.</summary>
    public float Flee { get; set; }
    /// <summary>Seconds left reeling from a hit, knocked back and holding still before it runs or attacks again.</summary>
    public float Stagger { get; set; }
    /// <summary>Whether the blow it reels from threw it onto its side, where it lies until it gets up.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Toppled { get => toppled && Stagger > 0; set => toppled = value; }
    private bool toppled;
    /// <summary>Whether a player has landed a blow and the wolf now runs whenever it moves in the open.</summary>
    public bool Aggressive { get; set; }
    /// <summary>Whether this wolf has turned on its prey and no longer backs off from a torch or campfire.</summary>
    [JsonIgnore] internal bool IgnoresFire => Aggressive || Follow == FollowStage.Bold;
    /// <summary>The locked path after the first weapon hit: zero side means no repositioning is active.</summary>
    public int CounterSide { get; set; }
    public float CounterTime { get; set; }
    public float CounterMarkX { get; set; }
    public float CounterMarkY { get; set; }
    public float CounterBearing { get; set; }
    public float CounterRadius { get; set; }
    /// <summary>Seconds spent standing its ground after the first hit, after the stagger.</summary>
    public float Threaten { get; set; }
    /// <summary>
    /// Seconds left circling after a miss; the sign gives the direction, and zero means it has finished.
    /// </summary>
    public float Circle { get; set; }
    /// <summary>Id of the player this wolf hunts, or zero while it patrols, answers a howl or heads home.</summary>
    public int Target { get; set; }
    public WolfMode Mode { get; set; }
    /// <summary>Id of the body a wolf in <see cref="WolfMode.Eat"/> eats, or zero.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int Meal { get; set; }
    /// <summary>The valley deer this wolf is hunting or whose carcass it claimed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int DeerId { get; set; }
    /// <summary>The wolf's place at that carcass, counted from one, or zero while hunting.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int DeerSeat { get; set; }
    /// <summary>
    /// The way the wolf means to face, in radians: the way a patrolling wolf walks, which it keeps until the ground ahead is
    /// impassable, and for one hunting a player the way it runs, or the way to them while it stands, creeps or backs off.
    /// Its body turns toward it (<see cref="Facing"/>).
    /// </summary>
    public float Heading { get; set; }
    /// <summary>
    /// The way the wolf's body faces now, in radians, which the view draws and a blow is judged against: turned toward the
    /// way it goes as it goes (<see cref="WolfTurns"/>). A wolf that has not turned yet faces its <see cref="Heading"/>.
    /// </summary>
    public float Facing { get => facing ?? Heading; set => facing = value; }
    private float? facing;
    /// <summary>How fast the body turns, in radians a second.</summary>
    [JsonIgnore] public float FacingSpeed { get; set; }
    /// <summary>The spot a feeding wolf takes at a lying body, counted from 1, or 0 for none yet (<see cref="WolfFeeding.Spot"/>).</summary>
    [JsonIgnore] internal int FeedSpot { get; set; }
    /// <summary>Where a wolf that pinned a player stood as it took them down, which one that tugged them out lunges from.</summary>
    [JsonIgnore] public Vector2 PinFrom { get => new(PinFromX, PinFromY); set { PinFromX = value.X; PinFromY = value.Y; } }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float PinFromX { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float PinFromY { get; set; }
    /// <summary>How far the wolf stepped aside this tick from a packmate in its way, which it does without turning.</summary>
    [JsonIgnore] internal Vector2 SteppedAside { get; set; }
    /// <summary>Where the howl that called this wolf came from.</summary>
    public float CallX { get; set; }
    public float CallY { get; set; }
    [JsonIgnore] public Vector2 Call { get => new(CallX, CallY); set { CallX = value.X; CallY = value.Y; } }
    /// <summary>Seconds left turning where it stands to a player it smelled, before it howls at them.</summary>
    public float HowlIn { get; set; }
    /// <summary>Seconds left howling at a player it smelled; it stands still until it is done.</summary>
    public float Howl { get; set; }
    /// <summary>Seconds the current howl lasts in all, the length of its recording.</summary>
    public float HowlLength { get; set; }
    /// <summary>The ledge the wolf is approaching for a jump or already jumping.</summary>
    public WolfJump? Jump { get; set; }
    /// <summary>Where the wolf stood as this tick began, to tell whether its move took it to a ledge.</summary>
    [JsonIgnore] internal Vector2? TickFrom { get; set; }
    [JsonIgnore] public List<Vector2> Route { get; } = new();
    [JsonIgnore] public Vector2 RouteTarget { get; set; } = new(-100, -100);
    [JsonIgnore] public float RouteRetry { get; set; }
    /// <summary>The den, by its place in <see cref="WolfPatrols.Dens"/>, that this wolf lives in and goes back into.</summary>
    public int Den { get; set; }
    /// <summary>Whether this is its den's guard: it stays at the den and comes out only at a player crawling toward it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public bool Guard { get; set; }
    /// <summary>How high the cave floor under the wolf is while it is underground; null in the valley.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public float? CaveFloor { get; set; }
    /// <summary>The fight of a wolf in the caves with the player it is after: a den's guard, or a wolf that followed its player in; null otherwise.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public CaveHunt? DenHunt { get; set; }
    /// <summary>Tells wolves apart for other machines; zero until <see cref="World.NumberWolvesAndOrders"/>.</summary>
    public int Id { get; set; }
    [JsonIgnore] public Vector2 Pos { get => new(X, Y); set { X = value.X; Y = value.Y; } }

    /// <summary>Lets go of the arm it holds.</summary>
    public void LetGoOfArm() { Side = 0; SideBitten = false; }

    /// <summary>Ends its door check, whatever stage it is at.</summary>
    public void EndDoorCheck() { DoorCheck = DoorCheckStage.None; DoorCheckCabin = 0; DoorCheckTime = 0; }
}
