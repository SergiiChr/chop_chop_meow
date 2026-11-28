using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The valley's caves in <paramref name="world"/>: walking in through X1, moving along the passages under their
/// ceilings, and walking back out.
/// </summary>
public sealed class Caves(World world) {
    /// <summary>Metres to either side of X1's middle that a player can step through.</summary>
    private const float MouthHalfWidth = .5f;
    /// <summary>Metres in front of the cliff's foot where a player walking in goes underground, and where one walking out comes up.</summary>
    private const float EnterAt = .25f, LeaveAt = .35f;
    /// <summary>Metres in front of X1 at which a player on the surface starts to duck.</summary>
    private const float Duck = 1.1f;
    /// <summary>Metres a second on hands and knees, and bent over; standing, a player walks.</summary>
    public const float CrawlSpeed = .62f, BentSpeed = 1.45f;

    private static CaveMap Map => ValleyCaves.Map;

    /// <summary>Whether the acting player is in the caves.</summary>
    public bool Underground => world.S.Actor.CaveFloor != null;
    /// <summary>The height of the floor the acting player stands on, against the valley floor.</summary>
    public float Floor => world.S.Actor.CaveFloor ?? 0;
    /// <summary>The way the acting player faces underground, as a step on the ground.</summary>
    public Vector2 Heading => Vector2.FromAngle(world.S.Actor.CaveYaw);

    /// <summary>The passage floor the acting player is on, or null on the surface.</summary>
    internal CaveSpot? Spot => world.S.Actor.CaveFloor is float floor && Map.Stand(world.Player, floor, out var spot) ? spot : null;

    /// <summary>How the acting player has to move under the ceiling over them.</summary>
    public CaveStance Stance => Spot?.Stance ?? CaveStance.Standing;

    /// <summary>How the ceiling over a player makes them move, for anyone in the game.</summary>
    public static CaveStance StanceOf(PlayerState player) {
        if (player.CaveFloor is float floor) return Map.Stand(player.Pos, floor, out var spot) ? spot.Stance : CaveStance.Standing;
        // A player about to step into X1 from outside ducks under its lintel.
        return Depth(player.Pos) > -Duck && Math.Abs(Aside(player.Pos)) < MouthHalfWidth + .25f ? CaveStance.Bent : CaveStance.Standing;
    }

    /// <summary>Metres a second the acting player covers underground.</summary>
    public float Speed => Stance switch {
        CaveStance.Crawling => CrawlSpeed,
        CaveStance.Bent => BentSpeed,
        _ => World.WorkerSpeed,
    };

    private static float Depth(Vector2 at) => (at - ValleyCaves.Entrance).Dot(ValleyCaves.Inward);
    private static float Aside(Vector2 at) => (at - ValleyCaves.Entrance).Dot(ValleyCaves.Inward.Orthogonal());

    /// <summary>Whether a spot lies in or just outside the bay X1 opens in, where nothing may grow or lie.</summary>
    public static bool InMouth(Vector2 at) => at.DistanceTo(Terrain.CaveBay) < Terrain.CaveBayRadius + 1.5f;

    /// <summary>Metres from the blocked far end at which a player has reached it, and at which its music takes over.</summary>
    private const float FarEndReach = 1.6f, FarMusicReach = 12;
    internal const string FarEndMessage = "The tunnel leads to the other side of the valley, but the exit is blocked.";
    internal const string FirstBurnMessage = "Torch burns you in tight spaces";

    /// <summary>Whether the acting player, underground, is near enough to something lying in the caves to see it.</summary>
    public bool Sees(Thing thing) => world.S.Actor.CaveFloor is float floor && thing.CaveFloor is float lies
        && Math.Abs(lies - floor) < CaveMap.StepHeight && thing.Pos.DistanceTo(world.Player) <= world.Data.SightRadius;

    /// <summary>The music for where the acting player is.</summary>
    public CaveMusicCue Music => !Underground ? CaveMusicCue.Outside
        : ValleyCaves.Ground(ValleyCaves.FarSide).DistanceTo(world.Player) <= FarMusicReach ? CaveMusicCue.FarExit : CaveMusicCue.Cave;

    /// <summary>What the caves do to the acting player over a moment: a lit torch burns them in a crawl, and the far end says it is blocked.</summary>
    internal void Tick(float dt) {
        var person = world.S.Actor;
        if (Spot is not { } spot || world.Dead) return;
        person.CaveBurnAge = Math.Min(1, person.CaveBurnAge + dt);
        bool atEnd = ValleyCaves.Ground(ValleyCaves.FarSide).DistanceTo(world.Player) <= FarEndReach;
        if (atEnd && !person.CaveFarMessage) world.Say(FarEndMessage);
        person.CaveFarMessage = atEnd;
        if (!person.CaveHeat.Tick(dt, world.TorchLit && spot.Stance == CaveStance.Crawling)) return;
        person.CaveBurnAge = 0;
        if (person.CaveBurns++ == 0) world.Say(FirstBurnMessage);
        person.Health = Math.Max(0, person.Health - CaveTorchHeat.Hit);
    }

    /// <summary>Takes a player walking on the surface underground when a step carries them into X1.</summary>
    internal bool Enter(Vector2 to) {
        if (Depth(to) < -EnterAt || Math.Abs(Aside(to)) > MouthHalfWidth || !Map.Stand(to, 0, out var spot)) return false;
        var person = world.S.Actor;
        person.CaveFloor = spot.Floor;
        person.CaveYaw = ValleyCaves.Inward.Angle();
        world.Player = to;
        return true;
    }

    /// <summary>Moves the acting player along the cave floor, sliding on its walls, and up to the surface when they walk out of X1.</summary>
    internal void Move(Vector2 step) {
        var person = world.S.Actor;
        if (person.CaveFloor is not float floor) return;
        var to = Map.Slide(world.Player, floor, step, out var spot);
        world.Player = to;
        person.CaveFloor = spot.Floor;
        if (Depth(to) < -LeaveAt && world.CanStand(to)) Leave(person);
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

    /// <summary>
    /// Takes a guest's report of where they stand: a place underground, or back on the surface out of X1.
    /// Returns false for a guest who stays on the surface, whom the usual walk moves.
    /// </summary>
    internal bool MoveGuest(Vector2 at, float? floor, float yaw) {
        var person = world.S.Actor;
        if (person.CaveFloor == null && floor == null) return false;
        if (world.Occupied || !float.IsFinite(yaw)) return true;
        if (floor is float height) {
            // In from the surface only through the mouth, and never further than a few steps at once.
            bool reachable = person.CaveFloor != null ? world.Player.DistanceTo(at) <= Net.MaxStep : Depth(world.Player) > -3 && Math.Abs(Aside(world.Player)) < 3;
            if (reachable && Map.Stand(at, height, out var spot)) {
                person.CaveFloor = spot.Floor;
                person.CaveYaw = yaw;
                world.Player = at;
            }
        } else if (Depth(world.Player) < 1 && world.CanStand(at) && world.Player.DistanceTo(at) <= Net.MaxStep) {
            Leave(person);
            world.Player = at;
        }
        return true;
    }
}
