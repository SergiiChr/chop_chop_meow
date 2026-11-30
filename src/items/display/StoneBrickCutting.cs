using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The stone on a bench, from an angular blank to a dressed brick, and the point on each face the chisel cuts.</summary>
internal static class StoneBrickCutting {
    private const float TopOfBench = .815f;
    private readonly record struct Stage(ArrayMesh Mesh, Vector3 Cut);
    private static readonly Stage[] stages = [
        Rough(0, new(-.055f, .86f, .08f)),
        Rough(1, new(.085f, .73f, .06f)),
        Rough(2, new(.035f, .59f, -.10f)),
        new(StoneBrickShape.Mesh, new(0, .5f, 0)),
    ];

    public static MeshInstance3D AddBlank(Node3D bench) => Add(bench, stages[0].Mesh, StoneBrickShape.Finish,
        new Vector3(0, TopOfBench + StoneBrickShape.Size.Y / 2, 0), scale: StoneBrickShape.Size);

    public static int At(float progress) => progress < .25f ? 0 : progress < .54f ? 1 : progress < .84f ? 2 : 3;

    public static ArrayMesh MeshAt(int step) => stages[step].Mesh;
    public static Vector3 CutAt(int step) => stages[step].Cut;

    /// <summary>Warms each form without adding another visible mesh to a normal bench.</summary>
    public static void Warm(Node3D bench) {
        foreach (var step in stages) Add(bench, step.Mesh, StoneBrickShape.Finish, Vector3.Up, scale: StoneBrickShape.Size);
    }

    private static Stage Rough(int step, Vector3 cut) {
        // The underside stays put on the bench. The two sides lose their high corners in turn, then the top comes down.
        Vector2[] floor = [new(-.46f, -.28f), new(-.34f, -.48f), new(.32f, -.45f), new(.49f, -.24f),
            new(.46f, .27f), new(.34f, .46f), new(-.32f, .46f), new(-.46f, .25f)];
        Vector3[] shoulder = [new(-.68f, .02f, -.38f), new(-.43f, .41f, -.69f), new(.38f, .18f, -.62f),
            new(.65f, .49f, -.29f), new(.73f, .24f, .34f), new(.34f, .43f, .64f), new(-.52f, .32f, .65f), new(-.75f, .26f, .29f)];
        Vector3[] crown = [new(-.47f, .55f, -.32f), new(-.32f, .81f, -.43f), new(.32f, .68f, -.42f),
            new(.50f, .60f, -.22f), new(.47f, .74f, .22f), new(.27f, .61f, .42f), new(-.32f, .73f, .46f), new(-.42f, .58f, .20f)];
        var mesh = new SurfaceTool();
        mesh.Begin(Godot.Mesh.PrimitiveType.Triangles);
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 outside, Color color) {
            var normal = (c - a).Cross(b - a).Normalized();
            if (normal.Dot(outside) < 0) { (b, c) = (c, b); normal = -normal; }
            mesh.SetNormal(normal); mesh.SetColor(color);
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
        bool Dressed(int corner) => step >= (corner is 0 or 1 or 6 or 7 ? 1 : 2);
        for (int i = 0; i < floor.Length; i++) {
            var p = floor[i];
            if (Dressed(i)) {
                shoulder[i] = new Vector3(p.X * 1.07f, .27f, p.Y * 1.06f);
                crown[i] = new Vector3(p.X * .93f, step == 2 ? .51f : .57f, p.Y * .93f);
            } else if (step == 1) crown[i].Y = Mathf.Min(crown[i].Y, .70f);
        }
        for (int i = 0; i < floor.Length; i++) {
            int j = (i + 1) % floor.Length;
            var a = new Vector3(floor[i].X, -.5f, floor[i].Y);
            var b = new Vector3(floor[j].X, -.5f, floor[j].Y);
            var side = new Vector3(a.X + b.X, 0, a.Z + b.Z);
            var rock = new Color(Dressed(i) && Dressed(j) ? "a09d91" : "737569").Lightened(.025f * (i % 3));
            Face(a, b, shoulder[j], side, rock); Face(a, shoulder[j], shoulder[i], side, rock);
            Face(shoulder[i], shoulder[j], crown[j], side, rock.Lightened(.08f));
            Face(shoulder[i], crown[j], crown[i], side, rock.Lightened(.12f));
            Face(cut, crown[i], crown[j], Vector3.Up, rock.Lightened(.08f));
            Face(Vector3.Down * .5f, a, b, Vector3.Down, rock);
        }
        return new Stage(mesh.Commit(), cut);
    }
}
