using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Steps that set up a night with wolves for the combat checks.</summary>
internal static class WolfSteps {
    /// <summary>A night with a steel axe in the backpack.</summary>
    public static World AxeNight(GameData data) {
        var world = NightWorld(data);
        Give(world, "steel_axe", 1);
        return world;
    }

    /// <summary>
    /// Four wolves that came at a badly hurt player out in the open, one pinning them and the rest feeding at the body,
    /// each at a spot of its own, but for any that found no spot left there and went back to patrolling, with the player
    /// kept alive so the pack stays at it. Fails saying which wolves stood off the body, left it with a spot free or walked back toward it.
    /// </summary>
    public static (World World, Wolf Pinner, List<Wolf> Feeders, List<Wolf> Left) PackOnAPinnedPlayer(GameData data) {
        var world = NightWorld(data);
        SetNeeds(world, health: 40);
        var pack = new[] { new Vector2(2.5f, .5f), new Vector2(-3, 1.5f), new Vector2(1, 4), new Vector2(-1.5f, -3.5f) }
            .Select(from => PlaceWolf(world, new Wolf { Pos = world.Player + from, Target = world.Me.Id })).ToList();
        for (int i = 0; i < 200 && !world.Mauled; i++) world.Tick(.05f);
        Require(world.Mauled, "a wolf should pin a badly hurt player");
        // A wolf that leaves walks out from the body, never back across it.
        var body = WolfFeeding.Lying(world.Player, world.Me.DownedToward);
        float FromBody(Wolf wolf) => Geometry2D.GetClosestPointToSegment(wolf.Pos, body.Feet, body.Feet + body.Length).DistanceTo(wolf.Pos);
        var leftFrom = new Dictionary<Wolf, float>();
        for (int i = 0; i < 80; i++) {
            SetNeeds(world, health: 40); world.Tick(.05f);
            foreach (var wolf in pack.Where(wolf => wolf.Target == 0)) {
                float off = FromBody(wolf);
                if (!leftFrom.TryAdd(wolf, off)) Require(off >= leftFrom[wolf] - .001f, $"a wolf going back to patrolling should walk away from the body, not back to {off:0.00} m from it after leaving at {leftFrom[wolf]:0.00} m");
                leftFrom[wolf] = off;
            }
        }
        var left = pack.Where(wolf => wolf.Target == 0).ToList();
        var standing = pack.Where(wolf => wolf.Target != 0 && !wolf.Pinning && !wolf.Feeding).ToList();
        Require(pack.Count(wolf => wolf.Pinning) == 1 && standing.Count == 0,
            $"every wolf but the one pinning should feed at the body within four seconds or go back to patrolling, not stand at {string.Join(", ", standing.Select(wolf => $"{wolf.Pos - world.Player}"))}");
        Require(left.All(wolf => wolf.Mode == WolfMode.Patrol && !world.WolfFeeding.RoomAt(wolf, world.Me)),
            $"a wolf should go back to patrolling only when no spot is left at the body: {left.Count} left with one free");
        return (world, pack.Single(wolf => wolf.Pinning), pack.Where(wolf => wolf.Feeding && !wolf.Pinning).ToList(), left);
    }

    /// <summary>
    /// The space each part of a wolf pinning a player on their back takes up, in its model, as it is drawn standing at
    /// <paramref name="place"/> with its jaws on the throat at <paramref name="throat"/>, through its shakes once it has
    /// settled there: centre and radius. Its forelegs, which stand on the player's chest, are left out.
    /// </summary>
    public static (Vector3 At, float Radius)[] PinningVolumes(Transform3D place, Vector3 throat) {
        var model = new WolfModel();
        Span<(Vector3 At, float Radius)> shown = stackalloc (Vector3, float)[WolfModel.VolumeCount];
        var travel = new Aabb[WolfModel.VolumeCount];
        var radius = new float[WolfModel.VolumeCount];
        // It comes down onto the throat from a standing pose over its first seconds.
        const int settled = 300;
        for (int frame = 0; frame < settled * 3; frame++) {
            model.Feed(frame / 60f, 1f / 60, true, 1, jaws: place.AffineInverse() * throat);
            if (frame < settled) continue;
            model.Volumes(shown);
            for (int i = 0; i < shown.Length; i++) {
                travel[i] = frame == settled ? new Aabb(shown[i].At, Vector3.Zero) : travel[i].Expand(shown[i].At);
                radius[i] = shown[i].Radius;
            }
        }
        model.Root.Free();
        return [.. Enumerable.Range(0, WolfModel.VolumeCount).Where(i => i < Forelegs || i >= Forelegs + 4).Select(i => (travel[i].GetCenter(), radius[i] + travel[i].Size.Length() / 2))];
    }
    /// <summary>The first of the spheres <see cref="WolfModel.Volumes"/> gives for the forelegs.</summary>
    private const int Forelegs = 8;

    /// <summary>Where a wolf's model stands in the world: at its place, turned the way it faces.</summary>
    public static Transform3D Placed(Vector2 at, float facing) =>
        new(new Basis(Vector3.Up, ActorAnimation.Yaw(Vector2.FromAngle(facing), 0)), new Vector3(at.X, 0, at.Y));

    /// <summary>Where a wolf's hips are, which it turns about where it stands.</summary>
    public static Vector2 Hips(Wolf wolf) => wolf.Pos - Vector2.FromAngle(wolf.Facing) * WolfTurns.HipsBehind;

    /// <summary>
    /// A wolf standing <paramref name="from"/> the player and facing them, held where it stands for five seconds as a
    /// howling wolf is, so a check can swing at a body that does not move.
    /// </summary>
    public static Wolf StillWolf(World world, Vector2 from) =>
        PlaceWolf(world, new Wolf { Pos = world.Player + from, Heading = (-from).Angle(), Howl = 5, HowlLength = 5 });

    /// <summary>Places a wolf already in flight toward the player from the given bearing.</summary>
    public static Wolf AirborneWolf(World world, float degrees) {
        var from = Vector2.FromAngle(Mathf.DegToRad(degrees));
        return PlaceWolf(world, new Wolf {
            Pos = world.Player + from * 2.6f,
            Heading = (-from).Angle(),
            SnapTo = world.Player + from * .59f,
            Leap = World.LeapSeconds
        });
    }

    /// <summary>The health one swing of a steel axe along <paramref name="aim"/> takes off a wolf standing still <paramref name="wolfAt"/> from the player.</summary>
    public static float TakenByAnAxe(GameData data, Vector2 wolfAt, Vector2 aim) {
        var world = AxeNight(data);
        var wolf = StillWolf(world, wolfAt);
        world.Attack(aim);
        world.Tick(.5f);
        return data.WolfHealth - wolf.Health;
    }

    /// <summary>Ticks a night in steps short enough to follow a snap and a throat leap.</summary>
    public static void SnapTick(World world, float seconds) {
        for (float t = 0; t < seconds - 1e-4f; t += SnapStep) { Nourished(world); world.Tick(SnapStep); }
    }
    private const float SnapStep = .02f;

    /// <summary>Walks in <paramref name="way"/> for the given seconds while the wolf has time to attack.</summary>
    public static void WalkThroughSnap(World world, Vector2 way, float seconds) {
        for (float t = 0; t < seconds - 1e-4f; t += SnapStep) {
            Nourished(world);
            world.MovePlayer(way * SnapStep * world.PlayerSpeed);
            world.Tick(SnapStep);
        }
    }

    /// <summary>A torch night with wolves in follow mode, settled on their circle; returns one of them.</summary>
    public static (World World, Wolf Wolf) Followed(GameData data, int count) {
        var world = TorchNight(data);
        var wolves = Enumerable.Range(0, count).Select(i => PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(World.StalkDistance, 0).Rotated(i * Mathf.Tau / count), Follow = FollowStage.Circling })).ToArray();
        WolfTick(world, 1, wolves);
        return (world, wolves[0]);
    }

    /// <summary>
    /// A torch night with wolves <paramref name="off"/> metres east of the player, a few degrees apart, that the player has
    /// just waved the torch at.
    /// </summary>
    public static (World World, Wolf[] Wolves) WavedAtUpClose(GameData data, int count, float off) {
        var world = TorchNight(data);
        var wolves = Enumerable.Range(0, count).Select(i => PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(off, 0).Rotated(Mathf.DegToRad(30 * i - 15 * (count - 1))) })).ToArray();
        world.UseTorch(Vector2.Right);
        return (world, wolves);
    }

    /// <summary>Puts the player a given distance from a wolf, on the line between them, as if they had walked at it.</summary>
    public static void WalkTo(World world, Wolf wolf, float distance) => world.Player = wolf.Pos + (world.Player - wolf.Pos).Normalized() * distance;

    /// <summary>Starts entering just as a wolf is about to bite at the doorstep.</summary>
    public static Wolf StepIntoBite(World world, Thing hut, Vector2 from, PlayerState? who = null) {
        who ??= world.Me;
        var wolf = PlaceWolf(world, new Wolf { Pos = who.Pos + from, Target = who.Id });
        for (int i = 0; i < 60 && !(WolfSnap.InAir(wolf) && WolfSnap.Remaining(wolf) <= .061f); i++)
            SnapTick(world, SnapStep);
        Require(WolfSnap.InAir(wolf) && WolfSnap.Remaining(wolf) <= .061f, "the wolf should be about to land as the player starts entering");
        world.As(who, () => Require(world.Doorways.Enter(hut, false), "the player should step into the cabin during the leap"));
        return wolf;
    }

    /// <summary>A night with the player caught while stepping into a cabin.</summary>
    public static (World World, Thing Hut, Wolf Wolf) TuggedAtNight(GameData data) {
        var world = NightWorld(data);
        var hut = world.Add(ThingKind.Hut, world.Player + new Vector2(0, -4));
        world.Player = Doorways.DoorPoint(hut);
        var wolf = StepIntoBite(world, hut, Vector2.Right * .8f);
        UntilTugged(world);
        return (world, hut, wolf);
    }

    /// <summary>
    /// Ticks until a wolf has a player, the acting one by default, by the waist at a cabin's door, for 0.85 seconds at most:
    /// a wolf at biting distance takes its last stride and leaps before its jaws take hold.
    /// </summary>
    public static void UntilTugged(World world, PlayerState? who = null) {
        who ??= world.Me;
        for (float time = 0; time < .85f && who.Door is not (Doorway.Tugged or Doorway.TuggedOff); time += .05f) world.Tick(.05f);
    }
}
