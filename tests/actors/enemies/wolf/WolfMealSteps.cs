using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class WolfMealSteps {
    /// <summary>The middle of the valley, well away from the dens' doors, where the bodies lie.</summary>
    public static readonly Vector2 Field = Terrain.Point(120, 0);
    /// <summary>Where the player waits, out of smell of any wolf at <see cref="Field"/>.</summary>
    public static readonly Vector2 FarAway = Terrain.Point(30, 0);

    /// <summary>
    /// A night with no den open and the player far away, after the player killed a worker on strike at each spot by day
    /// with a steel axe. Returns the bodies in the order of the spots.
    /// </summary>
    public static (World World, Thing[] Bodies) NightWithBodies(GameData data, params Vector2[] spots) {
        var world = EmptyWorld(data);
        Give(world, "steel_axe");
        var bodies = new Thing[spots.Length];
        for (int i = 0; i < spots.Length; i++) {
            var worker = AddWorkerOnStrike(world, spots[i]);
            worker.HealthLost = Worker.FullHealth - 1;
            world.Player = spots[i] + Vector2.Left * .8f;
            world.Attack(Vector2.Right);
            world.Tick(.7f);
            bodies[i] = world.ThingsOf(ThingKind.HumanCorpse).SingleOrDefault(t => t.HumanCorpse?.ActorId == worker.Id)
                ?? throw new System.InvalidOperationException($"the axe should have left the worker's body at {spots[i]}");
        }
        world.Player = FarAway;
        RunUntilNight(world);
        ShutDens(world);
        world.Firebugs.KeepIn();
        Require(bodies.All(body => world.Find(body.Id) == body), "the bodies should still lie where the workers fell at night");
        return (world, bodies);
    }

    /// <summary>Runs the world until the wolf eats, failing after ten seconds.</summary>
    public static void UntilEating(World world, Wolf wolf) {
        for (int i = 0; i < 100 && !(wolf.Mode == WolfMode.Eat && wolf.Feeding); i++) SafeTick(world, .1f);
        Require(wolf.Mode == WolfMode.Eat && wolf.Feeding, $"the wolf should be eating within ten seconds, not {wolf.Mode}");
    }
}
