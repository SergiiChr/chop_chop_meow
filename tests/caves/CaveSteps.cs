using System;
using System.Collections.Generic;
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

    /// <summary>The player walks from the valley in front of X1 through it until they are <paramref name="metres"/> inside, and is underground.</summary>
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
        foreach (var bend in BendsOnTheWayTo(world, goal)) WalkStraightTo(world, ValleyCaves.Ground(bend), onTheWay);
    }

    /// <summary>
    /// The floors of the bends on the shortest way along the passages from where the player stands to a place of the cave's
    /// map: to the nearer end of the passage they stand in, then along each passage that leads on.
    /// </summary>
    public static List<Vector3> BendsOnTheWayTo(World world, int goal) {
        var spot = world.Caves.Spot ?? throw new InvalidOperationException($"the player should stand on the cave floor, but is at {world.Player}");
        var bends = new List<Vector3>();
        var tunnel = Map.Tunnels[spot.Tunnel];
        bool toEnd = tunnel.Length - spot.Metres + Map.Route(tunnel.To, goal) < spot.Metres + Map.Route(tunnel.From, goal);
        int from = Mathf.Clamp(Mathf.RoundToInt(spot.Metres / tunnel.Step), 0, tunnel.Bends.Length - 1);
        for (int i = from; i >= 0 && i < tunnel.Bends.Length; i += toEnd ? 1 : -1) bends.Add(tunnel.Bends[i].Floor);
        int reached = toEnd ? tunnel.To : tunnel.From;
        for (int passages = 0; reached != goal; passages++) {
            Require(passages < Map.Tunnels.Length, $"some way along the passages should lead to place {goal} of the cave");
            CaveTunnel? next = null;
            float shortest = float.PositiveInfinity;
            foreach (var candidate in Map.Tunnels) {
                if (candidate.From != reached && candidate.To != reached) continue;
                float way = candidate.Length + Map.Route(candidate.From == reached ? candidate.To : candidate.From, goal);
                if (way < shortest) (next, shortest) = (candidate, way);
            }
            Require(next != null, $"some passage should lead on from place {reached} toward place {goal}");
            bool forward = next.From == reached;
            for (int i = forward ? 0 : next.Bends.Length - 1; i >= 0 && i < next.Bends.Length; i += forward ? 1 : -1) bends.Add(next.Bends[i].Floor);
            reached = forward ? next.To : next.From;
        }
        return bends;
    }

    /// <summary>Metres of crawl between the player and a den, or infinity when they are off its crawl.</summary>
    public static float FromDen(World world, int den) => world.Caves.Spot is { } spot ? CaveDens.FromDen(den, spot) : float.PositiveInfinity;

    /// <summary>The player crawls down a den's crawl toward the den, at a crawl's pace, until <paramref name="left"/> metres of it remain.</summary>
    public static void CrawlToward(World world, int den, float left) {
        for (int steps = 0; steps < 2000 && FromDen(world, den) > left; steps++) {
            var ahead = world.Caves.Spot!.Value.Ahead;
            world.Caves.Face(ahead);
            world.MovePlayer(ahead * .04f);
            world.Tick(.05f);
        }
        Require(FromDen(world, den) <= left, $"the player should have crawled to {left} m from den {den + 1}, but has {FromDen(world, den)} m left");
    }

    /// <summary>
    /// The player starts a little way down a den's crawl, out of its wolf's hearing, and crawls in until the wolf comes
    /// out after them; returns the den's guard.
    /// </summary>
    public static Wolf RouseDen(World world, int den) {
        var crawl = Map.Tunnels[ValleyCaves.DenCrawls[den]];
        SetupSteps.PutInCave(world, crawl.At(1));
        CrawlToward(world, den, 3.9f);
        var guard = world.CaveDens.Hunter;
        Require(guard?.DenHunt is { WolfOut: true }, "a wolf should come out of its den at a player within four metres of it");
        return guard!;
    }

    /// <summary>The player rouses a den's wolf and backs out of its crawl the way they came, with the wolf at their heels, until it fights them on their feet.</summary>
    public static Wolf OutOfTheCrawl(World world, int den) {
        var guard = RouseDen(world, den);
        var hunt = guard.DenHunt!;
        var mouth = ValleyCaves.Ground(Map.Tunnels[ValleyCaves.DenCrawls[den]].At(0));
        for (int steps = 0; steps < 400 && world.Caves.Stance == CaveStance.Crawling; steps++) {
            world.MovePlayer((mouth - world.Player).Normalized() * .04f);
            world.Tick(.05f);
        }
        Require(world.Caves.Stance != CaveStance.Crawling && !world.Downed, $"the player should get out of the crawl alive, but is {world.Caves.Stance} with health {world.Health}");
        world.Tick(.05f);
        Require(hunt.Stage == CaveDenStage.Standing, $"out of the crawl the wolf should fight the player on their feet, but it is in stage {hunt.Stage}");
        return guard;
    }

    /// <summary>The player turns their back on the wolf after them, as one crawling away from it has.</summary>
    public static void TurnBackOn(World world, Wolf guard) => world.Caves.Face(world.Player - guard.Pos);

    /// <summary>The player strikes at the wolf each time it closes on them, and each of the first four blows should land.</summary>
    public static void StrikeFourTimes(World world, Wolf guard, string blow) {
        var hunt = guard.DenHunt!;
        for (int struck = 1; struck <= 4; struck++) {
            // A wolf in front keeps a head's length further from the place the game has the player at.
            Until(world, 8, () => hunt.KickTime == 0 && guard.Pos.DistanceTo(world.Player) - CaveDens.Ahead(hunt) <= 1.3f, $"the wolf should close on the player again before {blow} {struck}");
            world.CaveDens.Kick();
            for (float t = 0; t < .6f && hunt.Kicks < struck; t += .05f) world.Tick(.05f);
            Require(hunt.Kicks == struck, $"{blow} {struck} should land on a wolf within reach, but {hunt.Kicks} have, with the wolf {guard.Pos.DistanceTo(world.Player):0.00} m away in stage {hunt.Stage} and the player's health at {world.Health}");
        }
    }

    /// <summary>Whether the player has to go down on hands and knees anywhere on the shortest way from where they stand to a place of the cave's map.</summary>
    public static bool CrawlsOnTheWayTo(World world, int goal) {
        foreach (var bend in BendsOnTheWayTo(world, goal))
            if (Map.Spot(ValleyCaves.Ground(bend), bend.Y, out var there) && there.Stance == CaveStance.Crawling) return true;
        return false;
    }

    /// <summary>Where a held key takes someone on the cave floor in two steps of a jog, a fifth of a metre, one of eight ways.</summary>
    private static (Vector2 At, float Floor) Press((Vector2 At, float Floor) from, int way) {
        for (int step = 0; step < 2; step++) {
            from.At = Map.Slide(from.At, from.Floor, Vector2.FromAngle(way * Mathf.Tau / 8) * .1f, out var spot);
            from.Floor = spot.Floor;
        }
        return from;
    }

    /// <summary>
    /// Every spot key presses can take a player to from a place on the cave floor, within <paramref name="reach"/> metres
    /// of it, a fifth of a metre apart.
    /// <paramref name="stuck"/> are those of them from which no run of key presses leads back to the place.
    /// </summary>
    public static List<(Vector2 At, float Floor)> WalkedToFrom(Vector3 place, float reach, out List<Vector2> stuck) {
        var start = ValleyCaves.Ground(place);
        Require(Map.Stand(start, place.Y, out var first), $"a player should be able to stand in the middle of a passage at {place}");
        var reached = new List<(Vector2 At, float Floor)> { (start, first.Floor) };
        var order = new Dictionary<Vector2I, int> { [Cell(start)] = 0 };
        // For each spot, the spots a key press leads to it from.
        var from = new List<List<int>> { new() };
        for (int next = 0; next < reached.Count; next++)
            for (int way = 0; way < 8; way++) {
                var to = Press(reached[next], way);
                if (!order.TryGetValue(Cell(to.At), out int landed)) {
                    if (to.At.DistanceTo(start) > reach) continue;
                    landed = reached.Count;
                    order[Cell(to.At)] = landed; reached.Add(to); from.Add(new());
                }
                from[landed].Add(next);
            }
        // Back from the place along the presses, the other way round.
        var back = new bool[reached.Count];
        var queue = new Queue<int>();
        back[0] = true; queue.Enqueue(0);
        while (queue.Count > 0)
            foreach (int before in from[queue.Dequeue()])
                if (!back[before]) { back[before] = true; queue.Enqueue(before); }
        stuck = new List<Vector2>();
        for (int i = 0; i < reached.Count; i++) if (!back[i]) stuck.Add(reached[i].At);
        return reached;

        static Vector2I Cell(Vector2 at) => (Vector2I)(at * 5).Round();
    }

    /// <summary>What happened to a player following a way: whether they got to its end, and the most steps in a row they stood still, and where.</summary>
    public readonly record struct Steering(bool Arrived, int Stalled, Vector2 StalledAt);

    /// <summary>
    /// The player follows a way along the passages, as one does who looks down the passage ahead: they hold the keys
    /// toward the point of the way a metre and a bit ahead of them, a step at a time, until they reach its end.
    /// </summary>
    public static Steering Follow(World world, IReadOnlyList<Vector2> way) {
        int stalled = 0, longest = 0, next = 0;
        var stalledAt = world.Player;
        for (int step = 0; step < 600; step++) {
            if (world.Player.DistanceTo(way[^1]) < .3f) return new Steering(true, longest, stalledAt);
            while (next < way.Count - 1 && world.Player.DistanceTo(way[next]) < 1.2f) next++;
            var from = world.Player;
            world.MovePlayer((way[next] - from).Normalized() * Pace);
            if (world.Player.DistanceTo(from) < Pace * .2f) {
                if (++stalled > longest) (longest, stalledAt) = (stalled, world.Player);
            } else stalled = 0;
        }
        return new Steering(false, longest, stalledAt);
    }

    /// <summary>Runs the world in short ticks until a condition holds, and fails if it does not within a time.</summary>
    public static void Until(World world, float seconds, Func<bool> condition, string expected) {
        for (float t = 0; t < seconds && !condition(); t += .05f) world.Tick(.05f);
        Require(condition(), expected);
    }
}
