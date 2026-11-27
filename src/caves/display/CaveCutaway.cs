using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Builds the rock shell around the cave layout's walkable floor.</summary>
internal sealed class CaveCutaway {
    private const int FloorColumns = 4, WallRows = 6, CrestRows = 4;
    private const float MaximumRelief = .68f, WallSegment = .21f;
    // A small overhang stays within the clearance around the walkable floor.
    private const float PassageInset = .10f;
    private static readonly FastNoiseLite StoneShape = new() {
        Seed = 273,
        NoiseType = FastNoiseLite.NoiseTypeEnum.Simplex,
        Frequency = .84f,
        FractalOctaves = 2,
        FractalGain = .31f,
    };
    private static readonly Vector3 CutawayProfile = new(-.045f, .47f, .11f);
    private static readonly Vector2 OverheadAngles = new(.46f, .67f);
    private static readonly StandardMaterial3D Rock = Scanned(Scan.CaveRock, .94f);
    private static readonly ShaderMaterial WallRock = MakeRock(floor: false), FloorRock = MakeRock(floor: true);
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

    private readonly record struct Point(Vector3 At, Color Cut = default) {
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
        var left = WallPoint(Vector3.Zero, corner, 1, 1);
        var right = WallPoint(Vector3.Right, corner, 1, 1);
        Quad(mesh, WallPoint(Vector3.Zero, corner, 1, 0), left, right,
            WallPoint(Vector3.Right, corner, 1, 0), Vector3.Back, WallColor);
        mesh.GenerateNormals();
        Commit(stage, mesh);
        using var floor = Begin(FloorRock);
        Quad(floor, Ground(Vector2.Zero, 0), Ground(Vector2.Right, 0), Ground(Vector2.One, 0),
            Ground(Vector2.Down, 0), Vector3.Up, FloorColor);
        Commit(stage, floor);
    }

    public static CaveCutaway Build(CaveLayout layout, Node3D root, Node3D[] passages, Node3D[] junctions) {
        Rock.GetRid();
        FloorRock.GetRid();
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
        for (int i = 0; i < junctions.Length; i++) {
            var surface = Child(root);
            junctions[i] = surface;
            float y = layout.Nodes[i].Y;
            JunctionFloor(surface, layout.Geometry.Boundary(i), y);
            cutaway.BuildWall(surface, junctionWalls[i], corners, y);
        }
        for (int i = 0; i < passages.Length; i++) {
            var surface = Child(root);
            passages[i] = surface;
            float y = layout.Nodes[layout.Passages[i].Start].Y;
            var sections = layout.Geometry.Sections(i);
            PassageFloor(surface, sections, y);
            LooseRock(surface, sections, i, y);
            cutaway.BuildWall(surface, passageWalls[i], corners, y);
        }
        return cutaway;

        void Add(List<WallEdge> edges, WallEdge edge) {
            float length = edge.From.DistanceTo(edge.To);
            if (length < .0001f) return;
            int pieces = Mathf.CeilToInt(length / WallSegment);
            var last = edge.From;
            for (int i = 1; i <= pieces; i++) {
                var next = i == pieces ? edge.To : edge.From.Lerp(edge.To, i / (float)pieces);
                var part = new WallEdge(last, next, Mathf.Lerp(edge.FromHeight, edge.ToHeight, (i - 1f) / pieces),
                    i == pieces ? edge.ToHeight : Mathf.Lerp(edge.FromHeight, edge.ToHeight, i / (float)pieces));
                edges.Add(part);
                corners[last] = corners.GetValueOrDefault(last) with { After = edge.Inward };
                corners[next] = corners.GetValueOrDefault(next) with { Before = edge.Inward };
                last = next;
            }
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

    private static ShaderMaterial MakeRock(bool floor) {
        var rock = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/cave/cave_rock.gdshader") };
        rock.SetShaderParameter("rock_albedo", ScanMap(Scan.CaveRock, "albedo"));
        rock.SetShaderParameter("rock_normal", ScanMap(Scan.CaveRock, "bump"));
        rock.SetShaderParameter("rock_height", ScanMap(Scan.CaveRock, "height"));
        rock.SetShaderParameter("scan_tile", floor ? 1.05f : ScanTile);
        rock.SetShaderParameter("scan_relief", floor ? .031f : ScanRelief);
        rock.SetShaderParameter("level_floor", floor);
        rock.SetShaderParameter("cutaway_profile", CutawayProfile);
        rock.SetShaderParameter("overhead_angles", OverheadAngles);
        return rock;
    }

    private static void JunctionFloor(Node3D surface, ReadOnlySpan<CaveBoundaryEdge> boundary, float y) {
        var outline = new List<Vector2>(boundary.Length + 4 * FloorColumns);
        foreach (var edge in boundary) {
            int columns = edge.Passage < 0 ? 1 : FloorColumns;
            for (int i = 0; i < columns; i++) {
                var at = edge.From.Lerp(edge.To, i / (float)columns);
                if (outline.Count == 0 || outline[^1].DistanceSquaredTo(at) > .00000001f) outline.Add(at);
            }
        }
        int[] triangles = Geometry2D.TriangulatePolygon(outline.ToArray());
        using var mesh = Begin(FloorRock);
        for (int i = 0; i < triangles.Length; i += 3) {
            Triangle(mesh, Ground(outline[triangles[i]], y), Ground(outline[triangles[i + 1]], y),
                Ground(outline[triangles[i + 2]], y), Vector3.Up, FloorColor);
        }
        Commit(surface, mesh);
    }

    private static void PassageFloor(Node3D surface, ReadOnlySpan<CaveSection> sections, float y) {
        using var mesh = Begin(FloorRock);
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

        // Feather steep changes in rock thickness along the rim without borrowing room from the next passage.
        for (int pass = 0; pass < 4; pass++) {
            foreach (var piece in passages) Feather(piece);
            foreach (var piece in junctions) Feather(piece);
        }

        void Feather(WallEdge[] edges) {
            foreach (var edge in edges) {
                var firstCorner = corners[edge.From];
                var to = corners[edge.To];
                float rise = .52f * edge.From.DistanceTo(edge.To);
                corners[edge.From] = firstCorner with { Clearance = Math.Min(firstCorner.Clearance, to.Clearance + rise) };
                corners[edge.To] = to with { Clearance = Math.Min(to.Clearance, firstCorner.Clearance + rise) };
            }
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

    private void BuildWall(Node3D surface, WallEdge[] edges, Dictionary<Vector2, Corner> corners, float y) {
        if (edges.Length == 0) return;
        using var mesh = Begin(WallRock);
        mesh.SetCustomFormat(0, SurfaceTool.CustomFormat.RgbaFloat);
        var faces = new List<RockFace>(edges.Length * 2 * (WallRows + CrestRows));
        foreach (var edge in edges) {
            var firstCorner = corners[edge.From];
            var to = corners[edge.To];
            var a = At(edge.From) + Vector3.Up * (y - .016f);
            var b = At(edge.To) + Vector3.Up * (y - .016f);
            var inward = At(edge.Inward);
            var lowA = WallPoint(a, firstCorner, edge.FromHeight, 0);
            var lowB = WallPoint(b, to, edge.ToHeight, 0);
            for (int row = 1; row <= WallRows; row++) {
                float t = row / (float)WallRows;
                var highA = WallPoint(a, firstCorner, edge.FromHeight, t);
                var highB = WallPoint(b, to, edge.ToHeight, t);
                Quad(mesh, lowA, highA, highB, lowB, inward, WallColor, faces);
                lowA = highA;
                lowB = highB;
            }
            var rimA = lowA;
            var rimB = lowB;
            for (int row = 1; row <= CrestRows; row++) {
                float t = row / (float)CrestRows;
                var highA = CrestPoint(rimA, a, firstCorner, t);
                var highB = CrestPoint(rimB, b, to, t);
                Quad(mesh, lowA, highA, highB, lowB, Vector3.Up, row < CrestRows ? WallColor : LipColor, faces);
                lowA = highA;
                lowB = highB;
            }
        }
        mesh.GenerateNormals();
        var bounds = Commit(surface, mesh);
        walls.Add(new(surface, bounds, faces.ToArray()));
    }

    private static float RockMass(Corner corner) => Mathf.SmoothStep(.045f, .52f, corner.Clearance);

    private static Point WallPoint(Vector3 floor, Corner corner, float height, float t) {
        float mass = RockMass(corner);
        float rise = t * height;
        float crest = StoneShape.GetNoise2D(floor.X, floor.Z);
        float ledge = StoneShape.GetNoise3D(floor.X + rise * .56f, rise * 1.3f, floor.Z - rise * .31f);
        float fracture = StoneShape.GetNoise3D(floor.X * 2.3f, rise * 3.5f, floor.Z * 2.3f);
        // Narrow tips taper toward the ground. Broad rock can keep its banks and uneven shelves.
        float crestHeight = Mathf.Lerp(.14f + height * .14f, height * (1 + .14f * crest), mass);
        float y = t * crestHeight + Mathf.Sin(t * Mathf.Pi) * Mathf.Lerp(0, .075f * ledge + .038f * fracture, mass);
        float back = .36f * Mathf.Pow(t, 1.4f) + (.12f + .38f * mass) * ledge + .055f * fracture;
        float reserve = Mathf.Lerp(.025f, .20f, mass) * Mathf.SmoothStep(.50f, 1, t);
        float relief = Mathf.Clamp(back, -PassageInset * (.45f + .55f * mass), Math.Max(0, corner.Clearance - reserve)) *
            Mathf.SmoothStep(0, .24f, t);
        return new(floor + Vector3.Up * y + At(corner.Outward) * relief,
            Cut: new Color(corner.Inward.X, corner.Inward.Y, crestHeight, y));
    }

    private static Point CrestPoint(Point top, Vector3 floor, Corner corner, float t) {
        var back = At(corner.Outward);
        float spread = back.LengthSquared();
        float room = spread < .001f ? 0 : corner.Clearance - (top.At - floor).Dot(back) / spread;
        float depth = Math.Clamp(room, 0, .51f);
        float rise = depth * (.62f * Mathf.Sin(t * Mathf.Pi) - .58f * t * t);
        return top with {
            At = top.At + back * (depth * t) + Vector3.Up * rise,
            Cut = top.Cut with { A = top.Cut.A + rise },
        };
    }

    private static Vector3 At(Vector2 ground) => new(ground.X, 0, ground.Y);

    private static Point Ground(Vector2 at, float y) => new(new Vector3(at.X, y, at.Y));

    private static SurfaceTool Begin(Material material) {
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetMaterial(material);
        return mesh;
    }

    private static Aabb Commit(Node3D node, SurfaceTool mesh) {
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
            if (point.Cut.B > 0) mesh.SetCustom(0, point.Cut);
            mesh.AddVertex(at);
        }
    }
}
