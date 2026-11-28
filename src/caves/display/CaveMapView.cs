using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The caves drawn flat, as on the underground layer of the map: every passage at its width, coloured by how a player
/// has to move under its ceiling, the way in, and each wolf den with the crawl that ends behind it.
/// </summary>
internal sealed class CaveMapView {
    private static readonly Color Passage = new("80e8bc"), Low = new("ffe2a1"), Crawl = new("ffab82"), Rim = new("14231e");
    private static readonly Color Entrance = new("ffe2a1"), Den = new("ffab82");

    /// <summary>A stretch of one passage under one height of ceiling.</summary>
    private readonly record struct Stretch(Vector2[] Ground, Vector2[] Screen, CaveStance Stance, float Width, float Depth);
    private readonly Stretch[] stretches;
    private readonly bool[] inFrame;

    public CaveMapView() {
        var found = new List<Stretch>();
        foreach (var tunnel in ValleyCaves.Map.Tunnels) {
            var bends = tunnel.Bends;
            int from = 0;
            for (int i = 1; i <= bends.Length; i++) {
                var stance = CaveTunnel.StanceUnder(bends[from].Ceiling);
                if (i < bends.Length && CaveTunnel.StanceUnder(bends[i].Ceiling) == stance) continue;
                // A stretch runs on to the first bend of the next, so the two join.
                int to = Math.Min(i, bends.Length - 1);
                var ground = new Vector2[to - from + 1];
                float width = 0, depth = float.MaxValue;
                for (int n = from; n <= to; n++) {
                    ground[n - from] = ValleyCaves.Ground(bends[n].Floor);
                    width += bends[n].HalfWidth * 2 / ground.Length;
                    depth = Math.Min(depth, bends[n].Floor.Y);
                }
                if (ground.Length > 1) found.Add(new Stretch(ground, new Vector2[ground.Length], stance, width, depth));
                from = i;
            }
        }
        // The lowest first, so a passage crossing over another is drawn across it.
        found.Sort((a, b) => a.Depth.CompareTo(b.Depth));
        stretches = found.ToArray();
        inFrame = new bool[stretches.Length];
    }

    /// <summary>The colour a passage is drawn in for each way of moving along it.</summary>
    public static Color Colour(CaveStance stance) => stance switch { CaveStance.Crawling => Crawl, CaveStance.Bent => Low, _ => Passage };

    /// <summary>Draws the caves on a canvas, given where the world's origin and its two ground axes fall on the screen.</summary>
    public void Draw(CanvasItem canvas, Rect2 frame, Vector2 origin, Vector2 xAxis, Vector2 zAxis) {
        frame = frame.Grow(40);
        float metre = (xAxis.Length() + zAxis.Length()) / 2;
        // Every rim first, so no stretch's rim cuts across the next stretch of the same passage.
        for (int n = 0; n < stretches.Length; n++) {
            var stretch = stretches[n];
            inFrame[n] = false;
            for (int i = 0; i < stretch.Ground.Length; i++) {
                stretch.Screen[i] = Project(stretch.Ground[i]);
                inFrame[n] |= frame.HasPoint(stretch.Screen[i]);
            }
            if (inFrame[n]) canvas.DrawPolyline(stretch.Screen, Rim, Math.Max(3, stretch.Width * metre) + 4, true);
        }
        for (int n = 0; n < stretches.Length; n++)
            if (inFrame[n]) canvas.DrawPolyline(stretches[n].Screen, Colour(stretches[n].Stance), Math.Max(3, stretches[n].Width * metre), true);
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
