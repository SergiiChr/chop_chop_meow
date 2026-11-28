using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The caves drawn over the valley on the underground layer: every passage at its width, the way in, and each wolf
/// den with the crawl that ends behind it.
/// </summary>
internal sealed class CaveMapView {
    private static readonly Color Passage = new("80e8bc"), Low = new("ffe2a1"), Crawl = new("ffab82"), Rim = new("14231e");
    private static readonly Color Entrance = new("ffe2a1"), Den = new("ffab82");
    private readonly int[] order;
    private readonly Vector2[][] ground, screen;

    public CaveMapView() {
        var tunnels = ValleyCaves.Map.Tunnels;
        ground = new Vector2[tunnels.Length][];
        screen = new Vector2[tunnels.Length][];
        var depth = new float[tunnels.Length];
        order = new int[tunnels.Length];
        for (int t = 0; t < tunnels.Length; t++) {
            var bends = tunnels[t].Bends;
            // Every other bend is fine enough for a line a few pixels wide.
            int count = (bends.Length + 1) / 2 + 1;
            ground[t] = new Vector2[count];
            screen[t] = new Vector2[count];
            for (int i = 0; i < count; i++) {
                var bend = bends[Math.Min(i * 2, bends.Length - 1)];
                ground[t][i] = ValleyCaves.Ground(bend.Floor);
                depth[t] = Math.Min(depth[t], bend.Floor.Y);
            }
            order[t] = t;
        }
        // The lowest first, so a passage crossing over another is drawn across it.
        Array.Sort(depth, order);
    }

    /// <summary>Draws the caves on a canvas, given where the world's origin and its two ground axes fall on the screen.</summary>
    public void Draw(CanvasItem canvas, Rect2 frame, Vector2 origin, Vector2 xAxis, Vector2 zAxis) {
        frame = frame.Grow(40);
        var tunnels = ValleyCaves.Map.Tunnels;
        float metre = (xAxis.Length() + zAxis.Length()) / 2;
        foreach (int t in order) {
            var tunnel = tunnels[t];
            bool seen = false;
            for (int i = 0; i < ground[t].Length; i++) {
                screen[t][i] = Project(ground[t][i]);
                seen |= frame.HasPoint(screen[t][i]);
            }
            if (!seen) continue;
            float width = Math.Max(3, tunnel.Bends[tunnel.Bends.Length / 2].HalfWidth * 2 * metre);
            var color = tunnel.Stance switch { CaveStance.Crawling => Crawl, CaveStance.Bent => Low, _ => Passage };
            canvas.DrawPolyline(screen[t], Rim, width + 4, true);
            canvas.DrawPolyline(screen[t], color, width, true);
        }
        Marker(Project(ValleyCaves.Entrance), Entrance);
        for (int den = 0; den < WolfPatrols.Dens.Length; den++) {
            var mouth = Project(WolfPatrols.Dens[den].Mouth);
            var end = Project(ValleyCaves.Ground(ValleyCaves.Map.Places[ValleyCaves.DenEnds[den]]));
            if (frame.HasPoint(mouth) || frame.HasPoint(end)) canvas.DrawDashedLine(mouth, end, Den, 3, 4, true);
            Marker(mouth, Den);
        }

        Vector2 Project(Vector2 at) => origin + xAxis * at.X + zAxis * at.Y;
        void Marker(Vector2 point, Color color) {
            if (!frame.HasPoint(point)) return;
            canvas.DrawCircle(point, 7, Rim, antialiased: true);
            canvas.DrawCircle(point, 5, color, antialiased: true);
        }
    }
}
