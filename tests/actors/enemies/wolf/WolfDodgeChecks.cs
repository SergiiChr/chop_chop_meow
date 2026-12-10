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
        Test(CheckATurnWithinTheReactionTimeGetsClear, data);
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

    /// <summary>On a line without lag, the player has 0.45 seconds from seeing the snarl to turn.</summary>
    private static void CheckATurnWithinTheReactionTimeGetsClear(GameData data) {
        foreach (var plan in new[] { Plan.SprintAndTurn, Plan.JogAndTurn, Plan.StandAndStep })
            Require(Bites(data, plan, .45f, lagged: false) == 0, $"a turn 0.45 seconds after the wolf is seen to snarl should get clear without lag ({plan}), not be bitten in {Bites(data, plan, .45f, lagged: false)} of {Chases} chases");
    }

    private static void CheckATurnAsTheWolfLandsIsBitten(GameData data) {
        float late = WolfSnap.Windup + WolfSnap.Flight;
        foreach (var plan in new[] { Plan.SprintAndTurn, Plan.JogAndTurn, Plan.StandAndStep })
            Require(Bites(data, plan, late) == Chases, $"a turn as the wolf lands should be too late ({plan})");
    }
}
