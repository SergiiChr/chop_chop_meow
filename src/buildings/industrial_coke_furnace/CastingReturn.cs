using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>Two trips from the tray to the pan, then one tilt. Progress pauses during each walk.</summary>
internal static class CastingReturn {
    internal const float Lift = .125f, SecondPiece = 2 * Lift, Tilt = 2 * SecondPiece;
    internal const float Reach = .045f, PickupReach = .49f;
    internal static readonly Vector2 PanStand = new(-1.10f, .18f);

    internal static float PanStroke(float progress) => Mathf.Max(0, (progress - Tilt) / (1 - Tilt));
    internal static bool Carrying(float progress) => progress == Lift || progress == SecondPiece + Lift;
    internal static bool Walking(float progress) => Carrying(progress) || progress is SecondPiece or Tilt;

    internal static bool Approaching(Thing furnace, Vector2 destination) {
        if (furnace.Casting is not { Phase: CastingPhase.Defective or CastingPhase.Remelting } run) return false;
        if (destination == furnace.ToWorld(PanStand) || destination == run.SetDown?.Position) return true;
        var local = (destination - furnace.Pos).Rotated(-furnace.Rotation);
        return Mathf.Abs(local.Y - OutputCenter.Y - PickupReach) < .01f && Mathf.Abs(local.X) < .81f;
    }

    internal static Vector2 Stand(Thing furnace, int full) {
        float progress = furnace.Progress;
        if (progress >= Tilt) return furnace.ToWorld(RefillStand);
        if (progress % SecondPiece >= Lift) return furnace.ToWorld(PanStand);
        if (furnace.Casting is { SetDown: { } at }) return at.Position;
        float offset = .80f * furnace.Casting!.Value.Bars / full;
        return furnace.ToWorld(new Vector2(progress < SecondPiece ? -offset : offset, OutputCenter.Y + PickupReach));
    }

    internal static void Pause(World world, Thing furnace, CastingRun run) {
        float progress = furnace.Progress;
        if (PanStroke(progress) >= FirstBar) {
            // Both pieces are sliding. Finish the tilt without the operator.
            furnace.Casting = run with { OperatorId = 0, Worker = false };
            return;
        }
        var pickup = run.SetDown;
        if (Carrying(progress)) {
            Vector2? at = null;
            if (run.Worker) {
                foreach (var worker in world.Workers)
                    if (worker.Id == run.OperatorId) { at = worker.Pos; break; }
            } else at = world.PlayerById(run.OperatorId)?.Pos;
            if (at is Vector2 spot) pickup = new(spot.X, spot.Y);
        }
        // Once the operator has reached the pan, leave this piece there even during the placing stroke.
        furnace.Progress = progress > SecondPiece + Lift ? Tilt : progress > Lift ? SecondPiece : 0;
        furnace.Casting = new(CastingPhase.Defective, Bars: run.Bars, SetDown: pickup);
    }

    internal static void Advance(Thing furnace, float dt) {
        float progress = furnace.Progress;
        if (progress >= Tilt) {
            furnace.Progress += dt * (1 - Tilt) / RefillSeconds;
            return;
        }
        float next = (Mathf.Floor(progress / Lift) + 1) * Lift;
        furnace.Progress = Mathf.Min(next, progress + dt * Lift / 1.32f);
        if (Carrying(furnace.Progress)) furnace.Casting = furnace.Casting!.Value with { SetDown = null };
    }
}
