using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A cave as passages joined at places, with the open space they leave in the rock.
/// The same shape, cut into flat faces, gives where the drawn rock walls are and where a player can stand.
/// </summary>
internal sealed class CaveMap {
    /// <summary>Metres a body keeps from the drawn rock: the threshold for a gap to be passable is twice this.</summary>
    public const float BodyRadius = .32f;
    /// <summary>Metres a body on hands and knees keeps from the drawn rock, narrower than one on its feet.</summary>
    public const float CrawlRadius = .2f;

    /// <summary>Metres a body keeps from the drawn rock in the passage of a spot: a gap narrower than twice this is not passable.</summary>
    public static float Keep(CaveSpot spot) => spot.Stance == CaveStance.Crawling ? CrawlRadius : BodyRadius;
    /// <summary>The most a floor may differ from where someone stands for them to step onto it, so a passage crossing above or below is out of reach.</summary>
    public const float StepHeight = .8f;
    /// <summary>Metres of solid rock the shape reports at most, far from any passage.</summary>
    public const float Solid = 4;
    private const float CellSize = 2, Reach = 2.2f, Blend = .45f;
    /// <summary>Metres past a passage's floor that its drawn rock can still be open, where the flat faces cut its walls back.</summary>
    private const float Beyond = 1.6f;
    /// <summary>Metres a place someone already stands on may be nearer a wall than a step would take them, since its floor is found again to within a few millimetres.</summary>
    private const float Slack = .03f;
    /// <summary>How many of the passages nearest a point are looked at for a thin wall between them.</summary>
    private const int Nearby = 4;
    /// <summary>Metres of rock a wall between two passages on one level has at least. A thinner one is left out, and the two run together.</summary>
    public const float ThinWall = 2;
    /// <summary>Metres over a passage's floor at which the passage nearest a point is looked for.</summary>
    private const float Knee = .3f;
    /// <summary>Metres one passage's floor must be over another's for the lower one to keep a rock roof under it, and the rock left between them.</summary>
    private const float CrossesOver = 1.2f, RockBetween = .6f;
    private const int BendBits = 12;

    private readonly CaveTunnel[] tunnels;
    private readonly Vector3[] places;
    private readonly int[]?[] cells;
    private readonly int cellsWide, cellsDeep, cellX, cellZ;
    private readonly float[,] routes;
    /// <summary>Whether two passages are one passage carrying on: they meet end to end at a place no third one reaches.</summary>
    private readonly bool[,] continues;

    public ReadOnlySpan<CaveTunnel> Tunnels => tunnels;
    public ReadOnlySpan<Vector3> Places => places;
    /// <summary>The ground the cave lies under, as a box.</summary>
    public Rect2 Bounds { get; }
    /// <summary>The floor and walls as the rock is drawn.</summary>
    public CaveGround Ground { get; }

    public CaveMap(ReadOnlySpan<Vector3> places, ReadOnlySpan<CaveTunnel> tunnels) {
        this.places = places.ToArray();
        this.tunnels = tunnels.ToArray();
        RoofCrossings();
        continues = Continuations();
        Ground = new CaveGround(this);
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

    /// <summary>
    /// Closes the rock over every stretch of passage that runs under another, so the upper one keeps its floor.
    /// The roof comes in over two metres, and the passage is lowered where the one above leaves it too little height.
    /// </summary>
    private void RoofCrossings() {
        foreach (var under in tunnels)
            for (int i = 0; i < under.Bends.Length; i++) {
                var bend = under.Bends[i];
                float roof = bend.Roof, ceiling = bend.Ceiling;
                foreach (var over in tunnels) {
                    if (over == under) continue;
                    foreach (var above in over.Bends) {
                        float higher = above.Floor.Y - bend.Floor.Y;
                        if (higher < CrossesOver) continue;
                        float reach = Widest(bend.HalfWidth) + Widest(above.HalfWidth) + .6f;
                        float apart = new Vector2(above.Floor.X - bend.Floor.X, above.Floor.Z - bend.Floor.Z).Length();
                        float covered = 1 - Mathf.SmoothStep(reach, reach + 2, apart);
                        if (covered <= 0) continue;
                        roof = Math.Max(roof, covered);
                        ceiling = Math.Min(ceiling, Mathf.Lerp(bend.Ceiling, Math.Min(bend.Ceiling, higher - RockBetween), covered));
                    }
                }
                under.Bends[i] = bend with { Roof = roof, Ceiling = ceiling };
            }
    }

    private bool[,] Continuations() {
        var meeting = new int[places.Length];
        foreach (var tunnel in tunnels) { meeting[tunnel.From]++; meeting[tunnel.To]++; }
        var carryOn = new bool[tunnels.Length, tunnels.Length];
        for (int a = 0; a < tunnels.Length; a++)
            for (int b = 0; b < tunnels.Length; b++) {
                if (a == b) continue;
                foreach (int end in (ReadOnlySpan<int>)[tunnels[a].From, tunnels[a].To])
                    carryOn[a, b] |= meeting[end] == 2 && (tunnels[b].From == end || tunnels[b].To == end);
            }
        return carryOn;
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

    /// <summary>The share of its widest that a passage's floor is.</summary>
    private const float FloorShare = .853f;
    /// <summary>The share of a passage's height at which it is widest, and stays so above.</summary>
    public const float Waist = .42f;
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
    /// A wall thinner than <see cref="ThinWall"/> between two passages on one level is no rock at all: the two run
    /// together there, so no sliver of wall stands between them, and a fork opens out until its corners are that thick.
    /// </summary>
    public float Rock(Vector3 p, out CaveBend near) {
        near = default;
        var pieces = Pieces(p.X, p.Z);
        if (pieces == null) return Solid;
        float rock = Solid, best = Solid;
        int current = -1, count = 0;
        CaveBend bestBend = default;
        // The few passages nearest the point, nearest first.
        Span<float> metres = stackalloc float[Nearby];
        Span<CaveBend> nearby = stackalloc CaveBend[Nearby];
        Span<int> which = stackalloc int[Nearby];
        foreach (int piece in pieces) {
            int t = piece >> BendBits;
            if (t != current) {
                Fold(metres, nearby, which);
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
        Fold(metres, nearby, which);
        if (count == 0) return Solid;
        near = nearby[0];
        rock = Math.Min(rock, Solid);
        if (metres[0] <= 0) return rock;
        // In rock between two passages on one level: a wall, or a corner where they fork.
        // Two that only carry on from one another, end to end, have no wall between them.
        for (int other = 1; other < count; other++) {
            if (continues[which[0], which[other]]) continue;
            float level = 1 - Mathf.SmoothStep(.5f, StepHeight, Math.Abs(near.Floor.Y - nearby[other].Floor.Y));
            rock = Math.Min(rock, Mathf.Lerp(Solid, (metres[0] + metres[other] - ThinWall) / 2, level));
        }
        return rock;

        void Fold(Span<float> metres, Span<CaveBend> nearby, Span<int> which) {
            if (current < 0) return;
            rock = SmoothMin(rock, best);
            if (best >= Solid) return;
            int at;
            if (count < Nearby) at = count++;
            else if (best < metres[Nearby - 1]) at = Nearby - 1;
            else return;
            while (at > 0 && metres[at - 1] > best) { (metres[at], nearby[at], which[at]) = (metres[at - 1], nearby[at - 1], which[at - 1]); at--; }
            (metres[at], nearby[at], which[at]) = (best, bestBend, current);
        }
    }

    private static float Along(Vector3 from, Vector3 to, float x, float z) {
        float lineX = to.X - from.X, lineZ = to.Z - from.Z, length = lineX * lineX + lineZ * lineZ;
        return length <= 1e-8f ? 0 : Math.Clamp(((x - from.X) * lineX + (z - from.Z) * lineZ) / length, 0, 1);
    }

    /// <summary>
    /// The passage a point on the floor belongs to for someone whose feet are at <paramref name="height"/>: the one they
    /// are furthest inside, with the passage's own floor height there.
    /// False where no passage on their level is near enough for its drawn rock to open that far.
    /// </summary>
    public bool Spot(Vector2 at, float height, out CaveSpot spot) {
        spot = default;
        var pieces = Pieces(at.X, at.Y);
        if (pieces == null) return false;
        float room = float.MinValue;
        foreach (int piece in pieces) {
            int t = piece >> BendBits, i = piece & (1 << BendBits) - 1;
            var tunnel = tunnels[t];
            var from = tunnel.Bends[i]; var to = tunnel.Bends[i + 1];
            float u = Along(from.Floor, to.Floor, at.X, at.Y);
            var floor = from.Floor.Lerp(to.Floor, u);
            if (Math.Abs(floor.Y - height) > StepHeight) continue;
            float inside = Mathf.Lerp(from.HalfWidth, to.HalfWidth, u) - new Vector2(floor.X, floor.Z).DistanceTo(at);
            if (inside <= room) continue;
            room = inside;
            var ahead = new Vector2(to.Floor.X - from.Floor.X, to.Floor.Z - from.Floor.Z).Normalized();
            spot = new CaveSpot(t, (i + u) * tunnel.Step, floor.Y, Mathf.Lerp(from.Ceiling, to.Ceiling, u), ahead);
        }
        return room > -Beyond;
    }

    /// <summary>
    /// Metres from a point to the nearest drawn rock for a body in the passage of a spot, at its thigh and its shoulder,
    /// standing on the drawn floor, or on the passage's own floor height where none is drawn; negative inside the rock.
    /// It changes smoothly from place to place, so it shows the way out of a wall.
    /// </summary>
    public float Room(Vector2 at, CaveSpot spot) =>
        Ground.Room(at, Ground.Floor(at, spot.Floor, out float floor) ? floor : spot.Floor, spot.Ceiling);

    /// <summary>The height of the floor as it is drawn under a point of a passage, with the rubble along the foot of its walls.</summary>
    public float FloorAt(Vector2 at, CaveSpot spot) {
        var p = new Vector3(at.X, spot.Floor, at.Y);
        Rock(p + Vector3.Up * Knee, out var near);
        float floor = CaveRock.Floor(p, near);
        return float.IsFinite(floor) && Math.Abs(floor - spot.Floor) < StepHeight / 2 ? floor : spot.Floor;
    }

    /// <summary>
    /// Whether a body with feet at a height fits at a point: the drawn floor there is the passage's own, and the drawn
    /// rock leaves the body the room it keeps (<see cref="Keep"/>), less <paramref name="slack"/>.
    /// It is decided by the point and its passage alone, never by where the body came from, so a step a body took it
    /// can always take back.
    /// The spot then has the drawn floor's height.
    /// </summary>
    private bool Fits(Vector2 at, float height, float slack, out CaveSpot spot) {
        if (!Spot(at, height, out spot) || !Ground.Floor(at, spot.Floor, out float floor) || Ground.Room(at, floor, spot.Ceiling) < Keep(spot) - slack) return false;
        spot = spot with { Floor = floor };
        return true;
    }

    /// <summary>The floor someone with feet at <paramref name="height"/> stands on at a point, or false when the point is too near the rock.</summary>
    public bool Stand(Vector2 at, float height, out CaveSpot spot) => Fits(at, height, Slack, out spot);

    /// <summary>The way a body's room to the walls grows fastest at a point, in metres a metre: away from the nearest wall.</summary>
    private Vector2 RoomSlope(Vector2 at, CaveSpot spot) {
        const float apart = .05f;
        return new Vector2(
            Room(at + Vector2.Right * apart, spot) - Room(at - Vector2.Right * apart, spot),
            Room(at + Vector2.Down * apart, spot) - Room(at - Vector2.Down * apart, spot)) / (2 * apart);
    }

    /// <summary>
    /// Where a step from a point on the floor ends, with the floor there.
    /// A step into a wall slides along it, and one into a corner turns aside; a step that finds no way stays put.
    /// Someone already nearer the rock than a body keeps, after a load or a wolf's drag, may step anywhere that gives
    /// them more room, so they always get free.
    /// </summary>
    public Vector2 Slide(Vector2 from, float height, Vector2 step, out CaveSpot spot) {
        var to = from + step;
        if (Fits(to, height, 0, out spot)) return to;
        float length = step.Length();
        if (length > 1e-6f && Spot(to, height, out var over)) {
            if (Spot(from, height, out var here) && Room(from, here) < Keep(here) && Room(to, over) > Room(from, here)) {
                spot = over with { Floor = FloorAt(to, over) };
                return to;
            }
            // Out of the wall by the shortest way, which leaves the part of the step that runs along it, or the step
            // turned aside: whichever fits and gets furthest the way the step went.
            var held = to;
            for (int go = 0; go < 3; go++) {
                float lack = Keep(over) + .002f - Room(held, over);
                var slope = RoomSlope(held, over);
                if (lack <= 0 || slope.LengthSquared() < 1e-4f) break;
                held += slope.Normalized() * Math.Min(lack, length);
            }
            var ahead = step / length;
            var best = from;
            float furthest = .1f * length;
            CaveSpot bestSpot = default;
            if (held != to && held.DistanceTo(from) <= 1.5f * length && Fits(held, height, 0, out var heldSpot)) Consider(held, heldSpot);
            foreach (float turn in (ReadOnlySpan<float>)[.5f, -.5f, 1f, -1f, 1.4f, -1.4f]) {
                var aside = from + step.Rotated(turn) * MathF.Cos(turn);
                if (Fits(aside, height, 0, out var asideSpot)) Consider(aside, asideSpot);
            }
            if (best != from) {
                spot = bestSpot;
                return best;
            }

            void Consider(Vector2 at, CaveSpot there) {
                float gone = (at - from).Dot(ahead);
                if (gone > furthest) (best, furthest, bestSpot) = (at, gone, there);
            }
        }
        if (!Spot(from, height, out spot)) return from;
        spot = spot with { Floor = FloorAt(from, spot) };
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
