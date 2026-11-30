using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A den's wolf and the player who came too near its den along the crawl: where the wolf is and what it is doing.</summary>
public sealed class CaveHunt {
    /// <summary>Which of the valley's dens the wolf is from.</summary>
    public int Den { get; set; }
    public CaveDenStage Stage { get; set; }
    public float WolfX { get; set; }
    public float WolfY { get; set; }
    /// <summary>Seconds in the current stage.</summary>
    public float StageAge { get; set; }
    public float Health { get; set; }
    /// <summary>Seconds the wolf still reels from a kick or a blow.</summary>
    public float Stagger { get; set; }
    /// <summary>Seconds into the player's kick or punch, or zero when they strike no blow.</summary>
    public float KickTime { get; set; }
    /// <summary>Seconds until the wolf can bite again.</summary>
    public float BiteTime { get; set; }
    /// <summary>Metres the wolf has dragged the player so far, which their struggle is drawn from.</summary>
    public float PullDistance { get; set; }
    /// <summary>Seconds until the next growl out of the den.</summary>
    public float WarningTime { get; set; }
    /// <summary>Kicks and punches that have landed.</summary>
    public int Kicks { get; set; }
    /// <summary>
    /// Whether the player faces the wolf: they then punch it rather than kick back at it, and it takes them by the arm
    /// rather than the leg. It holds from the start of a blow to its end, and for as long as the wolf has them.
    /// </summary>
    public bool Front { get; set; }

    [JsonIgnore] public Vector2 Wolf { get => new(WolfX, WolfY); set => (WolfX, WolfY) = (value.X, value.Y); }
    /// <summary>How far through their kick or punch the player is, from 0 to 1, or -1 when they strike no blow.</summary>
    [JsonIgnore] public float KickProgress => KickTime > 0 ? KickTime / CaveDens.KickSeconds : -1;
    /// <summary>Whether the wolf is out of its den, to be seen.</summary>
    [JsonIgnore] public bool WolfOut => Stage is not (CaveDenStage.Approach or CaveDenStage.Home);
    /// <summary>Whether the player cannot move: in the middle of a kick or punch, or in the wolf's jaws.</summary>
    [JsonIgnore] public bool Held => KickTime > 0 || Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;

    internal void Change(CaveDenStage next) => (Stage, StageAge) = (next, 0);

    internal bool Valid => (uint)Den < (uint)WolfPatrols.Dens.Length && Enum.IsDefined(Stage) && Wolf.IsFinite()
        && float.IsFinite(StageAge) && StageAge >= 0 && float.IsFinite(Health) && float.IsFinite(Stagger)
        && float.IsFinite(KickTime) && float.IsFinite(BiteTime) && float.IsFinite(PullDistance)
        && float.IsFinite(WarningTime) && Kicks is >= 0 and <= CaveDens.KicksToRepel;
}
