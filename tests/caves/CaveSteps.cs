using System;
using ChopChopMeow;
using Godot;
using static Checks;

/// <summary>What a player does in the caves in the cave checks.</summary>
internal static class CaveSteps {
    private const float Pace = .05f;
    private static CaveMap Map => ValleyCaves.Map;

    /// <summary>The number of the place of the cave's map that lies at a spot.</summary>
    public static int Place(Vector3 at) {
        for (int i = 0; i < Map.Places.Length; i++) if (Map.Places[i] == at) return i;
        throw new InvalidOperationException($"no place of the cave lies at {at}");
    }

    /// <summary>The player walks one way in small steps for a distance, as held keys move them, while the world runs.</summary>
    public static void Walk(World world, Vector2 way, float metres) {
        for (float done = 0; done < metres; done += Pace) {
            world.MovePlayer(way * Pace);
            world.Tick(Pace / 2);
        }
    }

    /// <summary>The player walks from the bay through X1 until they are <paramref name="metres"/> inside, and is underground.</summary>
    public static void WalkIntoCave(World world, float metres = 2) {
        world.Player = ValleyCaves.Entrance - ValleyCaves.Inward * 1.5f;
        Walk(world, ValleyCaves.Inward, 1.5f + metres);
        Require(world.Caves.Underground, $"walking into X1 should take the player underground, but they stand at {world.Player} on the surface");
    }

    /// <summary>The player walks straight to a spot on the cave floor and arrives within a step of it.</summary>
    public static void WalkStraightTo(World world, Vector2 goal, Action? onTheWay = null) {
        for (int steps = 0; steps < 2000 && world.Player.DistanceTo(goal) > .25f; steps++) {
            world.MovePlayer((goal - world.Player).Normalized() * Pace);
            world.Tick(Pace / 2);
            onTheWay?.Invoke();
        }
        Require(world.Player.DistanceTo(goal) <= .25f, $"the player should have reached {goal}, but stands at {world.Player}");
    }

    /// <summary>The player walks along the passages, by the shortest way, to a place of the cave's map.</summary>
    public static void WalkTo(World world, int goal, Action? onTheWay = null) {
        for (int passages = 0; passages < 60; passages++) {
            var spot = world.Caves.Spot ?? throw new InvalidOperationException($"the player should stand on the cave floor, but is at {world.Player}");
            var tunnel = Map.Tunnels[spot.Tunnel];
            bool toEnd = tunnel.Length - spot.Metres + Map.Route(tunnel.To, goal) < spot.Metres + Map.Route(tunnel.From, goal);
            // Bend by bend to that end of the passage.
            int from = Mathf.Clamp(Mathf.RoundToInt(spot.Metres / tunnel.Step), 0, tunnel.Bends.Length - 1);
            for (int i = from; i >= 0 && i < tunnel.Bends.Length; i += toEnd ? 1 : -1)
                WalkStraightTo(world, ValleyCaves.Ground(tunnel.Bends[i].Floor), onTheWay);
            int reached = toEnd ? tunnel.To : tunnel.From;
            if (reached == goal) return;
            // A few steps into the passage that leads on from here.
            CaveTunnel? next = null;
            float shortest = float.PositiveInfinity;
            foreach (var candidate in Map.Tunnels) {
                if (candidate == tunnel || candidate.From != reached && candidate.To != reached) continue;
                float way = candidate.Length + Map.Route(candidate.From == reached ? candidate.To : candidate.From, goal);
                if (way < shortest) (next, shortest) = (candidate, way);
            }
            Require(next != null, $"some passage should lead on from place {reached} toward place {goal}");
            int inside = Math.Min(4, next.Bends.Length - 1);
            WalkStraightTo(world, ValleyCaves.Ground(next.Bends[next.From == reached ? inside : next.Bends.Length - 1 - inside].Floor), onTheWay);
        }
        throw new InvalidOperationException($"the player should have reached place {goal} of the cave");
    }

    /// <summary>Metres of crawl between the player and a den, or infinity when they are off its crawl.</summary>
    public static float FromDen(World world, int den) => world.Caves.Spot is { } spot ? CaveDens.FromDen(den, spot) : float.PositiveInfinity;

    /// <summary>The player crawls down a den's crawl toward the den, at a crawl's pace, until <paramref name="left"/> metres of it remain.</summary>
    public static void CrawlToward(World world, int den, float left) {
        for (int steps = 0; steps < 2000 && FromDen(world, den) > left; steps++) {
            world.MovePlayer(world.Caves.Spot!.Value.Ahead * .04f);
            world.Tick(.05f);
        }
        Require(FromDen(world, den) <= left, $"the player should have crawled to {left} m from den {den + 1}, but has {FromDen(world, den)} m left");
    }

    /// <summary>
    /// The player starts a little way down a den's crawl, out of its wolf's hearing, and crawls in until the wolf comes
    /// out after them.
    /// </summary>
    public static CaveHunt RouseDen(World world, int den) {
        var crawl = Map.Tunnels[ValleyCaves.DenCrawls[den]];
        SetupSteps.PutInCave(world, crawl.At(1));
        CrawlToward(world, den, 3.9f);
        var hunt = world.CaveDens.Hunt;
        Require(hunt is { WolfOut: true }, "a wolf should come out of its den at a player within four metres of it");
        return hunt;
    }

    /// <summary>Runs the world in short ticks until a condition holds, and fails if it does not within a time.</summary>
    public static void Until(World world, float seconds, Func<bool> condition, string expected) {
        for (float t = 0; t < seconds && !condition(); t += .05f) world.Tick(.05f);
        Require(condition(), expected);
    }
}
