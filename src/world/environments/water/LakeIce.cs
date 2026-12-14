using Godot;

namespace ChopChopMeow;

/// <summary>The winter lake surface and the holes in it. Each hole has a fixed center a step out from the bank.</summary>
public sealed class LakeIce {
    internal const int Sites = 64;
    internal const float HoleRadius = .51f, Reach = 2.5f;
    private const float Inset = .9f, AngleStep = Mathf.Tau / Sites;
    private readonly World world;

    internal LakeIce(World world) {
        this.world = world;
        world.SeasonChanged += OnSeasonChanged;
    }

    public bool Frozen => world.Season == Season.Winter;
    internal ulong OpenHoles => Frozen ? world.S.LakeIceHoles : 0;

    /// <summary>Whether this exact spot is open water in a hole in the winter ice.</summary>
    public bool IsOpenHole(Vector2 at) {
        if (OpenHoles == 0 || !at.IsFinite()) return false;
        int site = SiteAt(at);
        return Open(site) && at.DistanceSquaredTo(Center(site)) < HoleRadius * HoleRadius;
    }

    internal static int SiteAt(Vector2 at) => ((int)Mathf.Round((at - Terrain.Lake).Angle() / AngleStep) + Sites) % Sites;

    internal static Vector2 Center(int site) {
        float angle = site * AngleStep;
        return Terrain.Lake + Vector2.FromAngle(angle) * (Terrain.Shore(angle) - Inset);
    }

    internal static bool ValidSite(int site) => (uint)site < Sites;

    internal bool Open(int site) => ValidSite(site) && (OpenHoles & (1UL << site)) != 0;

    /// <summary>Opens an ice hole when the acting player reaches the shoreline site in winter.</summary>
    internal bool Break(int site) {
        if (!Frozen || world.Remote || !ValidSite(site) || Open(site) || world.Occupied || world.Sheltered != 0
            || !world.Sees(Center(site)) || world.Player.DistanceSquaredTo(Center(site)) > Reach * Reach) return false;
        world.S.LakeIceHoles |= 1UL << site;
        return true;
    }

    internal void Refreeze() {
        if (world.S.LakeIceHoles == 0) return;
        world.S.LakeIceHoles = 0;
        foreach (var player in world.Players) if (player.LakeIceGatherSite > 0) player.GatherClock = 0;
    }

    private void OnSeasonChanged(Season season) => Refreeze();
}
