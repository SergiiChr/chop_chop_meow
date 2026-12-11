using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static ShotgunSteps;
using static WolfSteps;

/// <summary>Who a misfiring shotgun hurts nearby, and what the blast leaves alone.</summary>
internal static class ShotgunMisfireChecks {
    public static void Run(GameData data) => Test(CheckAMisfireHurtsWorkersAndWolvesWithinOneMetre, data);

    private static void CheckAMisfireHurtsWorkersAndWolvesWithinOneMetre(GameData data) {
        var (world, gun) = Armed(data, spare: 512);
        var at = world.Player;
        var nearWorker = AddWorker(world, at + Vector2.Up * .99f);
        var farWorker = AddWorker(world, at + Vector2.Down * 1.01f);
        var hurtWorker = AddWorker(world, at + Vector2.Down * .5f);
        hurtWorker.HealthLost = 60;
        var nearWolf = StillWolf(world, Vector2.Right * .99f);
        var farWolf = StillWolf(world, Vector2.Left * 1.01f);
        var hurtWolf = StillWolf(world, Vector2.Left * .5f);
        hurtWolf.Health = 70;
        var tree = world.Add(ThingKind.Tree, at + new Vector2(-.5f, -.5f), World.TreeWood);

        FireUntilMisfire(world, gun, () => {
            // The clearances here are for the instant of the shot, not where actors walked between shots.
            nearWorker.Pos = at + Vector2.Up * .99f;
            farWorker.Pos = at + Vector2.Down * 1.01f;
            hurtWorker.Pos = at + Vector2.Down * .5f;
            nearWolf.Pos = at + Vector2.Right * .99f;
            farWolf.Pos = at + Vector2.Left * 1.01f;
            hurtWolf.Pos = at + Vector2.Left * .5f;
            nearWolf.Howl = farWolf.Howl = hurtWolf.Howl = 5;
        });

        Require(nearWorker.Health == 50 && farWorker.Health == 100, "a worker inside 1 m should lose 50 health and a worker outside should lose none");
        Require(nearWolf.Health == 80 && farWolf.Health == 160, "a wolf inside 1 m should lose 80 health and a wolf outside should lose none");
        Require(!world.Workers.Contains(hurtWorker) && WoundOfTheBodyNear(world, hurtWorker.Pos) == Wound.None, "the injured worker should die without losing any limbs");
        Require(!world.Wolves.Contains(hurtWolf) && CarcassNear(world, hurtWolf.Pos).Wound == Wound.None, "the injured wolf should die without losing any limbs");
        Require(world.Find(tree.Id) == tree && tree.Remaining == World.TreeWood, "the blast should not harm the nearby tree");
    }
}
