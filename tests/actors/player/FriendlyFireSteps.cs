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
}
