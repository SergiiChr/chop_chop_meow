using System;
using Godot;

namespace ChopChopMeow;

public enum MountainStairStage { Marked, Carved, Built, Supplied }

/// <summary>A hillside stair segment in metres, with its lower edge turned to meet the preceding tread.</summary>
public readonly record struct MountainStairSegment(Vector2 Base, float Rotation, float BaseHeight, int Bend = 0) {
    public const float Length = 7, Rise = 2.2f, HalfWidth = 1.2f;
    public const int Treads = 16, HeadingCount = 24;
    public const float Turn = Mathf.Tau / HeadingCount;
    internal const int MaxBend = 3;
    internal const float TreadDepth = Length / Treads;
    internal const float TreadRise = Rise / Treads;
    private const int TurningTreads = 5;
    internal const float BendLength = TreadDepth * TurningTreads;
    private const float CutShoulder = .38f;
    private const float SummitFade = 3.4f;
    internal const float CutReach = Length + HalfWidth + SummitFade;
    // Spread the deeper cuts over several ground samples so a diagonal bank slopes evenly.
    internal float CutFade => VolcanoCrater.OnFace(Landing) ? SummitFade : 1.22f;
    public Vector2 Up => Vector2.FromAngle(Rotation);
    public Vector2 Landing => Base + Up * Length;
    public float LandingHeight => BaseHeight + Rise;

    internal static MountainStairSegment Of(Thing t) => new(t.Pos, t.Rotation, t.MountainStairBaseHeight, t.MountainStairBend);
    internal static bool ValidRotation(float rotation) => rotation >= 0 && rotation <= (HeadingCount - 1) * Turn && rotation == MathF.Round(rotation / Turn) * Turn;

    private Vector2 StartSide => Vector2.Down.Rotated(Bend * Turn);

    internal Vector2 LocalPoint(float along, float across) =>
        new Vector2(along, 0) + StartSide.Lerp(Vector2.Down, Math.Clamp(along / BendLength, 0, 1)) * across;

    internal Vector2 At(float along, float across = 0) => Base + LocalPoint(along, across).Rotated(Rotation);

    private Vector2 Local(Vector2 at) => (at - Base).Rotated(-Rotation);

    /// <summary>Distance to the outer edge of the treads, negative inside.</summary>
    internal float EdgeDistance(Vector2 at) {
        var p = Local(at);
        float across = MathF.Abs(p.Y) - HalfWidth;
        if (Bend == 0 || p.X >= BendLength) return Math.Max(across, Math.Max(-p.X, p.X - Length));

        var right = StartSide * HalfWidth;
        var near = new Vector2(BendLength, -HalfWidth);
        var far = new Vector2(BendLength, HalfWidth);
        return Math.Max(Side(p, -right, right), Math.Max(Side(p, right, far), Side(p, near, -right)));
    }

    private static float Side(Vector2 p, Vector2 a, Vector2 b) => (b - a).Normalized().Cross(p - a);

    internal int TreadAt(Vector2 at) {
        var p = Local(at);
        if (Bend != 0 && p.X < BendLength) {
            for (int tread = 1; tread < TurningTreads; tread++) {
                float along = tread * TreadDepth;
                if ((p - new Vector2(along, 0)).Cross(LocalPoint(along, HalfWidth) - new Vector2(along, 0)) < 0) return tread - 1;
            }
            return TurningTreads - 1;
        }
        return Math.Clamp((int)MathF.Floor(p.X / TreadDepth), 0, Treads - 1);
    }

    internal float TreadHeight(Vector2 at) => BaseHeight + (TreadAt(at) + 1) * TreadRise;

    /// <summary>Trims rock just under the treads and tapers back to the surface beside them.</summary>
    internal float CutHeight(Vector2 at, float rock) {
        float edge = EdgeDistance(at);
        float fade = CutFade;
        if (edge >= fade) return rock;
        float along = Math.Clamp(Local(at).X, 0, Length);
        float bed = Math.Max(0, BaseHeight + along / Length * (LandingHeight - BaseHeight) - .19f);
        return Mathf.Lerp(Math.Min(rock, bed), rock, Mathf.SmoothStep(CutShoulder, fade, edge));
    }
}
