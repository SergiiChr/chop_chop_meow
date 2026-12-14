using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The visible passage and the rock face that moves farther into the cliff as stone is excavated.</summary>
internal sealed partial class MinePassageView : Node3D {
    private const float MouthHeight = 1.76f;
    private static readonly Material Timber = Wood("805c42");
    private static readonly Mesh Throat = MineShape.Passage(MinePassage.MouthHalfWidth, MinePassage.HalfWidth, MouthHeight, MinePassage.Ceiling, false, false);
    private static readonly Mesh ThroatCut = MineShape.Passage(MinePassage.MouthHalfWidth, MinePassage.HalfWidth, MouthHeight, MinePassage.Ceiling, false, true);
    private static readonly Mesh ThroatRoof = MineShape.Passage(MinePassage.MouthHalfWidth, MinePassage.HalfWidth, MouthHeight, MinePassage.Ceiling, true, false);
    private static readonly Mesh Passage = MineShape.Passage(MinePassage.HalfWidth, MinePassage.HalfWidth, MinePassage.Ceiling, MinePassage.Ceiling, false, false);
    private static readonly Mesh PassageCut = MineShape.Passage(MinePassage.HalfWidth, MinePassage.HalfWidth, MinePassage.Ceiling, MinePassage.Ceiling, false, true);
    private static readonly Mesh PassageRoof = MineShape.Passage(MinePassage.HalfWidth, MinePassage.HalfWidth, MinePassage.Ceiling, MinePassage.Ceiling, true, false);

    private readonly Node3D throat, interior, face;
    private readonly Node3D rubble;
    private readonly MeshInstance3D throatWall, wall, throatRoof, roof, cutBed;
    private readonly OmniLight3D light;
    private readonly (Node3D Frame, MeshInstance3D Header)[] timber = new (Node3D, MeshInstance3D)[MineSupports.LastSupport / MineSupports.Interval];
    private readonly Node3D[] steel = new Node3D[(MineSupports.LastSupport - MineSupports.TimberLimit) / MineSupports.Interval + 1];
    private int shownTimber = -1, shownSteel = -1;
    private float length;
    private bool cut;

    public MinePassageView() {
        cutBed = Add(this, MineShape.CutBed, MineShape.Rock, new Vector3(0, 0, .4f));
        cutBed.Visible = false;
        cutBed.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        throat = Pivot(this, Vector3.Zero);
        throat.Scale = new Vector3(1, 1, MinePassage.ThroatLength);
        interior = Pivot(this, new Vector3(0, 0, -MinePassage.ThroatLength));
        throatWall = Add(throat, Throat, MineShape.Rock, Vector3.Zero);
        throatRoof = Add(throat, ThroatRoof, MineShape.Rock, Vector3.Zero);
        wall = Add(interior, Passage, MineShape.Rock, Vector3.Zero);
        roof = Add(interior, PassageRoof, MineShape.Rock, Vector3.Zero);
        face = Pivot(this, Vector3.Zero);
        Add(face, MineShape.Face, MineShape.Rock, Vector3.Zero);
        rubble = Pivot(face, Vector3.Zero);
        BuildRubble(rubble);
        light = WorldModels.Light(face, new Vector3(0, 1.7f, 1.45f), 4.6f);
        light.LightColor = new Color("d2bda0");
        for (int i = 0; i < timber.Length; i++) {
            int depth = (i + 1) * MineSupports.Interval;
            var frame = Pivot(this, new Vector3(0, 0, .18f - depth));
            const float post = .23f, top = MinePassage.Ceiling - .12f;
            const float span = MinePassage.HalfWidth - post * .5f;
            for (int side = -1; side <= 1; side += 2)
                Box(frame, new Vector3(post, top, post), new Vector3(side * span, top * .5f, 0), Timber);
            var header = Box(frame, new Vector3(2 * MinePassage.HalfWidth, post, post), new Vector3(0, top, 0), Timber);
            timber[i] = (frame, header);
        }
        for (int i = 0; i < steel.Length; i++) {
            int depth = MineSupports.TimberLimit + i * MineSupports.Interval;
            var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
            steel[i] = Pivot(this, new Vector3(0, MinePassage.Ceiling - load.Height / 2, .18f - depth));
            HeavyCarryProp.BuildSteelBeam(steel[i]);
        }
        Update(MinePassage.StarterLength, false, false, 0, 0, false);
    }

    private static void BuildRubble(Node3D parent) {
        var gray = Stone("7d766a", .94f);
        var tan = Stone("998977", .94f);
        var random = new System.Random(1472);
        for (int row = 0; row < 4; row++) {
            int count = row % 2 == 0 ? 5 : 4;
            for (int col = 0; col < count; col++) {
                float x = ((col + .5f) / count - .5f) * 2.64f + (random.NextSingle() - .5f) * .26f;
                float y = .16f + row * .48f + (random.NextSingle() - .5f) * .30f;
                float z = .25f - row * .16f + (random.NextSingle() - .5f) * .28f;
                var rock = Add(parent, NatureShape.RollingStone(random.Next(8)), (col + row) % 3 == 0 ? tan : gray, new Vector3(x, y, z));
                rock.Scale = new Vector3(.28f + random.NextSingle() * .22f, .23f + random.NextSingle() * .23f, .29f + random.NextSingle() * .13f);
                rock.RotationDegrees = new Vector3(random.Next(115), random.Next(360), random.Next(95));
            }
        }
    }

    public void Warm() {
        timber[0].Frame.Visible = true;
        steel[0].Visible = true;
        shownTimber = shownSteel = -1;
        rubble.Visible = true;
    }

    public void Update(float openLength, bool cutaway, bool occupied, int installedTimber, int installedSteel, bool collapsed) {
        rubble.Visible = collapsed;
        if (shownTimber != installedTimber || cut != cutaway) {
            shownTimber = installedTimber;
            for (int i = 0; i < timber.Length; i++) {
                timber[i].Frame.Visible = (installedTimber & (1 << i)) != 0;
                timber[i].Header.Visible = !cutaway;
            }
        }
        if (shownSteel != installedSteel) {
            shownSteel = installedSteel;
            for (int i = 0; i < steel.Length; i++)
                steel[i].Visible = (installedSteel & MineSupports.Bit(MineSupports.TimberLimit + i * MineSupports.Interval)) != 0;
        }
        if (length != openLength) {
            length = openLength;
            interior.Scale = new Vector3(1, 1, length - MinePassage.ThroatLength);
            face.Position = new Vector3(0, 0, -length);
            cutBed.Scale = new Vector3(1, 1, length + 5);
        }
        if (cut != cutaway) {
            cut = cutaway;
            throatWall.Mesh = cut ? ThroatCut : Throat;
            wall.Mesh = cut ? PassageCut : Passage;
            throatRoof.Visible = roof.Visible = !cut;
            cutBed.Visible = cut;
        }
        light.LightEnergy = cut ? .85f : occupied ? .47f : .12f;
    }
}
