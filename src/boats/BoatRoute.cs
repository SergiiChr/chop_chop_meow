using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Looks for a course a rowboat can actually row, including room to turn and back up.</summary>
internal sealed class BoatRoute {
    private const int Headings = 16, SearchLimit = 5000;
    private const float LegLength = .9f, HeadingStep = MathF.Tau / Headings;
    private readonly Stack<PoseAtSea> legs = new();

    internal readonly record struct PoseAtSea(Vector2 Position, float Heading);
    private readonly record struct SearchStep(PoseAtSea Pose, int Direction, int From, float Cost);

    internal bool Row(Boats boats, Thing boat, float dt) {
        while (legs.TryPeek(out var goal) && dt > 0) {
            var state = boat.Boat!;
            float distance = boat.Pos.DistanceTo(goal.Position);
            float angle = Mathf.AngleDifference(state.Heading, goal.Heading);
            bool backing = (goal.Position - boat.Pos).Dot(Vector2.FromAngle(state.Heading)) < 0;
            float speed = backing ? Boats.ReverseSpeed : Boats.ForwardSpeed;
            float seconds = Math.Max(distance / speed, Math.Abs(angle) / Boats.TurnRate);
            float step = Math.Min(dt, .05f);
            float share = seconds <= step ? 1 : step / seconds;
            var next = new PoseAtSea(boat.Pos.Lerp(goal.Position, share), state.Heading + angle * share);
            if (!boats.WorkerPassage(boat, new(boat.Pos, state.Heading), next)) return false;
            boat.Pos = next.Position;
            state.Heading = Mathf.Wrap(next.Heading, -MathF.PI, MathF.PI);
            state.Thrust = distance < .001f ? 0 : backing ? -1 : 1;
            state.Helm = Math.Abs(angle) < .001f ? 0 : Math.Sign(angle);
            state.Speed = state.Thrust * speed;
            state.TurnSpeed = state.Helm * Boats.TurnRate;
            if (share == 1) legs.Pop();
            dt -= step;
        }
        return true;
    }

    internal bool Arrived => legs.Count == 0;

    internal static BoatRoute? Find(Boats boats, Thing boat, Vector2 goal, float reach, float? berthHeading = null) {
        var start = new PoseAtSea(boat.Pos, boat.Boat!.Heading);
        var course = new List<SearchStep> { new(start, 0, -1, 0) };
        var next = new PriorityQueue<int, float>();
        var costs = new Dictionary<(Vector2I Point, int Direction), float> { [(Vector2I.Zero, 0)] = 0 };
        next.Enqueue(0, 0);
        for (int visited = 0; visited < SearchLimit && next.TryDequeue(out int i, out _); visited++) {
            var step = course[i];
            if (step.Cost > costs[Key(step.Pose, step.Direction)]) continue;
            if (step.Pose.Position.DistanceSquaredTo(goal) <= reach * reach && (berthHeading == null ||
                Math.Abs(Mathf.AngleDifference(step.Pose.Heading, berthHeading.Value)) <= HeadingStep ||
                Math.Abs(Mathf.AngleDifference(step.Pose.Heading, berthHeading.Value + MathF.PI)) <= HeadingStep)) {
                var route = new BoatRoute();
                for (; i != 0; i = course[i].From) route.legs.Push(course[i].Pose);
                return route;
            }
            var ahead = Vector2.FromAngle(step.Pose.Heading) * LegLength;
            Add(new(step.Pose.Position + ahead, step.Pose.Heading), step.Direction, LegLength / Boats.ForwardSpeed);
            Add(new(step.Pose.Position - ahead, step.Pose.Heading), step.Direction, LegLength / Boats.ReverseSpeed);
            Add(new(step.Pose.Position, step.Pose.Heading - HeadingStep), (step.Direction + Headings - 1) % Headings, HeadingStep / Boats.TurnRate);
            Add(new(step.Pose.Position, step.Pose.Heading + HeadingStep), (step.Direction + 1) % Headings, HeadingStep / Boats.TurnRate);

            void Add(PoseAtSea pose, int direction, float seconds) {
                var key = Key(pose, direction);
                float cost = step.Cost + seconds;
                if (costs.TryGetValue(key, out float oldCost) && oldCost <= cost || !boats.WorkerPassage(boat, step.Pose, pose)) return;
                costs[key] = cost;
                next.Enqueue(course.Count, cost + 1.6f * pose.Position.DistanceTo(goal) / Boats.ForwardSpeed);
                course.Add(new(pose, direction, i, cost));
            }
        }
        return null;

        (Vector2I, int) Key(PoseAtSea pose, int direction) => ((Vector2I)((pose.Position - start.Position) / .65f).Round(), direction);
    }
}
