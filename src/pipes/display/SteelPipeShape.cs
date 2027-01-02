using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Thin, open steel tubes for the underground layer, the plans and storage piles.</summary>
internal static class SteelPipeShape {
    private const int East = 1, South = 4, West = 16, North = 64;
    private const int EastWest = East | West, NorthSouth = North | South;
    internal const float CenterHeight = .065f, OuterRadius = .047f;
    private const float InnerRadius = .033f;
    private const float Padding = .119f, Rope = .131f;
    private const float WrapEnd = .403f, JunctionCenter = .14f;
    private const float LooseEnd = .45f;
    internal const float JoinedEnd = .5f;
    internal const float LooseLength = LooseEnd * 2;
    private const int Sides = 8;
    private static readonly Color Steel = new("8e9fa8"), Inside = new("566872");
    private static readonly Vector3 Center = Vector3.Up * CenterHeight;
    private static readonly Vector3[] Directions = [Vector3.Right, Vector3.Back, Vector3.Left, Vector3.Forward];
    private static readonly Vector2[] Circle = Ring(Sides), ClothRing = Ring(10);
    private static readonly Dictionary<(int Ports, int Links, bool Insulated, int InsulatedLinks), ArrayMesh> Tiles = new();
    public static readonly StandardMaterial3D Finish = Vertex(Surface.Metal, .52f, .47f);
    public static readonly StandardMaterial3D Insulation = Vertex(Surface.Cloth, .9f);
    private static ArrayMesh? loose, heap, continuation, wrappedContinuation;
    public static Mesh Loose => loose ??= Straight(LooseEnd, LooseEnd, Circle, interior: true);
    public static Mesh Heap => heap ??= Straight(LooseEnd, LooseEnd, Ring(6), interior: false);
    internal static Mesh BuriedContinuation => continuation ??= Straight(0, .145f, Circle, interior: false);
    internal static Mesh InsulatedContinuation => wrappedContinuation ??= Straight(0, .145f, Circle, interior: false,
        insulated: true, joinStart: true, joinEnd: true);

    private readonly record struct VertexAt(Vector3 Position, Vector3 Normal);

    public static MeshInstance3D Build(Node3D parent, int ports = EastWest, int links = 0, bool insulated = false, int insulatedLinks = 0) {
        var pipe = Add(parent, Loose, insulated ? Insulation : Finish, Vector3.Zero);
        SetConnections(pipe, ports, links, insulated, insulatedLinks);
        return pipe;
    }

    /// <summary>
    /// Cardinal bits run clockwise from +X toward +Z.
    /// Joined walls meet at the tile boundary, and free ends stop short with their cut edges visible.
    /// </summary>
    public static void SetConnections(MeshInstance3D pipe, int ports, int links, bool insulated, int insulatedLinks) {
        ports &= EastWest | NorthSouth;
        links &= ports;
        insulatedLinks = insulated ? insulatedLinks & links : 0;
        bool straight = ports is EastWest or NorthSouth;
        if (straight && links == 0 && !insulated) pipe.Mesh = Loose;
        else {
            var key = (ports, links, insulated, insulatedLinks);
            if (!Tiles.TryGetValue(key, out var tile)) {
                int start = ports == EastWest ? West : South, end = ports == EastWest ? East : North;
                tile = straight
                    ? Straight(End(links, start), End(links, end), Circle, interior: true, insulated,
                        (insulatedLinks & start) != 0, (insulatedLinks & end) != 0)
                    : Junction(ports, links, insulated, insulatedLinks);
                Tiles.Add(key, tile);
            }
            pipe.Mesh = tile;
        }
        pipe.Rotation = new Vector3(0, ports == NorthSouth ? Mathf.Pi / 2 : 0, 0);
    }

    /// <summary>Bounds for one tube from the middle of its tile to the open end.</summary>
    internal static Aabb ArmBounds(Vector2I offset, int port, int links, bool insulated) {
        var end = new Vector3(offset.X, 0, offset.Y) * End(links, port);
        float reach = insulated ? Rope : OuterRadius;
        var radius = new Vector3(offset.X == 0 ? reach : 0, reach, offset.Y == 0 ? reach : 0);
        var start = end.Min(Vector3.Zero) - radius;
        return new Aabb(Center + start, end.Max(Vector3.Zero) + radius - start);
    }

    private static float End(int links, int port) => (links & port) == 0 ? LooseEnd : JoinedEnd;

    private static ArrayMesh Straight(float from, float to, Vector2[] ring, bool interior, bool insulated = false,
        bool joinStart = false, bool joinEnd = false) {
        var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles);
        Wall(OuterRadius, Steel, 1);
        // Piles show the open cut edges with six sides, with the bore wall left out.
        if (interior) Wall(InnerRadius, Inside, -1);
        if (from == LooseEnd) Lip(s, Vector3.Left, from, ring);
        if (to == LooseEnd) Lip(s, Vector3.Right, to, ring);
        if (insulated) Wrap(s, Vector3.Right, joinStart ? -from : -WrapEnd, joinEnd ? to : WrapEnd,
            tieStart: !joinStart, tieEnd: !joinEnd);
        return s.Commit();

        void Wall(float radius, Color color, int facing) {
            s.SetColor(color);
            for (int side = 0; side < ring.Length; side++) {
                var a = Around(Vector3.Back, ring[side]); var b = Around(Vector3.Back, ring[(side + 1) % ring.Length]);
                VertexAt Point(float x, Vector3 radial) =>
                    new(Center + Vector3.Right * x + radial * radius, radial * facing);
                Quad(s, Point(-from, a), Point(to, a), Point(to, b), Point(-from, b));
            }
        }
    }

    /// <summary>Both walls follow the perimeter of each horizontal slice through the intersecting tubes.</summary>
    private static ArrayMesh Junction(int ports, int links, bool insulated, int insulatedLinks) {
        var s = new SurfaceTool(); s.Begin(Mesh.PrimitiveType.Triangles);
        Wall(OuterRadius, Steel, 1, Circle);
        Wall(InnerRadius, Inside, -1, Circle);
        if (insulated) Wall(Padding, new Color("ffe2b4"), 1, ClothRing, JunctionCenter);

        for (int i = 0; i < Directions.Length; i++) {
            int bit = 1 << (2 * i);
            if ((ports & bit) == 0) continue;
            if (insulated) {
                bool joined = (insulatedLinks & bit) != 0;
                Wrap(s, Directions[i], JunctionCenter, joined ? JoinedEnd : WrapEnd, tieStart: false, tieEnd: !joined);
            }
            if ((links & bit) == 0) Lip(s, Directions[i], LooseEnd, Circle);
        }
        return s.Commit();

        void Wall(float radius, Color color, int facing, Vector2[] ring, float? extent = null) {
            s.SetColor(color);
            for (int i = 0; i < Directions.Length; i++) {
                var along = Directions[i];
                var across = along.Cross(Vector3.Up);
                int bit = 1 << (2 * i);
                float length = extent ?? End(links, bit);
                for (int level = 0; level < ring.Length / 2; level++) {
                    var top = ring[level]; var bottom = ring[level + 1];
                    if ((ports & bit) == 0) {
                        // A missing branch is a continuous side of the pipe running across its mouth.
                        VertexAt At(Vector2 arc, int side) =>
                            new(Center + (Around(along, arc) + across * (side * arc.X)) * radius,
                                Around(along, arc) * facing);
                        Quad(s, At(top, -1), At(top, 1), At(bottom, 1), At(bottom, -1));
                        continue;
                    }
                    for (int side = -1; side <= 1; side += 2) {
                        var flank = across * side;
                        VertexAt At(Vector2 arc, float reach) =>
                            new(Center + Around(flank, arc) * radius + along * reach, Around(flank, arc) * facing);
                        Quad(s, At(top, top.X * radius), At(top, length),
                            At(bottom, length), At(bottom, bottom.X * radius));
                    }
                }
            }
        }
    }

    /// <summary>Carry the cloth to the next section. Only the ends of a run need rope ties.</summary>
    private static void Wrap(SurfaceTool s, Vector3 along, float start, float end, bool tieStart, bool tieEnd) {
        var across = along.Cross(Vector3.Up);
        float cuff = end - start > .5f ? .104f : .068f;
        float first = tieStart ? start + cuff : start;
        float last = tieEnd ? end - cuff : end;
        int turns = Math.Max(1, Mathf.RoundToInt((last - first) / .16f));
        float pitch = (last - first) / turns;
        if (tieStart) Cuff(start, 1);
        if (tieEnd) Cuff(end, -1);

        // Start underneath the pipe. Each turn ends one pitch further along, where the next turn starts.
        for (int i = 0; i < turns; i++) {
            float at = first + i * pitch;
            float width = i == 0 ? 0 : pitch;
            float fold = at - width * .26f, foldRise = i == 0 ? pitch * .74f : pitch;
            float seam = at - width * .12f, seamRise = i == 0 ? pitch * .88f : pitch;
            Band(at - width, Padding, width, fold, Padding, foldRise, "ffe2b4");
            Band(fold, Padding, foldRise, seam, .103f, seamRise, "c3874b", i);
            Band(seam, .103f, seamRise, at, Padding, pitch, "85512c", i);
        }
        Band(last - pitch, Padding, pitch, last, Padding, 0, "ffe2b4");

        void Cuff(float at, float sign) {
            float d = cuff * sign;
            Band(at, OuterRadius, 0, at, .099f, 0, "e1af72");
            Band(at, .099f, 0, at + d * .19f, Padding, 0, "fff4cd");
            Band(at + d * .19f, Padding, 0, at + d * .41f, .111f, 0, "ddad74");
            for (int i = 0; i < 2; i++) {
                float tie = at + d * (.41f + i * .24f);
                Band(tie, .111f, 0, tie + d * .08f, Rope, 0, "344623");
                Band(tie + d * .08f, Rope, 0, tie + d * .18f, Rope, 0, "819448");
                Band(tie + d * .18f, Rope, 0, tie + d * .24f, .111f, 0, "485c2d");
            }
            Band(at + d * .89f, .111f, 0, at + d, Padding, 0, "e0ba7e");
        }

        void Band(float x, float r, float tilt, float next, float nextR, float nextTilt, string tint, int turn = -1) {
            s.SetColor(new Color(tint));
            float slope = (r - nextR) * MathF.Sign(next - x + .5f * (nextTilt - tilt));
            for (int j = 0; j < ClothRing.Length; j++) {
                var a = -Around(across, ClothRing[j]);
                var b = -Around(across, ClothRing[(j + 1) % ClothRing.Length]);
                Quad(s, Point(a, j, false), Point(a, j, true), Point(b, j + 1, true), Point(b, j + 1, false));
            }

            VertexAt Point(Vector3 radial, int j, bool far) {
                float fraction = (float)j / ClothRing.Length;
                float from = x + tilt * fraction, to = next + nextTilt * fraction;
                // Taper the crease to the full cloth radius where the spiral meets another section.
                bool join = !tieStart && turn == 0 && j == 0 || !tieEnd && turn == turns - 1 && j == ClothRing.Length;
                var point = Center + along * (far ? to : from) + radial * (join ? Padding : far ? nextR : r);
                var normal = r == nextR ? radial : next == x && tilt == nextTilt ? along * (x == start ? -1 : 1)
                    : (radial * MathF.Abs(to - from) + along * slope).Normalized();
                return new(point, normal);
            }
        }
    }

    private static void Lip(SurfaceTool s, Vector3 along, float length, Vector2[] ring) {
        s.SetColor(Steel);
        var at = Center + along * length;
        var across = along.Cross(Vector3.Up);
        for (int i = 0; i < ring.Length; i++) {
            var a = Around(across, ring[i]); var b = Around(across, ring[(i + 1) % ring.Length]);
            Quad(s, new(at + a * OuterRadius, along), new(at + b * OuterRadius, along),
                new(at + b * InnerRadius, along), new(at + a * InnerRadius, along));
        }
    }

    private static Vector3 Around(Vector3 across, Vector2 arc) => across * arc.X + Vector3.Up * arc.Y;

    private static Vector2[] Ring(int sides) {
        var ring = new Vector2[sides];
        for (int i = 0; i <= sides / 2; i++) {
            float angle = i * Mathf.Tau / sides;
            float span = i == 0 || i == sides / 2 ? 0 : MathF.Sin(angle);
            ring[i] = new Vector2(span, MathF.Cos(angle));
            if (span != 0) ring[sides - i] = new Vector2(-span, ring[i].Y);
        }
        return ring;
    }

    private static void Quad(SurfaceTool s, VertexAt a, VertexAt b, VertexAt c, VertexAt d) {
        Triangle(s, a, b, c); Triangle(s, a, c, d);
    }

    private static void Triangle(SurfaceTool s, VertexAt a, VertexAt b, VertexAt c) {
        var normal = (c.Position - a.Position).Cross(b.Position - a.Position);
        if (normal.LengthSquared() < 1e-15f) return;
        if (normal.Dot(a.Normal + b.Normal + c.Normal) < 0) (b, c) = (c, b);
        s.SetNormal(a.Normal); s.AddVertex(a.Position);
        s.SetNormal(b.Normal); s.AddVertex(b.Position);
        s.SetNormal(c.Normal); s.AddVertex(c.Position);
    }
}
