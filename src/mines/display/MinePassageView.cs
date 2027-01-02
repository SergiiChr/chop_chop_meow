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
    private static readonly Material DarkRock = RubbleMaterial("786f67");
    private static readonly Material GreyRock = RubbleMaterial("a19586");

    private static readonly (Mesh Mesh, Vector3[] Points)[] Fragments = [MineShape.Rubble(0), MineShape.Rubble(1), MineShape.Rubble(2), MineShape.Rubble(3)];
    private readonly Node3D rubble;
    private readonly List<Stone> stones = new();
    private readonly record struct Stone(MeshInstance3D Rock, Transform3D Rest, float ClearAt, float Delay, float Spin, bool Floor);
    private float dugTo, builtTo, shownOpen;
    private bool falling;
    private readonly MeshInstance3D passage, faceRock;
    private readonly OmniLight3D light, leftFill, rightFill;
    private readonly (Node3D Frame, MeshInstance3D Header)[] timber = new (Node3D, MeshInstance3D)[MineSupports.LastSupport / MineSupports.Interval];
    private readonly SteelSupportFrame[] steel = new SteelSupportFrame[(MineSupports.LastSupport - MineSupports.TimberLimit) / MineSupports.Interval + 1];
    private int shownTimber = -1, shownSteel = -1;
    private bool cut, fittingSteel;

    public MinePassageView() {
        passage = Add(this, MineShape.Passage, Rock, Vector3.Zero);
        faceRock = Add(this, MineShape.WorkingFace, Rock, Vector3.Zero);
        faceRock.SetInstanceShaderParameter(WorkingFace, true);
        rubble = Pivot(this, Vector3.Zero);
        rubble.Name = "MineRubble";
        light = WorldModels.Light(this, new Vector3(0, 1.7f, 1.45f), 4.6f);
        light.LightColor = new Color("d2bda0");
        leftFill = WorldModels.Light(this, Vector3.Zero, 2.8f);
        rightFill = WorldModels.Light(this, Vector3.Zero, 2.8f);
        leftFill.LightColor = rightFill.LightColor = new Color("cde4ff");
        for (int i = 0; i < timber.Length; i++) {
            int depth = (i + 1) * MineSupports.Interval;
            var frame = Pivot(this, new Vector3(0, 0, MineSupports.FrameSetback - depth));
            timber[i] = (frame, BuildTimberFrame(frame));
        }
        for (int i = 0; i < steel.Length; i++) {
            int depth = MineSupports.TimberLimit + i * MineSupports.Interval;
            var frame = Pivot(this, new Vector3(0, 0, MineSupports.SteelSetback - depth));
            frame.Name = $"SteelSupport{depth}";
            steel[i] = new SteelSupportFrame(frame);
        }
        Update(MinePassage.StarterLength, false, false, 0, 0, MinePassage.StarterLength);
    }

    // The grain turns with the rocks. Keep it visible on the shaded side of the cutaway, like the rock face.
    private static Material RubbleMaterial(string tint) {
        var rock = (StandardMaterial3D)CaveBlockageProp.Rock.Duplicate();
        rock.AlbedoColor = rock.Emission = new Color(tint);
        rock.EmissionTexture = rock.AlbedoTexture;
        rock.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Multiply;
        rock.EmissionEnabled = true;
        rock.EmissionEnergyMultiplier = .15f;
        return rock;
    }

    // Anchor each row to the excavated end. A second collapse adds rows on the entrance side of the old pile.
    private void BuildRubble(float openLength) {
        for (; builtTo > openLength; builtTo -= 1) {
            var random = new System.Random(1472 + stones.Count);
            float Jitter(float radius) => (random.NextSingle() * 2 - 1) * radius;
            // Small stones fall first. Larger blocks fill the passage from the floor up.
            for (int layer = -1; layer < 3; layer++) {
                bool small = layer < 0;
                int count = layer == 1 ? 3 : 4;
                for (int column = 0; column < count; column++) {
                    var (mesh, points) = Fragments[random.Next(Fragments.Length)];
                    var material = random.Next(4) switch { 0 => LooseRock, 1 => DarkRock, _ => GreyRock };
                    var rotation = Basis.FromEuler(new Vector3(Jitter(.46f), Jitter(3.14f), Jitter(.51f)));
                    var size = new Vector3(1.04f + Jitter(.24f), .82f + Jitter(.16f), 1.23f + Jitter(.28f));
                    var basis = rotation.Scaled(size * (small ? .20f + Jitter(.07f) : layer == 1 ? .56f : .49f));
                    float width = 0, bottom = 0;
                    foreach (var point in points) {
                        var offset = basis * point;
                        width = Math.Max(width, Math.Abs(offset.X));
                        bottom = Math.Max(bottom, -offset.Y);
                    }
                    float x = ((column + .5f) / count - .5f) * 2.76f + Jitter(.14f);
                    float edge = MinePassage.HalfWidth - width;
                    float y = layer <= 0 ? bottom + .012f : .33f + layer * .59f + Jitter(.13f);
                    float z = (small ? .49f : .24f) - builtTo + Jitter(.18f);
                    var seat = new Transform3D(basis, new Vector3(Math.Clamp(x, -edge, edge), y, z));
                    // Shoveling takes the top stones first and leaves a slope at the open end.
                    float clear = builtTo - Math.Max(0, layer) * .58f - .1f * column;
                    float delay = layer * .32f + Jitter(.15f);
                    var rock = Add(rubble, mesh, material, Vector3.Zero);
                    CaveMouthLight.Receive(rock);
                    stones.Add(new Stone(rock, seat, clear, delay, Jitter(1.45f), layer <= 0));
                }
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

    private void ShowRubble(float openLength, MineCaveInView? fall) {
        if (!falling && fall == null && shownOpen == openLength) return;
        if (openLength < builtTo) BuildRubble(openLength);
        shownOpen = openLength;
        rubble.Visible = openLength < dugTo;
        if (!rubble.Visible) return;
        foreach (var stone in stones) {
            var rock = stone.Rock;
            var rest = stone.Rest;
            if (stone.ClearAt <= openLength) { rock.Hide(); continue; }
            if (fall == null || fall.AlreadyBuried(dugTo, stone.ClearAt)) {
                rock.Transform = rest;
                rock.Show();
                continue;
            }

            // Pieces break free at different times and land on the layers already resting below.
            float drop = MinePassage.Ceiling + .15f - rest.Origin.Y;
            float flight = MathF.Sqrt(2 * drop / Movement.Gravity);
            float since = -fall.TimeUntilBuried(-rest.Origin.Z) - stone.Delay;
            float t = since + flight;
            if (t < 0) { rock.Hide(); continue; }
            if (since >= 0 && since < fall.FrameSeconds) fall.Land(ToGlobal(rest.Origin), stone.Floor);
            rock.Show();
            float left = Math.Max(0, drop - Movement.Gravity * t * t / 2);
            float bounce = Movement.Rise(Math.Clamp(since, 0, .21f), .21f);
            float rise = left + bounce;
            var basis = rest.Basis.Rotated(Vector3.Right, stone.Spin * left);
            float emerge = Mathf.SmoothStep(0, .2f, t);
            var shift = new Vector3(-rest.Origin.X * left * .06f, rise - (1 - emerge) * .18f, -left * .12f);
            rock.Transform = new Transform3D(basis.Scaled(Vector3.One * Math.Max(.001f, emerge)), rest.Origin + shift);
        }
    }

    public void Warm() {
        timber[0].Frame.Visible = true;
        steel[0].Show(true, null, 0);
        shownTimber = shownSteel = -1;
        BuildRubble(dugTo - 1);
        rubble.Visible = true;
    }

    public void Update(float openLength, bool cutaway, bool occupied, int installed, int installedSteel, float excavated, MineCaveInView? fall = null, SteelSupportFitting? fitting = null) {
        if (dugTo != excavated) {
            dugTo = builtTo = excavated;
            shownOpen = 0;
            passage.CustomAabb = new Aabb(PassageBounds.Position with { Z = -dugTo }, PassageBounds.Size with { Z = dugTo });
            passage.SetInstanceShaderParameter(OpenLength, dugTo);
            faceRock.Position = new Vector3(0, 0, -dugTo);
            foreach (var stone in stones) stone.Rock.QueueFree();
            stones.Clear();
        }
        light.Position = new Vector3(0, 1.7f, 1.45f - (fall?.LightDepth ?? openLength));
        ShowRubble(openLength, fall);
        if (fitting is { Seconds: >= SteelSupportFitting.Seated } replacing) installed &= ~MineSupports.Bit(replacing.Depth);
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
        if (fall != null || falling || shownSteel != installedSteel || fitting != null || fittingSteel) {
            fittingSteel = fitting != null;
            // Reflected light on the outside of the carriers, where the central light leaves them in silhouette.
            if (fitting is { } work) {
                leftFill.Position = new(-2.1f, 1.65f, .52f - work.Depth);
                rightFill.Position = new(2.1f, 1.65f, .52f - work.Depth);
                leftFill.LightEnergy = rightFill.LightEnergy = .55f * work.Raise * (1 - Mathf.SmoothStep(2.8f, MineSteelSupports.FitSeconds, work.Seconds));
            } else leftFill.LightEnergy = rightFill.LightEnergy = 0;
            shownSteel = installedSteel;
            for (int i = 0; i < steel.Length; i++) {
                int depth = MineSupports.TimberLimit + i * MineSupports.Interval;
                int bit = MineSupports.Bit(depth);
                bool breaking = fall != null && depth > fall.Passage.OpenLength && (fall.SteelSupports & bit) != 0;
                float tilt = breaking ? Mathf.SmoothStep(.49f, -.04f, fall!.TimeUntilBuried(depth)) : 0;
                steel[i].Show(breaking ? tilt < 1 : (installedSteel & bit) != 0, fitting?.Depth == depth ? fitting : null, tilt);
            }
        }
        falling = fall != null;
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
