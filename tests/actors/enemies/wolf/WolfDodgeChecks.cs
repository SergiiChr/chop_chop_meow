using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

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

    /// <summary>What the player does with the keys.</summary>
    private enum Plan {
        /// <summary>Stands still.</summary>
        Stand,
        /// <summary>Jogs straight away from the wolf.</summary>
        JogOn,
        /// <summary>Sprints straight away from the wolf.</summary>
        SprintOn,
        /// <summary>Stands, and sprints aside a reaction time after seeing the wolf snarl.</summary>
        StandAndStep,
        /// <summary>Jogs straight away and turns 90 degrees a reaction time after seeing the wolf snarl.</summary>
        JogAndTurn,
        /// <summary>Sprints straight away and turns 90 degrees a reaction time after seeing the wolf snarl.</summary>
        SprintAndTurn,
    }

    /// <summary>How many chases each plan is played over, half of them with lag.</summary>
    private const int Chases = 12;
    /// <summary>The seconds a frame, a window's position report and a server's update take, as in <see cref="Net"/>.</summary>
    private const float Frame = 1 / 60f, Report = .05f, Update = 1 / 30f;
    /// <summary>Seconds a message takes each way in the chases with lag, as through the network check's relay.</summary>
    private const float Lag = .08f;

    /// <summary>How many of the chases end in a bite, for a player who reacts <paramref name="reaction"/> seconds after seeing the snarl.</summary>
    private static int Bites(GameData data, Plan plan, float reaction) {
        int bites = 0;
        for (int chase = 0; chase < Chases; chase++) if (Bitten(data, plan, reaction, chase % 2 * Lag, chase)) bites++;
        return bites;
    }

    /// <summary>
    /// One chase to the first bite: a wolf runs in from eight metres behind the player, who follows their plan.
    /// Reports and updates each take <paramref name="lag"/> seconds, give or take a quarter.
    /// </summary>
    private static bool Bitten(GameData data, Plan plan, float reaction, float lag, int seed) {
        var random = new Random(seed);
        var world = NightWorld(data);
        // The widest open ground of the empty map.
        var start = new Vector2(130, 150);
        world.Player = start;
        bool moves = plan is not (Plan.Stand or Plan.StandAndStep), reacts = plan is Plan.StandAndStep or Plan.JogAndTurn or Plan.SprintAndTurn;
        var away = Vector2.FromAngle(random.Next(8) * Mathf.Pi / 4);
        var wolf = PlaceWolf(world, new Wolf { Pos = start - away.Rotated(random.NextSingle() * .6f - .3f) * 8, Galloping = true });

        var window = start;
        var newest = start;
        var reports = new Queue<(float Due, Vector2 At, bool Sprinting)>();
        var updates = new Queue<(float Due, bool Snarled)>();
        world.PlaceBiteTarget = _ => world.MoveTo(newest);
        float reportIn = random.NextSingle() * Report, updateIn = random.NextSingle() * Update, turnIn = float.PositiveInfinity;
        var heading = moves ? away : Vector2.Zero;
        bool seen = false, snarled = false;
        var momentum = new Momentum();
        for (float time = 0; time < 6; time += Frame) {
            // The window: what the player sees, decides and walks.
            while (updates.Count > 0 && updates.Peek().Due <= time)
                if (updates.Dequeue().Snarled && !seen) { seen = true; turnIn = reaction; }
            if ((turnIn -= Frame) <= 0 && reacts) { heading = away.Rotated(Mathf.Pi / 2); turnIn = float.PositiveInfinity; }
            bool sprinting = heading != Vector2.Zero && plan is not (Plan.JogOn or Plan.JogAndTurn);
            window += momentum.Step(heading, Frame) * (data.MoveSpeed(sprinting) * Frame);
            Require(world.CanStand(window), "the chase should stay on open ground");
            if ((reportIn -= Frame) <= 0) { reportIn += Report; reports.Enqueue((time + Delay(random, lag), window, sprinting)); }

            // The server: glides its copy of the player to the newest report and runs the wolf.
            while (reports.Count > 0 && reports.Peek().Due <= time) {
                var report = reports.Dequeue();
                newest = report.At; world.Me.Sprinting = report.Sprinting;
            }
            Nourished(world);
            world.MoveTo(world.Player.Lerp(newest, 1 - MathF.Exp(-Frame * 12)));
            world.Tick(Frame);
            if (world.Health < 100) return true;
            bool active = WolfSnap.Active(wolf);
            if (snarled && !active) return false;
            snarled |= active;
            if ((updateIn -= Frame) <= 0) { updateIn += Update; updates.Enqueue((time + Delay(random, lag), active)); }
        }
        Require(false, $"the wolf should reach the player within six seconds ({plan})");
        return false;
    }

    private static float Delay(Random random, float lag) => lag * (.75f + .5f * random.NextSingle());
}
