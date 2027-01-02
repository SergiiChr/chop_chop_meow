using ChopChopMeow;
using static Checks;
using static WorldSteps;

internal static class MineSteelSupportSteps {
    internal static void DeliverSteelBeam(World world, Thing mine, Thing beam) {
        string message = "";
        world.Notify += Remember;
        world.Player = beam.Pos;
        RunUntilOnDutyFor(world, 50);
        Require(world.HeavyCarry.Start(beam, default, false, mine), $"the workers must lift the cast beam from its mold. {message}");
        Work(world, 80, () => world.Mines.Steel.Supplied(mine) == 1);
        Require(world.Mines.Steel.Supplied(mine) == 1, $"the workers must set the cast beam down in Supply. {message}");
        world.Notify -= Remember;

        void Remember(string notice) => message = notice;
    }
}
