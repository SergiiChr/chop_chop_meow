using Godot;

namespace ChopChopMeow;

/// <summary>The far mouth is a broken sandstone arch with a shaded recess.</summary>
internal static class BadlandsPortal {
    // Just beyond the point where walking takes the player onto the steppe.
    internal const float DaylightDepth = -.55f;
    private static readonly Vector2[] Opening = [
        new(-1.12f, -.18f), new(-1.18f, .77f), new(-.95f, 1.75f), new(-.47f, 2.32f),
        new(.38f, 2.43f), new(.91f, 1.96f), new(1.12f, 1.01f), new(1.16f, -.18f)
    ];

    internal static Mesh Build() {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        Vector2[] outer = [
            new(-5.5f, -.29f), new(-4.2f, 1.2f), new(-4.1f, 2.94f), new(-2.58f, 4.14f),
            new(.98f, 3.97f), new(2.84f, 3.71f), new(3.56f, 1.7f), new(5.35f, -.29f)
        ];
        float[] chips = [0, .23f, -.19f, .15f, -.04f, .14f, -.17f, .01f];
        for (int i = 0; i + 1 < Opening.Length; i++) {
            var a = At(Opening[i], chips[i]); var b = At(Opening[i + 1], chips[i + 1]);
            var c = At(outer[i], -.15f - chips[i]); var d = At(outer[i + 1], -.15f - chips[i + 1]);
            var backA = At(Opening[i] * new Vector2(.87f, .96f), 2.2f);
            var backB = At(Opening[i + 1] * new Vector2(.87f, .96f), 2.2f);
            var backC = At(outer[i] * new Vector2(.86f, 1.04f), 2.6f);
            var backD = At(outer[i + 1] * new Vector2(.86f, 1.04f), 2.6f);
            Quad(a, b, d, c);
            Quad(b, a, backA, backB);
            Quad(c, d, backD, backC);
            Quad(backB, backA, backC, backD);
        }
        // A dark recess just past the arch suggests the cave continuing behind the view's rock.
        var portal = mesh.Commit();
        return OpeningMesh(2.24f, new StandardMaterial3D {
            AlbedoColor = new Color("241a15"),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        }, portal);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { Face(a, b, c); Face(a, c, d); }

        void Face(Vector3 a, Vector3 b, Vector3 c) {
            mesh.SetNormal((c - a).Cross(b - a).Normalized());
            mesh.SetColor(new Color(1, 0, .5f));
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
    }

    /// <summary>The recess seen from the steppe and the daylight seen from the cave share the arch's outline.</summary>
    internal static ArrayMesh OpeningMesh(float z, Material? material = null, ArrayMesh? mesh = null, float scale = 1) {
        using var opening = new SurfaceTool();
        opening.Begin(Mesh.PrimitiveType.Triangles);
        opening.SetMaterial(material);
        opening.SetNormal(Vector3.Back);
        for (int i = 0; i < Opening.Length; i++) {
            Corner(Opening[i], 0);
            Corner(Opening[(i + 1) % Opening.Length], 0);
            Corner(new Vector2(0, 1.1f), 1);
        }
        return opening.Commit(mesh);

        void Corner(Vector2 at, float interior) {
            at *= scale;
            opening.SetUV(at);
            opening.SetUV2(new Vector2(interior, 0));
            opening.AddVertex(At(at, z));
        }
    }

    private static Vector3 At(Vector2 p, float z) => new(p.X, p.Y, z);
}
