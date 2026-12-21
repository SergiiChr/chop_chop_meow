using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The valley's caves in <paramref name="world"/>: walking in through X1, moving along the passages under their
/// ceilings, and walking back out.
/// </summary>
public sealed class Caves(World world) {
    /// <summary>Metres in front of the cliff's foot where a player walking in goes underground, and where one walking out comes up.</summary>
    private const float EnterAt = .25f, LeaveAt = .35f;
    /// <summary>Metres in front of X1 at which a player on the surface starts to duck.</summary>
    private const float Duck = 1.1f;
    /// <summary>Metres from a wolf in a crawl that a player cannot come nearer than.</summary>
    private const float WolfFills = 1;
    /// <summary>Metres a second on hands and knees, and bent over; where they can stand, a player moves as they do outside.</summary>
    public const float CrawlSpeed = .8f, BentSpeed = 1.45f;

    private static CaveMap Map => ValleyCaves.Map;
    private static Mouth ValleyMouth => new(ValleyCaves.Entrance, ValleyCaves.Inward, .5f);
    private static Mouth BadlandsMouth => new(BadlandsTerrain.Mouth, BadlandsTerrain.Inward, .75f);

    private readonly struct Mouth(Vector2 at, Vector2 inward, float halfWidth) {
        public Vector2 Inward => inward;
        private float Depth(Vector2 p) => (p - at).Dot(inward);
        private float Aside(Vector2 p) => Math.Abs((p - at).Cross(inward));
        private bool Near(Vector2 p, float reach) => p.DistanceSquaredTo(at) < reach * reach;

        public bool UnderLintel(Vector2 p) => Near(p, Duck + .75f) && Depth(p) > -Duck && Aside(p) < halfWidth + .25f;

        public bool Enters(Vector2 from, Vector2 to) => Near(to, 1.4f) && Aside(to) <= halfWidth
            && Depth(to) is >= -EnterAt and <= 1 && Depth(from) < Depth(to);

        public bool Leaves(Vector2 to) => Near(to, 1.5f) && Depth(to) < -LeaveAt;
    }

    /// <summary>Whether the acting player is in the caves.</summary>
    public bool Underground => world.S.Actor.CaveFloor != null;
    /// <summary>The height of the floor the acting player stands on, against the valley floor.</summary>
    public float Floor => world.S.Actor.CaveFloor ?? 0;
    /// <summary>The way the acting player faces underground, as a step on the ground.</summary>
    public Vector2 Heading => Vector2.FromAngle(world.S.Actor.CaveYaw);

    /// <summary>The passage floor the acting player is on, or null on the surface.</summary>
    internal CaveSpot? Spot => world.S.Actor.CaveFloor is float floor && Map.Spot(world.Player, floor, out var spot) ? spot : null;

    /// <summary>How the acting player has to move under the ceiling over them.</summary>
    public CaveStance Stance => Spot?.Stance ?? CaveStance.Standing;

    /// <summary>How the ceiling over a player makes them move, for anyone in the game.</summary>
    public static CaveStance StanceOf(PlayerState player) {
        if (player.CaveFloor is float floor) return Map.Spot(player.Pos, floor, out var spot) ? spot.Stance : CaveStance.Standing;
        // A player about to step into either mouth from outside ducks under its lintel.
        return ValleyMouth.UnderLintel(player.Pos) || BadlandsMouth.UnderLintel(player.Pos) ? CaveStance.Bent : CaveStance.Standing;
    }

    /// <summary>Whether the ceiling over the acting player keeps them from walking upright, and so from jogging or sprinting.</summary>
    public bool Low => Stance != CaveStance.Standing;

    /// <summary>Metres a second the acting player covers bent over or on hands and knees.</summary>
    public float LowSpeed => Stance == CaveStance.Crawling ? CrawlSpeed : BentSpeed;

    /// <summary>Metres round X1 in which nothing may grow or lie, so the way in stays clear.</summary>
    private const float MouthClear = 2.5f;

    /// <summary>Whether a spot lies in or just outside X1, where nothing may grow or lie.</summary>
    public static bool InMouth(Vector2 at) => at.DistanceTo(ValleyCaves.Entrance) < MouthClear;

    /// <summary>Metres from the blocked far end at which a player has reached it, and at which its music takes over.</summary>
    private const float FarEndReach = 3, FarMusicReach = 12;
    internal const string FarEndMessage = "The tunnel leads to the other side of the valley, but the exit is blocked.";
    internal const string FirstBurnMessage = "Torch burns you in tight spaces";

    /// <summary>Whether the acting player, underground, is near enough to something lying in the caves to see it.</summary>
    public bool Sees(Thing thing) => thing.CaveFloor is float lies && Sees(thing.Pos, lies);

    /// <summary>Whether the acting player, underground, is near enough to a spot on a cave floor to see it.</summary>
    public bool Sees(Vector2 at, float floor) => world.S.Actor.CaveFloor is float here
        && Math.Abs(floor - here) < CaveMap.StepHeight && at.DistanceTo(world.Player) <= world.Data.SightRadius;

    /// <summary>Whether stone or its falling final pieces still close the far exit.</summary>
    public bool ExitBlocked {
        get {
            foreach (var stone in world.ThingsOf(ThingKind.Stone))
                if (CaveBlockage.Is(stone)) return stone.Remaining > 0 || world.Time - stone.Progress < CaveBlockage.CollapseSeconds;
            return false;
        }
    }

    /// <summary>The music for where the acting player is.</summary>
    public CaveMusicCue Music => !Underground ? CaveMusicCue.Outside
        : ValleyCaves.Ground(ValleyCaves.FarSide).DistanceTo(world.Player) <= FarMusicReach ? CaveMusicCue.FarExit : CaveMusicCue.Cave;

    /// <summary>What the caves do to the acting player over a moment: a lit torch burns them in a crawl, and the far end says it is blocked.</summary>
    internal void Tick(float dt) {
        var person = world.S.Actor;
        if (Spot is not { } spot || world.Dead) return;
        person.CaveBurnAge = Math.Min(1, person.CaveBurnAge + dt);
        Saltpeter.Look(world);
        bool atEnd = ValleyCaves.Ground(ValleyCaves.FarSide).DistanceTo(world.Player) <= FarEndReach;
        if (atEnd && ExitBlocked && !person.CaveFarMessage) world.Say(FarEndMessage);
        person.CaveFarMessage = atEnd;
        if (!person.CaveHeat.Tick(dt, world.TorchLit && spot.Stance == CaveStance.Crawling)) return;
        person.CaveBurnAge = 0;
        if (person.CaveBurns++ == 0) world.Say(FirstBurnMessage);
        person.Health = Math.Max(0, person.Health - CaveTorchHeat.Hit);
    }

    /// <summary>
    /// Lays what a new world's caves hold: the pile outside, the diary by the skeleton, a cold campfire with a half
    /// burned page in its ashes, what the dead left, and the saltpeter along the passages.
    /// </summary>
    internal void Furnish() {
        var blockage = world.Add(ThingKind.Stone, ValleyCaves.Ground(CaveBlockage.At), CaveBlockage.Stone);
        blockage.CaveFloor = CaveBlockage.At.Y;
        world.Add(ThingKind.CrumpledPage, ValleyCaves.Droppings, 1);
        Lay(ThingKind.CaveDiary, ValleyCaves.Diary, ValleyCaves.DiaryBack, 1, .34f, .2f);
        // The page lies on the campfire, so a click there takes the page first and reaches the campfire after.
        Lay(ThingKind.Campfire, ValleyCaves.Campfire, Vector2.Zero, 0, 0, .5f);
        Lay(ThingKind.CaveAshes, ValleyCaves.Campfire, Vector2.Zero, 0, 0, .5f);
        Lay(ThingKind.LostPickaxe, ValleyCaves.DeadEnds[0], ValleyCaves.DeadEndBacks[0], .9f, -.3f, .45f);
        Lay(ThingKind.LostTorch, ValleyCaves.DeadEnds[1], ValleyCaves.DeadEndBacks[1], .8f, .25f, .3f);
        Saltpeter.Furnish(world);
    }

    /// <summary>Lays a thing <paramref name="reach"/> metres across on the cave floor, <paramref name="along"/> metres back from a passage's end and <paramref name="aside"/> to its side.</summary>
    private void Lay(ThingKind kind, Vector3 end, Vector2 back, float along, float aside, float reach) {
        var at = ValleyCaves.OnFloor(end, back, along, aside, reach);
        world.Add(kind, ValleyCaves.Ground(at), 1).CaveFloor = at.Y;
    }

    /// <summary>
    /// Whether a building or a container stands alone, needing nothing of the valley, and so can go up underground.
    /// A cabin, a mine, a yard, pipes, a pump, a gravel path and a trading post each need its ground, water, ore or road.
    /// </summary>
    public static bool BuildsBelow(ThingKind kind) => kind is ThingKind.Chest or ThingKind.Campfire or ThingKind.StrawBed
        or ThingKind.Furnace or ThingKind.Reinforced or ThingKind.Anvil or ThingKind.Bench or ThingKind.Toolstation
        or ThingKind.Cooktable or ThingKind.Cannery or ThingKind.Packer or ThingKind.WeaponStation
        or ThingKind.Crate or ThingKind.Barrel or ThingKind.Lantern or ThingKind.ExplosiveCharge;

    internal const string NotBelow = "That cannot go up underground.";
    internal const string NoRoomBelow = "Choose open cave floor where you can stand upright.";
    internal const string NoFloorBelow = "Choose open cave floor.";

    /// <summary>Whether the acting player, underground, could stand upright at a spot on their level.</summary>
    internal bool Open(Vector2 at) => world.S.Actor.CaveFloor is float floor && Map.Stand(at, floor, out var spot) && spot.Stance == CaveStance.Standing;

    /// <summary>Whether a building or container has open floor under all of it at a spot, where one can stand upright. A charge needs only the floor.</summary>
    internal bool Fits(ThingKind kind, Vector2 at, float rotation) {
        bool low = kind == ThingKind.ExplosiveCharge;
        bool Floor(Vector2 spot) => low ? world.S.Actor.CaveFloor is float floor && Map.Stand(spot, floor, out _) : Open(spot);
        return FitsCircle(at, World.Footprint(kind)) && (kind != ThingKind.Reinforced
            || FitsCircle(at + World.BellowsFootprintOffset.Rotated(rotation), World.BellowsFootprintRadius));

        bool FitsCircle(Vector2 center, float radius) {
            if (!Floor(center)) return false;
            for (int i = 0; i < 8; i++) if (!Floor(center + Vector2.FromAngle(i * Mathf.Tau / 8) * radius)) return false;
            return true;
        }
    }

    /// <summary>
    /// The half burned page that still lies on a campfire for the acting player, or null.
    /// A click on that campfire is a click on the page, so the campfire cannot be fed before the page is taken.
    /// </summary>
    public Thing? PageOn(Thing fire) {
        if (fire.Kind != ThingKind.Campfire || fire.CaveFloor == null) return null;
        foreach (var page in world.ThingsOf(ThingKind.CaveAshes))
            if (page.Pos == fire.Pos && Diary.ShowsTo(world.S.Actor, page)) return page;
        return null;
    }

    /// <summary>Whether a thing lies on the acting player's level of the caves.</summary>
    internal bool OnMyLevel(Thing thing) => world.S.Actor.CaveFloor is float floor && thing.CaveFloor is float lies && Math.Abs(lies - floor) < CaveMap.StepHeight;

    /// <summary>Rests a thing on the cave floor under it, starting from the acting player's level unless one is given.</summary>
    internal void Rest(Thing placed, float? floor = null) =>
        placed.CaveFloor = ValleyCaves.OnFloor(new Vector3(placed.Pos.X, floor ?? Floor, placed.Pos.Y), Vector2.Zero, 0, 0, World.Footprint(placed.Kind)).Y;

    /// <summary>Takes a player walking on the surface underground when a step carries them into X1.</summary>
    internal bool Enter(Vector2 to) {
        Mouth mouth;
        if (ValleyMouth.Enters(world.Player, to)) mouth = ValleyMouth;
        else if (BadlandsMouth.Enters(world.Player, to)) mouth = BadlandsMouth;
        else return false;
        if (!Map.Stand(to, 0, out var spot)) return false;
        var person = world.S.Actor;
        person.CaveFloor = spot.Floor;
        person.CaveYaw = mouth.Inward.Angle();
        world.Player = to;
        return true;
    }

    /// <summary>Moves the acting player along the cave floor, sliding on its walls, and up to the surface when they walk out of X1.</summary>
    internal void Move(Vector2 step) {
        var person = world.S.Actor;
        var hunter = world.CaveDens.Hunter;
        if (person.CaveFloor is not float floor || hunter?.DenHunt is { Held: true }) return;
        var to = Map.Slide(world.Player, floor, step, out var spot);
        if (BlocksExit(world.Player, to) || world.WolfPatrols.Buries(spot) >= 0) return;
        // A wolf in a crawl fills it: there is no way past, only back.
        if (hunter?.DenHunt is { WolfOut: true, Stage: not CaveDenStage.Standing } hunt && to.DistanceTo(hunter.Pos) < WolfFills + CaveDens.Ahead(hunt)
            && to.DistanceTo(hunter.Pos) < world.Player.DistanceTo(hunter.Pos)) return;
        // What stands on the cave floor is walked round, as it is outside.
        var from = world.Player;
        foreach (var kind in World.WalkBlockers)
            foreach (var thing in world.ThingsOf(kind)) {
                if (!OnMyLevel(thing)) continue;
                float keep = World.Footprint(kind) + CaveMap.BodyRadius;
                if (!Round(thing.Pos, keep)) return;
                if (kind != ThingKind.Reinforced) continue;
                var atBodyEdge = to;
                if (!Round(thing.ToWorld(World.BellowsFootprintOffset), World.BellowsFootprintRadius + CaveMap.BodyRadius)
                    || to != atBodyEdge && PressesInto(thing.Pos, keep)) return;
            }
        world.Player = to;
        person.CaveFloor = spot.Floor;
        if ((ValleyMouth.Leaves(to) || BadlandsMouth.Leaves(to)) && world.CanStand(to)) Leave(person);

        bool PressesInto(Vector2 center, float radius) => to.DistanceSquaredTo(center) < Math.Min(radius * radius, from.DistanceSquaredTo(center));

        bool Round(Vector2 center, float radius) {
            if (!PressesInto(center, radius)) return true;
            // A step that slides out to the edge of a building must still stand clear of the cave walls.
            to = center + (to - center).Normalized() * radius;
            return Map.Stand(to, floor, out spot);
        }
    }

    /// <summary>Whether a step passes through the stone across the far passage, including while its last stones fall.</summary>
    internal bool BlocksExit(Vector2 from, Vector2 to) {
        var middle = ValleyCaves.Ground(CaveBlockage.At);
        if (from.DistanceSquaredTo(middle) > 49 && to.DistanceSquaredTo(middle) > 49 || !ExitBlocked) return false;
        var back = ValleyCaves.FarSideBack;
        float before = (from - middle).Dot(back), after = (to - middle).Dot(back);
        float edge = CaveBlockage.HalfDepth + CaveMap.BodyRadius;
        return before >= 0 && after < before && after < edge
            || before < 0 && after > before && after > -edge;
    }

    /// <summary>Turns the acting player underground.</summary>
    internal void Face(Vector2 heading) {
        if (Underground && heading.IsFinite() && heading.LengthSquared() > 1e-8f) world.S.Actor.CaveYaw = heading.Angle();
    }

    /// <summary>Puts a player back on the surface.</summary>
    internal static void Leave(PlayerState person) {
        person.CaveFloor = null;
        person.CaveYaw = 0;
        person.CaveHeat = default;
        person.CaveFarMessage = false;
        person.CaveBurnAge = 1;
    }

    /// <summary>Whether a saved place is on the cave's floor.</summary>
    internal static bool Holds(Vector2 at, float floor) =>
        at.IsFinite() && float.IsFinite(floor) && Map.Stand(at, floor, out _);

    /// <summary>Metres of rock a saltpeter deposit, which sits in a wall's face, may have round it.</summary>
    private const float InWall = .8f;

    /// <summary>Whether a saved thing can lie on the cave floor at that place, or for saltpeter on the wall beside it.</summary>
    internal static bool Lies(ThingKind kind, Vector2 at, float floor) =>
        (BuildsBelow(kind) || kind is ThingKind.Stone or ThingKind.Saltpeter or ThingKind.LooseStone or ThingKind.LooseSaltpeter
            or ThingKind.Grave or ThingKind.WolfCorpse or ThingKind.HumanCorpse or ThingKind.CaveDiary or ThingKind.CaveAshes
            or ThingKind.LostPickaxe or ThingKind.LostTorch or ThingKind.SpentCasing || ShotgunParts.Is(kind))
        && at.IsFinite() && float.IsFinite(floor) && Map.Rock(new Vector3(at.X, floor + .3f, at.Y), out _) < (kind == ThingKind.Saltpeter ? InWall : 0);

    /// <summary>
    /// Takes a guest's report of where they stand: a place underground, or back on the surface out of X1.
    /// As in the valley, the report is taken however far it is from the last, so reports lost on the line cost nothing.
    /// Returns false for a guest who stays on the surface, whom the usual walk moves.
    /// </summary>
    internal bool MoveGuest(Vector2 at, float? floor, float yaw) {
        var person = world.S.Actor;
        if (person.CaveFloor == null && floor == null) return false;
        if (world.Occupied || world.CaveDens.Hunt is { Held: true } || !float.IsFinite(yaw)) return true;
        if (floor is float height) {
            // The guest's own window keeps them between the walls; here it is enough that a passage is there.
            if (!Map.Spot(at, height, out var spot) || BlocksExit(world.Player, at) || world.WolfPatrols.Buries(spot) >= 0) return true;
            person.CaveFloor = height;
            person.CaveYaw = yaw;
            world.MoveTo(at);
        } else if (world.CanStand(at) && !BlocksExit(world.Player, at)) {
            Leave(person);
            world.MoveTo(at);
        }
        return true;
    }
}
