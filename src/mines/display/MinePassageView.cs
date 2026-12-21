using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The visible passage and the rock face that moves farther into the cliff as stone is excavated.</summary>
internal sealed partial class MinePassageView : Node3D {
    private static readonly Mesh Throat = MineShape.Passage(MinePassage.MouthHalfWidth, MinePassage.HalfWidth, MineShape.MouthHeight, MinePassage.Ceiling, false, false);
    private static readonly Mesh ThroatCut = MineShape.Passage(MinePassage.MouthHalfWidth, MinePassage.HalfWidth, MineShape.MouthHeight, MinePassage.Ceiling, false, true);
    private static readonly Mesh ThroatRoof = MineShape.Passage(MinePassage.MouthHalfWidth, MinePassage.HalfWidth, MineShape.MouthHeight, MinePassage.Ceiling, true, false);
    private static readonly Mesh Passage = MineShape.Passage(MinePassage.HalfWidth, MinePassage.HalfWidth, MinePassage.Ceiling, MinePassage.Ceiling, false, false);
    private static readonly Mesh PassageCut = MineShape.Passage(MinePassage.HalfWidth, MinePassage.HalfWidth, MinePassage.Ceiling, MinePassage.Ceiling, false, true);
    private static readonly Mesh PassageRoof = MineShape.Passage(MinePassage.HalfWidth, MinePassage.HalfWidth, MinePassage.Ceiling, MinePassage.Ceiling, true, false);
    private static readonly StandardMaterial3D CutFaceRock = CutFaceMaterial();

    private readonly Node3D throat, interior, face;
    private readonly MeshInstance3D throatWall, wall, throatRoof, roof, faceRock;
    private readonly OmniLight3D light;
    private float length;
    private bool cut;

    public MinePassageView() {
        throat = Pivot(this, Vector3.Zero);
        throat.Scale = new Vector3(1, 1, MinePassage.ThroatLength);
        interior = Pivot(this, new Vector3(0, 0, -MinePassage.ThroatLength));
        throatWall = Add(throat, Throat, MineShape.Rock, Vector3.Zero);
        throatRoof = Add(throat, ThroatRoof, MineShape.Rock, Vector3.Zero);
        wall = Add(interior, Passage, MineShape.Rock, Vector3.Zero);
        roof = Add(interior, PassageRoof, MineShape.Rock, Vector3.Zero);
        face = Pivot(this, Vector3.Zero);
        faceRock = Add(face, MineShape.Face, MineShape.Rock, Vector3.Zero);
        light = WorldModels.Light(face, new Vector3(0, 1.7f, 1.45f), 4.6f);
        light.LightColor = new Color("d2bda0");
        Update(MinePassage.StarterLength, false, false);
    }

    public void Update(float openLength, bool cutaway, bool occupied) {
        if (length != openLength) {
            length = openLength;
            interior.Scale = new Vector3(1, 1, length - MinePassage.ThroatLength);
            face.Position = new Vector3(0, 0, -length);
        }
        if (cut != cutaway) {
            cut = cutaway;
            throatWall.Mesh = cut ? ThroatCut : Throat;
            wall.Mesh = cut ? PassageCut : Passage;
            throatRoof.Visible = roof.Visible = !cut;
            faceRock.MaterialOverride = cut ? CutFaceRock : MineShape.Rock;
        }
        light.LightEnergy = cut ? .85f : occupied ? .47f : .12f;
    }

    private static StandardMaterial3D CutFaceMaterial() {
        // The sides of the cut are beyond the work light. Keep their outline readable in the overhead view.
        var rock = (StandardMaterial3D)MineShape.Rock.Duplicate();
        rock.EmissionEnabled = true;
        rock.Emission = new Color("6f655b");
        rock.EmissionEnergyMultiplier = .32f;
        return rock;
    }
}
