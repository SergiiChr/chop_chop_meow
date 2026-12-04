using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static SetupSteps;

internal static class FriendlyFireSteps {
    /// <summary>Puts a worker on strike so they stand where placed instead of walking to the trading post.</summary>
    internal static Worker AddWorkerOnStrike(World world, Vector2 at) {
        var worker = AddWorker(world, at);
        worker.WageDebt = worker.Wage;
        return worker;
    }

    /// <summary>Checks that both standing targets took one nonfatal hit each in blade-travel order.</summary>
    internal static bool IsSweepContactOrder(IReadOnlyList<CombatImpact> hits, int first, int second) =>
        hits is [{ Kind: CombatantKind.Worker, Fatal: false } left, { Kind: CombatantKind.Player, Fatal: false } right] &&
        left.Id == first && right.Id == second && left.Damage > 0 && right.Damage > 0;
}
