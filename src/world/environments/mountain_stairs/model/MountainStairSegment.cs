using System;
using Godot;

namespace ChopChopMeow;

public enum MountainStairStage { Marked, Carved, Built }

/// <summary>One set of treads between two level landings. Coordinates and heights are in metres.</summary>
public readonly record struct MountainStairSegment(Vector2 Base, float Rotation, float BaseHeight) {
    public const float TreadDepth = .36f, TreadRise = .22f, HalfWidth = 1.5f, LandingRadius = 1.8f;
    public const int Treads = 10;
    public const float Turn = Mathf.Pi / 4;
    internal const float FirstTread = 1.9f, LastTreadEnd = FirstTread + Treads * TreadDepth;
    internal const float LandingAlong = LastTreadEnd + 1.5f;
    private const float CutShoulder = 1.5f, CutBlend = 1.2f;
    internal const float CutFade = CutShoulder + CutBlend;
    internal const float CutReach = LandingAlong + LandingRadius + CutShoulder + CutBlend;
    public Vector2 Up => Vector2.FromAngle(Rotation);
    public Vector2 Landing => Base + Up * LandingAlong;
    public float LandingHeight => BaseHeight + Treads * TreadRise;

    internal static MountainStairSegment Of(Thing t) => new(t.Pos, t.Rotation, t.MountainStairBaseHeight);
    internal static bool ValidRotation(float rotation) => rotation >= 0 && rotation < 8 * Turn && rotation == MathF.Round(rotation / Turn) * Turn;

    private float Offset(Vector2 at, out float along) {
        var direction = Up;
        var delta = at - Base;
        along = delta.Dot(direction);
        return MathF.Abs(delta.Dot(direction.Orthogonal()));
    }

    /// <summary>Distance to the outside edge, negative inside the stairs or a landing.</summary>
    internal float EdgeDistance(Vector2 at, out float along) {
        float across = Offset(at, out along);
        float stairRun = Math.Max(across - HalfWidth, Math.Max(.65f - along, along - LandingAlong));
        float landings = Math.Min(at.DistanceTo(Base), at.DistanceTo(Landing)) - LandingRadius;
        return Math.Min(stairRun, landings);
    }

    internal float TreadHeight(float along) {
        int step = Math.Clamp(1 + (int)MathF.Floor((along - FirstTread) / TreadDepth), 0, Treads);
        return BaseHeight + step * TreadRise;
    }

    /// <summary>The coarse terrain is lowered below the masonry, with a continuous shoulder back into the rock.</summary>
    internal float CutHeight(Vector2 at, float rock) {
        float edge = EdgeDistance(at, out float along);
        if (edge >= CutFade) return rock;
        float rise = Math.Clamp((along - FirstTread - .45f) / (Treads * TreadDepth), 0, 1);
        float bed = Math.Max(0, BaseHeight + rise * (LandingHeight - BaseHeight) - .30f);
        float cut = Math.Min(rock, bed);
        return Mathf.Lerp(cut, rock, Mathf.SmoothStep(0, 1, (edge - CutShoulder) / CutBlend));
    }
}
