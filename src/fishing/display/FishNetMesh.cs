using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The moving strands of a Nettle fish net, joined from its center line to its weighted rim.</summary>
internal sealed class FishNetMesh {
    private const int Sectors = 12, Rings = 3;
    private const float OpenRadius = 1.28f;
    private readonly record struct Strand(MeshInstance3D Mesh, int From, int To);
    private readonly Strand[] strands = new Strand[6 * Sectors];
    private readonly Vector3[] knots = new Vector3[1 + Rings * Sectors];
    private static readonly Vector2[] directions = MakeDirections();
    internal Node3D Root { get; } = new();

    internal FishNetMesh() {
        var twine = Mat("c5af82", .9f);
        var rim = Mat("a98b59", .9f);
        int next = 0;
        void Tie(int from, int to, Material material, float width) {
            var mesh = Box(Root, new(width, 1, width), Vector3.Zero, material);
            strands[next++] = new(mesh, from, to);
        }

        for (int sector = 0; sector < Sectors; sector++) {
            int inner = Knot(0, sector), middle = Knot(1, sector), edge = Knot(2, sector);
            Tie(0, inner, twine, .014f);
            Tie(inner, middle, twine, .015f);
            Tie(inner, Knot(1, sector - 1), twine, .015f);
            Tie(middle, edge, twine, .016f);
            Tie(middle, Knot(2, sector + 1), twine, .016f);
            Tie(edge, Knot(2, sector + 1), rim, .032f);
        }
        Cast(.62f, OpenRadius);
    }

    /// <summary>The leading weights pull the net open, with the trailing edge and the loose strands following.</summary>
    internal void Cast(float progress, float radius, Vector3? heldRim = null, float heldWidth = 0) {
        float landing = 1 - Mathf.SmoothStep(.74f, 1, progress);
        float free = heldRim.HasValue ? Mathf.SmoothStep(0, .43f, progress) : 1;
        for (int index = 0; index < directions.Length; index++) {
            var direction = directions[index];
            float distance = (index / Sectors + 1f) / Rings;
            float trailing = .5f - .5f * direction.Y;
            float stagger = Mathf.Sin(index % Sectors * Mathf.Tau / Sectors * 3 + .5f);
            float opensAt = .05f + .20f * trailing + .04f * stagger * distance;
            float open = Mathf.SmoothStep(opensAt, opensAt + .49f, progress);
            float bow = Mathf.Sin(Mathf.Pi * open);
            float reach = distance * Mathf.Lerp(.12f, radius, open);
            float drop = distance * (-.40f * (1 - open) + bow * (.24f * direction.Y + .09f * stagger));
            drop -= .26f * bow * Mathf.Sin(Mathf.Pi * distance);
            float sink = .19f * distance * Mathf.SmoothStep(.79f + .10f * trailing, 1, progress);
            var openKnot = new Vector3(direction.X * reach, drop * landing - sink, direction.Y * reach - .17f * distance * bow);
            // The portion opposite the leading fist hangs slack while the fist draws a section of the rim forward.
            float spread = Mathf.Lerp(1, .42f, trailing);
            var heldKnot = (heldRim.GetValueOrDefault() * (1 - trailing)
                + new Vector3(direction.X * heldWidth * spread, -.42f * trailing, -.09f * trailing)) * distance;
            knots[index + 1] = heldKnot.Lerp(openKnot, free);
        }
        DrawStrands();
    }

    /// <summary>The center comes up first, and the wet weighted rim trails and draws in beneath it.</summary>
    internal void Haul(float gather, float sway) {
        for (int index = 0; index < directions.Length; index++) {
            var direction = directions[index];
            float distance = (index / Sectors + 1f) / Rings;
            float radius = distance * Mathf.Lerp(.91f, .18f, gather);
            float drop = -distance * Mathf.Lerp(.13f, .48f, gather);
            float fold = distance * distance * sway;
            knots[index + 1] = new(direction.X * radius + .16f * fold, drop + .10f * direction.Y * fold,
                direction.Y * radius - .37f * fold);
        }
        DrawStrands();
    }

    internal static float RadiusAt(float distance) => Mathf.Clamp(.35f + .39f * distance, .35f, OpenRadius);

    private static int Knot(int ring, int sector) => 1 + ring * Sectors + (sector + Sectors) % Sectors;

    private static Vector2[] MakeDirections() {
        var points = new Vector2[Rings * Sectors];
        for (int ring = 0; ring < Rings; ring++)
            for (int sector = 0; sector < Sectors; sector++)
                points[Knot(ring, sector) - 1] = Vector2.FromAngle((sector + .5f * (ring % 2)) * Mathf.Tau / Sectors);
        return points;
    }

    private void DrawStrands() {
        foreach (var strand in strands) {
            var from = knots[strand.From];
            var to = knots[strand.To];
            var span = to - from;
            float length = span.Length();
            strand.Mesh.Visible = length > .0001f;
            if (!strand.Mesh.Visible) continue;
            var basis = new Basis(new Quaternion(Vector3.Up, span / length)).ScaledLocal(new(1, length, 1));
            strand.Mesh.Transform = new Transform3D(basis, (from + to) / 2);
        }
    }
}
