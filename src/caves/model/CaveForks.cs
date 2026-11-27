using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Fans the approaches at forks and eases each approach back into its surveyed route.</summary>
internal static class CaveForks {
    private const float Spread = 56 * Mathf.Pi / 180;
    private static readonly float[] CurveWeights = [1, .82f, .37f];

    public static void Shape(List<Vector3> nodes, List<CavePassage> passages,
        int entry, int toCampfire, int toLowerValley, int toInland, int campfireChamber) {
        var neighbours = new List<int>[nodes.Count];
        for (int i = 0; i < neighbours.Length; i++) neighbours[i] = new List<int>(4);
        foreach (var passage in passages) {
            neighbours[passage.Start].Add(passage.End);
            neighbours[passage.End].Add(passage.Start);
        }

        // Viewed from X1, one way continues ahead and the other two curve out on either side.
        var opening = passages[ValleyCaves.EntryPassage];
        float inwards = Heading(opening.Start, entry);
        Curve(entry, passages[toCampfire].End, inwards);
        Curve(entry, passages[toLowerValley].End, inwards - Mathf.DegToRad(62));
        Curve(entry, passages[toInland].End, inwards + Mathf.DegToRad(54));
        for (int node = 0; node < nodes.Count; node++)
            if (node != entry && neighbours[node].Count >= 3) SpreadExits(node);

        Vector2 Ground(int node) => ValleyCaves.Ground(nodes[node]);
        float Heading(int from, int to) => (Ground(to) - Ground(from)).Angle();

        void SpreadExits(int centre) {
            var ring = neighbours[centre].ConvertAll(next => (Next: next, Angle: Mathf.PosMod(Heading(centre, next), Mathf.Tau)));
            ring.Sort(static (a, b) => a.Angle.CompareTo(b.Angle));
            var angles = ring.ConvertAll(exit => exit.Angle);
            for (int pass = 0; pass < 24; pass++) {
                bool settled = true;
                for (int i = 0; i < angles.Count; i++) {
                    int next = (i + 1) % angles.Count;
                    float gap = angles[next] - angles[i] + (next == 0 ? Mathf.Tau : 0);
                    if (gap >= Spread - .001f) continue;
                    float shift = (Spread - gap) / 2;
                    angles[i] -= shift;
                    angles[next] += shift;
                    settled = false;
                }
                if (settled) break;
            }
            for (int i = 0; i < ring.Count; i++)
                if (MathF.Abs(ring[i].Angle - angles[i]) > .006f) Curve(centre, ring[i].Next, angles[i]);
        }

        void Curve(int from, int next, float angle) {
            var old = Ground(next) - Ground(from);
            var offset = Vector2.FromAngle(angle) * old.Length() - old;
            foreach (float weight in CurveWeights) {
                var links = neighbours[next];
                // Surveyed destinations and junctions stay put. Only intermediate points move.
                if (links.Count != 2 || next == campfireChamber) break;
                nodes[next] += new Vector3(offset.X, 0, offset.Y) * weight;
                (from, next) = (next, links[0] == from ? links[1] : links[0]);
            }
        }
    }
}
