using Godot;

namespace ChopChopMeow;

/// <summary>
/// Wolves in <paramref name="world"/> eating the bodies of players and workers killed in combat.
/// A wolf that hunts nobody goes to the nearest body it smells, eats it and keeps an eye out: a living player it sees
/// is prey first. One that finds no spot left at the body goes back to patrolling.
/// A body feeds wolves for one in-game hour of eating in all and stays where it lies after that.
/// A wolf that was eating a body when it was finished is fed and goes back to its den for the night.
/// </summary>
public sealed class WolfMeals(World world) {
    /// <summary>How far from a body a wolf walking up to it heads for, and how near it from where it goes round to its feeding spot.</summary>
    private const float Seat = 1.1f, NearBody = 2.5f;

    /// <summary>Seconds of eating a body has left in it.</summary>
    internal float Left(Thing body) => world.Data.HourSeconds - body.Progress;

    /// <summary>Whether a body still feeds wolves: on the surface, with some of its hour of eating left.</summary>
    private bool Edible(Thing body) => body.CaveFloor == null && Left(body) > 0 && body.HumanCorpse?.ImpalePlaying(world.Time) != true;

    /// <summary>
    /// Every wolf hunting a player who just died goes to eat the nearest body it smells, which is usually theirs.
    /// One that smells no body goes back to patrolling.
    /// </summary>
    internal void Release(int player) {
        foreach (var wolf in world.S.Wolves) {
            // Wolves in the caves are the den's.
            if (wolf.Target != player || wolf.CaveFloor != null) continue;
            WolfPatrols.Patrol(wolf, wolf.Heading);
            Find(wolf);
        }
    }

    /// <summary>Sends a wolf that hunts nobody to the nearest body it smells that still feeds it, with a spot left round it to feed at; returns whether one did.</summary>
    internal bool Find(Wolf wolf) {
        Thing? nearest = null;
        float best = world.Data.SmellRadius * world.Data.SmellRadius;
        foreach (var body in world.ThingsOf(ThingKind.HumanCorpse)) {
            float distance = body.Pos.DistanceSquaredTo(wolf.Pos);
            if (distance > best || !Edible(body) || !world.WolfFeeding.RoomAt(wolf, body)) continue;
            nearest = body; best = distance;
        }
        if (nearest == null) return false;
        wolf.Mode = WolfMode.Eat; wolf.Meal = nearest.Id; wolf.Route.Clear();
        return true;
    }

    /// <summary>
    /// Moves a wolf that eats through this tick: it turns on a living player it sees, walks up to its body and eats it.
    /// Once the body is eaten, a wolf that was eating it goes home fed, and one still on its way looks for the next.
    /// </summary>
    internal void Tick(Wolf wolf, float step) {
        if (world.WolfPatrols.Smell(wolf, world.Data.WolfSightRange)) return;
        if (world.Find(wolf.Meal) is not { Kind: ThingKind.HumanCorpse } body || !Edible(body)) {
            if (wolf.Feeding) {
                WolfPatrols.GoHome(wolf);
                return;
            }
            WolfPatrols.Patrol(wolf, wolf.Heading);
            Find(wolf);
            return;
        }
        // It walks up to the body, then round it to a spot of its own, and faces back in there after a blow (WolfFeeding).
        var away = wolf.Pos - body.Pos;
        if (away.Length() > NearBody) {
            world.Travel(wolf, body.Pos + (away == Vector2.Zero ? Vector2.Right : away.Normalized()) * Seat, step, step);
            return;
        }
        // One that finds no spot left clear of the others goes back to patrolling.
        if (world.WolfFeeding.BodyOf(wolf) is not { } lying) return;
        if (world.WolfFeeding.TakeSpot(wolf, lying)) wolf.Feeding = WolfFeeding.Seat(wolf, lying, step);
        else WolfPatrols.Patrol(wolf, WolfFeeding.AwayFrom(lying, wolf.Pos));
    }

    /// <summary>Counts this tick's eating against each body a wolf eats, once however many share it.</summary>
    internal void Eat(float dt) {
        foreach (var body in world.ThingsOf(ThingKind.HumanCorpse)) {
            if (!Edible(body)) continue;
            foreach (var wolf in world.S.Wolves) {
                if (wolf.Mode != WolfMode.Eat || !wolf.Feeding || wolf.Meal != body.Id) continue;
                body.Progress = Mathf.Min(world.Data.HourSeconds, body.Progress + dt);
                break;
            }
        }
    }
}
