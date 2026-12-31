using System;
using System.Runtime.InteropServices;
using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>A fast pour hits the bed of the mold, runs along it and breaks over the rim beside the crank.</summary>
internal sealed class MoldSpill {
    internal const float Start = .318f, Stop = .488f;
    private const float Gravity = 9.8f, Speed = .38f, Bed = .087f;
    private const int JetSteps = 4, FallSteps = 3;
    private readonly ArrayMesh mesh = new();
    private readonly Vector3[] vertices = new Vector3[3 * (JetSteps + 1 + Wave.Length + FallSteps)];
    private readonly byte[] moldColors = new byte[Wave.Length * 3 * 4];
    internal readonly MeshInstance3D Flow;
    internal ReadOnlySpan<Vector3> Jet => vertices.AsSpan(0, (JetSteps + 1) * 3);
    internal ReadOnlySpan<Vector3> Overflow => vertices.AsSpan((JetSteps + 1) * 3);
    internal bool HitMold { get; private set; }
    internal bool HitGround { get; private set; }
    private static readonly Vector3 Lip = IndustrialCokeFurnaceShape.Spout + Vector3.Up * .006f;

    // Travel along the bed and up the rear wall, in seconds after hitting the mold.
    // At the rim the sheet clears the steelwork and falls freely to the burn site.
    private static readonly (float Time, Vector3 At, Vector3 Across)[] Wave = [
        (-.21f, new(-.48f, Bed, 1.05f), Vector3.Zero),
        (-.12f, new(-.31f, Bed, 1.05f), Vector3.Back * .12f),
        (0, new(0, Bed, 1.05f), Vector3.Back * .148f),
        (.14f, new(.32f, Bed, 1.05f), Vector3.Back * .143f),
        (.28f, new(.62f, Bed, 1.05f), Vector3.Back * .14f),
        (.38f, new(.81f, Bed, 1.047f), new(.054f, 0, .127f)),
        (.45f, new(.89f, .185f, .976f), Vector3.Right * .115f),
        (.515f, new(SpillCenter.X, .241f, .888f), Vector3.Right * .105f),
        (.58f, new(SpillCenter.X, .259f, .78f), Vector3.Right * .088f)
    ];
    private static readonly float Fall = Mathf.Sqrt(2 * Wave[^1].At.Y / Gravity);
    private static readonly float Travel = Wave[^1].Time + Fall;
    private static readonly float Impact = Start * PourSeconds + Flight(Start);
    private static readonly Color[] Hot = [new("e55717"), new("f38921"), new("ffc653")];
    private static readonly Color Cold = new("432e24");
    private static readonly StandardMaterial3D HotSteel = new() {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };

    internal MoldSpill(Node3D body) {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        int rings = vertices.Length / 3;
        int[] indices = new int[(rings - 2) * 18];
        int index = 0;
        // Separate triangular sections for the falling jet and the wider surge in the mold.
        for (int ring = 0; ring < rings - 1; ring++) {
            if (ring == JetSteps) continue;
            for (int side = 0; side < 3; side++) {
                int a = ring * 3 + side, b = ring * 3 + (side + 1) % 3;
                indices[index++] = a;
                indices[index++] = b;
                indices[index++] = a + 3;
                indices[index++] = b;
                indices[index++] = b + 3;
                indices[index++] = a + 3;
            }
        }
        // The edges lose heat first. Leave a bright core visible as the wave thins.
        var colors = new Color[vertices.Length];
        for (int i = 0; i < colors.Length; i += 3) Hot.CopyTo(colors, i);
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUseDynamicUpdate);
        Flow = ModelKit.Add(body, mesh, HotSteel, Vector3.Zero);
        Flow.CustomAabb = new Aabb(new(-.5f, 0, .45f), new(1.6f, 1, .8f));
        Flow.Hide();
    }

    internal static float Tilt(float pour) =>
        (.168f * Mathf.SmoothStep(.23f, Start - .016f, pour) + .722f * Mathf.SmoothStep(Start - .016f, Stop, pour))
        * (1 - Mathf.SmoothStep(.61f, .83f, pour));

    private static float Flight(float pour) {
        float tilt = Tilt(pour);
        float height = (LadlePivot + Lip.Rotated(Vector3.Right, tilt)).Y - Bed;
        float down = Speed * Mathf.Sin(tilt);
        return (Mathf.Sqrt(down * down + 2 * Gravity * height) - down) / Gravity;
    }

    /// <summary>Tracks the steel already in flight when the crank is released, without feeding any more.</summary>
    internal float Update(float pour, float elapsedSinceRelease, float held) {
        float time = pour * PourSeconds + elapsedSinceRelease;
        HitMold = pour > Start && time >= Impact;
        HitGround = HitMold && time >= Impact + Travel;
        if (pour <= Start) {
            Flow.Hide();
            return 0;
        }
        float end = Mathf.Min(pour, Stop);
        float last = end * PourSeconds + Flight(end);
        Flow.Visible = time < last + Travel && held > 0;
        if (Flow.Visible) {
            JetAt(time, end, last, held);
            SurgeAt(time, last, held);
            mesh.SurfaceUpdateVertexRegion(0, 0, MemoryMarshal.AsBytes(vertices.AsSpan()));
            mesh.SurfaceUpdateAttributeRegion(0, Jet.Length * 4, moldColors);
        }
        return held * Mathf.SmoothStep(Impact + Travel, PourSeconds, time);
    }

    private void JetAt(float time, float end, float last, float held) {
        if (time >= last) {
            vertices.AsSpan(0, Jet.Length).Fill(WorldView.To3(MoldCenter, Bed));
            return;
        }
        // Each drop retains the moving lip's position and direction at the instant it left.
        float youngest = time - end * PourSeconds;
        float oldest = time - Start * PourSeconds;
        if (HitMold) {
            // The ladle is still tipping. Later drops have a shorter fall to the mold.
            float low = youngest, high = oldest;
            for (int i = 0; i < 8; i++) {
                float age = (low + high) * .5f;
                if (age < Flight((time - age) / PourSeconds)) low = age;
                else high = age;
            }
            oldest = high;
        }
        for (int i = 0; i <= JetSteps; i++) {
            float age = Mathf.Lerp(youngest, oldest, i / (float)JetSteps);
            float tilt = Tilt((time - age) / PourSeconds);
            var at = LadlePivot + (Lip + Vector3.Back * (Speed * age)).Rotated(Vector3.Right, tilt)
                + Vector3.Down * (.5f * Gravity * age * age);
            at.Y = Mathf.Max(Bed, at.Y);
            float width = .044f * held / Mathf.Sqrt(1 + 6 * age);
            Ring(i, at, Vector3.Right * width, Vector3.Back * width);
        }
    }

    private void SurgeAt(float time, float last, float held) {
        // Let the bed fill on both sides of the impact. Lower the surface as the crest runs over the rim.
        float front = Mathf.Max(0, time - Impact);
        var tip = WorldView.To3(MoldCenter, Bed);
        int first = 0;
        while (Wave[first].Time < -front) first++;
        for (int i = 0; i < Wave.Length; i++) {
            var (arrival, at, across) = Wave[i];
            float reached = Mathf.SmoothStep(0, .07f, front - Mathf.Abs(arrival));
            if (i < first) at = Between(first - 1, -front);
            else if (front < arrival) at = Wave[i - 1].Time <= front ? Between(i - 1, front) : tip;
            tip = at;
            float depth = .045f, width = held * reached;
            if (Wave[i].At.Y == Bed) {
                float cooled = Mathf.SmoothStep(.21f, .69f, time - last - .24f * arrival);
                depth = Mathf.Lerp(.076f, .152f, Mathf.SmoothStep(-.2f, .38f, arrival)) * (1 - cooled);
                width *= 1 - .18f * cooled;
                Cool(i, cooled);
            } else {
                width *= Mathf.SmoothStep(0, .1f, last + arrival - time);
                // As the surge recedes its lower edge settles against the bed instead of hanging on the wall.
                float settled = Mathf.SmoothStep(.44f, .66f, time - last);
                if (Wave[i - 1].At.Y == Bed) at = at.Lerp(Wave[i - 1].At, settled);
                Cool(i, settled);
            }
            Ring(JetSteps + 1 + i, at, across * width, Vector3.Up * (depth * width));
        }
        // After clearing the rim the steel travels forward at constant speed while gravity pulls it down.
        var rim = Wave[^1];
        float head = Mathf.Clamp(front - rim.Time, 0, Fall);
        float tail = Mathf.Clamp(time - last - rim.Time, 0, Fall);
        for (int i = 1; i <= FallSteps; i++) {
            float age = Mathf.Lerp(tail, head, i / (float)FallSteps);
            var at = tip;
            if (front < rim.Time) {
                Ring(JetSteps + Wave.Length + i, tip, Vector3.Zero, Vector3.Zero);
                continue;
            }
            at.Z = Mathf.Lerp(at.Z, SpillCenter.Y, age / Fall);
            at.Y = Mathf.Max(0, at.Y - .5f * Gravity * age * age);
            float width = held * Mathf.SmoothStep(0, .07f, front - rim.Time - age)
                * Mathf.SmoothStep(0, .1f, last + rim.Time + age - time) / Mathf.Sqrt(1 + 5 * age);
            Ring(JetSteps + Wave.Length + i, at, rim.Across * width, Vector3.Up * (.045f * width));
        }

        static Vector3 Between(int i, float time) => Wave[i].At.Lerp(Wave[i + 1].At, Mathf.InverseLerp(Wave[i].Time, Wave[i + 1].Time, time));
    }

    // Only the metal left in the mold darkens. Each vertex stores four bytes of color.
    private void Cool(int section, float cooled) {
        for (int side = 0; side < 3; side++) {
            var color = Hot[side].Lerp(Cold, cooled);
            int offset = (section * 3 + side) * 4;
            moldColors[offset] = (byte)color.R8;
            moldColors[offset + 1] = (byte)color.G8;
            moldColors[offset + 2] = (byte)color.B8;
            moldColors[offset + 3] = 255;
        }
    }

    private void Ring(int ring, Vector3 center, Vector3 across, Vector3 depth) {
        vertices[3 * ring] = center - across;
        vertices[3 * ring + 1] = center + across;
        vertices[3 * ring + 2] = center + depth;
    }
}
