using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The hero's face in the film: its eyes and brows, and a mouth that shuts in a line, tightens with worry and opens to eat.</summary>
internal sealed class HeroFace {
    private const float MouthRadius = .029f;
    private static readonly Vector3 MouthCenter = new(0, .073f, .104f);
    private readonly FilmFace expression;
    private readonly Node3D mouth;

    public HeroFace(ActorRig hero) {
        expression = new FilmFace(hero, ActorSkin.Player);
        mouth = Sphere(hero.Head, MouthRadius, MouthCenter, Mat(FilmFace.Ink, .61f), new Vector3(1, .12f, .31f), 16);
    }

    /// <summary>The visible front of the mouth in its current pose.</summary>
    public Vector3 MouthPosition => mouth.ToGlobal(Vector3.Back * MouthRadius);

    /// <summary>Openness of the eyes from shut to wide, gaze left or right, and the brows and mouth from anger to worry.</summary>
    public void Look(float open, float across = 0, float worry = 0) {
        expression.Look(open, across, worry);
        mouth.Position = MouthCenter;
        mouth.Scale = new Vector3(1 - .16f * worry, .11f + .18f * Mathf.Max(0, worry), .29f);
        mouth.RotationDegrees = Vector3.Back * (worry * 7);
    }

    /// <summary>Opens the mouth past its resting line while keeping it against the face.</summary>
    public void OpenMouth(float opening) {
        mouth.Position = MouthCenter + Vector3.Back * (.008f * opening);
        mouth.Scale = new Vector3(.94f, .11f + .78f * opening, .29f);
    }
}
