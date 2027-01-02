using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws only the small part of a pipe that a worker has uncovered from the surface.</summary>
internal sealed class PipeExcavations(Node3D surfaceLayer, SubViewport underground, Material cutaway) {
    internal const float Depth = .30f;
    private const float PipeBed = Depth - .035f, CouplingRadius = .057f;
    private const float PipeShowsAt = (PipeBed - SteelPipeShape.CenterHeight - CouplingRadius) / Depth;
    private static readonly Material Soil = ModelKit.Scanned(Scan.Soil, 1);
    private static readonly Material Burst = ModelKit.Flat(new Color("ff992e"));
    private static readonly Material Coupling = ModelKit.Metal("aeb7bc", .55f, .40f);
    private static readonly Dictionary<(int Ports, int Links), (ArrayMesh Opening, ArrayMesh Ground, ArrayMesh Clods)> shapes = new();
    private readonly Dictionary<int, Site> sites = new();
    private readonly HashSet<Vector2> openings = new();
    private readonly HashSet<int> drawn = new();
    private readonly List<int> gone = new();

    private sealed class Site {
        public readonly Node3D Root = new();
        public readonly MeshInstance3D Opening = new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        public readonly MeshInstance3D Clods = new() { MaterialOverride = Soil };
        public readonly MeshInstance3D Ground = new() { MaterialOverride = Soil };
        public readonly Node3D Pipes = new() { Position = Vector3.Down * PipeBed };
        public readonly MeshInstance3D Pipe;
        public readonly (Node3D Join, MeshInstance3D Tube)[] Adjacent = new (Node3D, MeshInstance3D)[SteelPipes.Sides.Length];
        public int Ports = -1, Links = -1, InsulatedLinks;
        public bool Insulated;

        public Site(Material cutaway) {
            Opening.MaterialOverride = cutaway;
            Opening.AddChild(Clods);
            Root.AddChild(Ground);
            Root.AddChild(Pipes);
            Pipe = SteelPipeShape.Build(Pipes);
            for (int i = 0; i < Adjacent.Length; i++) {
                var direction = WorldView.To3(SteelPipes.Sides[i].Offset);
                var join = new Node3D {
                    Position = direction * SteelPipeShape.JoinedEnd,
                    Rotation = new Vector3(0, -i * (Mathf.Pi / 2), 0)
                };
                Pipes.AddChild(join);
                var tube = ModelKit.Add(join, SteelPipeShape.BuriedContinuation, SteelPipeShape.Finish, Vector3.Zero);
                Adjacent[i] = (join, tube);
                ModelKit.Cylinder(join, CouplingRadius, CouplingRadius, .047f, Vector3.Up * SteelPipeShape.CenterHeight, Coupling, new Vector3(0, 0, 90), sides: 8);
            }
        }
    }

    public bool Sync(World world, bool surface) {
        openings.Clear();
        drawn.Clear();
        if (surface) foreach (int index in world.SteelPipes.Bursts) {
            float open = world.SteelPipes.Excavation(index);
            if (open <= .03f) continue;
            var at = world.SteelPipes.ExcavationAt(index);
            if (!world.Sees(at) || !openings.Add(at)) continue;
            var tile = SteelPipes.Tile(index);
            int ports = SteelPipes.PortMask(world.SteelPipes.RotationAt(tile)!.Value, world.SteelPipes.ShapeAt(tile)!.Value);
            int links = world.SteelPipes.LaidConnectionMask(tile, ports);
            if (!sites.TryGetValue(index, out var site)) {
                site = new Site(cutaway);
                underground.AddChild(site.Root);
                surfaceLayer.AddChild(site.Opening);
                sites.Add(index, site);
            }
            bool insulated = world.SteelPipes.Insulated(tile);
            int insulatedLinks = insulated ? world.SteelPipes.InsulatedLinks(tile, ports) : 0;
            if (site.Ports != ports || site.Links != links || site.Insulated != insulated || site.InsulatedLinks != insulatedLinks) {
                var key = (ports, links);
                if (!shapes.TryGetValue(key, out var shape)) shapes.Add(key, shape = Dig(ports, links));
                (site.Opening.Mesh, site.Ground.Mesh, site.Clods.Mesh) = shape;
                SteelPipeShape.SetConnections(site.Pipe, ports, links, insulated, insulatedLinks);
                site.InsulatedLinks = insulatedLinks;
                for (int i = 0; i < site.Adjacent.Length; i++) {
                    bool wrapped = (insulatedLinks & SteelPipes.Sides[i].Port) != 0;
                    site.Adjacent[i].Tube.Mesh = wrapped ? SteelPipeShape.InsulatedContinuation : SteelPipeShape.BuriedContinuation;
                }
                site.Insulated = insulated;
                (site.Ports, site.Links) = (ports, links);
            }
            float height = world.WalkingHeight(at);
            site.Opening.Position = site.Root.Position = WorldView.To3(at, height + .015f);
            // The first shovelfuls break the turf. Later strokes deepen the cut around the pipe.
            float width = 1 - (1 - open) * (1 - open) * (1 - open);
            site.Opening.Scale = site.Ground.Scale = new Vector3(width, open, width);
            site.Pipes.Visible = open >= PipeShowsAt;
            var finish = insulated ? SteelPipeShape.Insulation : SteelPipeShape.Finish;
            site.Pipe.MaterialOverride = world.SteelPipes.StageOf(index) == SteelPipes.RepairStage.Backfilling ? finish : Burst;
            if (site.Pipes.Visible) for (int i = 0; i < site.Adjacent.Length; i++) {
                var (offset, port, _) = SteelPipes.Sides[i];
                var (join, tube) = site.Adjacent[i];
                join.Visible = (links & port) != 0;
                if ((links & port) == 0) continue;
                var neighbor = tile + offset;
                int next = Terrain.TileIndex(neighbor);
                // Another exposed tile already supplies this piece of tube when the two openings meet.
                tube.Visible = world.SteelPipes.Excavation(next) < PipeShowsAt || world.SteelPipes.ExcavationAt(next) != at + offset
                    || !world.Sees(at + offset) || !Mathf.IsEqualApprox(height, world.WalkingHeight(at + offset));
                tube.MaterialOverride = world.SteelPipes.Broken(next) ? Burst
                    : (insulatedLinks & port) != 0 ? SteelPipeShape.Insulation : SteelPipeShape.Finish;
            }
            site.Opening.Visible = site.Root.Visible = true;
            drawn.Add(index);
        }
        gone.Clear();
        foreach (var (index, site) in sites) {
            if (!world.SteelPipes.Broken(index)) gone.Add(index);
            else if (!drawn.Contains(index)) site.Opening.Visible = site.Root.Visible = false;
        }
        foreach (int index in gone) {
            sites[index].Opening.QueueFree();
            sites[index].Root.QueueFree();
            sites.Remove(index);
        }
        return openings.Count != 0;
    }

    /// <summary>The opening clips the banks and pipe to the broken edge of the turf. Loose earth sits on the surface beside it.</summary>
    private static (ArrayMesh Opening, ArrayMesh Ground, ArrayMesh Clods) Dig(int ports, int links) {
        var opening = Begin();
        var ground = Begin();
        var clods = Begin();
        const int count = 40;
        var bottom = Vector3.Down * Depth;
        var a = Bank(0);
        for (int i = 0; i < count; i++) {
            var b = Bank((i + 1) % count);
            opening.AddVertex(Vector3.Zero); opening.AddVertex(a.Edge); opening.AddVertex(b.Edge);
            Face(ground, a.Edge, b.Edge, a.Slope, "a0b9ac");
            Face(ground, b.Edge, b.Slope, a.Slope, "96ab9c");
            Face(ground, a.Slope, b.Slope, a.Foot, "7f998f");
            Face(ground, b.Slope, b.Foot, a.Foot, "778b82");
            Face(ground, bottom, a.Foot, b.Foot, "627971");
            a = b;
        }
        // A few overlapping shovelfuls on one bank and smaller pieces kicked clear of the opening.
        int bank = (ports & SteelPipes.Sides[1].Port) == 0 ? 10 : 20;
        for (int i = 0; i < 24; i++) {
            bool heap = i < 8;
            var edge = Bank(heap ? bank + 1 + i % 5 : i * 13 % count).Edge;
            float size = (heap ? .11f : .027f) + Thing.Variation(i, 41) * (heap ? .15f : .056f);
            var center = edge + edge.Normalized() * ((heap ? .15f : .055f) + Thing.Variation(i, 42) * .17f) + Vector3.Down * .017f;
            var peak = center + Vector3.Up * size * (.52f + Thing.Variation(i, 43) * .36f);
            var previous = Corner(0);
            for (int k = 1; k <= 6; k++) {
                var next = Corner(k % 6);
                Face(clods, peak, previous, next, k % 3 == 0 ? "9fb8a7" : "c7d8ca");
                previous = next;
            }

            Vector3 Corner(int n) => center + WorldView.To3(Vector2.Right.Rotated(n * Mathf.Tau / 6 + i))
                * (size * (.65f + Thing.Variation(i, n) * .55f));
        }
        ground.GenerateTangents();
        clods.GenerateTangents();
        return (opening.Commit(), ground.Commit(), clods.Commit());

        (Vector3 Edge, Vector3 Slope, Vector3 Foot) Bank(int i) {
            var direction = Vector2.Right.Rotated(Mathf.Tau * i / count);
            // Widen the cut at the couplings. The pipe continues under the bank beyond each one.
            float radius = float.MaxValue;
            foreach (var (offset, port, _) in SteelPipes.Sides) {
                float toward = direction.Dot(offset);
                if (toward <= 0) continue;
                float length = (links & port) != 0 ? .56f : (ports & port) != 0 ? .44f : .28f;
                radius = Mathf.Min(radius, length / toward);
            }
            var along = WorldView.To3(direction);
            var foot = along * (radius + Thing.Variation(i, 7) * .022f);
            var slope = foot + along * (.03f + Thing.Variation(i, 8) * .07f);
            var edge = slope + along * (.075f + Thing.Variation(i, 9) * .12f);
            // The middle is deepest, so the falling soil surface uncovers the pipe there first.
            var bed = foot + bottom + Vector3.Up * (.045f + Thing.Variation(i, 11) * .025f);
            return (edge, slope + bottom * (.23f + Thing.Variation(i, 10) * .42f), bed);
        }

        static SurfaceTool Begin() {
            var mesh = new SurfaceTool();
            mesh.Begin(Mesh.PrimitiveType.Triangles);
            return mesh;
        }

        static void Face(SurfaceTool mesh, Vector3 a, Vector3 b, Vector3 c, string tint) {
            var normal = (c - a).Cross(b - a).Normalized();
            mesh.SetNormal(normal);
            mesh.SetColor(new Color(tint));
            Corner(a); Corner(b); Corner(c);

            void Corner(Vector3 p) {
                mesh.SetUV(normal.Y > .55f ? new Vector2(p.X, p.Z)
                    : Mathf.Abs(normal.X) > Mathf.Abs(normal.Z) ? new Vector2(p.Z, -p.Y) : new Vector2(p.X, -p.Y));
                mesh.AddVertex(p);
            }
        }
    }
}
