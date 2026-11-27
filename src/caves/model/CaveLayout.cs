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

    public float Length(int passage) => lengths[passage];

    public bool Contains(CaveLocation at) => (uint)at.Passage < lengths.Length
        && at.Metres >= 0 && at.Metres <= lengths[at.Passage];

    public Vector2 Direction(int path) {
        var a = nodes[passages[path].Start]; var b = nodes[passages[path].End];
        return new Vector2(b.X - a.X, b.Z - a.Z).Normalized();
    }

    /// <summary>Follows the guide of the current tunnel, choosing the passage the player points into at each junction.</summary>
    public CaveLocation Walk(CaveLocation at, Vector2 step) {
        float remaining = step.Length();
        if (remaining <= .00001f) return at;
        var direction = step / remaining;
        for (int turn = 0; turn <= passages.Length && remaining > .00001f; turn++) {
            int path = at.Passage;
            bool start = at.Metres == 0, end = at.Metres == lengths[path];
            float along = direction.Dot(Direction(path));
            if (start || end) {
                int node = start ? passages[path].Start : passages[path].End;
                float best = .12f;
                for (int i = 0; i < passages.Length; i++) {
                    bool fromStart = passages[i].Start == node, fromEnd = passages[i].End == node;
                    if (!fromStart && !fromEnd) continue;
                    float score = direction.Dot(Direction(i)) * (fromStart ? 1 : -1);
                    if (score <= best) continue;
                    best = score; path = i; along = best * (fromStart ? 1 : -1);
                }
                if (best <= .12f) return at;
                at = new(path, along > 0 ? 0 : lengths[path]);
            }
            if (MathF.Abs(along) < .12f) return at;
            float metres = Math.Clamp(at.Metres + remaining * along, 0, lengths[path]);
            remaining -= MathF.Abs((metres - at.Metres) / along);
            at = new(path, metres);
        }
        return at;
    }

    /// <summary>Metres along connected passages between two positions.</summary>
    public float Distance(CaveLocation from, CaveLocation to) {
        if (from.Passage == to.Passage) return MathF.Abs(from.Metres - to.Metres);
        var path = passages[to.Passage];
        return Math.Min(Distance(from, path.Start) + to.Metres, Distance(from, path.End) + lengths[to.Passage] - to.Metres);
    }

    public CaveLocation AtNode(int node) {
        for (int path = 0; path < passages.Length; path++) {
            if (passages[path].Start == node) return new(path, 0);
            if (passages[path].End == node) return new(path, lengths[path]);
        }
        throw new ArgumentException("A cave node needs an attached passage.", nameof(node));
    }

    /// <summary>Follows the shortest joined route instead of cutting across the rock at a crossing.</summary>
    public CaveLocation Towards(CaveLocation at, CaveLocation goal, float metres) {
        for (int turn = 0; metres > 0 && turn <= passages.Length; turn++) {
            if (at.Passage == goal.Passage) return at with { Metres = Mathf.MoveToward(at.Metres, goal.Metres, metres) };
            var path = passages[at.Passage];
            float left = at.Metres, right = lengths[at.Passage] - at.Metres;
            bool start = left + FromNode(path.Start) <= right + FromNode(path.End);
            int node = start ? path.Start : path.End;
            float toEnd = start ? left : right;
            if (metres <= toEnd) return at with { Metres = at.Metres + (start ? -metres : metres) };
            metres -= toEnd;
            bool found = false;
            float closest = FromNode(node);
            var route = passages[goal.Passage];
            if (route.Start == node || route.End == node)
                return new(goal.Passage, Mathf.MoveToward(route.Start == node ? 0 : lengths[goal.Passage], goal.Metres, metres));
            for (int next = 0; next < passages.Length; next++) {
                var edge = passages[next];
                if (edge.Start != node && edge.End != node) continue;
                bool forward = edge.Start == node;
                if (lengths[next] + FromNode(forward ? edge.End : edge.Start) > closest + .001f) continue;
                found = true;
                at = new(next, forward ? 0 : lengths[next]);
                break;
            }
            if (!found) return at;
        }
        return at;

        float FromNode(int node) {
            var path = passages[goal.Passage];
            return Math.Min(distances[node, path.Start] + goal.Metres,
                distances[node, path.End] + lengths[goal.Passage] - goal.Metres);
        }
    }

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
