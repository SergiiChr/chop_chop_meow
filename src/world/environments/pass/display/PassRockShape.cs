using System;
using Godot;

namespace ChopChopMeow;

/// <summary>One section of the rock that closes the pass: a heap of broken stone across the trail, with a sheer face at each end.</summary>
internal static class PassRockShape {
    /// <summary>Metres between the mesh's points, how far the heap reaches to the hill's side and to the camera's, and how high it stands.</summary>
    private const float Cell = .5f, FarReach = 6.5f, NearReach = 4.4f, Height = 4.4f;

    /// <summary>The section's mesh in the world's own coordinates.</summary>
    public static ArrayMesh Build(int section) {
        var (valley, badlands) = MountainPass.Span(section);
        int rows = Mathf.RoundToInt((valley - badlands) / Cell), columns = Mathf.RoundToInt((FarReach + NearReach) / Cell);
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        // Every point is rock to the ground's shader.
        mesh.SetColor(new Color(1, 0, 0, 0));
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++) {
                Vector3 a = Top(row, column), b = Top(row, column + 1), c = Top(row + 1, column + 1), d = Top(row + 1, column);
                Face(a, b, c); Face(a, c, d);
            }
        // The sheer faces at both ends and along the camera's side come down to just under the trail.
        for (int column = 0; column < columns; column++) {
            Wall(Top(0, column + 1), Top(0, column));
            Wall(Top(rows, column), Top(rows, column + 1));
        }
        for (int row = 0; row < rows; row++) Wall(Top(row, columns), Top(row + 1, columns));
        mesh.GenerateNormals();
        return mesh.Commit();

        Vector3 Top(int row, int column) {
            float y = Mathf.Lerp(valley, badlands, row / (float)rows), side = -FarReach + column * Cell;
            var at = new Vector2(PassTerrain.Centre(y) + side, y);
            // Lower toward the camera's side, where it lies over the trail's bank, and ragged all over.
            float lean = side < 0 ? 1 : Mathf.Lerp(1, .32f, Mathf.SmoothStep(.4f, NearReach, side));
            float ragged = .78f + .22f * CaveNoise.Line(side * .83f + y * .37f, 61 + section) + .16f * CaveNoise.Line(y * 1.1f - side * .29f, 97 + section);
            return new Vector3(at.X, PassTerrain.Height(at) + Height * lean * ragged, at.Y);
        }

        void Wall(Vector3 left, Vector3 right) {
            Vector3 leftFoot = Foot(left), rightFoot = Foot(right);
            Face(left, right, rightFoot); Face(left, rightFoot, leftFoot);
        }

        Vector3 Foot(Vector3 top) => top with { Y = PassTerrain.Height(new Vector2(top.X, top.Z)) - .3f };

        // Godot draws the side a triangle winds clockwise on.
        void Face(Vector3 a, Vector3 b, Vector3 c) { mesh.AddVertex(a); mesh.AddVertex(c); mesh.AddVertex(b); }
    }
}
