using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A cave as passages joined at places, with the open space they leave in the rock.
/// The same shape gives where a player can stand and where the drawn rock walls are.
/// </summary>
internal sealed class CaveMap {
    /// <summary>Metres a body keeps from the foot of a wall.</summary>
    public const float BodyRadius = .22f;
    /// <summary>The most a floor may differ from where someone stands for them to step onto it, so a passage crossing above or below is out of reach.</summary>
    public const float StepHeight = .8f;
    /// <summary>Metres of solid rock the shape reports at most, far from any passage.</summary>
    public const float Solid = 4;
    private const float CellSize = 2, Reach = 2.2f, Blend = .45f;
    private const int BendBits = 12;

    private readonly CaveTunnel[] tunnels;
    private readonly Vector3[] places;
    private readonly int[]?[] cells;
    private readonly int cellsWide, cellsDeep, cellX, cellZ;
    private readonly float[,] routes;

    public ReadOnlySpan<CaveTunnel> Tunnels => tunnels;
    public ReadOnlySpan<Vector3> Places => places;
    /// <summary>The ground the cave lies under, as a box.</summary>
    public Rect2 Bounds { get; }

    public CaveMap(ReadOnlySpan<Vector3> places, ReadOnlySpan<CaveTunnel> tunnels) {
        this.places = places.ToArray();
        this.tunnels = tunnels.ToArray();
        var box = new Rect2(new Vector2(places[0].X, places[0].Z), Vector2.Zero);
        foreach (var tunnel in tunnels)
            foreach (var bend in tunnel.Bends)
                box = box.Expand(new Vector2(bend.Floor.X, bend.Floor.Z)).Merge(Around(bend));
        Bounds = box;
        cellX = Mathf.FloorToInt(box.Position.X / CellSize);
        cellZ = Mathf.FloorToInt(box.Position.Y / CellSize);
        cellsWide = Mathf.FloorToInt(box.End.X / CellSize) - cellX + 1;
        cellsDeep = Mathf.FloorToInt(box.End.Y / CellSize) - cellZ + 1;
        cells = Index();
        routes = Routes();
    }

    private static float Outer(float halfWidth) => halfWidth / FloorShare;
    private static Rect2 Around(CaveBend bend) {
        float reach = Outer(bend.HalfWidth) + Reach;
        return new Rect2(bend.Floor.X - reach, bend.Floor.Z - reach, reach * 2, reach * 2);
    }

    /// <summary>Lists, for each square of ground, the pieces of passage that can shape the rock over it, passage by passage.</summary>
    private int[]?[] Index() {
        var lists = new List<int>?[cellsWide * cellsDeep];
        for (int t = 0; t < tunnels.Length; t++) {
            var bends = tunnels[t].Bends;
            for (int i = 0; i < bends.Length - 1; i++) {
                var box = Around(bends[i]).Merge(Around(bends[i + 1]));
                int fromX = Mathf.FloorToInt(box.Position.X / CellSize) - cellX, toX = Mathf.FloorToInt(box.End.X / CellSize) - cellX;
                int fromZ = Mathf.FloorToInt(box.Position.Y / CellSize) - cellZ, toZ = Mathf.FloorToInt(box.End.Y / CellSize) - cellZ;
                for (int z = Math.Max(0, fromZ); z <= Math.Min(cellsDeep - 1, toZ); z++)
                    for (int x = Math.Max(0, fromX); x <= Math.Min(cellsWide - 1, toX); x++)
                        (lists[z * cellsWide + x] ??= new List<int>()).Add(t << BendBits | i);
            }
        }
        var index = new int[]?[lists.Length];
        for (int i = 0; i < lists.Length; i++) index[i] = lists[i]?.ToArray();
        return index;
    }

    private int[]? Pieces(float x, float z) {
        int cx = Mathf.FloorToInt(x / CellSize) - cellX, cz = Mathf.FloorToInt(z / CellSize) - cellZ;
        return (uint)cx < (uint)cellsWide && (uint)cz < (uint)cellsDeep ? cells[cz * cellsWide + cx] : null;
    }

    // A passage is widest from 42% of its height up, and its floor is this share of that width.
    private const float FloorShare = .853f, Waist = .42f;
    /// <summary>How much wider a passage's walls stand apart for each metre above its waist, as a share of its width.</summary>
    private const float Lean = .09f;

    /// <summary>
    /// Metres from a passage's wall for a point <paramref name="across"/> from its middle line and <paramref name="up"/>
    /// from its floor, negative inside.
    /// The walls round in to the floor and lean apart above the waist; the passage is drawn cut open, with no roof, except
    /// where <paramref name="roof"/> closes the rock over it.
    /// </summary>
    private static float Tube(float across, float up, float halfWidth, float ceiling, float roof) {
        float a = halfWidth / FloorShare, b = ceiling * (1 - Waist), y = up - ceiling * Waist;
        float open = across - a * (1 + Lean * y);
        if (y >= 0 && roof <= 0) return Math.Max(open, -up);
        float qx = across / a, qy = Math.Abs(y) / b;
        float k = MathF.Cbrt(qx * qx * qx + qy * qy * qy);
        float closed = k < .02f ? -Math.Min(a, b) : MathF.Sqrt(across * across + y * y) * (1 - 1 / k);
        // Where the roof gives out, the ceiling lifts away until the passage stands open.
        return Math.Max(y >= 0 ? Mathf.Lerp(open, closed, roof) : closed, -up);
    }

    /// <summary>
    /// How high the drawn walls stand over a passage's floor, for a ceiling at a height: little over a crawl's ceiling, so
    /// whoever is in it shows and it reads as low, and well over the head in a passage to stand in.
    /// </summary>
    public static float WallHeight(float ceiling) => Math.Min(ceiling + Mathf.Lerp(.3f, 1.2f, Mathf.SmoothStep(.8f, 2.5f, ceiling)), 5.2f);
    /// <summary>How high the rock is drawn where it stands outside, round the cave's mouth.</summary>
    public const float OutsideHeight = 4.6f;
    /// <summary>The widest a passage's open space is, for half the width of its floor.</summary>
    public static float Widest(float halfWidth) => halfWidth / FloorShare;

    private static float SmoothMin(float a, float b) {
        float h = Math.Max(Blend - Math.Abs(a - b), 0) / Blend;
        return Math.Min(a, b) - h * h * Blend * .25f;
    }

    /// <summary>
    /// Metres of rock between a point and the nearest open passage, negative in the open, with the passage's bend nearest
    /// to it: its floor under the point, its width and its ceiling there.
    /// </summary>
    public float Rock(Vector3 p, out CaveBend near) {
        near = default;
        var pieces = Pieces(p.X, p.Z);
        if (pieces == null) return Solid;
        float rock = Solid, best = Solid, nearest = float.MaxValue;
        int current = -1;
        CaveBend bestBend = default;
        foreach (int piece in pieces) {
            int t = piece >> BendBits;
            if (t != current) {
                Fold(ref near);
                current = t;
                best = Solid;
            }
            var bends = tunnels[t].Bends;
            int i = piece & (1 << BendBits) - 1;
            var from = bends[i]; var to = bends[i + 1];
            float u = Along(from.Floor, to.Floor, p.X, p.Z);
            var floor = from.Floor.Lerp(to.Floor, u);
            float width = Mathf.Lerp(from.HalfWidth, to.HalfWidth, u), ceiling = Mathf.Lerp(from.Ceiling, to.Ceiling, u);
            float roof = Mathf.Lerp(from.Roof, to.Roof, u);
            float dx = p.X - floor.X, dz = p.Z - floor.Z;
            float d = Tube(MathF.Sqrt(dx * dx + dz * dz), p.Y - floor.Y, width, ceiling, roof);
            if (d < best) { best = d; bestBend = new CaveBend(floor, width, ceiling, roof); }
        }
        Fold(ref near);
        return Math.Min(rock, Solid);

        void Fold(ref CaveBend near) {
            if (current < 0) return;
            if (best < nearest) { nearest = best; near = bestBend; }
            rock = SmoothMin(rock, best);
        }
    }

    private static float Along(Vector3 from, Vector3 to, float x, float z) {
        float lineX = to.X - from.X, lineZ = to.Z - from.Z, length = lineX * lineX + lineZ * lineZ;
        return length <= 1e-8f ? 0 : Math.Clamp(((x - from.X) * lineX + (z - from.Z) * lineZ) / length, 0, 1);
    }

    /// <summary>
    /// The floor under a point for someone at <paramref name="height"/>: the passage they are furthest inside, or the one
    /// whose wall is nearest when they are outside every passage. <paramref name="room"/> is how far they are from that
    /// wall, negative outside it.
    /// </summary>
    private bool Nearest(Vector2 at, float height, out CaveSpot spot, out Vector2 middle, out float room) {
        (spot, middle, room) = (default, default, float.MinValue);
        var pieces = Pieces(at.X, at.Y);
        if (pieces == null) return false;
        foreach (int piece in pieces) {
            int t = piece >> BendBits, i = piece & (1 << BendBits) - 1;
            var tunnel = tunnels[t];
            var from = tunnel.Bends[i]; var to = tunnel.Bends[i + 1];
            float u = Along(from.Floor, to.Floor, at.X, at.Y);
            var floor = from.Floor.Lerp(to.Floor, u);
            if (Math.Abs(floor.Y - height) > StepHeight) continue;
            var centre = new Vector2(floor.X, floor.Z);
            float inside = Mathf.Lerp(from.HalfWidth, to.HalfWidth, u) - BodyRadius - centre.DistanceTo(at);
            if (inside <= room) continue;
            room = inside;
            middle = centre;
            var ahead = new Vector2(to.Floor.X - from.Floor.X, to.Floor.Z - from.Floor.Z).Normalized();
            spot = new CaveSpot(t, (i + u) * tunnel.Step, floor.Y, Mathf.Lerp(from.Ceiling, to.Ceiling, u), ahead);
        }
        return room > float.MinValue;
    }

    /// <summary>The floor someone at <paramref name="height"/> stands on at a point, or false when the point is in rock.</summary>
    public bool Stand(Vector2 at, float height, out CaveSpot spot) => Nearest(at, height, out spot, out _, out float room) && room >= 0;

    /// <summary>Where a step from a point on the floor ends, sliding along the walls, with the floor there.</summary>
    public Vector2 Slide(Vector2 from, float height, Vector2 step, out CaveSpot spot) {
        var to = from + step;
        if (Nearest(to, height, out spot, out var middle, out float room)) {
            if (room >= 0) return to;
            // Outside every wall: back to the nearest one, which slides the step along it.
            var beyond = to - middle;
            float distance = beyond.Length();
            var held = distance > 1e-5f ? middle + beyond * ((distance + room - .002f) / distance) : middle;
            if (Nearest(held, height, out spot, out _, out room) && room >= -.01f) return held;
        }
        Nearest(from, height, out spot, out _, out _);
        return from;
    }

    /// <summary>Metres along the passages between two places, by the shortest way.</summary>
    public float Route(int from, int to) => routes[from, to];

    private float[,] Routes() {
        int count = places.Length;
        var metres = new float[count, count];
        for (int a = 0; a < count; a++)
            for (int b = 0; b < count; b++) metres[a, b] = a == b ? 0 : float.PositiveInfinity;
        foreach (var tunnel in tunnels) {
            float length = Math.Min(metres[tunnel.From, tunnel.To], tunnel.Length);
            metres[tunnel.From, tunnel.To] = metres[tunnel.To, tunnel.From] = length;
        }
        for (int via = 0; via < count; via++)
            for (int a = 0; a < count; a++)
                for (int b = 0; b < count; b++)
                    metres[a, b] = Math.Min(metres[a, b], metres[a, via] + metres[via, b]);
        return metres;
    }

    /// <summary>Metres along the passages from a spot to a place, by the shortest way.</summary>
    public float Route(CaveSpot from, int to) {
        var tunnel = tunnels[from.Tunnel];
        return Math.Min(from.Metres + routes[tunnel.From, to], tunnel.Length - from.Metres + routes[tunnel.To, to]);
    }
}
