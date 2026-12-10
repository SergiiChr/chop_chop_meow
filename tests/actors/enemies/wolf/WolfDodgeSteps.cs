using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>
/// Steps that play a chase as a played game has it: the player's window walks them and reports where they stand, the
/// server glides its copy toward the newest report, and the window learns of the wolf's snarl from the server's updates.
/// </summary>
internal static class WolfDodgeSteps {
    /// <summary>What the player does with the keys.</summary>
    public enum Plan {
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
    public const int Chases = 12;
    /// <summary>The seconds a frame, a window's position report and a server's update take, as in <see cref="Net"/>.</summary>
    private const float Frame = 1 / 60f, Report = Net.InputInterval, Update = Net.SnapshotInterval;
    /// <summary>Seconds a message takes each way in the chases with lag, as through the network check's relay.</summary>
    private const float Lag = .08f;

    /// <summary>
    /// How many of the chases end in a bite, for a player who reacts <paramref name="reaction"/> seconds after seeing the
    /// snarl. Half of them are played with lag, or none when <paramref name="lagged"/> is false.
    /// </summary>
    public static int Bites(GameData data, Plan plan, float reaction, bool lagged = true) {
        int bites = 0;
        for (int chase = 0; chase < Chases; chase++) if (Bitten(data, plan, reaction, lagged ? chase % 2 * Lag : 0, chase)) bites++;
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
            window += momentum.Advance(heading, Frame) * (data.MoveSpeed(sprinting) * Frame);
            Require(world.CanStand(window), "the chase should stay on open ground");
            if ((reportIn -= Frame) <= 0) { reportIn += Report; reports.Enqueue((time + Delay(random, lag), window, sprinting)); }

            // The server: glides its copy of the player to the newest report and runs the wolf.
            while (reports.Count > 0 && reports.Peek().Due <= time) {
                var report = reports.Dequeue();
                newest = report.At; world.Me.Sprinting = report.Sprinting;
            }
            Nourished(world);
            world.MoveTo(Net.Glide(world.Player, newest, Frame));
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

    /// <summary>The seconds one message takes on a line with <paramref name="lag"/>: a quarter less to a quarter more.</summary>
    private static float Delay(Random random, float lag) => lag * (.75f + .5f * random.NextSingle());
}
