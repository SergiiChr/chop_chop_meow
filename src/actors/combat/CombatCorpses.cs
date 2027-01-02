using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Leaves bodies distinct from recovery boxes until a day has passed since the death.
/// A body's <see cref="Thing.Progress"/> is the seconds wolves have spent eating it (<see cref="WolfMeals"/>).
/// </summary>
internal sealed class CombatCorpses(World world) {
    /// <summary>How far up from the feet of a crushed body, past where it falls to, the trunk lies across it.</summary>
    private const float PinnedAt = Knockdown.FallHips - Knockdown.KnockDownSlide + .25f;
    internal Thing Leave(PlayerState victim, Vector2 at, Vector2 fallToward, float visibleAfter = 0,
        HumanCorpseStart start = HumanCorpseStart.Standing, Wound wound = Wound.None, int impalingStag = 0) =>
        Leave(at, victim.CaveFloor,
            new HumanCorpse(HumanCorpseKind.Player, victim.Shirt, fallToward.Angle(), world.Time, visibleAfter, start, victim.Id, wound, impalingStag));

    internal Thing Leave(Worker victim, Vector2 fallToward, Wound wound = Wound.None) {
        var kind = victim == world.GeologicalSurveys.Visit.Geologist ? HumanCorpseKind.Geologist : HumanCorpseKind.Worker;
        if (kind == HumanCorpseKind.Geologist && world.GeologicalSurveys.Visit.Escape is { PinYaw: not null } escape)
            return Leave(victim.Pos, null, new HumanCorpse(kind, 0, (-escape.Toward).Angle(), world.Time,
                Start: HumanCorpseStart.Prone, ActorId: victim.Id, Wound: wound));
        var start = victim.WorkState is WorkerWorkState.Resting or WorkerWorkState.Perching
            ? HumanCorpseStart.Seated : HumanCorpseStart.Standing;
        return Leave(victim.Pos, null,
            new HumanCorpse(kind, 0, fallToward.Angle(), world.Time, Start: start, ActorId: victim.Id, Wound: wound));
    }

    /// <summary>Leaves the courier of a cart a tree killed.</summary>
    internal Thing Leave(TradeOrder order, Vector2 fallToward, Wound wound) =>
        Leave(order.Pos, null, new HumanCorpse(HumanCorpseKind.Courier, 0, fallToward.Angle(), world.Time, Wound: wound));

    private static Vector3 Flat(Vector2 at) => new(at.X, 0, at.Y);

    private Thing Leave(Vector2 at, float? floor, HumanCorpse body) {
        // A body under a trunk lies across it, so its head and legs show on either side.
        if (body.Wound == Wound.Crushed) body = body with { FallYaw = body.FallYaw + MathF.PI / 2 };
        var corpse = world.Add(ThingKind.HumanCorpse, at);
        corpse.HumanCorpse = body;
        corpse.CaveFloor = floor;
        return corpse;
    }

    /// <summary>
    /// Where a human body lands from where they died, clear of the recovery box at its feet: the first of a few places
    /// that hold it up, as the offset from where they died and the change of height, or nothing where none does.
    /// The wolves that eat it stand round it there (<see cref="WolfFeeding"/>), and the view draws it there.
    /// </summary>
    internal Vector3 Landing(Thing corpse, float fallYaw) {
        // A trunk pins the body by the middle where it stood.
        if (corpse.HumanCorpse is { Wound: Wound.Crushed }) return Flat(-Vector2.FromAngle(fallYaw) * PinnedAt);
        if (corpse.HumanCorpse is { Kind: HumanCorpseKind.Geologist, Start: HumanCorpseStart.Prone }) return Vector3.Zero;
        float floor = corpse.CaveFloor ?? world.WalkingHeight(corpse.Pos);
        var away = Vector2.FromAngle(fallYaw);
        var across = away.Orthogonal();
        if ((corpse.Id & 1) != 0) across = -across;
        ReadOnlySpan<Vector2> options = corpse.HumanCorpse is { ImpalingStag: > 0 } ? [away * 1.8f, away * 1.42f, away * 1.08f] : [
            away * .63f + across * .68f,
            away * .63f - across * .68f,
            away * 1.08f
        ];
        foreach (var offset in options) {
            var hips = corpse.Pos + offset + away * (Knockdown.FallHips - Knockdown.KnockDownSlide);
            if (!OnFloor(hips, out float height) || !OnFloor(hips + away * .74f, out _) ||
                !OnFloor(hips - away * .65f, out _) || !OnFloor(hips + across * .27f, out _) ||
                !OnFloor(hips - across * .27f, out _)) continue;
            return new Vector3(offset.X, height - floor, offset.Y);
        }
        return Vector3.Zero;

        bool OnFloor(Vector2 at, out float height) {
            const float acceptableStep = .12f;
            if (corpse.CaveFloor != null) {
                bool room = ValleyCaves.Map.Stand(at, floor, out var spot);
                height = spot.Floor;
                return room && Math.Abs(height - floor) <= acceptableStep;
            }
            height = world.WalkingHeight(at);
            return Math.Abs(height - floor) <= acceptableStep && world.CanStand(at);
        }
    }

    internal void Tick() {
        var corpses = world.ThingsOf(ThingKind.HumanCorpse);
        float now = world.Time, day = world.Data.DaySeconds;
        for (int i = corpses.Count - 1; i >= 0; --i) {
            var corpse = corpses[i];
            if (corpse.HumanCorpse is not HumanCorpse body) continue;
            if (body.ImpalingStag > 0 && corpse.Inventory.Count > 0 && !body.ImpalePlaying(now)) {
                var box = world.Add(ThingKind.Grave, BesideBody(corpse, body.FallYaw));
                box.HumanCorpseId = corpse.Id;
                (box.Inventory, corpse.Inventory) = (corpse.Inventory, box.Inventory);
            }
            if (now - body.DiedAt >= day) world.S.Things.Remove(corpse);
        }
    }

    /// <summary>Try either side of the landed player, then beyond the boots or head when space is tight.</summary>
    private Vector2 BesideBody(Thing corpse, float yaw) {
        var offset = Landing(corpse, yaw);
        var at = corpse.Pos + new Vector2(offset.X, offset.Z);
        var away = Vector2.FromAngle(yaw);
        var knees = at - away * .30f;
        var side = away.Orthogonal() * .82f;
        float floor = world.WalkingHeight(corpse.Pos) + offset.Y;
        ReadOnlySpan<Vector2> spots = [knees - side, knees + side, at - away * 1.12f, at + away * 1.30f];
        foreach (var spot in spots)
            if (world.CanStandDry(spot) && Math.Abs(world.WalkingHeight(spot) - floor) <= .12f) return spot;
        return offset == Vector3.Zero ? at : at - away * .53f;
    }

    internal static bool Valid(Thing thing, float now, float day, float hour) {
        if (thing.Kind != ThingKind.HumanCorpse)
            return thing.HumanCorpse == null && (thing.HumanCorpseId == 0 || thing.Kind == ThingKind.Grave && thing.HumanCorpseId > 0);
        if (thing.HumanCorpse is not HumanCorpse body || !thing.Pos.IsFinite() || thing.Inventory.Count != 0 && !body.ImpalePlaying(now)
            || thing.HumanCorpseId != 0 || !ValidPose(body, now, day) || thing.Progress < 0 || thing.Progress > hour) return false;
        if (body.ImpalingStag != 0 && (body.ImpalingStag < 0 || body.ImpalingStag > DeerHabitat.RouteCount ||
            body.Kind != HumanCorpseKind.Player || thing.CaveFloor != null || body.VisibleAfter != 0 || body.Wound != Wound.None)) return false;
        return body.Kind switch {
            HumanCorpseKind.Player => body.Shirt is >= 0 and < 4,
            HumanCorpseKind.Worker or HumanCorpseKind.Geologist or HumanCorpseKind.Courier => body.Shirt == 0 && body.VisibleAfter == 0 && thing.CaveFloor == null && body.Wound != Wound.BothHands,
            _ => false
        };
    }

    private static bool ValidPose(HumanCorpse body, float now, float day) =>
        float.IsFinite(body.FallYaw) && body.DiedAt >= 0 && body.DiedAt <= now && now - body.DiedAt < day
        && body.VisibleAfter >= 0 && body.VisibleAfter < day && body.ActorId >= 0 && Enum.IsDefined(body.Start) && Enum.IsDefined(body.Wound);
}
