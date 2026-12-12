using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Where a wolf checking a cabin's door stands at each moment of it, measured from the door point: in front of the door to
/// scratch, over at its free edge to pry, in the doorway to stare, and inside at the end of its launch.
/// The game puts the wolf there and the view draws it there (<see cref="DoorCheckView"/>).
/// </summary>
public static class DoorCheckPath {
    /// <summary>Where a wolf stands and how far it has turned to its left of facing straight into the door, in degrees.</summary>
    public readonly record struct Stand(Vector2 At, float Turn) {
        /// <summary>The way the wolf faces, and the way to its left.</summary>
        public Vector2 Ahead => new(-MathF.Sin(Mathf.DegToRad(Turn)), -MathF.Cos(Mathf.DegToRad(Turn)));
        public Vector2 Left => new(-MathF.Cos(Mathf.DegToRad(Turn)), MathF.Sin(Mathf.DegToRad(Turn)));
        /// <summary>A spot in the wolf's model, X to its left and Y ahead, measured from the door point.</summary>
        public Vector2 Out(Vector2 model) => At + Left * model.X + Ahead * model.Y;
        /// <summary>A spot measured from the door point, in the wolf's model.</summary>
        public Vector2 In(Vector2 spot) => new((spot - At).Dot(Left), (spot - At).Dot(Ahead));
        public static Stand Lerp(Stand a, Stand b, float t) => new(a.At.Lerp(b.At, t), Mathf.Lerp(a.Turn, b.Turn, t));
    }

    /// <summary>
    /// The wolf's stands: in front of the door's free half to scratch at it, turned to face the gap the door's free edge
    /// opens, further in along that line with its forepaws on the step and its shoulders between the door and the frame,
    /// and inside, where its launch ends.
    /// </summary>
    public static readonly Stand Front = new(new(DoorCheck.ScratchAside, -.01f), 0), Edge = new(new(.434f, .025f), 15), InDoorway = new(new(.32f, -.4f), 15), Inside = new(new(.2f, -.95f), 0);

    /// <summary>Seconds into a door check, counted from the first scratch, at which each stage starts.</summary>
    public const float PryAt = DoorCheck.ScratchSeconds, OpenAt = PryAt + DoorCheck.PrySeconds, StareAt = OpenAt + DoorCheck.OpenSeconds,
        LaunchAt = StareAt + DoorCheck.StareSeconds, End = LaunchAt + DoorCheck.LaunchSeconds;
    /// <summary>Seconds into a door check between which the wolf steps over to the door's edge, and steps round the door into the doorway.</summary>
    public const float ToEdgeFrom = 2.5f, ToEdgeBy = 3.35f, ToDoorwayFrom = OpenAt + .15f, ToDoorwayBy = StareAt - .2f;

    /// <summary>Seconds into a door check, counted from the first scratch.</summary>
    public static float Clock(DoorCheckStage stage, float time) => stage switch {
        DoorCheckStage.Scratching => Math.Min(time, PryAt),
        DoorCheckStage.Prying => PryAt + Math.Min(time, DoorCheck.PrySeconds),
        DoorCheckStage.Opening => OpenAt + Math.Min(time, DoorCheck.OpenSeconds),
        DoorCheckStage.Staring => StareAt + Math.Min(time, DoorCheck.StareSeconds),
        DoorCheckStage.Launching => LaunchAt + Math.Min(time, DoorCheck.LaunchSeconds),
        DoorCheckStage.TakingOut => End,
        _ => 0
    };

    /// <summary>The stands a wolf is between this far into a door check, and how far from the first to the second, 0 to 1.</summary>
    public static (Stand From, Stand To, float Along) Between(float clock) =>
        clock < ToEdgeFrom ? (Front, Front, 0)
        : clock < ToDoorwayFrom ? (Front, Edge, Math.Clamp((clock - ToEdgeFrom) / (ToEdgeBy - ToEdgeFrom), 0, 1))
        : clock < LaunchAt ? (Edge, InDoorway, Math.Clamp((clock - ToDoorwayFrom) / (ToDoorwayBy - ToDoorwayFrom), 0, 1))
        : (InDoorway, Inside, Math.Clamp((clock - LaunchAt) / DoorCheck.LaunchSeconds, 0, 1));

    /// <summary>Where a wolf stands this far into a door check.</summary>
    public static Stand StandAt(float clock) {
        var (from, to, along) = Between(clock);
        // Stepping between stands, the body eases off one and onto the other; launching, it flies at an even pace.
        return Stand.Lerp(from, to, clock < LaunchAt ? Mathf.SmoothStep(0, 1, along) : along);
    }

    /// <summary>
    /// Where a wolf stands this far into a door check at the cabin whose door point is <paramref name="door"/>, turned
    /// <paramref name="rotation"/>, and the way it faces as an angle on the ground.
    /// </summary>
    public static (Vector2 At, float Facing) Placement(Vector2 door, float clock, float rotation = 0) {
        var stand = StandAt(clock);
        return (door + stand.At.Rotated(rotation), stand.Ahead.Rotated(rotation).Angle());
    }
}
