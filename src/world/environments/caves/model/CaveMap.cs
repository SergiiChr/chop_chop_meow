using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A cave as passages joined at places, with the open space they leave in the rock.
/// The same shape, cut into flat faces, gives where the drawn rock walls are and where a player can stand.
/// </summary>
internal sealed class CaveMap {
    /// <summary>Metres a body reaches round it that must be clear of the drawn rock, on its feet or on hands and knees: a gap narrower than twice this is not passable.</summary>
    public const float BodyRadius = .22f;
    /// <summary>Metres past a body's reach at which a wall it is about to touch is felt, so a step glides along it rather than into it.</summary>
    private const float Feel = .06f;
    /// <summary>Metres of rock, added up over a body's test points, that a body may poke into and still fit: a graze.</summary>
    private const float Grazes = .02f;
    /// <summary>Metres past a body's reach within which a wall is eased off from as one walks, and how far each step eases off it, as a share of the step.</summary>
    private const float Margin = .12f, EaseOff = .35f;
    /// <summary>Half steps a step into a narrowing passage may be pushed back out of its rock.</summary>
    private const int PushOut = 6;
    /// <summary>The share of a step's progress easing off a wall must keep.</summary>
    private const float Kept = .6f;
    /// <summary>How many angles to each side, out to across the step, a step into a wall is turned to.</summary>
    private const int Turns = 9;
    /// <summary>The most a floor may differ from where someone stands for them to step onto it, so a passage crossing above or below is out of reach.</summary>
    public const float StepHeight = .8f;
    /// <summary>Metres of solid rock the shape reports at most, far from any passage.</summary>
    public const float Solid = 4;
    private const float CellSize = 2, Reach = 2.2f, Blend = .45f;
    /// <summary>Metres past a passage's floor that its drawn rock can still be open, where the flat faces cut its walls back.</summary>
    private const float Beyond = 1.6f;
    /// <summary>How many of the passages nearest a point are looked at for a thin wall between them.</summary>
    private const int Nearby = 4;
    /// <summary>Metres of rock a wall between two passages on one level has at least. A thinner one is left out, and the two run together.</summary>
    public const float ThinWall = 2;
    /// <summary>How many metres nearer a passage's middle line count as much as a metre nearer the feet's level, when passages overlap.</summary>
    private const float Level = 3;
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
    /// to it: its floor under the point, its width and its ceiling there; where the point is inside several, the one with the
    /// lowest floor.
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
        // Where the point is inside more than one passage, its floor is the lowest of theirs, so a passage running beside
        // a higher one is not filled up to that one's floor.
        for (int other = 1; other < count; other++)
            if (metres[other] < 0 && nearby[other].Floor.Y < near.Floor.Y - .05f) near = nearby[other];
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
            // Of passages that overlap, the one on the level of the feet, so one running beside and below another is told apart.
            float score = inside - Level * Math.Abs(floor.Y - height);
            if (score <= room) continue;
            room = score;
            var ahead = new Vector2(to.Floor.X - from.Floor.X, to.Floor.Z - from.Floor.Z).Normalized();
            spot = new CaveSpot(t, (i + u) * tunnel.Step, floor.Y, Mathf.Lerp(from.Ceiling, to.Ceiling, u), ahead);
        }
        return room > -Beyond - Level * StepHeight && Math.Abs(spot.Floor - height) <= StepHeight;
    }

    /// <summary>The height of the floor as it is drawn under a point of a passage, with the rubble along the foot of its walls.</summary>
    public float FloorAt(Vector2 at, CaveSpot spot) {
        var p = new Vector3(at.X, spot.Floor, at.Y);
        Rock(p + Vector3.Up * Knee, out var near);
        float floor = CaveRock.Floor(p, near);
        return float.IsFinite(floor) && Math.Abs(floor - spot.Floor) < StepHeight / 2 ? floor : spot.Floor;
    }

    /// <summary>
    /// How far a body with feet at a height pokes into the drawn rock at a point (<see cref="CaveGround.Pokes"/>), and its
    /// passage with the drawn floor's height, or null where the point has no floor of a passage on that level.
    /// </summary>
    private float? Pokes(Vector2 at, float height, out CaveSpot spot, out Vector2 wall) {
        wall = Vector2.Zero;
        if (!Spot(at, height, out spot) || !Ground.Floor(at, spot.Floor, out float floor)) return null;
        // Measured from the passage's own floor, so rubble heaped along the foot of a wall is part of the wall.
        float pokes = Ground.Pokes(at, spot.Floor, spot.Ceiling, BodyRadius, out wall);
        spot = spot with { Floor = floor };
        return pokes;
    }

    /// <summary>The floor someone with feet at <paramref name="height"/> stands on at a point, or false when a body there would poke into the rock.</summary>
    public bool Stand(Vector2 at, float height, out CaveSpot spot) => Pokes(at, height, out spot, out _) <= Grazes;

    /// <summary>
    /// A lane down a passage, one point a bend, one way: <paramref name="lane"/> 0 keeps to its middle, -1 and 1 as near
    /// each wall as a body may go.
    /// Where the passage narrows the lane moves nearer its middle, and away from its ends it keeps to this passage, not one
    /// running beside it. <paramref name="ground"/> takes a point in the world to its place on the ground.
    /// </summary>
    public List<Vector2> Lane(int tunnel, bool backward, float lane, Func<Vector3, Vector2> ground) {
        var bends = Tunnels[tunnel].Bends;
        var way = new List<Vector2>();
        for (int n = 0; n < bends.Length; n++) {
            int i = backward ? bends.Length - 1 - n : n;
            var ahead = ground(bends[Math.Min(i + 1, bends.Length - 1)].Floor - bends[Math.Max(i - 1, 0)].Floor).Normalized();
            float aside = Math.Max(0, bends[i].HalfWidth - BodyRadius) * lane;
            var middle = ground(bends[i].Floor);
            var point = middle + ahead.Orthogonal() * aside;
            bool own = n * Tunnels[tunnel].Step > 2 && (bends.Length - 1 - n) * Tunnels[tunnel].Step > 2;
            for (int pull = 0; pull < 10 && !(Stand(point, bends[i].Floor.Y, out var there) && (!own || there.Tunnel == tunnel)
                && Stand(point.Lerp(middle, .5f), bends[i].Floor.Y, out _)); pull++)
                point = point.Lerp(middle, .25f);
            way.Add(point);
        }
        return way;
    }

    /// <summary>
    /// Where a step from a point on the floor ends, with the floor there.
    /// A step may end wherever a body pokes no further into the drawn rock than a graze, so where open floor shows and a
    /// gap is wide enough, it can walk.
    /// A step into a wall slides along it and a step into a corner turns aside: of the step itself, the step with the
    /// part into the wall taken out, that step drawn a little off the wall, and the step turned, it takes whichever is
    /// allowed and gets furthest the way it went.
    /// Someone poking into the rock already, after a load or a wolf's drag, may take any step that pokes in less, so
    /// nobody is ever held fast.
    /// A long step, as after a slow frame, is taken as short ones, so it slides as the frames it stands for would have.
    /// </summary>
    public Vector2 Slide(Vector2 from, float height, Vector2 step, out CaveSpot spot) {
        int parts = Math.Max(1, (int)MathF.Ceiling(step.Length() / LongestStep));
        var at = from;
        spot = default;
        for (int part = 0; part < parts; part++) {
            at = SlideOnce(at, height, step / parts, out spot);
            height = spot.Floor;
        }
        return at;
    }

    /// <summary>Metres of the longest step <see cref="Slide"/> takes at once: a little over a sprint's step at 60 frames a second, so only a slow frame's step is split.</summary>
    private const float LongestStep = .12f;

    private Vector2 SlideOnce(Vector2 from, float height, Vector2 step, out CaveSpot spot) {
        float length = step.Length();
        float? here = Pokes(from, height, out var standing, out _);
        if (length < 1e-6f || here is not float poking) {
            if (!Spot(from, height, out spot)) return from;
            spot = spot with { Floor = FloorAt(from, spot) };
            if (length < 1e-6f) return from;
            // Off any floor of its own, as on a saved spot the rock has since changed under: any step back onto one.
            var on = from + step;
            if (Pokes(on, height, out var landed, out _) is not null) { spot = landed; return on; }
            return from;
        }
        float allowed = Math.Max(Grazes, poking);
        var ahead = step / length;
        var best = from;
        float furthest = .05f * length;
        var bestSpot = standing;
        Consider(from + step);
        if (furthest < .9f * length) {
            // The way into the rock about to be touched, felt a little further out than a body reaches.
            var wall = Into(from, standing, BodyRadius + Feel);
            if (wall == Vector2.Zero) wall = Into(from + step, standing, BodyRadius + Feel);
            if (wall != Vector2.Zero) {
                var along = step - wall * Math.Max(0, step.Dot(wall));
                Consider(from + along);
                Consider(from + along - wall * (.5f * length));
                Consider(from + along - wall * length);
            }
            // Turned aside, each way, as far as across the step, at full length and drawn a little off the wall: what the
            // wall leaves open is found whatever its faces are like.
            for (int turn = 1; turn <= Turns && furthest < .9f * length; turn++)
                foreach (float side in (ReadOnlySpan<float>)[1, -1]) {
                    var aside = step.Rotated(side * turn * MathF.PI / 2 / Turns);
                    Consider(from + aside);
                    if (wall != Vector2.Zero) Consider(from + aside - wall * (.5f * length));
                }
            // Where the passage narrows ahead, the step, straight and turned, pushed sideways out of the rock half a step at
            // a time, keeping all its way forward: a body walking at a slant into a neck must move aside more than a step
            // to keep on.
            if (furthest < .5f * length)
                foreach (float turn in (ReadOnlySpan<float>)[0, 1, -1, 2, -2]) {
                    var way = step.Rotated(turn * MathF.PI / 6);
                    var across = way.Orthogonal().Normalized();
                    var pushed = from + way;
                    for (int push = 0; push < PushOut && furthest < .5f * length; push++) {
                        float side = Into(pushed, standing, BodyRadius).Dot(across);
                        if (Math.Abs(side) < 1e-3f) break;
                        pushed -= across * (Math.Sign(side) * .5f * length);
                        Consider(pushed);
                    }
                }
        }
        // Walking near a wall, each step also eases off it, so the small juts of its faces are passed rather than caught on.
        // It never takes back most of the step's own progress, or pushing into a corner would pin a body where it stands.
        if (best != from && Into(best, bestSpot, BodyRadius + Margin) is var near && near != Vector2.Zero) {
            var eased = best - near * (EaseOff * length);
            if ((eased - from).Dot(ahead) >= Kept * furthest && Pokes(eased, height, out var easedSpot, out _) is float pokes && pokes <= Grazes)
                (best, bestSpot) = (eased, easedSpot);
        }
        spot = bestSpot;
        return best;

        void Consider(Vector2 at) {
            float gone = (at - from).Dot(ahead);
            if (gone <= furthest) return;
            if (Pokes(at, height, out var there, out _) is float pokes && pokes <= allowed) (best, furthest, bestSpot) = (at, gone, there);
        }
    }

    /// <summary>
    /// The way a body of <paramref name="radius"/> at a point pokes further into the rock, or zero where it touches none.
    /// It is read from how the poking changes a few millimetres to each side, so in a crawl as narrow as a body, touched
    /// on both sides at once, it points to the nearer wall rather than adding the two walls into nothing.
    /// </summary>
    private Vector2 Into(Vector2 at, CaveSpot spot, float radius) {
        float Poke(Vector2 p) => Ground.Pokes(p, spot.Floor, spot.Ceiling, radius, out _);
        var rise = new Vector2(Poke(at + new Vector2(Nudge, 0)) - Poke(at - new Vector2(Nudge, 0)),
            Poke(at + new Vector2(0, Nudge)) - Poke(at - new Vector2(0, Nudge)));
        return rise.LengthSquared() > 1e-12f ? rise.Normalized() : Vector2.Zero;
    }

    /// <summary>Metres to each side at which <see cref="Into"/> reads the rock.</summary>
    private const float Nudge = .01f;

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

    /// <summary>
    /// Where a walker at <paramref name="from"/> gets to after <paramref name="metres"/> down the middle of the passages
    /// on the shortest way to <paramref name="to"/>, where it stops: the point on the floor under it.
    /// </summary>
    public Vector3 Walk(CaveSpot from, CaveSpot to, float metres) {
        int tunnel = from.Tunnel, way = 0;
        float at = from.Metres;
        // Whether it has come along the tunnel it is on, which it then never turns back down at a place.
        bool came = false;
        for (int turns = 0; turns <= tunnels.Length && metres > 0; turns++) {
            var t = tunnels[tunnel];
            if (tunnel == to.Tunnel) { at = Mathf.MoveToward(at, to.Metres, metres); break; }
            if (way == 0) way = at + Rest(t.From, to) <= t.Length - at + Rest(t.To, to) ? -1 : 1;
            float room = way < 0 ? at : t.Length - at;
            if (room >= metres) { at += way * metres; break; }
            metres -= room;
            came |= room > 0;
            // At the place the tunnel ends, the next is the one with the shortest way on from there.
            int place = way < 0 ? t.From : t.To, next = -1;
            float best = float.PositiveInfinity;
            for (int k = 0; k < tunnels.Length; k++) {
                var other = tunnels[k];
                if (k == tunnel && came || other.From != place && other.To != place) continue;
                float rest = k == to.Tunnel ? (other.From == place ? to.Metres : other.Length - to.Metres)
                    : other.Length + Rest(other.From == place ? other.To : other.From, to);
                if (rest < best) (best, next) = (rest, k);
            }
            if (next < 0) { at = way < 0 ? 0 : t.Length; break; }
            (tunnel, way, came) = (next, tunnels[next].From == place ? 1 : -1, true);
            at = way > 0 ? 0 : tunnels[next].Length;
        }
        return tunnels[tunnel].At(at);
    }

    /// <summary>Metres along the passages between two spots, by the shortest way.</summary>
    public float Route(CaveSpot from, CaveSpot to) {
        if (from.Tunnel == to.Tunnel) return Math.Abs(from.Metres - to.Metres);
        var tunnel = tunnels[from.Tunnel];
        return Math.Min(from.Metres + Rest(tunnel.From, to), tunnel.Length - from.Metres + Rest(tunnel.To, to));
    }

    /// <summary>Metres along the passages from a place to a spot, by the shortest way.</summary>
    private float Rest(int place, CaveSpot to) {
        var tunnel = tunnels[to.Tunnel];
        return Math.Min(routes[place, tunnel.From] + to.Metres, routes[place, tunnel.To] + tunnel.Length - to.Metres);
    }

    /// <summary>Metres along the passages from a spot to a place, by the shortest way.</summary>
    public float Route(CaveSpot from, int to) {
        var tunnel = tunnels[from.Tunnel];
        return Math.Min(from.Metres + routes[tunnel.From, to], tunnel.Length - from.Metres + routes[tunnel.To, to]);
    }
}
