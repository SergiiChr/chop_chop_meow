using ChopChopMeow;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Checks of wolves out on patrol smelling a player.</summary>
public static class WolfPatrolsChecks {
    public static void Run(GameData data) {
        Test(CheckAWolfTurnsToAPlayerItSmellsBeforeItHowls, data);
        Test(CheckMissedMealsBringPatrolsIntoDaylightAndTheSaveKeepsThatOpening, data);
    }

    /// <summary>A wolf walking straight away from a player it smells has half a turn to make, which takes it 1.3 seconds.</summary>
    private static void CheckAWolfTurnsToAPlayerItSmellsBeforeItHowls(GameData data) {
        var world = NightWorld(data);
        world.Player = Terrain.Point(120, 0);
        var smeller = PatrolWolf(world, new Wolf { Pos = world.Player + Terrain.Seaward * (data.SmellRadius - 5), Heading = Terrain.Seaward.Angle() });
        var called = PatrolWolf(world, new Wolf { Pos = smeller.Pos + Terrain.Seaward * 20, Heading = Terrain.Seaward.Angle() });
        var heard = Listen(world);
        SafeTick(world, .1f);
        var at = WolfSteps.Hips(smeller);
        Require(smeller.Target == world.Me.Id, "a wolf within smell of the player should take them as its prey");
        SafeTick(world, 1);
        Require(smeller.Howl == 0 && !heard.Contains("wolf_howl") && called.Mode == WolfMode.Patrol, $"a wolf facing away from the player it smells should turn to them in silence before it howls: heard {string.Join(", ", heard)}");
        float moved = WolfSteps.Hips(smeller).DistanceTo(at);
        Require(moved < .01f, $"a wolf turning to the player it smells should stand where it is, turning about its hips, not move them {moved:0.00} m");
        SafeTick(world, .4f);
        Require(smeller.Howl > 0 && heard.Contains("wolf_howl") && called.Mode == WolfMode.Called, "a wolf that has turned to the player it smells should howl, calling the wolves around");
        Require(smeller.Howl > smeller.HowlLength - .35f, $"the howl should start once the half turn is made, 1.3 s in, not {smeller.HowlLength - smeller.Howl:0.00} s before now");
    }

    private static void CheckMissedMealsBringPatrolsIntoDaylightAndTheSaveKeepsThatOpening(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Terrain.Point(125, 0);
        RunUntilDawn(world);
        Require(world.WolfPatrols.OpeningPhase == 16.75f / 24, "one missed meal should move the next opening to 22:45");
        RunUntilDawn(world);
        Require(world.WolfPatrols.OpeningPhase == 16.5f / 24, "two missed meals should move the next opening to 22:30");
        while (world.Day < 12) RunUntilDawn(world);
        float opening = 14.25f * data.HourSeconds;
        RunUntil(world, 11 * data.DaySeconds + opening - 1);
        KeepDeerInMountains(world);
        string saved = world.Serialize();
        RunUntilDawn(world);
        Require(world.WolfPatrols.OpeningPhase == 14f / 24, "the next missed meal should move the opening to 20:00");
        world.Deserialize(saved);

        SafeTick(world, .5f);
        Require(!world.Dusk && world.Wolves.Count == 0, "after loading, the first den should wait until 20:15");
        SafeTick(world, 1);
        Require(!world.Dusk && world.Wolves.Count == 1 && world.Wolves[0].Mode == WolfMode.Patrol,
            "after eleven missed meals the first wolf should leave its den and patrol in daylight at 20:15");
        var wolf = world.Wolves[0];
        var before = wolf.Pos;
        SafeTick(world, 1);
        Require(wolf.Pos != before, "a wolf that came out in daylight should walk its patrol");
    }
}
