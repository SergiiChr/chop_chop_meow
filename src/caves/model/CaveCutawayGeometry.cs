using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

internal readonly record struct CaveSection(Vector2 Left, Vector2 Right);
internal readonly record struct CaveBoundaryEdge(Vector2 From, Vector2 To, int Passage, float FromHeight, float ToHeight);

/// <summary>The connected floor outlines and their openings, shared by the cave cutaway and movement.</summary>
internal sealed class CaveCutawayGeometry {
    internal const float CampfireChamberRadius = 5.1f;
    private const float RowLength = .35f;
    private readonly record struct Arm(int Passage, bool Starts, Vector2 Direction, float Angle, float Length);
    private readonly record struct Opening(CaveSection Section, float LeftSpread, float RightSpread);
    private readonly CaveSection[][] sections;
    private readonly CaveBoundaryEdge[][] junctions, passages;

    public CaveCutawayGeometry(CaveLayout layout, ReadOnlySpan<int> chambers, int? campfireChamber, float clearance) {
        sections = new CaveSection[layout.Passages.Length][];
        passages = new CaveBoundaryEdge[sections.Length][];
        junctions = new CaveBoundaryEdge[layout.Nodes.Length][];
        var arms = new List<Arm>[junctions.Length];
        for (int i = 0; i < arms.Length; i++) arms[i] = new List<Arm>(3);
        for (int i = 0; i < sections.Length; i++) {
            var path = layout.Passages[i];
            var delta = ValleyCaves.Ground(layout.Nodes[path.End] - layout.Nodes[path.Start]);
            var direction = delta.Normalized();
            arms[path.Start].Add(new(i, true, direction, direction.Angle(), delta.Length()));
            arms[path.End].Add(new(i, false, -direction, (-direction).Angle(), delta.Length()));
        }
        var starts = new Opening[sections.Length];
        var ends = new Opening[sections.Length];
        for (int i = 0; i < junctions.Length; i++)
            junctions[i] = Junction(layout, i, arms[i], chambers.Contains(i), i == campfireChamber, clearance, starts, ends);
        for (int i = 0; i < sections.Length; i++) {
            sections[i] = Strip(layout, i, starts[i], ends[i], clearance);
            passages[i] = Outline(sections[i], i);
        }
    }

    public ReadOnlySpan<CaveSection> Sections(int passage) => sections[passage];
    public ReadOnlySpan<CaveBoundaryEdge> Boundary(int node) => junctions[node];
    public ReadOnlySpan<CaveBoundaryEdge> PassageBoundary(int passage) => passages[passage];

    public static float Height(CaveHeight height) => height switch {
        CaveHeight.Crawling => .77f,
        CaveHeight.BentOver => 1.23f,
        _ => 2.12f,
    };

    private static float Width(CaveHeight height) => height switch {
        CaveHeight.Crawling => .44f,
        CaveHeight.BentOver => .82f,
        _ => .98f,
    };

    private static Vector2 Across(Vector2 direction) => new(-direction.Y, direction.X);
    private static float Gap(float from, float to) => Mathf.PosMod(to - from, Mathf.Tau);

    private static CaveBoundaryEdge[] Junction(CaveLayout layout, int node, List<Arm> arms, bool chamber,
            bool campfireChamber, float clearance, Opening[] starts, Opening[] ends) {
        var center = ValleyCaves.Ground(layout.Nodes[node]);
        arms.Sort(static (a, b) => a.Angle.CompareTo(b.Angle));
        float radius = campfireChamber ? CampfireChamberRadius : chamber ? 1.62f : arms.Count >= 3 ? 1.42f : .71f;
        foreach (var arm in arms) radius = Math.Min(radius, arm.Length * .36f);
        var openings = new CaveSection[arms.Count];
        for (int i = 0; i < arms.Count; i++) {
            var arm = arms[i];
            float leftSpread = float.PositiveInfinity, rightSpread = float.PositiveInfinity;
            if (arms.Count > 1) {
                float before = Gap(arms[(i + arms.Count - 1) % arms.Count].Angle, arm.Angle);
                float after = Gap(arm.Angle, arms[(i + 1) % arms.Count].Angle);
                float share = arms.Count >= 3 ? .40f : .47f;
                leftSpread = Mathf.Tan(Math.Min(1f, before * share));
                rightSpread = Mathf.Tan(Math.Min(1f, after * share));
            }
            float width = chamber ? 1.32f : Width(layout.Passages[arm.Passage].Height);
            float left = Math.Min(width, radius * leftSpread);
            float right = Math.Min(width, radius * rightSpread);
            var across = Across(arm.Direction);
            var at = center + radius * arm.Direction;
            var section = new CaveSection(at - across * Clear(left, clearance), at + across * Clear(right, clearance));
            openings[i] = section;
            if (arm.Starts) starts[arm.Passage] = new(section, leftSpread, rightSpread);
            else ends[arm.Passage] = new(new(section.Right, section.Left), rightSpread, leftSpread);
        }
        var edges = new List<CaveBoundaryEdge>();
        for (int i = 0; i < openings.Length; i++) {
            int next = (i + 1) % openings.Length;
            var opening = openings[i];
            float height = Height(layout.Passages[arms[i].Passage].Height);
            float nextHeight = Height(layout.Passages[arms[next].Passage].Height);
            edges.Add(new(opening.Left, opening.Right, arms[i].Passage, height, height));
            var a = opening.Right - center;
            var b = openings[next].Left - center;
            float from = a.Angle();
            float arc = Gap(from, b.Angle());
            bool shoulder = arms.Count >= 3 && arc < 1.1f;
            float nose = Math.Min(.37f, a.DistanceTo(b) * .67f);
            var fromControl = a - arms[i].Direction * nose;
            var toControl = b - arms[next].Direction * nose;
            float edgeLength = arc * Math.Max(a.Length(), b.Length());
            int rows = shoulder ? Math.Max(4, Mathf.CeilToInt((edgeLength + nose) / .16f))
                : Math.Max(1, Mathf.CeilToInt(edgeLength / RowLength));
            var last = opening.Right;
            for (int row = 1; row <= rows; row++) {
                float t = row / (float)rows;
                float angle = from + arc * t;
                float fade = Mathf.Sin(t * Mathf.Pi);
                float relief = .063f * Mathf.Sin(angle * 8.7f);
                if (campfireChamber) relief += .49f * Mathf.Sin(angle * 2 + .4f) + .22f * Mathf.Cos(angle * 5);
                float width = Mathf.Lerp(a.Length(), b.Length(), t) + (relief - clearance) * fade;
                var shape = shoulder
                    ? a.BezierInterpolate(fromControl, toControl, b, t)
                        - (a + b).Normalized() * clearance * Mathf.Sin(t * Mathf.Pi)
                    : Vector2.FromAngle(angle) * width;
                var point = row == rows ? openings[next].Left : center + shape;
                edges.Add(new(last, point, -1, WallHeight((row - 1f) / rows), WallHeight(t)));
                last = point;
            }

            float WallHeight(float t) => campfireChamber
                ? Mathf.Lerp(Height(CaveHeight.FullHeight), Mathf.Lerp(height, nextHeight, t),
                    1 - Mathf.SmoothStep(0, .14f, Math.Min(t, 1 - t)))
                : Mathf.Lerp(height, nextHeight, t);
        }
        return edges.ToArray();
    }

    private static CaveSection[] Strip(CaveLayout layout, int index, Opening start, Opening end, float clearance) {
        var path = layout.Passages[index];
        var origin = ValleyCaves.Ground(layout.Nodes[path.Start]);
        var next = ValleyCaves.Ground(layout.Nodes[path.End]);
        var direction = (next - origin).Normalized();
        var across = Across(direction);
        var a = start.Section;
        var b = end.Section;
        var first = (a.Left + a.Right) * .5f;
        var last = (b.Left + b.Right) * .5f;
        float length = (last - first).Dot(direction);
        int count = Math.Max(1, Mathf.CeilToInt(length / RowLength));
        float anchor = first.Dot(direction);
        var result = new CaveSection[count + 1];
        result[0] = a;
        result[count] = b;
        for (int row = 1; row < count; row++) {
            float t = row / (float)count;
            var left = a.Left.Lerp(b.Left, t);
            var right = a.Right.Lerp(b.Right, t);
            var center = (left + right) * .5f;
            float weight = Mathf.SmoothStep(0, .36f, t) * (1 - Mathf.SmoothStep(.64f, 1, t));
            float phase = anchor + t * length;
            float width = Clear(Width(path.Height) + .065f * Mathf.Sin(phase * 4.82f), clearance);
            var wobble = across * (.053f * Mathf.Sin(phase * 5.48f));
            float from = (center - origin).Dot(direction), to = (next - center).Dot(direction);
            var axis = origin + direction * from;
            result[row] = new(Limit(left.Lerp(center - across * width + wobble, weight), -across,
                    start.LeftSpread, end.LeftSpread, axis, from, to),
                Limit(right.Lerp(center + across * width + wobble, weight), across,
                    start.RightSpread, end.RightSpread, axis, from, to));
        }
        return result;

        Vector2 Limit(Vector2 wall, Vector2 outward, float startSpread, float endSpread, Vector2 axis,
                float from, float to) {
            float limit = Clear(Math.Min(startSpread * from, endSpread * to), clearance);
            return axis + outward * Math.Clamp((wall - axis).Dot(outward), .003f, limit);
        }
    }

    private static float Clear(float width, float clearance) =>
        Math.Max(.003f, width - Math.Min(clearance, .55f * width));

    private static CaveBoundaryEdge[] Outline(CaveSection[] strip, int passage) {
        int last = strip.Length - 1;
        var edges = new CaveBoundaryEdge[strip.Length * 2];
        for (int i = 0; i < last; i++) {
            edges[i] = new(strip[i].Left, strip[i + 1].Left, -1, 0, 0);
            edges[last + 1 + i] = new(strip[last - i].Right, strip[last - i - 1].Right, -1, 0, 0);
        }
        edges[last] = new(strip[last].Left, strip[last].Right, passage, 0, 0);
        edges[^1] = new(strip[0].Right, strip[0].Left, passage, 0, 0);
        return edges;
    }
}
