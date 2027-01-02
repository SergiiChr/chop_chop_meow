using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Steel pipe tiles in their own layer under the ground, buildings and paths.</summary>
public sealed class SteelPipes(World world) {
    internal static bool IsPlan(ThingKind? kind) => kind is ThingKind.SteelPiping or ThingKind.InsulatedPipe;
    public const double Capacity = 1;
    private const float RepairSeconds = 6;
    internal const float DigSeconds = 1.5f, BackfillSeconds = 1.5f;
    private const float AccessReach = .1f, StandDistance = .74f;
    private const int East = 1 << 0, South = 1 << 2, West = 1 << 4, North = 1 << 6;
    private static readonly (Vector2I Offset, int Port, int Opposite)[] SideDirections = [
        (Vector2I.Right, East, West), (Vector2I.Down, South, North),
        (Vector2I.Left, West, East), (Vector2I.Up, North, South)
    ];

    /// <summary>Adjacent tiles and their reciprocal ports, clockwise from east.</summary>
    internal static ReadOnlySpan<(Vector2I Offset, int Port, int Opposite)> Sides => SideDirections;
    private Dictionary<int, PipeTile>? seen;
    private Dictionary<int, double>? seenWater, seenJam;
    private int revision, waterRevision;
    private readonly HashSet<int> validatedTiles = [];
    private readonly Queue<int> validateNext = [];
    private readonly List<int> bursting = [];
    private int checkedWater = -1;

    /// <summary>A number that changes when a pipe's layout or condition changes, or the pipe layer is loaded.</summary>
    public int Revision {
        get {
            var pipes = world.S.SteelPipes;
            if (!ReferenceEquals(seen, pipes)) { seen = pipes; revision++; }
            return revision;
        }
    }

    /// <summary>Changes when a tile fills or empties, or a save or network update replaces the stored water.</summary>
    internal int WaterRevision {
        get {
            var water = world.S.PipeWater;
            var jam = world.S.PipeJam;
            if (!ReferenceEquals(seenWater, water) || !ReferenceEquals(seenJam, jam)) { seenWater = water; seenJam = jam; waterRevision++; }
            return waterRevision;
        }
    }

    /// <summary>The map indices of all tiles with steel pipes.</summary>
    public Dictionary<int, PipeTile>.KeyCollection Tiles => world.S.SteelPipes.Keys;

    private int countedRevision = -1, insulatedCount;

    /// <summary>The Goal Log counts protected sections again only when the network changes.</summary>
    public int InsulatedCount {
        get {
            if (countedRevision == Revision) return insulatedCount;
            countedRevision = Revision;
            insulatedCount = 0;
            foreach (var pipe in world.S.SteelPipes.Values) if (pipe.Insulated) insulatedCount++;
            return insulatedCount;
        }
    }

    /// <summary>Whether a pipe is already laid on this tile.</summary>
    public bool Laid(Vector2I tile) => Terrain.OnMap(tile) && world.S.SteelPipes.ContainsKey(Terrain.TileIndex(tile));

    private PipeTile? PipeAt(Vector2I tile) =>
        Terrain.OnMap(tile) && world.S.SteelPipes.TryGetValue(Terrain.TileIndex(tile), out var pipe) ? pipe : null;

    /// <summary>Whether a pipe on this tile is insulated.</summary>
    public bool Insulated(Vector2I tile) => PipeAt(tile) is { Insulated: true };

    /// <summary>The item or plan that supplies the name and icon for a laid section.</summary>
    internal string SectionId(int index) => Insulated(Tile(index)) ? ThingKind.InsulatedPipe.Id() : "steel_pipe";

    /// <summary>Whether a pipe on this tile has burst and needs repair.</summary>
    public bool Broken(Vector2I tile) => Terrain.OnMap(tile) && Broken(Terrain.TileIndex(tile));

    /// <summary>Work left on the burst pipe, or zero if there is no repair to do.</summary>
    public float RepairSecondsLeft(Vector2I tile) => Terrain.OnMap(tile)
        ? world.S.PipeRepairs.GetValueOrDefault(Terrain.TileIndex(tile))?.SecondsLeft ?? 0 : 0;

    internal bool Broken(int index) => world.S.PipeRepairs.ContainsKey(index);

    internal Dictionary<int, RepairWork>.KeyCollection Bursts => world.S.PipeRepairs.Keys;

    internal enum RepairStage { Digging, Repairing, Backfilling }

    internal RepairStage StageOf(int index) => world.S.PipeRepairs[index].SecondsLeft switch {
        > RepairSeconds - DigSeconds => RepairStage.Digging,
        > BackfillSeconds => RepairStage.Repairing,
        _ => RepairStage.Backfilling
    };

    /// <summary>How much ground is open above a pipe while its repair is in progress.</summary>
    internal float Excavation(int index) {
        if (!world.S.PipeRepairs.TryGetValue(index, out var work)) return 0;
        return Mathf.Clamp(Mathf.Min((RepairSeconds - work.SecondsLeft) / DigSeconds, work.SecondsLeft / BackfillSeconds), 0, 1);
    }

    internal static Vector2I Tile(int index) => new(index % Terrain.Size, index / Terrain.Size);

    /// <summary>The rotation of the pipe on this tile in radians from east toward south, or null if there is none.</summary>
    public float? RotationAt(Vector2I tile) => PipeAt(tile)?.Rotation;

    /// <summary>The shape of the pipe on this tile, or null if there is none.</summary>
    public PipeShape? ShapeAt(Vector2I tile) => PipeAt(tile)?.Shape;

    /// <summary>Open pipe ends on the east, south, west and north, at bits 0, 2, 4 and 6.</summary>
    public static int PortMask(float rotation, PipeShape shape) {
        int ports = shape switch {
            PipeShape.Tee => East | South | West,
            PipeShape.Cross => East | South | West | North,
            PipeShape.Elbow => East | South,
            _ => East | West
        };
        int shift = 2 * Mathf.RoundToInt(rotation / (Mathf.Pi / 2));
        return ((ports << shift) | (ports >> (8 - shift))) & 0xff;
    }

    /// <summary>Directions shared by this laid pipe and the pipes next to it, as bits clockwise from east.</summary>
    public int ConnectionMask(Vector2I tile) =>
        PipeAt(tile) is PipeTile pipe && !Broken(tile) ? PreviewMask(tile, pipe.Rotation, pipe.Shape) : 0;

    /// <summary>Directions that laying this pipe on the tile would join to its neighbors, as bits clockwise from east.</summary>
    public int PreviewMask(Vector2I tile, float rotation, PipeShape shape) => MatchingPorts(tile, PortMask(rotation, shape), intactOnly: true);

    /// <summary>Where neighboring pipes meet this tile, even when a burst has stopped flow between them.</summary>
    internal int LaidConnectionMask(Vector2I tile, int ports) => MatchingPorts(tile, ports, intactOnly: false);

    /// <summary>Matching ends where an insulated section shares its wrapping with the next one.</summary>
    internal int InsulatedLinks(Vector2I tile, int ports) => MatchingPorts(tile, ports, intactOnly: false, insulatedOnly: true);

    private int MatchingPorts(Vector2I tile, int ports, bool intactOnly, bool insulatedOnly = false) {
        if (!Terrain.OnMap(tile)) return 0;
        int links = 0;
        foreach (var (offset, port, opposite) in Sides) {
            var next = tile + offset;
            if ((ports & port) == 0 || PipeAt(next) is not PipeTile other || intactOnly && Broken(Terrain.TileIndex(next))) continue;
            if (insulatedOnly && !other.Insulated) continue;
            if ((PortMask(other.Rotation, other.Shape) & opposite) != 0) links |= port;
        }
        return links;
    }

    /// <summary>Lays a pipe under a tile that construction has accepted.</summary>
    internal void Lay(Vector2I tile, float rotation, PipeShape shape, bool insulated = false) {
        world.S.SteelPipes.Add(Terrain.TileIndex(tile), new(rotation, shape) { Insulated = insulated });
        revision++;
    }

    /// <summary>Removes a pipe from an occupied tile that construction has accepted.</summary>
    internal void Remove(Vector2I tile) {
        int index = Terrain.TileIndex(tile);
        if (!world.S.SteelPipes.Remove(index)) return;
        if (LiquidAt(index) is string liquid) Store(index, liquid, 0);
        world.S.PipeRepairs.Remove(index);
        world.DropPipeRepairDuties(index);
        revision++;
    }

    /// <summary>Fits insulation to one laid pipe without changing its contents or its connections.</summary>
    internal void Insulate(Vector2I tile) {
        if (PipeAt(tile) is not { Insulated: false } pipe) return;
        world.S.SteelPipes[Terrain.TileIndex(tile)] = pipe with { Insulated = true };
        revision++;
    }

    /// <summary>Water in bare pipe sections freezes and bursts them while the settlement is in winter.</summary>
    internal void BurstWetPipes() {
        if (world.Season != Season.Winter) { checkedWater = -1; return; }
        if (checkedWater == WaterRevision) return;
        var pipes = world.S.SteelPipes;
        foreach (int index in world.S.PipeWater.Keys)
            if (!pipes[index].Insulated) bursting.Add(index);
        foreach (int index in bursting) {
            world.S.PipeRepairs.Add(index, new RepairWork { SecondsLeft = RepairSeconds });
            Store(index, Water.Liquid, 0);
        }
        if (bursting.Count > 0) { revision++; bursting.Clear(); }
        checkedWater = WaterRevision;
    }

    internal bool Repair(Worker worker, int index, float dt) {
        var at = Tile(index);
        if (!world.S.PipeRepairs.TryGetValue(index, out var work)) {
            worker.Status = "Waiting for pipe damage";
            return false;
        }
        var pipe = world.S.SteelPipes[index];
        if (world.PipesWouldMix(at, PreviewMask(at, pipe.Rotation, pipe.Shape))) {
            worker.Status = "Waiting for the pipe lines to hold the same liquid";
            return false;
        }
        var access = CabinRepairAccess(at);
        var stand = access?.Stand ?? ExcavationStand(worker, at);
        string name = world.Lower(world.Data.Name(SectionId(index)));
        if (!world.Repairs.WorkAt(worker, stand ?? at, stand.HasValue ? AccessReach : World.WalkReach, name, work, dt, exact: stand.HasValue)) return false;
        if (worker.WorkState == WorkerWorkState.Repairing && work.Needed) {
            worker.RepairPipeIndex = index;
            worker.Status = StageOf(index) switch {
                RepairStage.Digging => world.Phrase("Digging up ", name),
                RepairStage.Backfilling => "Filling the repair hole",
                _ => worker.Status
            };
        }
        if (!work.Needed) {
            world.S.PipeRepairs.Remove(index);
            revision++;
        }
        return true;
    }

    /// <summary>The ground opened to reach a buried pipe, including the outside of a cabin.</summary>
    internal Vector2 ExcavationAt(int index) => CabinRepairAccess(Tile(index))?.Pit ?? Tile(index);

    /// <summary>A pipe under a cabin is reached from the outside where its plumbing rises.</summary>
    private (Vector2 Stand, Vector2 Pit)? CabinRepairAccess(Vector2I tile) {
        float radius = World.Footprint(ThingKind.Hut);
        foreach (var cabin in world.ThingsOf(ThingKind.Hut))
            if (cabin.Pos.DistanceSquaredTo(tile) < radius * radius) {
                var stand = BarrelHaul.LadderApproach;
                return (cabin.ToWorld(stand), cabin.ToWorld(stand + Vector2.Down * StandDistance));
            }
        return null;
    }

    private Vector2? ExcavationStand(Worker worker, Vector2 tile) {
        if (Mathf.IsEqualApprox(worker.RouteTarget.DistanceSquaredTo(tile), StandDistance * StandDistance)
            && world.CanStand(worker.RouteTarget)) return worker.RouteTarget;
        var side = tile.DirectionTo(worker.Pos);
        if (side == Vector2.Zero) side = Vector2.Down;
        for (int turn = 0; turn < 8; turn++) {
            int step = (turn + 1) / 2 * (turn % 2 == 0 ? -1 : 1);
            var stand = tile + side.Rotated(step * Mathf.Pi / 4) * StandDistance;
            if (world.CanStand(stand)) return stand;
        }
        return null;
    }

    /// <summary>Applying repair progress from the host only changes connections when a tile breaks or is fixed.</summary>
    internal void SyncRepairs(Dictionary<int, RepairWork> repairs) {
        var prior = world.S.PipeRepairs;
        bool changed = prior.Count != repairs.Count;
        if (!changed) foreach (int index in repairs.Keys) if (!prior.ContainsKey(index)) { changed = true; break; }
        world.S.PipeRepairs = repairs;
        if (changed) revision++;
    }

    /// <summary>Liters standing in the pipe at this map index, or zero when it is empty.</summary>
    internal double LitersAt(int index) => world.S.PipeWater.GetValueOrDefault(index) + world.S.PipeJam.GetValueOrDefault(index);

    internal string? LiquidAt(int index) => world.S.PipeJam.ContainsKey(index) ? BerryJam.Liquid
        : world.S.PipeWater.ContainsKey(index) ? Water.Liquid : null;

    internal void Store(int index, string liquid, double liters) {
        var contents = liquid == BerryJam.Liquid ? world.S.PipeJam : world.S.PipeWater;
        int before = contents.Count;
        if (liters > 0) contents[index] = liters;
        else contents.Remove(index);
        if (contents.Count != before) waterRevision++;
    }

    /// <summary>Saved and synchronized lines can hold only one kind of liquid apiece.</summary>
    internal bool ValidContents(Dictionary<int, double>? water, Dictionary<int, double>? jam, Dictionary<int, PipeTile> layout, Dictionary<int, RepairWork>? repairs) {
        if (repairs == null || water == null || jam == null || !ValidLiquid(water, layout, repairs) || !ValidLiquid(jam, layout, repairs)) return false;
        foreach (var (index, work) in repairs)
            if (!layout.ContainsKey(index) || work is not { Valid: true, Needed: true }) return false;
        if (water.Count == 0 || jam.Count == 0) return true;
        validatedTiles.Clear();
        validateNext.Clear();
        foreach (int start in jam.Keys) {
            if (!validatedTiles.Add(start)) continue;
            validateNext.Enqueue(start);
            while (validateNext.TryDequeue(out int tile)) {
                if (water.ContainsKey(tile)) return false;
                var at = new Vector2I(tile % Terrain.Size, tile / Terrain.Size);
                var pipe = layout[tile];
                int ports = PortMask(pipe.Rotation, pipe.Shape);
                foreach (var (offset, port, opposite) in Sides) {
                    var next = at + offset;
                    if ((ports & port) == 0 || !Terrain.OnMap(next)) continue;
                    int index = Terrain.TileIndex(next);
                    if (layout.TryGetValue(index, out var other) && !repairs.ContainsKey(index)
                        && (PortMask(other.Rotation, other.Shape) & opposite) != 0 && validatedTiles.Add(index))
                        validateNext.Enqueue(index);
                }
            }
        }
        return true;
    }

    /// <summary>Whether liquid is stored in intact laid pipes within their capacity.</summary>
    private static bool ValidLiquid(Dictionary<int, double> contents, Dictionary<int, PipeTile> layout, Dictionary<int, RepairWork> repairs) {
        foreach (var (index, liters) in contents)
            if (!layout.ContainsKey(index) || repairs.ContainsKey(index) || !(liters > 0 && liters <= Capacity)) return false;
        return true;
    }

    /// <summary>Whether every saved or synchronized pipe names a map tile, a valid quarter-turn, and a known shape.</summary>
    internal static bool ValidLayout(Dictionary<int, PipeTile>? pipes) {
        if (pipes == null) return false;
        foreach (var (tile, pipe) in pipes)
            if ((uint)tile >= Terrain.Size * Terrain.Size || !Construction.IsQuarterTurn(pipe.Rotation) || !Enum.IsDefined(pipe.Shape)) return false;
        return true;
    }
}
