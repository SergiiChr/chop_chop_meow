using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The visible passage and the rock face that moves farther into the cliff as stone is excavated.</summary>
internal sealed partial class MinePassageView : Node3D {
    private static readonly StringName OpenLength = "open_length", Cutaway = "cutaway", WorkingFace = "working_face";
    private static readonly ShaderMaterial Rock = RockMaterial();
    private static readonly Aabb PassageBounds = MineShape.Passage.GetAabb();
    internal static readonly Aabb FaceBounds = MineShape.WorkingFace.GetAabb();
    internal static readonly Aabb RubbleBounds = FaceBounds.Expand(new Vector3(0, 0, .8f));
    private static readonly Material Timber = Wood("805c42");
    internal const float PostWidth = .23f, PostHeight = MinePassage.Ceiling - .12f;
    internal const float PostAcross = MinePassage.HalfWidth - PostWidth * .5f;
    internal static readonly Material LooseRock = RubbleMaterial("c3b4a0");
    internal static readonly Material DarkRock = RubbleMaterial("998e83");

    private readonly Node3D face, rubble;
    private readonly List<(MeshInstance3D Rock, Transform3D Seat, float Start, float Drop)> stones = new();
    private bool falling;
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
        rubble = Pivot(face, Vector3.Zero);
        BuildRubble(rubble);
        light = WorldModels.Light(face, new Vector3(0, 1.7f, 1.45f), 4.6f);
        light.LightColor = new Color("d2bda0");
        for (int i = 0; i < timber.Length; i++) {
            int depth = (i + 1) * MineSupports.Interval;
            var frame = Pivot(this, new Vector3(0, 0, MineSupports.FrameSetback - depth));
            timber[i] = (frame, BuildTimberFrame(frame));
        }
        Update(MinePassage.StarterLength, false, false, 0, false);
    }

    // The grain turns with the rocks. Keep it visible on the shaded side of the cutaway, like the rock face.
    private static Material RubbleMaterial(string tint) {
        var rock = (StandardMaterial3D)CaveBlockageProp.Rock.Duplicate();
        rock.AlbedoColor = rock.Emission = new Color(tint);
        rock.EmissionTexture = rock.AlbedoTexture;
        rock.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
        rock.EmissionEnabled = true;
        rock.EmissionEnergyMultiplier = .34f;
        return rock;
    }

    private void BuildRubble(Node3D parent) {
        var random = new System.Random(1472);
        for (int row = 0; row < 4; row++) {
            int count = row % 2 == 0 ? 5 : 4;
            for (int col = 0; col < count; col++) {
                float x = ((col + .5f) / count - .5f) * 2.64f + (random.NextSingle() - .5f) * .26f;
                float y = .28f + row * .48f + (random.NextSingle() - .5f) * .25f;
                float z = .28f - row * .07f + (random.NextSingle() - .5f) * .21f;
                var rock = Add(parent, NatureShape.RollingStone(random.Next(8)), (col + row) % 3 == 0 ? LooseRock : DarkRock, new Vector3(x, y, z));
                rock.Scale = new Vector3(.28f + random.NextSingle() * .22f, .23f + random.NextSingle() * .23f, .29f + random.NextSingle() * .13f);
                rock.RotationDegrees = new Vector3(random.Next(115), random.Next(360), random.Next(95));
                // A rounded corner must stay inside the cutaway even when the rock turns as it falls.
                var basis = rock.Basis;
                float width = 0, bottom = 0;
                foreach (var point in rock.Mesh.GetFaces()) {
                    var offset = basis * point;
                    width = Math.Max(width, Math.Abs(offset.X));
                    bottom = Math.Max(bottom, -offset.Y);
                }
                float limit = MinePassage.HalfWidth - width;
                if (row == 0) y = bottom + .012f;
                rock.Position = new Vector3(Math.Clamp(x, -limit, limit), y, z);
                float delay = .19f + row * .41f + random.NextSingle() * .26f;
                stones.Add((rock, rock.Transform, delay, MinePassage.Ceiling + .14f - y));
            }
        }
    }

    internal static MeshInstance3D Post(Node3D parent, Vector3 center) =>
        Box(parent, new Vector3(PostWidth, PostHeight, PostWidth), center, Timber);

    internal static MeshInstance3D BuildTimberFrame(Node3D frame) {
        for (int side = -1; side <= 1; side += 2)
            Post(frame, new Vector3(side * PostAcross, PostHeight * .5f, 0));
        return Box(frame, new Vector3(2 * MinePassage.HalfWidth, PostWidth, PostWidth), new Vector3(0, PostHeight, 0), Timber);
    }

    /// <summary>The bottom course lands first. Each higher stone drops onto those below it.</summary>
    private void Fall(float age) {
        foreach (var (rock, rest, start, drop) in stones) {
            float t = age - start;
            rock.Visible = t >= 0;
            if (!rock.Visible) continue;
            float left = Math.Max(0, drop - Movement.Gravity * t * t / 2);
            float bounce = Math.Clamp(t - MathF.Sqrt(2 * drop / Movement.Gravity), 0, .19f);
            float height = left + Movement.Rise(bounce, .19f);
            var basis = rest.Basis.Rotated(Vector3.Right, -left * .68f);
            float emerge = Mathf.SmoothStep(0, .12f, t);
            rock.Transform = new Transform3D(basis, rest.Origin + new Vector3(0, height, -.46f * (1 - emerge) - left * .09f));
        }
    }

    public void Warm() {
        timber[0].Frame.Visible = true;
        rubble.Visible = true;
    }

    public void Update(float openLength, bool cutaway, bool occupied, int installed, bool collapsed, MineCaveInView? fall = null) {
        rubble.Visible = collapsed || fall != null;
        if (fall != null) {
            openLength = Math.Max(openLength, fall.Length);
            Fall(fall.PileAge);
        } else if (falling) {
            foreach (var stone in stones) {
                stone.Rock.Visible = true;
                stone.Rock.Transform = stone.Seat;
            }
        }
        if (fall != null || falling || shownTimber != installed || cut != cutaway) {
            shownTimber = installed;
            for (int i = 0; i < timber.Length; i++) {
                var (frame, header) = timber[i];
                int depth = (i + 1) * MineSupports.Interval;
                bool breaking = fall != null && depth > fall.Passage.OpenLength && (fall.Supports & (1 << i)) != 0;
                float tilt = breaking ? Mathf.SmoothStep(.49f, -.04f, fall!.TimeUntilBuried(depth)) : 0;
                frame.Visible = breaking ? tilt < 1 : (installed & (1 << i)) != 0;
                frame.Rotation = Vector3.Right * (tilt * 1.38f);
                header.Visible = !cutaway || tilt > 0;
            }
        }
        falling = fall != null;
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
