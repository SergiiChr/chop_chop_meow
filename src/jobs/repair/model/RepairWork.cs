using System;

namespace ChopChopMeow;

/// <summary>Work left on a repairable target. Zero means it is ready for use.</summary>
public sealed class RepairWork {
    public float SecondsLeft { get; set; }

    internal bool Valid => float.IsFinite(SecondsLeft) && SecondsLeft >= 0;
    internal bool Needed => SecondsLeft > 0;

    internal void Advance(float dt) => SecondsLeft = Math.Max(0, SecondsLeft - dt);
}
