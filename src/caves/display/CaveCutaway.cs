using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Builds the rock shell around the cave layout's walkable floor.</summary>
internal sealed class CaveCutaway {
    private const int FloorColumns = 4, WallRows = 4;
    private const float LipDepth = .16f, WallTopOffset = .065f, MaximumRelief = .26f;
    private static readonly Vector3 CutawayProfile = new(-.045f, .47f, .11f);
    private static readonly Vector2 OverheadAngles = new(.46f, .67f);
    private static readonly StandardMaterial3D Rock = Scanned(Scan.CaveRock, .94f);
    private static readonly ShaderMaterial WallRock = MakeWallRock();
    private static readonly Color FloorColor = new("f2eee6"), WallColor = new("e9e5de"), LipColor = new("f5f2ed");
    private readonly List<RockPiece> walls = [];
    private Vector2 cameraSide;
    private float overhead;

    private readonly record struct WallEdge(Vector2 From, Vector2 To, float FromHeight, float ToHeight) {
        public Vector2 Inward => -(To - From).Orthogonal().Normalized();
    }

    private readonly record struct Corner(Vector2 Before, Vector2 After, float Clearance = MaximumRelief) {
        public Vector2 Inward => (Before + After).Normalized();
        public Vector2 Outward => -Inward / Math.Max(.50f, Inward.Dot(Before == Vector2.Zero ? After : Before));
    }

    private readonly record struct Point(Vector3 At, Vector2 Uv, Color Cut = default, bool OnLip = false) {
        public Vector3 InView(Vector2 cameraSide, float overhead) {
            float facing = new Vector2(Cut.R, Cut.G).Dot(cameraSide);
            float backWall = Mathf.SmoothStep(CutawayProfile.X, CutawayProfile.Y, facing);
            float lip = Math.Min(CutawayProfile.Z / Cut.B, 1);
            float stretch = Mathf.Lerp(1, Mathf.Lerp(lip, 1, backWall), overhead);
            return At - Vector3.Up * (Cut.A * (1 - stretch));
        }
    }

    private readonly record struct RockFace(Point A, Point B, Point C) {
        public float RayDistance(Vector3 origin, Vector3 ray, Vector2 cameraSide, float overhead) {
            var a = A.InView(cameraSide, overhead);
            var ab = B.InView(cameraSide, overhead) - a;
            var ac = C.InView(cameraSide, overhead) - a;
            var across = ray.Cross(ac);
            float determinant = ab.Dot(across);
            if (Math.Abs(determinant) < .000001f) return float.PositiveInfinity;
            var start = origin - a;
            float u = start.Dot(across) / determinant;
            if (u is < 0 or > 1) return float.PositiveInfinity;
            across = start.Cross(ab);
            float v = ray.Dot(across) / determinant;
            if (v < 0 || u + v > 1) return float.PositiveInfinity;
            float distance = ac.Dot(across) / determinant;
            return distance < 0 ? float.PositiveInfinity : distance;
        }
    }

    private readonly record struct RockPiece(Node3D Surface, Aabb Bounds, RockFace[] Faces);

    /// <summary>Draws a wall behind the terrain during loading to prepare the cave shader before entry.</summary>
    public static void Warm(Node3D stage) {
        using var mesh = Begin(WallRock);
        WallRock.GetRid();
        mesh.SetCustomFormat(0, SurfaceTool.CustomFormat.RgbaFloat);
        var corner = new Corner(Vector2.Down, Vector2.Down);
        var left = WallPoint(Vector3.Zero, corner, 0, 1, 1);
        var right = WallPoint(Vector3.Right, corner, 1, 1, 1);
        Quad(mesh, WallPoint(Vector3.Zero, corner, 0, 1, 0), left, right,
            WallPoint(Vector3.Right, corner, 1, 1, 0), Vector3.Back, WallColor);
        Commit(stage, mesh);
    }

    public static CaveCutaway Build(CaveLayout layout, Node3D root, Node3D[] passages, Node3D[] junctions) {
        Rock.GetRid();
        WallRock.GetRid();
        var cutaway = new CaveCutaway();
        var corners = new Dictionary<Vector2, Corner>();
        var passageWalls = new WallEdge[passages.Length][];
        var junctionWalls = new WallEdge[junctions.Length][];
        int entrance = layout.Passages[ValleyCaves.EntryPassage].Start;
        for (int i = 0; i < junctions.Length; i++) {
            var boundary = layout.Geometry.Boundary(i);
            var edges = new List<WallEdge>(boundary.Length);
            foreach (var edge in boundary) {
                if (edge.Passage >= 0 || i == entrance) continue;
                Add(edges, new(edge.From, edge.To, edge.FromHeight, edge.ToHeight));
            }
            junctionWalls[i] = edges.ToArray();
        }
        for (int i = 0; i < passages.Length; i++) {
            var sections = layout.Geometry.Sections(i);
            float height = CaveCutawayGeometry.Height(layout.Passages[i].Height);
            var edges = new List<WallEdge>(2 * (sections.Length - 1));
            for (int row = 1; row < sections.Length; row++) {
                var prev = sections[row - 1];
                var next = sections[row];
                Add(edges, new(prev.Left, next.Left, height, height));
                Add(edges, new(next.Right, prev.Right, height, height));
            }
            passageWalls[i] = edges.ToArray();
        }
        LimitWallDepth(corners, passageWalls, junctionWalls);
        var wallUv = WallUv(passageWalls, junctionWalls);
        for (int i = 0; i < junctions.Length; i++) {
            var surface = Child(root);
            junctions[i] = surface;
            float y = layout.Nodes[i].Y;
            JunctionFloor(surface, layout.Geometry.Boundary(i), ValleyCaves.Ground(layout.Nodes[i]), y);
            cutaway.BuildWall(surface, junctionWalls[i], corners, wallUv, y);
        }
        for (int i = 0; i < passages.Length; i++) {
            var surface = Child(root);
            passages[i] = surface;
            float y = layout.Nodes[layout.Passages[i].Start].Y;
            var sections = layout.Geometry.Sections(i);
            PassageFloor(surface, sections, y);
            LooseRock(surface, sections, i, y);
            cutaway.BuildWall(surface, passageWalls[i], corners, wallUv, y);
        }
        return cutaway;

        void Add(List<WallEdge> edges, WallEdge edge) {
            if (edge.From.DistanceSquaredTo(edge.To) < .00000001f) return;
            edges.Add(edge);
            corners[edge.From] = corners.GetValueOrDefault(edge.From) with { After = edge.Inward };
            corners[edge.To] = corners.GetValueOrDefault(edge.To) with { Before = edge.Inward };
        }
    }

    public void SetViewDirection(Vector3 cameraBack) {
        cameraSide = new Vector2(cameraBack.X, cameraBack.Z);
        cameraSide /= Math.Max(cameraSide.Length(), .001f);
        overhead = Mathf.SmoothStep(OverheadAngles.X, OverheadAngles.Y, cameraBack.Y);
    }

    /// <summary>Hit the rock surface visible in the overhead cutaway.</summary>
    public Vector3? Probe(Vector3 origin, Vector3 toward, float reach) {
        var ray = toward.Normalized();
        var end = origin + ray * reach;
        var extent = new Aabb(origin.Min(end), (end - origin).Abs()).Grow(.001f);
        float distance = reach;
        foreach (var wall in walls) {
            if (!wall.Bounds.Intersects(extent) || !wall.Surface.Visible) continue;
            foreach (var face in wall.Faces)
                distance = Math.Min(distance, face.RayDistance(origin, ray, cameraSide, overhead));
        }
        return distance < reach ? origin + ray * distance : null;
    }

    private static Node3D Child(Node3D root) {
        var surface = new Node3D { Visible = false };
        root.AddChild(surface);
        return surface;
    }

    private static ShaderMaterial MakeWallRock() {
        var wall = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/cave/cave_wall.gdshader") };
        wall.SetShaderParameter("rock_albedo", ScanMap(Scan.CaveRock, "albedo"));
        wall.SetShaderParameter("rock_normal", ScanMap(Scan.CaveRock, "bump"));
        wall.SetShaderParameter("rock_height", ScanMap(Scan.CaveRock, "height"));
        wall.SetShaderParameter("scan_tile", ScanTile);
        wall.SetShaderParameter("scan_relief", ScanRelief);
        wall.SetShaderParameter("cutaway_profile", CutawayProfile);
        wall.SetShaderParameter("overhead_angles", OverheadAngles);
        return wall;
    }

    private static void JunctionFloor(Node3D surface, ReadOnlySpan<CaveBoundaryEdge> boundary, Vector2 at, float y) {
        using var mesh = Begin(Rock);
        var center = Ground(at, y);
        foreach (var edge in boundary) {
            int columns = edge.Passage < 0 ? 1 : FloorColumns;
            for (int column = 0; column < columns; column++) {
                var a = Ground(edge.From.Lerp(edge.To, column / (float)columns), y);
                var b = Ground(edge.From.Lerp(edge.To, (column + 1) / (float)columns), y);
                Triangle(mesh, center, a, b, Vector3.Up, FloorColor);
            }
        }
        Commit(surface, mesh);
    }

    private static void PassageFloor(Node3D surface, ReadOnlySpan<CaveSection> sections, float y) {
        using var mesh = Begin(Rock);
        for (int row = 1; row < sections.Length; row++) {
            var prev = sections[row - 1];
            var next = sections[row];
            for (int column = 0; column < FloorColumns; column++) {
                float a = column / (float)FloorColumns, b = (column + 1f) / FloorColumns;
                Quad(mesh, Ground(prev.Left.Lerp(prev.Right, a), y), Ground(prev.Left.Lerp(prev.Right, b), y),
                    Ground(next.Left.Lerp(next.Right, b), y), Ground(next.Left.Lerp(next.Right, a), y),
                    Vector3.Up, FloorColor);
            }
        }
        Commit(surface, mesh);
    }

    private static void LooseRock(Node3D surface, ReadOnlySpan<CaveSection> sections, int passage, float y) {
        float length = ((sections[^1].Left + sections[^1].Right - sections[0].Left - sections[0].Right) * .5f).Length();
        for (int i = 0; i < Mathf.RoundToInt(length * 2.2f); i++) {
            int key = passage * 37 + i;
            float at = Thing.Variation(key, 27) * (sections.Length - 1);
            int row = Math.Min((int)at, sections.Length - 2);
            float across = i % 2 == 0 ? .12f : .88f;
            var from = sections[row].Left.Lerp(sections[row].Right, across);
            var to = sections[row + 1].Left.Lerp(sections[row + 1].Right, across);
            float size = Mathf.Lerp(.21f, .45f, Thing.Variation(key, 29));
            var stone = Add(surface, NatureShape.Lumps(key % NatureShape.Variants, detail: 0), Rock,
                Ground(from.Lerp(to, at - row), y).At, scale: new Vector3(size, .34f * size, size));
            stone.Rotation = new Vector3(0, Mathf.Tau * Thing.Variation(key, 30), 0);
        }
    }

    private static void LimitWallDepth(Dictionary<Vector2, Corner> corners, WallEdge[][] passages,
        WallEdge[][] junctions) {
        const float rockShare = .45f;
        var nearby = new Dictionary<Vector2I, List<WallEdge>>();
        foreach (var piece in passages) Index(piece);
        foreach (var piece in junctions) Index(piece);
        foreach (var at in new List<Vector2>(corners.Keys)) {
            var corner = corners[at];
            var outward = corner.Outward;
            var end = at + outward * (MaximumRelief / rockShare);
            var min = Cell(at.Min(end));
            var max = Cell(at.Max(end));
            float clearance = MaximumRelief;
            for (int x = min.X; x <= max.X; x++)
                for (int y = min.Y; y <= max.Y; y++) {
                    if (!nearby.TryGetValue(new Vector2I(x, y), out var edges)) continue;
                    foreach (var edge in edges) {
                        if (edge.From == at || edge.To == at) continue;
                        var along = edge.To - edge.From;
                        float cross = outward.Cross(along);
                        if (Math.Abs(cross) < .000001f) continue;
                        float t = (edge.From - at).Cross(along) / cross;
                        float hit = (edge.From - at).Cross(outward) / cross;
                        // Two rock faces share the space between them at the point of a narrow fork.
                        if (t > 0 && hit is >= 0 and <= 1) clearance = Math.Min(clearance, t * rockShare);
                    }
                }
            corners[at] = corner with { Clearance = clearance };
        }

        void Index(WallEdge[] edges) {
            foreach (var edge in edges) {
                var min = Cell(edge.From.Min(edge.To));
                var max = Cell(edge.From.Max(edge.To));
                for (int x = min.X; x <= max.X; x++)
                    for (int y = min.Y; y <= max.Y; y++) {
                        var cell = new Vector2I(x, y);
                        if (!nearby.TryGetValue(cell, out var list)) nearby[cell] = list = [];
                        list.Add(edge);
                    }
            }
        }

        static Vector2I Cell(Vector2 at) => new(Mathf.FloorToInt(at.X), Mathf.FloorToInt(at.Y));
    }

    private static Dictionary<Vector2, float> WallUv(WallEdge[][] passages, WallEdge[][] junctions) {
        var next = new Dictionary<Vector2, Vector2>();
        var incoming = new HashSet<Vector2>();
        foreach (var piece in passages) Add(piece);
        foreach (var piece in junctions) Add(piece);
        var along = new Dictionary<Vector2, float>();
        // Start open walls at the mouth, then trace any closed rings. A texture seam stays in one place on each ring.
        foreach (var from in next.Keys)
            if (!incoming.Contains(from)) Trace(from);
        foreach (var from in next.Keys) Trace(from);
        return along;

        void Add(WallEdge[] edges) {
            foreach (var edge in edges) {
                next[edge.From] = edge.To;
                incoming.Add(edge.To);
            }
        }

        void Trace(Vector2 from) {
            float u = from.X + from.Y;
            while (along.TryAdd(from, u) && next.TryGetValue(from, out var to)) {
                u += from.DistanceTo(to);
                from = to;
            }
        }
    }

    private void BuildWall(Node3D surface, WallEdge[] edges, Dictionary<Vector2, Corner> corners,
        Dictionary<Vector2, float> along, float y) {
        if (edges.Length == 0) return;
        using var mesh = Begin(WallRock);
        mesh.SetCustomFormat(0, SurfaceTool.CustomFormat.RgbaFloat);
        var faces = new List<RockFace>(edges.Length * 2 * WallRows);
        foreach (var edge in edges) {
            var from = corners[edge.From];
            var to = corners[edge.To];
            var a = Ground(edge.From, y).At;
            var b = Ground(edge.To, y).At;
            var inward = At(edge.Inward);
            float u = along[edge.From], v = u + edge.From.DistanceTo(edge.To);
            var lowA = WallPoint(a, from, u, edge.FromHeight, 0);
            var lowB = WallPoint(b, to, v, edge.ToHeight, 0);
            for (int row = 1; row <= WallRows; row++) {
                float t = row / (float)WallRows;
                var highA = WallPoint(a, from, u, edge.FromHeight, t);
                var highB = WallPoint(b, to, v, edge.ToHeight, t);
                Quad(mesh, lowA, highA, highB, lowB, inward, WallColor, faces);
                lowA = highA;
                lowB = highB;
            }
            // The small remaining lip points into the surrounding rock, never across the tunnel opening.
            Quad(mesh, Lip(lowA), Cap(lowA, from), Cap(lowB, to), Lip(lowB), Vector3.Up, LipColor);
        }
        var bounds = Commit(surface, mesh);
        walls.Add(new(surface, bounds, faces.ToArray()));
    }

    private static Point WallPoint(Vector3 floor, Corner corner, float u, float height, float t) {
        float y = t * height;
        float grain = .023f * Mathf.Sin(floor.X * 12 + floor.Z * 9 + y * 15) + .016f * Mathf.Cos(floor.Z * 7 - y * 6);
        float relief = Math.Min(corner.Clearance, WallTopOffset * t * t + (.042f + grain) * Mathf.Sin(t * Mathf.Pi));
        return new(floor + Vector3.Up * y + At(corner.Outward) * relief, new(u, y),
            new Color(corner.Inward.X, corner.Inward.Y, height, y));
    }

    private static Point Cap(Point point, Corner corner) {
        float depth = Math.Clamp(corner.Clearance - WallTopOffset, 0, LipDepth);
        return Lip(point with { At = point.At + At(corner.Outward) * depth });
    }

    private static Point Lip(Point point) => point with { Uv = ValleyCaves.Ground(point.At), OnLip = true };

    private static Vector3 At(Vector2 ground) => new(ground.X, 0, ground.Y);

    private static Point Ground(Vector2 at, float y) => new(
        new Vector3(at.X, y + .014f * Mathf.Sin(at.X * 19 + at.Y * 16), at.Y), at);

    private static SurfaceTool Begin(Material material) {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetMaterial(material);
        return mesh;
    }

    private static Aabb Commit(Node3D node, SurfaceTool mesh) {
        mesh.GenerateTangents();
        var baked = mesh.Commit();
        node.AddChild(new MeshInstance3D { Mesh = baked });
        return baked.GetAabb();
    }

    private static void Quad(SurfaceTool mesh, Point a, Point b, Point c, Point d, Vector3 normal, Color color,
        List<RockFace>? faces = null) {
        Triangle(mesh, a, b, c, normal, color, faces);
        Triangle(mesh, a, c, d, normal, color, faces);
    }

    private static void Triangle(SurfaceTool mesh, Point a, Point b, Point c, Vector3 inward, Color color,
        List<RockFace>? faces = null) {
        var normal = (c.At - a.At).Cross(b.At - a.At).Normalized();
        if (normal.LengthSquared() < .9f) return;
        if (normal.Dot(inward) < 0) { (b, c) = (c, b); normal = -normal; }
        mesh.SetNormal(normal);
        faces?.Add(new(a, b, c));
        Vertex(a); Vertex(b); Vertex(c);

        void Vertex(Point point) {
            var at = point.At;
            float grain = .039f * Mathf.Sin(at.X * 21 + at.Z * 12 + at.Y * 14)
                + .03f * Mathf.Cos(at.X * 11 - at.Z * 19);
            mesh.SetColor(grain < 0 ? color.Darkened(-grain) : color.Lightened(grain));
            mesh.SetUV(point.Uv);
            if (point.Cut.B > 0) {
                mesh.SetCustom(0, point.Cut);
                mesh.SetUV2(point.OnLip ? Vector2.Right : Vector2.Zero);
            }
            mesh.AddVertex(at);
        }
    }
}
