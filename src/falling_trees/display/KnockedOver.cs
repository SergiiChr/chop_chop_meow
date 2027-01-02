using System;
using Godot;

namespace ChopChopMeow;

/// <summary>An animal thrown onto its side by falling branches, which lies there and gets back up.</summary>
internal static class KnockedOver {
    private const float FallsIn = .32f;

    /// <summary>How far over it is so many seconds after it was struck, from standing at zero to lying on its side at one.</summary>
    internal static float Share(float since) {
        float fall = Mathf.Clamp(since / FallsIn, 0, 1);
        return fall * fall * (1 - Mathf.SmoothStep(Shove.GetUp, Shove.KnockdownSeconds, since));
    }

    /// <summary>Tips a posed model onto its side, its flank on the ground.</summary>
    /// <param name="flank">How far its flank is from the middle of its body.</param>
    internal static void Tip(Node3D model, float share, float flank) {
        float angle = Mathf.Pi * .5f * share;
        var root = model.Transform;
        root.Basis *= new Basis(Vector3.Back, angle);
        root.Origin += Vector3.Up * (flank * MathF.Sin(angle));
        model.Transform = root;
    }
}
