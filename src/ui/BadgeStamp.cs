using Godot;

namespace ChopChopMeow;

/// <summary>Brings a newly revealed toolbar badge into place, large and tilted at first, then flat with a small bounce.</summary>
internal sealed class BadgeStamp(Control badge) {
    private const float Seconds = .45f;
    private static readonly NodePath ScalePath = new("scale"), RotationPath = new("rotation_degrees"), AlphaPath = new("modulate:a");
    private Tween? tween;

    internal void SetVisible(bool visible, bool animate) {
        if (badge.Visible == visible) return;
        Restore(visible);
        if (!visible || !animate) return;

        badge.PivotOffset = badge.CustomMinimumSize / 2;
        badge.Modulate = new Color(badge.Modulate, 0);
        // The container lays out the badge as it appears, so each tween supplies its own starting value.
        tween = badge.CreateTween().SetParallel();
        tween.TweenProperty(badge, ScalePath, Vector2.One, Seconds).From(Vector2.One * 2.4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(badge, RotationPath, 0f, Seconds).From(-14f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(badge, AlphaPath, 1f, Seconds * .4f).From(0f);
    }

    /// <summary>Shows or hides a badge in its resting pose when opening an existing world.</summary>
    internal void Restore(bool visible) {
        tween?.Kill(); tween = null;
        badge.Scale = Vector2.One;
        badge.RotationDegrees = 0;
        badge.Modulate = new Color(badge.Modulate, 1);
        badge.Visible = visible;
    }
}
