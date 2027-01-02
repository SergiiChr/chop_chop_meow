using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Searches walkable tiles with reusable buffers, checking solid footprints in the cells a step crosses.
/// Its tiles cover the valley and the Badlands.
/// </summary>
internal sealed class WalkSearch(World world) {
    internal enum Result { Searching, Found, Blocked }

    internal const float WaypointReach = .06f;
    private const float CellWidth = 4;
    private static readonly Vector2I[] Steps = {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
    };

    /// <summary>The corner of the searched tiles with the lowest coordinates, and how many tiles lie along each side.</summary>
    private static readonly Vector2I Corner = new(
        Math.Min(0, Mathf.FloorToInt(BadlandsTerrain.Origin.X - BadlandsTerrain.HalfWidth)),
        Math.Min(0, Mathf.FloorToInt(BadlandsTerrain.Origin.Y - BadlandsTerrain.Length)));
    private static readonly int Width = Math.Max(Terrain.Size, Mathf.CeilToInt(BadlandsTerrain.Origin.X + BadlandsTerrain.HalfWidth) + 1) - Corner.X,
        Height = Terrain.Size - Corner.Y;

    private static bool Searched(Vector2I tile) => (uint)(tile.X - Corner.X) < Width && (uint)(tile.Y - Corner.Y) < Height;
    private static int Index(Vector2I tile) => (tile.Y - Corner.Y) * Width + tile.X - Corner.X;
    private static Vector2 Tile(int index) => new(index % Width + Corner.X, index / Width + Corner.Y);

    /// <summary>Tiles further into the Badlands than its cave mouth lie on ground that never changes.</summary>
    private static readonly int FixedGroundBelow = Mathf.FloorToInt(TunnelTerrain.BadlandsEnd.Y - TunnelTerrain.BadlandsApron);
    private const byte Stands = 1, Closed = 2;
    /// <summary>What that ground answered for each tile asked so far, or zero. Every search shares it.</summary>
    private static readonly byte[] fixedGround = new byte[Width * (FixedGroundBelow - Corner.Y)];

    private readonly record struct Obstacle(Thing Thing, Vector2 Center, float Radius);
    private Thing? approachedFurnace;
    private readonly Queue<Vector2I> queue = new();
    private readonly Dictionary<Vector2I, List<Obstacle>> obstacles = new();
    private readonly Stack<List<Obstacle>> spare = new();
    private readonly List<(int Id, Vector2 Center, float Rotation)> layout = new();
    private int[] seen = [], previous = [];
    private int search;
    private Vector2 from, destination;
    private Vector2I start;
    private bool exact, wholeWalk, near, hasWorkshops;
    private LedgeRule ledges;

    /// <summary>Checks a straight approach with the same terrain and solid footprints as a route search.</summary>
    internal bool DirectlyOpen(Vector2 from, Vector2 to, LedgeRule ledges) {
        this.ledges = ledges;
        ReadObstacles(rememberLayout: false);
        return OpenSegment(from, to);
    }

    /// <summary>Starts a route search, or takes a clear straight leg when the whole walk is needed.</summary>
    /// <param name="ledges">Which ledges the walker can step, climb or drop across.</param>
    public Result Begin(Vector2 from, Vector2 destination, List<Vector2> route, bool exact, LedgeRule ledges,
        bool wholeWalk = false) {
        this.from = from;
        this.destination = destination;
        this.exact = exact;
        this.wholeWalk = wholeWalk;
        this.ledges = ledges;
        ReadObstacles(rememberLayout: wholeWalk, approaching: exact);
        if (exact && !Open(destination)) return Result.Blocked;
        bool canStart = Open(from);
        if (wholeWalk) {
            if (!canStart) return Result.Blocked;
            if (OpenSegment(from, destination)) { route.Add(destination); return Result.Found; }
        }
        start = Terrain.TileAt(from);
        if (!Searched(start)) return Result.Blocked;
        if (seen.Length == 0) { seen = new int[Width * Height]; previous = new int[seen.Length]; }
        search++;
        queue.Clear();
        near = from.DistanceTo(destination) < World.WalkReach;
        // An exact walk can meet the grid at any adjacent tile it has a clear step to.
        if (exact && canStart) {
            if (OpenSegment(from, start)) Seed(start);
            foreach (var step in Steps) {
                var tile = start + step;
                if (Searched(tile) && OpenSegment(from, tile)) Seed(tile);
            }
        } else Seed(start);
        return queue.Count == 0 ? Result.Blocked : Result.Searching;
    }

    /// <summary>Visits at most <paramref name="tiles"/> more tiles and appends the waypoints when it finds a route.</summary>
    public Result Continue(List<Vector2> route, int tiles) {
        float endRange = exact ? 1.5f : 1.15f;
        while (tiles-- > 0 && queue.TryDequeue(out var current)) {
            if ((near || exact || current != start) && ((Vector2)current).DistanceSquaredTo(destination) <= endRange * endRange
                && (!exact || OpenSegment(current, destination))) {
                Finish(Index(current), route);
                return Result.Found;
            }
            bool canLeave = !exact || Open(current);
            foreach (var step in Steps) {
                var next = current + step;
                if (!Searched(next)) continue;
                int index = Index(next);
                if (seen[index] == search || !Open(next)) continue;
                if (exact) {
                    if (canLeave && !OpenSegment(current, next)) continue;
                } else if (!LedgeOpen(current, next) || hasWorkshops && CrossesWorkshop(current == start ? from : current, next)
                    || step.X != 0 && step.Y != 0
                    && (!Open(current + new Vector2I(step.X, 0)) || !Open(current + new Vector2I(0, step.Y)))) continue;
                seen[index] = search;
                previous[index] = Index(current);
                queue.Enqueue(next);
            }
        }
        return queue.Count == 0 ? Result.Blocked : Result.Searching;
    }

    private void Seed(Vector2I tile) {
        int index = Index(tile);
        seen[index] = search;
        previous[index] = -1;
        queue.Enqueue(tile);
    }

    private void Finish(int node, List<Vector2> route) {
        int first = route.Count;
        for (; previous[node] >= 0; node = previous[node]) route.Add(Tile(node));
        var firstTile = Tile(node);
        if (exact && Open(firstTile) && from.DistanceSquaredTo(firstTile) > WaypointReach * WaypointReach) route.Add(firstTile);
        route.Reverse(first, route.Count - first);
        if (wholeWalk) route.Add(destination);
    }

    private static Vector2I Cell(Vector2 point) => new(Mathf.FloorToInt(point.X / CellWidth), Mathf.FloorToInt(point.Y / CellWidth));

    /// <summary>Whether the solid things have changed since the cabin began its walk search.</summary>
    public bool LayoutChanged() {
        int i = 0;
        foreach (var kind in World.WalkBlockers)
            foreach (var thing in world.ThingsOf(kind)) {
                if (thing.CaveFloor.HasValue) continue;
                if (i >= layout.Count || layout[i++] != (thing.Id, thing.Pos, thing.Rotation)) return true;
            }
        return i != layout.Count;
    }

    private void ReadObstacles(bool rememberLayout, bool approaching = false) {
        layout.Clear();
        approachedFurnace = null;
        hasWorkshops = world.ThingsOf(ThingKind.Workshop).Count > 0;
        foreach (var list in obstacles.Values) { list.Clear(); spare.Push(list); }
        obstacles.Clear();
        foreach (var kind in World.WalkBlockers) {
            float radius = kind switch {
                ThingKind.Workshop => WorkshopSite.HalfLength + CaveMap.BodyRadius,
                ThingKind.SawingStation => SawingStation.WalkHalfSize.Y,
                _ => World.Footprint(kind)
            };
            foreach (var thing in world.ThingsOf(kind)) {
                if (thing.CaveFloor.HasValue) continue;
                if (rememberLayout) layout.Add((thing.Id, thing.Pos, thing.Rotation));
                if (kind == ThingKind.Tent) {
                    foreach (var post in Tent.PostOffsets) AddObstacle(thing, thing.Pos + post, Tent.PostRadius);
                    continue;
                }
                if (kind == ThingKind.SulfurQuarry) {
                    foreach (var rock in SulfurQuarry.RockCenters) AddObstacle(thing, thing.ToWorld(rock), SulfurQuarry.RockRadius);
                    foreach (var rail in SulfurQuarry.RailCenters) AddObstacle(thing, thing.ToWorld(rail), SulfurQuarry.RailRadius);
                    AddObstacle(thing, thing.ToWorld(SulfurQuarry.Pallet), SulfurQuarry.PalletRadius);
                    continue;
                }
                if (approaching && kind == ThingKind.IndustrialCokeFurnace && IndustrialCokeFurnace.Approach(thing, from, destination)) {
                    approachedFurnace = thing;
                    AddObstacle(thing, thing.Pos, IndustrialCokeFurnace.ApproachRadius);
                    continue;
                }
                AddObstacle(thing, thing.Pos, radius);
                if (kind == ThingKind.Reinforced)
                    AddObstacle(thing, thing.ToWorld(World.BellowsFootprintOffset), World.BellowsFootprintRadius);
            }
        }
    }

    private void AddObstacle(Thing thing, Vector2 center, float radius) {
        var min = Cell(center - Vector2.One * radius);
        var max = Cell(center + Vector2.One * radius);
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++) {
                var cell = new Vector2I(x, y);
                if (!obstacles.TryGetValue(cell, out var list)) obstacles.Add(cell, list = spare.Count > 0 ? spare.Pop() : []);
                list.Add(new Obstacle(thing, center, radius));
            }
    }

    /// <summary>
    /// Whether a walker can stand on a tile. The Badlands' ground beyond the cave mouth never changes, so its answer
    /// for a tile there is kept. A search with no way through asks it of every tile it can reach.
    /// </summary>
    private bool Open(Vector2I tile) {
        if (tile.Y >= FixedGroundBelow) return Open((Vector2)tile);
        ref byte known = ref fixedGround[Index(tile)];
        if (known == 0) known = world.GroundOpen(tile) ? Stands : Closed;
        return known == Stands && ClearOfObstacles(tile);
    }

    private bool Open(Vector2 at) => world.GroundOpen(at) && ClearOfObstacles(at);

    // A thin Workshop wall can stand between two open tile centers.
    private bool CrossesWorkshop(Vector2 from, Vector2 to) {
        var min = Cell(from.Min(to));
        var max = Cell(from.Max(to));
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++) {
                if (!obstacles.TryGetValue(new Vector2I(x, y), out var list)) continue;
                foreach (var entry in list)
                    if (entry.Thing.Kind == ThingKind.Workshop && WorkshopSite.BlocksSegment(entry.Thing, from, to)) return true;
            }
        return false;
    }

    private bool ClearOfObstacles(Vector2 at) {
        if (obstacles.TryGetValue(Cell(at), out var list))
            foreach (var obstacle in list) {
                if (obstacle.Thing.Kind == ThingKind.Workshop) {
                    if (WorkshopSite.Blocks(obstacle.Thing, at)) return false;
                } else if (obstacle.Thing.Kind == ThingKind.SawingStation) {
                    if (SawingStation.Blocks(obstacle.Thing, at, null)) return false;
                } else if (BlockedAt(obstacle, at)) return false;
            }
        return true;
    }

    private bool BlockedAt(Obstacle obstacle, Vector2 at) => obstacle.Thing.Kind switch {
        ThingKind.IndustrialCokeFurnace => IndustrialCokeFurnace.Blocks(obstacle.Thing, at, obstacle.Thing == approachedFurnace),
        ThingKind.SteamPress => SteamPresses.Blocks(obstacle.Thing, at),
        _ => at.DistanceTo(obstacle.Center) < obstacle.Radius && !world.WalkingSurfaces.BelongsTo(obstacle.Thing, at)
    };

    private bool OpenSegment(Vector2 from, Vector2 to) {
        if (!world.GroundOpen(from) || !world.GroundOpen(to)) return false;
        var segment = to - from;
        float length = segment.Length();
        if (length == 0) return Open(to);
        var heading = segment / length;
        var min = Cell(new Vector2(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y)));
        var max = Cell(new Vector2(Math.Max(from.X, to.X), Math.Max(from.Y, to.Y)));
        for (int y = min.Y; y <= max.Y; y++)
            for (int x = min.X; x <= max.X; x++) {
                if (!obstacles.TryGetValue(new Vector2I(x, y), out var list)) continue;
                foreach (var obstacle in list) {
                    if (!OpenFootprint(obstacle, from, heading, length)) return false;
                }
            }
        var before = from;
        for (float d = .1f; d < length; d += .1f) {
            var at = from + heading * d;
            if (!world.GroundOpen(at) || !LedgeOpen(before, at)) return false;
            before = at;
        }
        return LedgeOpen(before, to);
    }

    private bool LedgeOpen(Vector2 from, Vector2 to) => SurfaceCrossing.RouteOpen(world, from, to, ledges);

    private bool OpenFootprint(Obstacle obstacle, Vector2 from, Vector2 heading, float length) {
        if (obstacle.Thing.Kind == ThingKind.Workshop) return !WorkshopSite.BlocksSegment(obstacle.Thing, from, from + heading * length);
        if (obstacle.Thing.Kind == ThingKind.SawingStation) return !SawingStation.BlocksSegment(obstacle.Thing, from, from + heading * length);
        if (obstacle.Thing.Kind == ThingKind.SteamPress) return !SteamPresses.BlocksSegment(obstacle.Thing, from, from + heading * length);
        float along = (obstacle.Center - from).Dot(heading);
        var nearest = from + heading * Math.Clamp(along, 0, length);
        if (nearest.DistanceSquaredTo(obstacle.Center) >= obstacle.Radius * obstacle.Radius) return true;
        if (obstacle.Thing.Kind == ThingKind.IndustrialCokeFurnace)
            return !IndustrialCokeFurnace.Blocks(obstacle.Thing, from, from + heading * length, obstacle.Thing == approachedFurnace);
        if (!world.WalkingSurfaces.BelongsTo(obstacle.Thing, nearest)) return false;
        // If the nearest point is on the object's surface, check the rest of the overlap for its solid parts.
        float across = (obstacle.Center - from).Dot(heading.Orthogonal());
        float half = MathF.Sqrt(Math.Max(0, obstacle.Radius * obstacle.Radius - across * across));
        float begin = Math.Max(0, along - half + .001f), end = Math.Min(length, along + half - .001f);
        for (float d = begin; d < end; d += .1f)
            if (!world.WalkingSurfaces.BelongsTo(obstacle.Thing, from + heading * d)) return false;
        return begin >= end || world.WalkingSurfaces.BelongsTo(obstacle.Thing, from + heading * end);
    }
}
