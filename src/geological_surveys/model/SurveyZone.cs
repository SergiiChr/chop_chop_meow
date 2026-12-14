using Godot;

namespace ChopChopMeow;

/// <summary>One of four equal survey zones within a land claim. Its number is stable across saves.</summary>
public readonly record struct SurveyZone(LandClaim Claim, int Quarter) {
    internal const int PerClaim = 4;
    public int Id => Claim.Id * PerClaim + Quarter;
    public Rect2 Bounds {
        get {
            var half = Claim.Bounds.Size / 2;
            var offset = new Vector2(Quarter % 2 * half.X, Quarter / 2 * half.Y);
            return new Rect2(Claim.Bounds.Position + offset, half);
        }
    }

    public static SurveyZone? At(Vector2 point) {
        if (!point.IsFinite() || LandClaims.At(point) is not LandClaim claim) return null;
        var middle = claim.Bounds.GetCenter();
        return new SurveyZone(claim, (point.X < middle.X ? 0 : 1) + (point.Y < middle.Y ? 0 : 2));
    }

    internal static SurveyZone? Find(int id) {
        if (id < 0) return null;
        foreach (var claim in LandClaims.All) if (claim.Id == id / PerClaim) return new SurveyZone(claim, id % PerClaim);
        return null;
    }
}
