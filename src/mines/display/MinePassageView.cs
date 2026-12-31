using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The visible passage and the rock face that moves farther into the cliff as stone is excavated.</summary>
internal sealed partial class MinePassageView : Node3D {
    private static readonly StringName OpenLength = "open_length", Cutaway = "cutaway", WorkingFace = "working_face";
    private static readonly ShaderMaterial Rock = RockMaterial();
    private static readonly Aabb PassageBounds = MineShape.Passage.GetAabb();
    internal static readonly Aabb FaceBounds = MineShape.WorkingFace.GetAabb();
    private static readonly Material Timber = Wood("805c42");
    internal const float PostWidth = .23f, PostHeight = MinePassage.Ceiling - .12f;
    internal const float PostAcross = MinePassage.HalfWidth - PostWidth * .5f;

    private readonly Node3D face;
    private readonly MeshInstance3D passage, faceRock;
    private readonly OmniLight3D light;
    private readonly (Node3D Frame, MeshInstance3D Header)[] timber = new (Node3D, MeshInstance3D)[MineSupports.LastSupport / MineSupports.Interval];
    private int shownTimber = -1;
    private float length;
    private bool cut;

    public MinePassageView() {
        passage = Add(this, MineShape.Passage, Rock, Vector3.Zero);
        face = Pivot(this, Vector3.Zero);
        faceRock = Add(face, MineShape.WorkingFace, Rock, Vector3.Zero);
        faceRock.SetInstanceShaderParameter(WorkingFace, true);
        light = WorldModels.Light(face, new Vector3(0, 1.7f, 1.45f), 4.6f);
        light.LightColor = new Color("d2bda0");
        for (int i = 0; i < timber.Length; i++) {
            int depth = (i + 1) * MineSupports.Interval;
            var frame = Pivot(this, new Vector3(0, 0, MineSupports.FrameSetback - depth));
            timber[i] = (frame, BuildTimberFrame(frame));
        }
        Update(MinePassage.StarterLength, false, false, 0);
    }

    internal static MeshInstance3D Post(Node3D parent, Vector3 center) =>
        Box(parent, new Vector3(PostWidth, PostHeight, PostWidth), center, Timber);

    internal static MeshInstance3D BuildTimberFrame(Node3D frame) {
        for (int side = -1; side <= 1; side += 2)
            Post(frame, new Vector3(side * PostAcross, PostHeight * .5f, 0));
        return Box(frame, new Vector3(2 * MinePassage.HalfWidth, PostWidth, PostWidth), new Vector3(0, PostHeight, 0), Timber);
    }

    public void Warm() {
        timber[0].Frame.Visible = true;
    }

    public void Update(float openLength, bool cutaway, bool occupied, int installed) {
        if (shownTimber != installed || cut != cutaway) {
            shownTimber = installed;
            for (int i = 0; i < timber.Length; i++) {
                timber[i].Frame.Visible = (installed & (1 << i)) != 0;
                timber[i].Header.Visible = !cutaway;
            }
        }
        if (length != openLength) {
            length = openLength;
            passage.CustomAabb = new Aabb(PassageBounds.Position with { Z = -length }, PassageBounds.Size with { Z = length });
            passage.SetInstanceShaderParameter(OpenLength, length);
            face.Position = new Vector3(0, 0, -length);
        }
        if (cut != cutaway) {
            cut = cutaway;
            passage.SetInstanceShaderParameter(Cutaway, cut);
            faceRock.SetInstanceShaderParameter(Cutaway, cut);
        }
        light.LightEnergy = cut ? .85f : occupied ? .47f : .12f;
    }

    private static ShaderMaterial RockMaterial() {
        var rock = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/mine/rock.gdshader") };
        CaveView.ApplyRockScan(rock);
        return rock;
    }
}
