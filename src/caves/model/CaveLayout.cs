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
    private readonly Vector2[] directions;
    private readonly float[] groundLengths;
    private readonly CaveCutawayGeometry walkable;
    private readonly int? campfireChamber;
    internal CaveCutawayGeometry Geometry { get; }
    private const float Clearance = .22f, BoundaryEpsilon = .00015f;

    public CaveLayout(ReadOnlySpan<Vector3> nodes, ReadOnlySpan<CavePassage> passages, ReadOnlySpan<int> chambers = default,
            int? campfireChamber = null) {
        this.campfireChamber = campfireChamber;
        this.nodes = nodes.ToArray();
        this.passages = passages.ToArray();
        lengths = new float[passages.Length];
        directions = new Vector2[passages.Length];
        groundLengths = new float[passages.Length];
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
            var ground = ValleyCaves.Ground(nodes[passage.End] - nodes[passage.Start]);
            groundLengths[i] = ground.Length();
            if (groundLengths[i] <= .001f)
                throw new ArgumentException($"Passage {i} needs distinct ends on the ground.", nameof(passages));
            lengths[i] = length;
            directions[i] = ground / groundLengths[i];
            distances[passage.Start, passage.End] = distances[passage.End, passage.Start] = length;
        }
        // Compare the direct route with a route through each junction in turn.
        for (int via = 0; via < nodes.Length; via++)
            for (int from = 0; from < nodes.Length; from++)
                for (int to = 0; to < nodes.Length; to++)
                    distances[from, to] = Math.Min(distances[from, to], distances[from, via] + distances[via, to]);
        Geometry = new CaveCutawayGeometry(this, chambers, campfireChamber, 0);
        walkable = new CaveCutawayGeometry(this, chambers, campfireChamber, Clearance);
    }

    public ReadOnlySpan<Vector3> Nodes => nodes;
    public ReadOnlySpan<CavePassage> Passages => passages;

    public float Length(int passage) => lengths[passage];

    public bool Contains(CaveLocation at) {
        if ((uint)at.Passage >= lengths.Length || !float.IsFinite(at.Metres) || !float.IsFinite(at.Lateral)) return false;
        var passage = passages[at.Passage];
        if (at.Junction is int node && node != passage.Start && node != passage.End) return false;
        if (at.Junction is null && (at.Metres < 0 || at.Metres > lengths[at.Passage])) return false;
        return Inside(Edges(at.Passage, Junction(at)), ValleyCaves.Ground(Position(at)));
    }

    public Vector2 Direction(int passage) => directions[passage];
    private Vector2 Across(int passage) => new(-directions[passage].Y, directions[passage].X);

    /// <summary>Moves freely over the connected floor and slides against the walls.</summary>
    public CaveLocation Walk(CaveLocation at, Vector2 step) {
        if (!step.IsFinite() || step.LengthSquared() < BoundaryEpsilon * BoundaryEpsilon) return at;
        var from = ValleyCaves.Ground(Position(at));
        var to = Trace(at, from, step, out int path, out int? node);
        if (to == from) return at;
        var offset = to - ValleyCaves.Ground(nodes[passages[path].Start]);
        float metres = offset.Dot(directions[path]) * lengths[path] / groundLengths[path];
        return new(path, metres, offset.Dot(Across(path)), node);
    }

    private int? Junction(CaveLocation at) {
        if (at.Junction is int node) return node;
        var path = passages[at.Passage];
        var direction = directions[at.Passage];
        var centre = ValleyCaves.Ground(nodes[path.Start]);
        var sections = walkable.Sections(at.Passage);
        float from = (sections[0].Left - centre).Dot(direction);
        float to = (sections[^1].Left - centre).Dot(direction);
        float along = at.Metres * groundLengths[at.Passage] / lengths[at.Passage];
        return along < from ? path.Start : along > to ? path.End : null;
    }

    private ReadOnlySpan<CaveBoundaryEdge> Edges(int path, int? node) =>
        node is int index ? walkable.Boundary(index) : walkable.PassageBoundary(path);

    private Vector2 Trace(CaveLocation at, Vector2 position, Vector2 step, out int path, out int? node) {
        path = at.Passage;
        node = Junction(at);
        for (int turn = 0; turn < passages.Length * 2 + 8 && step.LengthSquared() > BoundaryEpsilon * BoundaryEpsilon; turn++) {
            float fraction = 1;
            var hit = default(CaveBoundaryEdge);
            bool found = false;
            foreach (var edge in Edges(path, node)) {
                var along = edge.To - edge.From;
                var outward = step.Cross(along);
                if (outward <= .0000001f) continue;
                float length = along.Length();
                float signed = along.Cross(position - edge.From);
                if (signed < -BoundaryEpsilon * length) continue;
                float t = Math.Max(0, signed / outward);
                if (t > fraction) continue;
                float onEdge = (position + step * t - edge.From).Dot(along) / (length * length);
                if (onEdge < -BoundaryEpsilon || onEdge > 1 + BoundaryEpsilon) continue;
                if (found && t >= fraction - BoundaryEpsilon && hit.Passage < 0) continue;
                fraction = t;
                hit = edge;
                found = true;
            }
            if (!found) return position + step;
            position += step * fraction;
            step *= 1 - fraction;
            if (hit.Passage < 0) {
                var tangent = (hit.To - hit.From).Normalized();
                position += new Vector2(-tangent.Y, tangent.X) * BoundaryEpsilon;
                step = tangent * step.Dot(tangent);
            } else if (node != null) {
                path = hit.Passage;
                node = null;
            } else {
                var pathStart = walkable.Sections(path)[0];
                node = hit.To == pathStart.Left ? passages[path].Start : passages[path].End;
            }
        }
        return position;
    }

    private static bool Inside(ReadOnlySpan<CaveBoundaryEdge> edges, Vector2 at) {
        bool inside = false;
        foreach (var edge in edges) {
            var segment = edge.To - edge.From;
            float t = Math.Clamp((at - edge.From).Dot(segment) / segment.LengthSquared(), 0, 1);
            if (at.DistanceSquaredTo(edge.From + segment * t) < 4 * BoundaryEpsilon * BoundaryEpsilon) return true;
            if ((edge.From.Y > at.Y) != (edge.To.Y > at.Y)
                && at.X < edge.From.X + (at.Y - edge.From.Y) * segment.X / segment.Y) inside = !inside;
        }
        return inside;
    }

    /// <summary>Metres along connected passages between two positions.</summary>
    public float Distance(CaveLocation from, CaveLocation to) {
        if (from.Passage == to.Passage) {
            float along = from.Metres - to.Metres;
            float across = from.Lateral - to.Lateral;
            return across == 0 ? MathF.Abs(along) : new Vector2(along, across).Length();
        }
        if (from.Junction != null && from.Junction == to.Junction)
            return Position(from).DistanceTo(Position(to));
        var path = passages[to.Passage];
        return Math.Min(Distance(from, path.Start) + ToEnd(to, start: true),
            Distance(from, path.End) + ToEnd(to, start: false));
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
        if (metres <= 0) return at;
        if (at.Passage == goal.Passage && (at.Lateral != 0 || goal.Lateral != 0))
            return Walk(at, (ValleyCaves.Ground(Position(goal)) - ValleyCaves.Ground(Position(at))).LimitLength(metres));
        for (int turn = 0; metres > 0 && turn <= passages.Length; turn++) {
            if (at.Passage == goal.Passage)
                return new(at.Passage, Mathf.MoveToward(at.Metres, CentreMetres(goal), metres));
            var path = passages[at.Passage];
            float left = CentreMetres(at), right = lengths[at.Passage] - left;
            float fromStart = FromNode(path.Start), fromEnd = FromNode(path.End);
            float viaStart = left + fromStart, viaEnd = right + fromEnd;
            if (!float.IsFinite(Math.Min(viaStart, viaEnd))) return at;
            // When both costs describe the same route, advance toward the end closer to the goal.
            const float routeTolerance = .001f;
            bool start = viaStart < viaEnd - routeTolerance
                || viaStart <= viaEnd + routeTolerance && fromStart <= fromEnd;
            int node = start ? path.Start : path.End;
            float toEnd = start ? left : right;
            if (metres <= toEnd) {
                if (at.Lateral != 0) {
                    var step = (ValleyCaves.Ground(nodes[node]) - ValleyCaves.Ground(Position(at))).LimitLength(metres);
                    return Walk(at, step);
                }
                return new(at.Passage, left + (start ? -metres : metres));
            }
            metres -= toEnd;
            bool found = false;
            float closest = FromNode(node);
            var route = passages[goal.Passage];
            if (route.Start == node || route.End == node)
                return new(goal.Passage, Mathf.MoveToward(route.Start == node ? 0 : lengths[goal.Passage], CentreMetres(goal), metres));
            for (int next = 0; next < passages.Length; next++) {
                var edge = passages[next];
                if (edge.Start != node && edge.End != node) continue;
                bool forward = edge.Start == node;
                if (lengths[next] + FromNode(forward ? edge.End : edge.Start) > closest + routeTolerance) continue;
                found = true;
                at = new(next, forward ? 0 : lengths[next]);
                break;
            }
            if (!found) return at;
        }
        return at;

        float FromNode(int node) {
            var path = passages[goal.Passage];
            return Math.Min(distances[node, path.Start] + ToEnd(goal, start: true),
                distances[node, path.End] + ToEnd(goal, start: false));
        }
    }

    public CaveHeight Height(CaveLocation location) {
        var path = passages[location.Passage];
        return campfireChamber is int chamber && (path.Start == chamber || path.End == chamber)
            && Junction(location) == chamber ? CaveHeight.FullHeight : path.Height;
    }

    public Vector3 Position(CaveLocation location) {
        var passage = passages[location.Passage];
        float centre = CentreMetres(location);
        var floor = nodes[passage.Start].Lerp(nodes[passage.End], centre / lengths[location.Passage]);
        var along = directions[location.Passage] * ((location.Metres - centre) * groundLengths[location.Passage] / lengths[location.Passage]);
        var shift = along + Across(location.Passage) * location.Lateral;
        return floor + new Vector3(shift.X, 0, shift.Y);
    }

    /// <summary>Metres to a node along the shortest connected route, or infinity when the passage cannot reach it.</summary>
    public float Distance(CaveLocation location, int node) {
        var passage = passages[location.Passage];
        return Math.Min(ToEnd(location, start: true) + distances[passage.Start, node],
            ToEnd(location, start: false) + distances[passage.End, node]);
    }

    private float CentreMetres(CaveLocation at) => Math.Clamp(at.Metres, 0, lengths[at.Passage]);

    private float ToEnd(CaveLocation at, bool start) {
        float end = start ? 0 : lengths[at.Passage];
        float along = MathF.Abs(at.Metres - end);
        return at.Lateral == 0 ? along : new Vector2(along, at.Lateral).Length();
    }

    public CaveDenRange Range(CaveLocation location, int denNode) => Distance(location, denNode) switch {
        <= ChaseDistance => CaveDenRange.Chase,
        <= GrowlDistance => CaveDenRange.Growling,
        _ => CaveDenRange.Outside,
    };
}
