using Godot;

namespace ChopChopMeow;

/// <summary>
/// Walks an idle player at a worker's pace to a station's free work spot while its page is open, it has a batch in progress or waiting, and its slots are in reach.
/// Input or someone taking the work spot stops the walk. It starts again once the spot is free and the player has been idle for <see cref="Delay"/>.
/// </summary>
internal sealed class WorkSpotPull(World world, SidePanel panel, InteractionApproach approach) {
    /// <summary>Seconds the player stays idle, with the station's page open and work there, before the walk starts or goes on.</summary>
    internal const float Delay = .5f;
    // Seconds the player has been idle while the station pulls them.
    private float idle;

    /// <summary>Starts, carries on or stops the walk for this frame, given whether the player is busy with input.</summary>
    internal void Tick(bool busy, float dt) {
        var spot = Spot();
        if (spot == null) approach.ForgetUnreached();
        if (approach.Slow && (busy || spot == null)) approach.Cancel();
        idle = busy || spot == null ? 0 : idle + dt;
        if (idle < Delay || approach.Active || spot is not (Thing station, Vector2 at) || approach.Unreached == at) return;
        approach.Start(station, at, false, _ => { }, null, slow: true);
    }

    /// <summary>The station whose page is open and the spot it pulls the player to, or null when it pulls nobody.</summary>
    private (Thing, Vector2)? Spot() {
        if (panel.Page != Page.Inspect || world.Find(panel.Selection.Thing) is not Thing station
            || station.Kind == ThingKind.SteamPress || !World.PlayersWork(station)
            || !world.Reaches(station) || world.WorkSpot(station, world.Selected(station)) is not Vector2 at
            || world.WorkSpotOccupied(station)) return null;
        // A player working the bellows of a glass furnace stays there.
        if (GlassBlowing.IsRecipe(station) && GlassBlowing.AtPump(world, station)) return null;
        return (station, at);
    }
}
