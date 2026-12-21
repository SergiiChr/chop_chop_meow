using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A den's guard after the player who came too near its den along the crawl (<see cref="Wolf.Target"/>): what it is
/// doing to them, and how the player fights it off.
/// </summary>
public sealed class CaveHunt {
    public CaveDenStage Stage { get; set; }
    /// <summary>Seconds in the current stage.</summary>
    public float StageAge { get; set; }
    /// <summary>Seconds into the player's kick or punch, or zero when they strike no blow.</summary>
    public float KickTime { get; set; }
    /// <summary>Seconds until the wolf can bite again.</summary>
    public float BiteTime { get; set; }
    /// <summary>Metres the wolf has dragged the player so far, which their struggle is drawn from.</summary>
    public float PullDistance { get; set; }
    /// <summary>Seconds until the next growl out of the den.</summary>
    public float WarningTime { get; set; }
    /// <summary>Metres the guard's body has surged forward of its feet in the bite it is making (<see cref="CaveDens.Lunge"/>).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public float Lunge { get; set; }
    /// <summary>Kicks and punches that have landed.</summary>
    public int Kicks { get; set; }
    /// <summary>
    /// Whether the player faces the wolf: they then punch it rather than kick back at it, and it takes them by the arm
    /// rather than the leg. It holds from the start of a blow to its end, and for as long as the wolf has them.
    /// </summary>
    public bool Front { get; set; }

    /// <summary>How far through their kick or punch the player is, from 0 to 1, or -1 when they strike no blow.</summary>
    [JsonIgnore] public float KickProgress => KickTime > 0 ? KickTime / CaveDens.KickSeconds : -1;
    /// <summary>How far out the player's kicking leg or punching fist is, from 0 to 1: out by a third of the blow and back by its end.</summary>
    [JsonIgnore]
    public float Blow => KickProgress is >= 0 and var progress
        ? Mathf.SmoothStep(.02f, .33f, progress) * (1 - Mathf.SmoothStep(.37f, .95f, progress)) : 0;
    /// <summary>How far out a player's kicking leg is, behind them, from 0 to 1.</summary>
    [JsonIgnore] public float Kick => Front ? 0 : Blow;
    /// <summary>How far out a player's fist is at a wolf in front of them, from 0 to 1.</summary>
    [JsonIgnore] public float Punch => Front ? Blow : 0;
    /// <summary>Whether the wolf is out of its den, to be seen.</summary>
    [JsonIgnore] public bool WolfOut => Stage is not (CaveDenStage.Approach or CaveDenStage.Home);
    /// <summary>Whether the player cannot move: in the middle of a kick or punch, or in the wolf's jaws.</summary>
    [JsonIgnore] public bool Held => KickTime > 0 || Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;

    internal void Change(CaveDenStage next) => (Stage, StageAge) = (next, 0);

    internal bool Valid => System.Enum.IsDefined(Stage) && float.IsFinite(StageAge) && StageAge >= 0
        && float.IsFinite(KickTime) && float.IsFinite(BiteTime) && float.IsFinite(PullDistance)
        && float.IsFinite(WarningTime) && float.IsFinite(Lunge) && Kicks is >= 0 and <= CaveDens.KicksToRepel;
}
