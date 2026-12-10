using ChopChopMeow;
using static Checks;
using static WolfDodgeSteps;

/// <summary>
/// Checks for getting clear of a wolf's bite in a played game, where the player's window walks them and reports where
/// they stand, the server glides its copy toward the newest report, and the window learns of the wolf's snarl from the
/// server's updates.
/// </summary>
public static class WolfDodgeChecks {
    public static void Run(GameData data) {
        Test(CheckKeepingOnIsBitten, data);
        Test(CheckATurnAfterTheSnarlGetsClear, data);
        Test(CheckATurnAsTheWolfLandsIsBitten, data);
    }

    private static void CheckKeepingOnIsBitten(GameData data) {
        foreach (var plan in new[] { Plan.SprintOn, Plan.JogOn, Plan.Stand })
            Require(Bites(data, plan, 0) == Chases, $"a wolf should bite a player who keeps on as they were ({plan})");
    }

    private static void CheckATurnAfterTheSnarlGetsClear(GameData data) {
        foreach (var plan in new[] { Plan.SprintAndTurn, Plan.JogAndTurn, Plan.StandAndStep })
            Require(Bites(data, plan, .3f) == 0, $"a turn 0.3 seconds after the wolf is seen to snarl should get clear ({plan})");
    }

    private static void CheckATurnAsTheWolfLandsIsBitten(GameData data) {
        float late = WolfSnap.Windup + WolfSnap.Flight;
        foreach (var plan in new[] { Plan.SprintAndTurn, Plan.JogAndTurn, Plan.StandAndStep })
            Require(Bites(data, plan, late) == Chases, $"a turn as the wolf lands should be too late ({plan})");
    }
}
