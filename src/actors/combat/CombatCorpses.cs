using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Leaves bodies distinct from recovery boxes until a day has passed since the death.
/// A body's <see cref="Thing.Progress"/> is the seconds wolves have spent eating it (<see cref="WolfMeals"/>).
/// </summary>
internal sealed class CombatCorpses(World world) {
    internal Thing Leave(PlayerState victim, Vector2 at, Vector2 fallToward, float visibleAfter = 0,
        HumanCorpseStart start = HumanCorpseStart.Standing, Wound wound = Wound.None) =>
        Leave(at, victim.CaveFloor,
            new HumanCorpse(HumanCorpseKind.Player, victim.Shirt, fallToward.Angle(), world.Time, visibleAfter, start, victim.Id, wound));

    internal Thing Leave(Worker victim, Vector2 fallToward, Wound wound = Wound.None) {
        var start = victim.WorkState is WorkerWorkState.Resting or WorkerWorkState.Perching
            ? HumanCorpseStart.Seated : HumanCorpseStart.Standing;
        return Leave(victim.Pos, null,
            new HumanCorpse(HumanCorpseKind.Worker, 0, fallToward.Angle(), world.Time, Start: start, ActorId: victim.Id, Wound: wound));
    }

    private Thing Leave(Vector2 at, float? floor, HumanCorpse body) {
        var corpse = world.Add(ThingKind.HumanCorpse, at);
        corpse.HumanCorpse = body;
        corpse.CaveFloor = floor;
        return corpse;
    }

    internal void Tick() {
        var corpses = world.ThingsOf(ThingKind.HumanCorpse);
        float now = world.Time, day = world.Data.DaySeconds;
        for (int i = corpses.Count - 1; i >= 0; --i) {
            var corpse = corpses[i];
            if (corpse.HumanCorpse is HumanCorpse body && now - body.DiedAt >= day) world.S.Things.Remove(corpse);
        }
    }

    internal static bool Valid(Thing thing, float now, float day, float hour) {
        if (thing.Kind != ThingKind.HumanCorpse)
            return thing.HumanCorpse == null && (thing.HumanCorpseId == 0 || thing.Kind == ThingKind.Grave && thing.HumanCorpseId > 0);
        if (thing.HumanCorpse is not HumanCorpse body || !thing.Pos.IsFinite() || thing.Inventory.Count != 0
            || thing.HumanCorpseId != 0 || !ValidPose(body, now, day) || thing.Progress < 0 || thing.Progress > hour) return false;
        return body.Kind switch {
            HumanCorpseKind.Player => body.Shirt is >= 0 and < 4,
            HumanCorpseKind.Worker => body.Shirt == 0 && body.VisibleAfter == 0 && thing.CaveFloor == null && body.Wound != Wound.BothHands,
            _ => false
        };
    }

    private static bool ValidPose(HumanCorpse body, float now, float day) =>
        float.IsFinite(body.FallYaw) && body.DiedAt >= 0 && body.DiedAt <= now && now - body.DiedAt < day
        && body.VisibleAfter >= 0 && body.VisibleAfter < day && body.ActorId >= 0 && Enum.IsDefined(body.Start) && Enum.IsDefined(body.Wound);
}
