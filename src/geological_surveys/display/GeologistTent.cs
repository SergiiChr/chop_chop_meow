using Godot;
using static ChopChopMeow.GeologistVisit;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A wall tent with a sagging canvas fly, a sewn skirt and two flaps gathered against the front poles.</summary>
internal static class GeologistTent {
    private const float Ridge = 1.97f, Eave = .96f, Pole = .705f, End = TentHalfLength - .11f;
    private static readonly Color Linen = new("e9c37e"), Hem = new("9e5736"), Olive = new("737748"), Skirt = new("434d37");
    private static readonly StandardMaterial3D Fabric = Vertex(Surface.Cloth, .94f);
    private static readonly ArrayMesh Canvas = Sew();

    internal static Node3D Make() {
        var root = new Node3D();
        Add(root, Canvas, Fabric, Vector3.Zero);
        var wood = Wood("673b24");
        var cord = Cloth("f3d5a0");
        Box(root, new(1.52f, .012f, End * 2), new(0, .005f, 0), Cloth("493b2b"));
        foreach (int side in new[] { -1, 1 }) {
            foreach (int end in new[] { -1, 1 }) {
                var pole = new Vector3(side * Pole, 0, end * End);
                Post(root, .033f, .027f, Eave, pole, wood, 7);
                Rod(pole + Vector3.Up * (Eave - .02f), new(0, Ridge - .045f, end * End), .024f, wood);
                var peg = new Vector3(side * (TentHalfWidth + .055f), 0, end * TentHalfLength);
                Post(root, .022f, .032f, .19f, peg, wood, 6);
                Rod(pole + new Vector3(side * .091f, Eave - .065f, 0), peg + Vector3.Up * .13f, .013f, cord);
                Cylinder(root, .036f, .036f, .045f, peg + Vector3.Up * .126f, cord, sides: 7);
            }
            // The tie gathers the folds at waist height, leaving the middle clear for the hat and shoulders.
            Cylinder(root, .104f, .097f, .071f, new(side * .661f, .72f, End + .047f), Cloth("87442f"), sides: 9);
            Rod(new(side * .661f, .72f, End + .135f), new(side * .599f, .525f, End + .14f), .017f, cord);
        }
        // A rolled blanket across the back of the groundsheet.
        Cylinder(root, .119f, .119f, 1.23f, new(0, .13f, -.82f), Cloth("417474"), new(0, 0, 90), 12);
        foreach (int side in new[] { -1, 1 })
            Cylinder(root, .125f, .125f, .064f, new(side * .39f, .13f, -.82f), wood, new(0, 0, 90), 12);
        return root;

        void Rod(Vector3 from, Vector3 to, float radius, Material material) {
            var run = to - from;
            var rod = Cylinder(root, radius, radius, run.Length(), (to + from) / 2, material, sides: 6);
            rod.Quaternion = new Quaternion(Vector3.Up, run.Normalized());
        }
    }

    private static ArrayMesh Sew() {
        Fabric.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        // Narrow panels at the edges fold over the ridge, the eaves and the ends of the fly.
        float[] across = [0, .046f, .21f, .39f, .57f, .72f, .86f, .96f, 1];
        float[] along = [-1, -.961f, -.75f, -.52f, -.36f, -.33f, -.16f, 0, .16f, .33f, .36f, .52f, .75f, .961f, 1];
        for (int side = -1; side <= 1; side += 2) {
            for (int j = 1; j < along.Length; j++) {
                float a = along[j - 1], b = along[j];
                for (int i = 1; i < across.Length; i++) {
                    float u = across[i - 1], v = across[i];
                    var cloth = i == 1 || i == across.Length - 1 || j == 1 || j == along.Length - 1 ? Hem
                        : j is 5 or 10 ? Linen.Darkened(.19f) : Linen;
                    Quad(Fly(u, a), Fly(v, a), Fly(v, b), Fly(u, b), cloth);
                }
                float z = a * End, next = b * End;
                Quad(Wall(0, z), Wall(0, next), Wall(.16f, next), Wall(.16f, z), Skirt);
                Quad(Wall(.16f, z), Wall(.16f, next), Wall(Eave, next), Wall(Eave, z), Olive);
                Quad(Wall(Eave, z), Wall(Eave, next), Fly(.86f, b), Fly(.86f, a), Olive);
                Quad(Fly(1, a), Fly(1, b), Lip(b), Lip(a), Linen.Darkened(.22f));
            }
            for (int end = -1; end <= 1; end += 2) {
                float z = end * End;
                var peak = new Vector3(0, Ridge - .017f, z);
                var edge = Wall(Eave, z);
                if (end < 0) {
                    var middle = new Vector3(0, Eave, z);
                    Quad(Wall(0, z), edge, middle, new(0, 0, z), Olive);
                    Point(peak); Point(middle); Point(edge);
                }
                // Sew the end wall to each curved panel of the overhanging fly.
                for (int i = 1; i < across.Length; i++) {
                    float u = across[i - 1], v = across[i];
                    Quad(peak.Lerp(edge, u), peak.Lerp(edge, v), Fly(v, end), Fly(u, end), Linen.Darkened(.18f));
                }
            }
            for (int fold = 0; fold < 6; fold++) {
                var cloth = fold == 0 ? Hem : fold % 2 == 0 ? Linen : Linen.Darkened(.14f);
                for (int row = 0; row < 3; row++)
                    Quad(Flap(row, fold), Flap(row, fold + 1), Flap(row + 1, fold + 1), Flap(row + 1, fold), cloth);
            }

            Vector3 Fly(float u, float v) {
                float sag = (1 - v * v) * (.074f + .023f * Mathf.Cos(v * 9));
                float height = Mathf.Lerp(Ridge, Eave, u) - sag - .059f * Mathf.Sin(u * Mathf.Pi);
                return new(side * u * (TentHalfWidth - .04f * (1 - v * v)), height, v * TentHalfLength);
            }
            Vector3 Lip(float v) => Fly(1, v) + new Vector3(-side * .012f, -.075f + .02f * Mathf.Cos(v * 9), 0);
            Vector3 Wall(float y, float z) => new(side * (Pole + (Eave - y) * (.085f + .023f * Mathf.Cos(10 * z))), y, z);
            Vector3 Flap(int row, int fold) {
                float t = fold / 6f;
                float pleat = fold % 2 == 0 ? 0 : .063f;
                return row switch {
                    0 => new(side * (.40f + .4f * t), .018f + pleat, End + pleat),
                    1 => new(side * (.592f + .138f * t), .72f, End + .037f + pleat * .4f),
                    2 => new(side * (.35f + .36f * t), 1.39f - .45f * t, End + pleat),
                    _ => new(side * Pole * t, Mathf.Lerp(Ridge - .017f, Eave, t), End)
                };
            }
        }
        mesh.GenerateNormals();
        return mesh.Commit();

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color) {
            mesh.SetColor(color);
            Point(a); Point(b); Point(c);
            Point(c); Point(d); Point(a);
        }

        void Point(Vector3 p) {
            mesh.SetUV(new Vector2(p.X + p.Z, p.Y));
            mesh.AddVertex(p);
        }
    }
}
