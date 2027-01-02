using System;
using System.Runtime.InteropServices;
using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceShape;
using static ChopChopMeow.SteelFlow;

namespace ChopChopMeow;

/// <summary>Steel from the fixed tap falls into the middle of the mold. Only excess steel runs over the full beam.</summary>
internal sealed class MoldFlow {
    private const int JetSteps = 6, FallSteps = 5;
    private readonly ArrayMesh mesh = new();
    private readonly Vector3[] vertices = new Vector3[3 * (JetSteps + 1 + Rim.Length + FallSteps)];
    internal readonly MeshInstance3D Steel;
    internal ReadOnlySpan<Vector3> Jet => vertices.AsSpan(0, (JetSteps + 1) * 3);
    internal ReadOnlySpan<Vector3> Overflow => vertices.AsSpan(Jet.Length);
    internal bool HitMold { get; private set; }
    internal bool OverRim { get; private set; }
    internal bool HitGround { get; private set; }

    // The excess runs along the full top flange, around the last clamp and across the steel rim.
    private static readonly (float Time, Vector3 At, Vector3 Across)[] Rim = [
        (0, new(0, Top, 1.05f), Vector3.Back * .097f),
        (.10f, new(.32f, Top, 1.05f), Vector3.Back * .127f),
        (.21f, new(.65f, Top, 1.04f), Vector3.Back * .113f),
        (.30f, new(.85f, Top, 1.01f), new(.057f, 0, .092f)),
        (.36f, new(SpillCenter.X, .311f, .93f), Vector3.Right * .093f),
        (.41f, new(SpillCenter.X, .315f, .855f), Vector3.Right * .093f),
        (AlongRim, new(SpillCenter.X, Lip, .78f), Vector3.Right * .077f)
    ];
    private static readonly StandardMaterial3D HotSteel = new() {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };

    internal MoldFlow(Node3D body) {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        int rings = vertices.Length / 3;
        int[] indices = new int[(rings - 2) * 18];
        int index = 0;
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
        var colors = new Color[vertices.Length];
        Color[] hot = [new("ec681e"), new("ffa42a"), new("ffe383")];
        for (int i = 0; i < colors.Length; i += 3) hot.CopyTo(colors, i);
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: Mesh.ArrayFormat.FlagUseDynamicUpdate);
        Steel = ModelKit.Add(body, mesh, HotSteel, Vector3.Zero);
        Steel.CustomAabb = new Aabb(new(-.1f, 0, .45f), new(1.2f, 1, .8f));
        Steel.Hide();
    }

    /// <summary>The tap stops first, then the channel drains, then the last drop reaches the rising casting.</summary>
    internal float Update(float time, float close, float height, bool spill) {
        float duration = Flight(height);
        float last = close + ChannelTime;
        HitMold = time >= Impact;
        OverRim = spill && time >= Filled;
        HitGround = spill && time >= Ground;
        Steel.Visible = time > FirstDrop && time < last + duration + (spill ? Rim[^1].Time + Fall : 0);
        if (Steel.Visible) {
            float front = Mathf.Min(time - FirstDrop, duration), back = Mathf.Clamp(time - last, 0, front);
            for (int i = 0; i <= JetSteps; i++) {
                float age = Mathf.Lerp(back, front, i / (float)JetSteps);
                var at = Spout + new Vector3(0, -.5f * Gravity * age * age, .57f * age);
                float width = .048f * Width(time - age, FirstDrop, last) / Mathf.Sqrt(1 + 6 * age);
                Ring(i, at, Vector3.Right * width, Vector3.Back * width);
            }
            if (OverRim) RunOff(time, last + duration);
            else vertices.AsSpan(Jet.Length).Clear();
            mesh.SurfaceUpdateVertexRegion(0, 0, MemoryMarshal.AsBytes(vertices.AsSpan()));
        }
        return spill ? Mathf.SmoothStep(Ground, Ground + .50f, time) : 0;
    }

    private static float Width(float time, float start, float end) =>
        Mathf.SmoothStep(0, .08f, time - start) * Mathf.SmoothStep(0, .10f, end - time);

    private void RunOff(float time, float end) {
        var tip = Rim[0].At;
        float front = time - Filled;
        for (int i = 0; i < Rim.Length; i++) {
            var (arrival, at, across) = Rim[i];
            if (arrival > front) {
                var previous = Rim[i - 1];
                at = previous.Time > front ? tip : previous.At.Lerp(at, Mathf.InverseLerp(previous.Time, arrival, front));
            }
            tip = at;
            float width = Width(time - arrival, Filled, end);
            Ring(JetSteps + 1 + i, at, across * width, Vector3.Up * (.04f * width));
        }

        var rim = Rim[^1];
        float head = Mathf.Clamp(front - rim.Time, 0, Fall);
        float tail = Mathf.Clamp(time - end - rim.Time, 0, Fall);
        for (int i = 1; i <= FallSteps; i++) {
            float age = Mathf.Lerp(tail, head, i / (float)FallSteps);
            var at = tip;
            at.Z = Mathf.Lerp(at.Z, SpillCenter.Y, age / Fall);
            at.Y = Mathf.Max(0, at.Y - .5f * Gravity * age * age);
            float width = Width(time - rim.Time - age, Filled, end) / Mathf.Sqrt(1 + 5 * age);
            Ring(JetSteps + Rim.Length + i, at, rim.Across * width, Vector3.Up * (.041f * width));
        }
    }

    private void Ring(int ring, Vector3 center, Vector3 across, Vector3 depth) {
        vertices[3 * ring] = center - across;
        vertices[3 * ring + 1] = center + across;
        vertices[3 * ring + 2] = center + depth;
    }
}
