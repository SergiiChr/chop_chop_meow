using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The caves' passages in three dimensions, joined only at nodes they share.</summary>
public sealed class CaveLayout {
    /// <summary>Metres of tunnel left when a wolf starts growling, and when it comes out of the den.</summary>
    public const float GrowlDistance = 6, ChaseDistance = 4;

    private readonly Vector3[] nodes;
    private readonly CavePassage[] passages;
    private readonly float[] lengths;
    private readonly float[,] distances;

    public CaveLayout(ReadOnlySpan<Vector3> nodes, ReadOnlySpan<CavePassage> passages) {
        this.nodes = nodes.ToArray();
        this.passages = passages.ToArray();
        lengths = new float[passages.Length];
        distances = new float[nodes.Length, nodes.Length];
        for (int from = 0; from < nodes.Length; from++)
            for (int to = 0; to < nodes.Length; to++)
                distances[from, to] = from == to ? 0 : float.PositiveInfinity;
        for (int i = 0; i < passages.Length; i++) {
            var passage = passages[i];
            if ((uint)passage.Start >= (uint)nodes.Length || (uint)passage.End >= (uint)nodes.Length)
                throw new ArgumentException($"Passage {i} has an end outside the cave layout.", nameof(passages));
            float length = nodes[passage.Start].DistanceTo(nodes[passage.End]);
            if (!float.IsFinite(length) || length <= 0)
                throw new ArgumentException($"Passage {i} needs two distinct, finite ends.", nameof(passages));
            lengths[i] = length;
            distances[passage.Start, passage.End] = distances[passage.End, passage.Start] = length;
        }
        // Compare the direct route with a route through each junction in turn.
        for (int via = 0; via < nodes.Length; via++)
            for (int from = 0; from < nodes.Length; from++)
                for (int to = 0; to < nodes.Length; to++)
                    distances[from, to] = Math.Min(distances[from, to], distances[from, via] + distances[via, to]);
    }

    public ReadOnlySpan<Vector3> Nodes => nodes;
    public ReadOnlySpan<CavePassage> Passages => passages;

    public CaveHeight Height(CaveLocation location) => passages[location.Passage].Height;

    public Vector3 Position(CaveLocation location) {
        var passage = passages[location.Passage];
        return nodes[passage.Start].Lerp(nodes[passage.End], location.Metres / lengths[location.Passage]);
    }

    /// <summary>Metres to a node along the shortest connected route, or infinity when the passage cannot reach it.</summary>
    public float Distance(CaveLocation location, int node) {
        var passage = passages[location.Passage];
        return Math.Min(location.Metres + distances[passage.Start, node],
            lengths[location.Passage] - location.Metres + distances[passage.End, node]);
    }

    public CaveDenRange Range(CaveLocation location, int denNode) => Distance(location, denNode) switch {
        <= ChaseDistance => CaveDenRange.Chase,
        <= GrowlDistance => CaveDenRange.Growling,
        _ => CaveDenRange.Outside,
    };
}
