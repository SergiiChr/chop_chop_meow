using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Projects the surveyed cave routes onto the valley map, with gaps where passages cross without joining.</summary>
internal sealed class CaveMapView {
    internal static readonly Color EntranceColor = new("ffe2a1"), DenColor = new("ffab82");
    private static readonly Color Tunnel = new("80e8bc"), Rim = new("14231e"), Junction = new("b4ffe0");
    private readonly Vector2[] ground, screen;
    private readonly int[] junctions;
    private readonly List<float>?[] crossings;

    public CaveMapView() {
        var layout = ValleyCaves.Layout;
        ground = new Vector2[layout.Nodes.Length];
        screen = new Vector2[ground.Length];
        for (int i = 0; i < ground.Length; i++) ground[i] = ValleyCaves.Ground(layout.Nodes[i]);
        var degree = new int[ground.Length];
        var passages = layout.Passages;
        crossings = new List<float>?[passages.Length];
        for (int i = 0; i < passages.Length; i++) {
            var a = passages[i];
            degree[a.Start]++;
            degree[a.End]++;
            for (int j = 0; j < i; j++) {
                var b = passages[j];
                if (a.Start == b.Start || a.Start == b.End || a.End == b.Start || a.End == b.End) continue;
                var from = ground[a.Start];
                var along = ground[a.End] - from;
                var cross = ground[b.End] - ground[b.Start];
                float sides = along.Cross(cross);
                if (Mathf.Abs(sides) < .001f) continue;
                var apart = ground[b.Start] - from;
                float onA = apart.Cross(cross) / sides, onB = apart.Cross(along) / sides;
                if (onA is <= 0 or >= 1 || onB is <= 0 or >= 1) continue;
                float aFloor = Mathf.Lerp(layout.Nodes[a.Start].Y, layout.Nodes[a.End].Y, onA);
                float bFloor = Mathf.Lerp(layout.Nodes[b.Start].Y, layout.Nodes[b.End].Y, onB);
                int underneath = aFloor < bFloor ? i : j;
                (crossings[underneath] ??= new List<float>()).Add(underneath == i ? onA : onB);
            }
        }
        foreach (var gap in crossings) gap?.Sort();
        var points = new List<int>();
        for (int i = 0; i < degree.Length; i++) if (degree[i] > 2) points.Add(i);
        junctions = points.ToArray();
    }

    public void Draw(CanvasItem canvas, Rect2 frame, Vector2 origin, Vector2 xAxis, Vector2 zAxis, bool review) {
        frame = frame.Grow(12);
        for (int i = 0; i < ground.Length; i++) screen[i] = Project(ground[i]);
        var passages = ValleyCaves.Layout.Passages;
        for (int rim = 1; rim >= 0; rim--) {
            for (int i = 0; i < passages.Length; i++) {
                if (i == ValleyCaves.EntryPassage) continue;
                var passage = passages[i];
                var a = screen[passage.Start]; var b = screen[passage.End];
                if (!Touches(frame, a, b)) continue;
                var color = rim == 1 ? Rim : passage.Height == CaveHeight.BentOver ? EntranceColor : Tunnel;
                float width = rim == 1 ? 8 : 4;
                if (crossings[i] is not { } gaps) { canvas.DrawLine(a, b, color, width, true); continue; }
                float at = 0, halfGap = Math.Min(.42f, 5.5f / a.DistanceTo(b));
                foreach (float crossing in gaps) {
                    float cut = Mathf.Clamp(crossing - halfGap, 0, 1);
                    if (cut > at) canvas.DrawLine(a.Lerp(b, at), a.Lerp(b, cut), color, width, true);
                    at = Math.Max(at, Mathf.Clamp(crossing + halfGap, 0, 1));
                }
                if (at < 1) canvas.DrawLine(a.Lerp(b, at), b, color, width, true);
            }
        }
        foreach (int node in junctions) Marker(screen[node], Junction, 3.5f);
        Mouth(ValleyCaves.EntryMouth, EntranceColor);
        foreach (var den in ValleyCaves.DenMouths) Mouth(den, DenColor);
        if (review) {
            Marker(screen[ValleyCaves.Campfire], EntranceColor, 5);
            Marker(screen[ValleyCaves.Diary], EntranceColor, 5);
            Marker(screen[ValleyCaves.FarSide], EntranceColor, 5);
        }

        Vector2 Project(Vector2 pos) => origin + xAxis * pos.X + zAxis * pos.Y;
        void Mouth(CaveMouth mouth, Color color) {
            var front = Project(mouth.Surface); var back = screen[mouth.Inside];
            if (Touches(frame, front, back)) {
                canvas.DrawLine(front, back, Rim, 6, true);
                canvas.DrawDashedLine(front, back, color, 3, 4, true);
            }
            Marker(front, color, 5);
        }
        void Marker(Vector2 point, Color color, float radius) {
            if (!frame.HasPoint(point)) return;
            canvas.DrawCircle(point, radius + 2, Rim, antialiased: true);
            canvas.DrawCircle(point, radius, color, antialiased: true);
        }
    }

    private static bool Touches(Rect2 frame, Vector2 a, Vector2 b) =>
        Math.Max(a.X, b.X) >= frame.Position.X && Math.Max(a.Y, b.Y) >= frame.Position.Y &&
        Math.Min(a.X, b.X) <= frame.End.X && Math.Min(a.Y, b.Y) <= frame.End.Y;
}
