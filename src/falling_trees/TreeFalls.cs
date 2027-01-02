using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Felled trees coming down in <paramref name="world"/>. The trunk of a big tree crushes any living thing it lands on. The crown around it,
/// and any part of a smaller tree, hurts it and knocks it down. A tree that meets a building stops on it, does it no harm and rolls off beside it.
/// </summary>
public sealed class TreeFalls(World world) {
    /// <summary>The share of full health the crown takes from whoever it strikes.</summary>
    internal const float CrownDamage = .15f;
    /// <summary>The height from which a building stops a tree; a tree lies across anything lower.</summary>
    private const float StopsFrom = .6f;
    /// <summary>The least room between a building and a tree lying beside it.</summary>
    private const float BesideRoom = .15f;
    private const float FirebugTop = 1.45f, RatTop = .15f, DeerTop = 1.35f, DeerRadius = .4f, SmallRadius = .12f;
    /// <summary>How far beside a crushed body its recovery box is put, out from under the trunk.</summary>
    private const float BoxBeside = .9f;

    /// <summary>How those who hear the yell get out of the way.</summary>
    internal TreeEscape Escape { get; } = new(world);
    internal List<FallingTree> Falling => world.S.FallingTrees;
    public IReadOnlyList<CrushedAnimal> Crushed => world.S.CrushedAnimals;

    /// <summary>The felled tree with this id while it is still coming down, or null.</summary>
    public FallingTree? Find(int tree) {
        foreach (var falling in Falling) if (falling.Id == tree) return falling;
        return null;
    }

    /// <summary>
    /// Brings a tree down away from <paramref name="feller"/>, leaving its stump.
    /// One felled with an axe also leaves its trunk, which is returned, and the cutter yells a warning.
    /// </summary>
    internal Thing? Fell(Thing tree, Vector2 feller, bool axe) {
        var stump = world.LeaveStump(tree);
        float heading = (tree.Pos - feller).Angle();
        var body = BodyOf(tree, heading);
        FallenTrunk.Spot? trunk = null;
        var building = BuildingUnder(tree, heading, out float rests);
        if (axe) {
            trunk = FallenTrunk.SpotFor(world, tree, heading);
            // A bank or water in the way turns the whole fall, while a building is fallen on.
            if (building == null) building = BuildingUnder(tree, heading = trunk.Value.Rotation, out rests);
        }
        float lies = heading;
        if (building != null) {
            lies = WayBeside(tree, heading, building);
            if (axe) {
                trunk = FallenTrunk.SpotFor(world, tree, lies, way => Math.Abs(Mathf.AngleDifference(heading, way)) <= FallenTrunk.FarthestTurn + .001f && BuildingUnder(tree, way, out _) == null);
                lies = trunk.Value.Rotation;
            }
        }
        stump.FellToward = heading;
        Falling.Add(new FallingTree {
            Id = tree.Id,
            Stage = tree.TreeStage,
            Pos = tree.Pos,
            Heading = heading,
            StartedAt = world.Time,
            Building = building?.Id ?? 0,
            Rests = building == null ? 0 : rests,
            Swing = Mathf.AngleDifference(heading, lies),
            Warned = axe && body.Falls
        });
        if (axe && body.Falls) world.Play("timber", feller);
        return trunk is FallenTrunk.Spot spot ? FallenTrunk.Leave(world, tree, spot) : null;
    }

    private FallingBody BodyOf(Thing tree, float heading, float rests = float.PositiveInfinity, float swing = 0) =>
        new(tree, heading, world.WalkingHeight(tree.Pos), rests, swing);

    /// <summary>A falling tree's motion, caught up to the world's clock for one that came from a save.</summary>
    internal FallingBody BodyOf(FallingTree falling) {
        if (falling.Body is FallingBody known) return known;
        var tree = new Thing { Id = falling.Id, Kind = ThingKind.Tree, TreeStage = falling.Stage, Pos = falling.Pos };
        var body = BodyOf(tree, falling.Heading, falling.Building == 0 ? float.PositiveInfinity : falling.Rests, falling.Swing);
        body.Advance(world.Time - falling.StartedAt);
        return falling.Body = body;
    }

    /// <summary>The first building a tree falling this way comes down on, with the lean at which it meets it, or null.</summary>
    private Thing? BuildingUnder(Thing tree, float heading, out float rests) {
        var body = BodyOf(tree, heading);
        rests = body.Motion.Lands;
        Thing? first = null;
        if (!body.Falls) return null;
        foreach (var thing in world.Things) {
            if (!Stops(thing, out float reach, out float height) || Meets(body, thing, heading, reach) is not float near) continue;
            float at = MathF.Atan2(Math.Max(near, .3f), height + world.WalkingHeight(thing.Pos) - world.WalkingHeight(tree.Pos));
            if (at >= rests || at <= 0) continue;
            (first, rests) = (thing, at);
        }
        return first;
    }

    /// <summary>How far along a fallen tree a building begins, or null when it lies clear of it.</summary>
    private static float? Meets(FallingBody body, Thing building, float heading, float reach) {
        var along = Vector2.FromAngle(heading);
        var to = building.Pos - body.Foot;
        if (building.Kind == ThingKind.Tent) return MeetsRoof(body, to, along);
        float down = to.Dot(along), across = Math.Abs(to.Dot(along.Orthogonal())), room = reach + body.TrunkRadius + BesideRoom;
        if (across >= room) return null;
        float half = MathF.Sqrt(room * room - across * across);
        return down + half <= 0 || down - half >= body.Length ? null : Math.Max(0, down - half);
    }

    /// <summary>The same for a Tent, whose square roof reaches further at its corners than along its sides.</summary>
    private static float? MeetsRoof(FallingBody body, Vector2 to, Vector2 along) {
        var aside = along.Orthogonal();
        float room = body.TrunkRadius + BesideRoom, near = float.MaxValue, far = float.MinValue;
        ReadOnlySpan<Vector2> corners = [new(-Tent.HalfSize, -Tent.HalfSize), new(Tent.HalfSize, -Tent.HalfSize), new(Tent.HalfSize, Tent.HalfSize), new(-Tent.HalfSize, Tent.HalfSize)];
        for (int i = 0; i < corners.Length; i++) {
            Vector2 from = to + corners[i], side = to + corners[(i + 1) % corners.Length] - from;
            float off = from.Dot(aside), drift = side.Dot(aside), first = 0, last = 1;
            // The part of this side of the roof that is under the trunk.
            if (Math.Abs(drift) > .0001f) {
                float one = (-room - off) / drift, other = (room - off) / drift;
                (first, last) = (Math.Max(first, Math.Min(one, other)), Math.Min(last, Math.Max(one, other)));
            } else if (Math.Abs(off) > room) continue;
            if (first > last) continue;
            float start = (from + side * first).Dot(along), end = (from + side * last).Dot(along);
            (near, far) = (Math.Min(near, Math.Min(start, end)), Math.Max(far, Math.Max(start, end)));
        }
        return far <= 0 || near >= body.Length ? null : Math.Max(0, near);
    }

    private bool Stops(Thing thing, out float reach, out float height) {
        (reach, height) = (0, 0);
        if (thing.CaveFloor != null || !world.Data.Buildings.ContainsKey(thing.Kind) || thing.Kind is ThingKind.Mine or ThingKind.Tunnel or ThingKind.SulfurQuarry or ThingKind.MountainStairs) return false;
        if (thing.Kind == ThingKind.Tent) (reach, height) = (Tent.HalfSize, Tent.Ridge);
        else {
            reach = World.Footprint(thing.Kind);
            foreach (var hit in WorldModels.Hits(thing)) (reach, height) = (Math.Max(reach, hit.Radius), Math.Max(height, hit.Top));
        }
        return height >= StopsFrom;
    }

    /// <summary>The nearest way to either side in which the tree lies clear of every building, or failing that of the one it fell on.</summary>
    private float WayBeside(Thing tree, float heading, Thing struck) {
        var body = BodyOf(tree, heading);
        Stops(struck, out float reach, out _);
        float? besideStruck = null;
        for (int degrees = 3; Mathf.DegToRad(degrees) <= FallenTrunk.FarthestTurn; degrees += 3)
            for (int side = -1; side <= 1; side += 2) {
                float way = heading + Mathf.DegToRad(degrees * side);
                if (Meets(body, struck, way, reach) != null) continue;
                besideStruck ??= way;
                if (BuildingUnder(tree, way, out _) == null) return way;
            }
        // A tree that stands against the building is never clear of it, so it rolls as far aside as it can.
        return besideStruck ?? heading + FallenTrunk.FarthestTurn;
    }

    /// <summary>Brings every felled tree further down and strikes whoever is under it.</summary>
    internal void Tick(float dt) {
        var animals = world.S.CrushedAnimals;
        for (int i = animals.Count - 1; i >= 0; i--) {
            if (world.Time - animals[i].At < world.Data.DaySeconds) continue;
            // Another deer walks the route from then on.
            if (animals[i].Kind == StruckAnimalKind.BadlandsDeer && Find(StruckAnimalKind.BadlandsDeer, animals[i].Animal) is { } dead) world.S.StruckAnimals.Remove(dead);
            animals.RemoveAt(i);
        }
        var struck = world.S.StruckAnimals;
        for (int i = struck.Count - 1; i >= 0; i--) if (Gone(struck[i])) struck.RemoveAt(i);
        // Whoever a tree strikes is known by their id.
        if (Falling.Count > 0) world.NumberWolvesAndOrders();
        for (int i = Falling.Count - 1; i >= 0; i--) {
            var tree = Falling[i];
            var body = BodyOf(tree);
            body.Advance(dt);
            if (body.Falls) {
                StrikePeople(tree, body);
                StrikeAnimals(tree, body);
            }
            if (body.Motion.Landed) Falling.RemoveAt(i);
        }
        Escape.Tick(dt);
    }

    /// <summary>Whether a Tent's roof, or the building a tree came down on, shields a spot inside it.</summary>
    private bool Shielded(FallingTree tree, Vector2 at) {
        foreach (var tent in world.ThingsOf(ThingKind.Tent)) if (Tent.Covers(tent, at)) return true;
        return tree.Building != 0 && world.Find(tree.Building) is Thing building && Stops(building, out float reach, out _) && at.DistanceTo(building.Pos) < reach;
    }

    internal bool Underground(Vector2 at) => world.Mines.PassageAt(at) != null || world.Tunnel.HasRoofAt(at);

    private TreeTouch Touch(FallingTree tree, FallingBody body, Vector2 at, float radius, float top) =>
        Shielded(tree, at) || Underground(at) ? TreeTouch.None : body.Touches(at, radius, top);

    private void StrikePeople(FallingTree tree, FallingBody body) {
        var way = Vector2.FromAngle(body.Heading);
        foreach (var player in world.S.Players) {
            if (player.RespawnIn > 0 || player.CaveFloor != null || Doorways.Indoors(player)) continue;
            var at = world.BodyOf(player);
            switch (Touch(tree, body, at, CaveMap.BodyRadius, world.Footing.Of(player) + Swings.TopOf(player))) {
                case TreeTouch.Trunk: world.Crush(player, way); break;
                case TreeTouch.Crown when tree.Struck.Add(new(TreeVictimKind.Player, player.Id)): world.HurtByCrown(player, Outward(body, at), CrownDamage); break;
            }
        }
        var workers = world.S.Workers;
        for (int i = workers.Count - 1; i >= 0; i--) {
            var worker = workers[i];
            if (worker.Passage is Passage.None or Passage.ToLanding) Strike(worker);
        }
        if (world.GeologicalSurveys.Outside is Worker geologist) Strike(geologist);
        var orders = world.S.Orders;
        for (int i = orders.Count - 1; i >= 0; i--) {
            var order = orders[i];
            if (order.Passage is not (Passage.None or Passage.ToLanding)) continue;
            switch (Touch(tree, body, order.Pos, CaveMap.BodyRadius, world.WalkingHeight(order.Pos) + Swings.StandingTop)) {
                case TreeTouch.Trunk: world.Carts.Crush(order, way); break;
                case TreeTouch.Crown when tree.Struck.Add(new(TreeVictimKind.Courier, order.Id)): world.Carts.HurtByCrown(order, Outward(body, order.Pos), CrownDamage); break;
            }
        }

        void Strike(Worker worker) {
            switch (Touch(tree, body, worker.Pos, CaveMap.BodyRadius, world.Footing.Of(worker) + Swings.TopOf(worker))) {
                case TreeTouch.Trunk: world.Crush(worker, way); break;
                case TreeTouch.Crown when tree.Struck.Add(new(TreeVictimKind.Worker, worker.Id)): world.HurtByCrown(worker, Outward(body, worker.Pos), CrownDamage); break;
            }
        }
    }

    /// <summary>The way the crown throws a body: out from under the trunk, to the side it is on.</summary>
    private static Vector2 Outward(FallingBody body, Vector2 at) {
        var side = Vector2.FromAngle(body.Heading).Orthogonal();
        return (at - body.Foot).Dot(side) < 0 ? -side : side;
    }

    private void StrikeAnimals(FallingTree tree, FallingBody body) {
        var way = Vector2.FromAngle(body.Heading);
        for (int i = world.S.Wolves.Count - 1; i >= 0; i--) {
            var wolf = world.S.Wolves[i];
            if (wolf.CaveFloor != null) continue;
            var (tail, nose) = WolfBodies.Body(wolf);
            var touch = TreeTouch.None;
            for (int part = 0; part < 3; part++) {
                var met = Touch(tree, body, tail.Lerp(nose, part / 2f), WolfBodies.WolfHalfWidth, world.Footing.Of(wolf) + WolfBodies.Top(wolf));
                if (met > touch) touch = met;
            }
            if (touch == TreeTouch.Trunk) world.Crush(wolf);
            else if (touch == TreeTouch.Crown && tree.Struck.Add(new(TreeVictimKind.Wolf, wolf.Id))) world.HurtByCrown(wolf, Outward(body, wolf.Pos), CrownDamage);
        }
        foreach (var deer in world.Deer.Herd) {
            if (deer.Activity == DeerActivity.Downed) continue;
            var touch = Touch(tree, body, deer.Pos, DeerRadius, world.WalkingHeight(deer.Pos) + DeerTop);
            if (touch == TreeTouch.Trunk) {
                world.Deer.Strike(deer, ValleyDeer.FullHealth, deer.Pos - way);
                deer.Crushed = true;
            } else if (touch == TreeTouch.Crown && tree.Struck.Add(new(TreeVictimKind.ValleyDeer, deer.Id))) world.Deer.Strike(deer, CrownDamage * ValleyDeer.FullHealth, deer.Pos - Outward(body, deer.Pos), topples: true);
        }
        if (BadlandsTerrain.Contains(tree.Pos)) StrikeBadlands(tree, body, way);
        foreach (var home in world.RatBurrows.Burrows) {
            if (home.Rat is not { AboveGround: true } rat || !Kills(tree, StruckAnimalKind.Rat, home.Id,
                Touch(tree, body, rat.Pos, SmallRadius, world.WalkingHeight(rat.Pos) + RatTop), rat.Pos, rat.Heading)) continue;
            RatBurrows.Empty(home, world.Time);
        }
        for (int i = world.S.Owls.Count - 1; i >= 0; i--) {
            var owl = world.S.Owls[i];
            if (Kills(tree, StruckAnimalKind.Owl, owl.Id, Touch(tree, body, owl.Pos, SmallRadius, owl.Height), owl.Pos, owl.Heading)) world.S.Owls.RemoveAt(i);
        }
        var bugs = world.ThingsOf(ThingKind.Firebug);
        for (int i = bugs.Count - 1; i >= 0; i--) {
            var bug = bugs[i];
            if (bug.CaveFloor != null) continue;
            var at = world.Firebugs.At(bug);
            if (Kills(tree, StruckAnimalKind.Firebug, bug.Id, Touch(tree, body, at, SmallRadius, world.WalkingHeight(at) + FirebugTop), at, 0)) world.S.Things.Remove(bug);
        }
    }

    private void StrikeBadlands(FallingTree tree, FallingBody body, Vector2 way) {
        for (int i = 0; i < BadlandsWildlife.Count; i++) {
            var animal = world.BadlandsAnimalAt(i);
            if (animal.Mode == BoarMode.Dead) continue;
            bool boar = animal.Kind == WildlifeKind.Boar;
            var touch = Touch(tree, body, animal.Position, DeerRadius, BadlandsTerrain.Height(animal.Position) + (boar ? BadlandsBoars.BackHeight : DeerTop));
            if (!boar) Kills(tree, StruckAnimalKind.BadlandsDeer, i, touch, animal.Position, animal.Heading.Angle());
            else if (touch == TreeTouch.Trunk) {
                var known = world.BadlandsBoars.Remember(i);
                world.BadlandsBoars.Hit(known, BadlandsBoars.FullHealth, animal.Position - way);
                known.Crushed = true;
            } else if (touch == TreeTouch.Crown && tree.Struck.Add(new(TreeVictimKind.Boar, i)))
                world.BadlandsBoars.Hit(world.BadlandsBoars.Remember(i), CrownDamage * BadlandsBoars.FullHealth, animal.Position - Outward(body, animal.Position), topples: true);
        }
    }

    /// <summary>
    /// Strikes an animal that keeps no health of its own, and returns whether that killed it, which leaves its remains.
    /// The trunk flattens it, and the crown hurts it once and knocks it down.
    /// </summary>
    private bool Kills(FallingTree tree, StruckAnimalKind kind, int animal, TreeTouch touch, Vector2 at, float heading) {
        if (touch == TreeTouch.None || touch == TreeTouch.Crown && (!tree.Struck.Add(TreeVictim.Of(kind, animal)) || !HurtByCrown(kind, animal))) return false;
        world.S.CrushedAnimals.Add(new(world.S.NextId++, kind, at.X, at.Y, heading, world.Time,
            kind == StruckAnimalKind.BadlandsDeer ? animal : 0, Whole: touch == TreeTouch.Crown));
        return true;
    }

    /// <summary>Takes the crown's share of an animal's health and knocks it down, and returns whether it had no more than that left.</summary>
    private bool HurtByCrown(StruckAnimalKind kind, int animal) {
        var struck = Find(kind, animal) ?? Remember(kind, animal);
        if (struck.Health <= CrownDamage) return true;
        struck.Health -= CrownDamage;
        if (struck.Down(world.Time)) return false;
        struck.DownAt = world.Time;
        struck.Lost += Shove.KnockdownSeconds;
        return false;
    }

    internal StruckAnimal Remember(StruckAnimalKind kind, int animal) {
        var struck = new StruckAnimal { Kind = kind, Animal = animal };
        world.S.StruckAnimals.Add(struck);
        return struck;
    }

    internal StruckAnimal? Find(StruckAnimalKind kind, int animal) {
        foreach (var struck in world.S.StruckAnimals) if (struck.Kind == kind && struck.Animal == animal) return struck;
        return null;
    }

    /// <summary>The blow that has an animal lying on the ground now, or null for one on its feet or in flight.</summary>
    internal StruckAnimal? Downed(StruckAnimalKind kind, int animal) => Find(kind, animal) is { } struck && struck.Down(world.Time) ? struck : null;

    /// <summary>Whether an animal that was hurt is no longer about. A dead deer's is kept with its remains, which lie where it had got to.</summary>
    private bool Gone(StruckAnimal struck) {
        switch (struck.Kind) {
            case StruckAnimalKind.Rat:
                foreach (var home in world.RatBurrows.Burrows) if (home.Id == struck.Animal) return home.Rat == null;
                return true;
            case StruckAnimalKind.Owl:
                foreach (var owl in world.S.Owls) if (owl.Id == struck.Animal) return false;
                return true;
            case StruckAnimalKind.Firebug: return world.Find(struck.Animal) == null;
            default: return false;
        }
    }

    /// <summary>The remains of this Badlands deer when a tree has killed it within the last day, or null.</summary>
    internal CrushedAnimal? CrushedDeer(int animal) {
        foreach (var crushed in world.S.CrushedAnimals)
            if (crushed.Kind == StruckAnimalKind.BadlandsDeer && crushed.Animal == animal) return crushed;
        return null;
    }

    /// <summary>A spot beside someone crushed for their recovery box, out from under the trunk along <paramref name="way"/>.</summary>
    internal Vector2 BoxSpot(Vector2 at, Vector2 way) {
        // The body lies across the trunk, so the free ground is at the corners between them.
        var (along, side) = (way * BoxBeside, way.Orthogonal() * BoxBeside);
        ReadOnlySpan<Vector2> corners = [side - along, -side - along, side + along, -side + along];
        foreach (var corner in corners) if (world.CanStandDry(at + corner)) return at + corner;
        return at;
    }

    /// <summary>A player who joins under another id is still the one a tree struck.</summary>
    internal void Renumber(int player, int id) {
        if (player == id) return;
        foreach (var tree in Falling) if (tree.Struck.Remove(new(TreeVictimKind.Player, player))) tree.Struck.Add(new(TreeVictimKind.Player, id));
    }

    internal static bool Valid(SaveState save) => save is { FallingTrees: not null, CrushedAnimals: not null, StruckAnimals: not null }
        && save.FallingTrees.TrueForAll(tree => tree?.Valid(save.Time) == true) && save.CrushedAnimals.TrueForAll(animal => animal.Valid(save.Time))
        && ValidStruck(save.StruckAnimals, save.Time);

    internal static bool ValidStruck(List<StruckAnimal> struck, float now) => struck.TrueForAll(animal => animal is { Sound: true } && animal.DownAt <= now);
}
