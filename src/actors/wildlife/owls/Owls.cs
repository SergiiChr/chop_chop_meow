using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Owls launch from mature woodland to take rats they find out at night.</summary>
public sealed class Owls(World world) {
    internal const float ForestRadius = 14;
    internal const int ForestTrees = 8;
    private const float LaunchClearance = 4, Spacing = 23, HuntSpeed = 8, ClimbSpeed = 5;
    private const float ScanSeconds = .65f, ContactHeight = .3f, LeaveHeight = 11, DropSpeed = 5, LyingHeight = .12f;

    public ListView<Owl> Flights => new(world.S.Owls);

    internal void Tick(float before, float dt) {
        var flights = world.S.Owls;
        for (int i = flights.Count - 1; i >= 0; i--) {
            var owl = flights[i];
            if (world.TreeFalls.Downed(StruckAnimalKind.Owl, owl.Id) != null) { Drop(owl, dt); continue; }
            var (at, heading) = (owl.Pos, owl.Heading);
            if (world.TreeFalls.Escape.Run(owl, owl.Id, ref at, ref heading, 0, TreeEscape.OwlRun, dt)) {
                // It climbs away as it does from any hunt, the way it turns to.
                owl.TargetBurrow = 0;
                owl.Heading = heading;
            }
            if (owl.Hunting) {
                if (world.Night && Prey(owl) is Rat prey) { Hunt(owl, prey, dt); continue; }
                owl.TargetBurrow = 0;
            }
            Climb(owl, dt);
            if (owl.Height >= Ground(owl.Pos) + LeaveHeight) flights.RemoveAt(i);
        }

        if (!world.Night || (int)(world.Time / ScanSeconds) == (int)(before / ScanSeconds)) return;
        foreach (var home in world.RatBurrows.Burrows) {
            if (home.Rat is not { AboveGround: true } prey || Occupied(home.Id, prey.Pos) || LaunchTree(prey.Pos) is not Thing tree) continue;
            world.S.Owls.Add(new Owl {
                Id = world.S.NextId++,
                TargetBurrow = home.Id,
                X = tree.Pos.X,
                Y = tree.Pos.Y,
                Height = Ground(tree.Pos) + 5 * TreePlanting.BaseScale(tree.Id) * TreePlanting.GrowthScale(tree.TreeStage),
                Heading = (prey.Pos - tree.Pos).Angle(),
                Pitch = .38f
            });
        }
    }

    private bool Occupied(int home, Vector2 at) {
        foreach (var owl in Flights)
            if (owl.TargetBurrow == home || owl.Pos.DistanceSquaredTo(at) < Spacing * Spacing) return true;
        return false;
    }

    private Rat? Prey(Owl owl) {
        foreach (var home in world.RatBurrows.Burrows)
            if (home.Id == owl.TargetBurrow) return home.Rat is { AboveGround: true } rat ? rat : null;
        return null;
    }

    internal Thing? LaunchTree(Vector2 at) {
        Thing? launch = null;
        int mature = 0;
        float best = ForestRadius * ForestRadius;
        foreach (var tree in world.ThingsOf(ThingKind.Tree)) {
            float distance = tree.Pos.DistanceSquaredTo(at);
            if (distance > ForestRadius * ForestRadius || !TreePlanting.IsAdult(tree) || tree.CaveFloor != null) continue;
            mature++;
            if (distance < LaunchClearance * LaunchClearance || distance >= best) continue;
            launch = tree;
            best = distance;
        }
        return mature >= ForestTrees ? launch : null;
    }

    private void Hunt(Owl owl, Rat prey, float dt) {
        var start = owl.FlightPosition;
        var to = new Vector3(prey.Pos.X, world.WalkingHeight(prey.Pos) + ContactHeight, prey.Pos.Y);
        var next = start.MoveToward(to, HuntSpeed * dt);
        var at = new Vector2(next.X, next.Z);
        if (next != to) next.Y = Math.Max(next.Y, Ground(at) + ContactHeight);
        owl.FlightPosition = next;
        var along = at - new Vector2(start.X, start.Z);
        if (along != Vector2.Zero) owl.Heading = along.Angle();
        owl.Pitch = Mathf.Clamp(MathF.Atan2(start.Y - next.Y, along.Length()), -.45f, .58f);
        if (next != to) return;
        world.RatBurrows.TryHunt(owl.TargetBurrow);
        owl.TargetBurrow = 0;
    }

    /// <summary>An owl knocked out of the air gives up its hunt and drops to the ground.</summary>
    private static void Drop(Owl owl, float dt) {
        owl.TargetBurrow = 0;
        owl.Height = Mathf.MoveToward(owl.Height, Ground(owl.Pos) + LyingHeight, DropSpeed * dt);
        owl.Pitch = Mathf.MoveToward(owl.Pitch, 0, 3.2f * dt);
    }

    private static void Climb(Owl owl, float dt) {
        owl.Pitch = Mathf.MoveToward(owl.Pitch, -.53f, 3.2f * dt);
        var direction = Vector2.Right.Rotated(owl.Heading);
        var at = owl.Pos + direction * ClimbSpeed * dt;
        owl.FlightPosition = new Vector3(at.X, Math.Max(owl.Height + 4.8f * dt, Ground(at) + ContactHeight), at.Y);
    }

    private static float Ground(Vector2 at) => -Terrain.BedDepth(at);
}
