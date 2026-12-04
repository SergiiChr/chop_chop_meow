using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Angular broken stone piled from the floor to the arch, packed more tightly at the working edge.</summary>
internal static class TunnelRubbleShape {
    private static readonly Color Stone = new("625b52"), DarkStone = new("383431");

    internal static Mesh Heap(float from, float to, int seed, bool edge = false) {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var random = new Random(3719 + seed);
        int rows = edge ? 1 : 2;
        for (int row = 0; row < rows; row++) {
            float depth = Mathf.Lerp(from, to, (row + .5f) / rows);
            for (int layer = 0; layer < 5; layer++) {
                int columns = layer < 2 ? 5 : layer < 4 ? 4 : 2;
                for (int column = 0; column < columns; column++) {
                    float side = (column - (columns - 1) * .5f) * .79f + .19f * (random.NextSingle() - .5f);
                    float height = .26f + layer * .57f + random.NextSingle() * .22f;
                    float along = depth + (random.NextSingle() - .5f) * .55f + (edge ? layer * .14f : 0);
                    StoneAt(side, height, along, .49f + .15f * random.NextSingle(), .33f + .14f * random.NextSingle(),
                        .40f + .31f * random.NextSingle());
                }
            }
            for (int shard = 0; shard < 10; shard++) {
                float side = (random.NextSingle() - .5f) * 3.7f;
                float along = depth + (random.NextSingle() - .7f) * (edge ? .94f : 1.27f);
                float size = .11f + random.NextSingle() * .19f;
                StoneAt(side, size * .45f, along, size, size * .78f, size * 1.17f);
            }
        }
        return mesh.Commit();

        void StoneAt(float side, float height, float depth, float width, float rise, float length) {
            const int sides = 6;
            Span<Vector3> lower = stackalloc Vector3[sides], upper = stackalloc Vector3[sides];
            float turn = random.NextSingle() * Mathf.Tau;
            var paint = Stone.Lerp(DarkStone, random.NextSingle() * .50f);
            for (int j = 0; j < sides; j++) {
                float angle = turn + Mathf.Tau * j / sides;
                float x = Mathf.Cos(angle) * width, z = Mathf.Sin(angle) * length;
                lower[j] = At(side + x, height - rise * (.42f + .37f * random.NextSingle()), depth + z);
                upper[j] = At(side + x * .68f, height + rise * (.49f + .36f * random.NextSingle()), depth + z * .75f);
            }
            var bottom = At(side, height - rise, depth);
            var top = At(side + width * .17f, height + rise, depth + length * .13f);
            for (int j = 0; j < sides; j++) {
                int k = (j + 1) % sides;
                var face = paint.Lightened((random.NextSingle() - .45f) * .20f);
                Tri(bottom, lower[k], lower[j], face.Darkened(.17f));
                Tri(lower[j], lower[k], upper[k], face);
                Tri(lower[j], upper[k], upper[j], face.Darkened(.04f));
                Tri(upper[j], upper[k], top, face.Lightened(.05f));
            }
        }

        static Vector3 At(float side, float y, float depth) => WorldView.To3(TunnelTerrain.At(depth, side), y);

        void Tri(Vector3 a, Vector3 b, Vector3 c, Color color) {
            mesh.SetNormal((c - a).Cross(b - a).Normalized());
            mesh.SetColor(color);
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
    }
}
