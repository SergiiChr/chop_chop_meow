using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static ShotgunSteps;
using static WolfSteps;

/// <summary>Who a misfiring shotgun hurts nearby, and what the blast leaves alone.</summary>
internal static class ShotgunMisfireChecks {
    public static void Run(GameData data) {
        Test(CheckAMisfireHurtsWorkersAndWolvesWithinOneMetre, data);
        Test(CheckAnUndergroundMisfireKillsAnotherPlayersDenWolfAndCanBeSaved, data);
    }

    private static void CheckAMisfireHurtsWorkersAndWolvesWithinOneMetre(GameData data) {
        var (world, gun) = Armed(data, spare: 512);
        var at = world.Player;
        var nearWorker = AddWorker(world, at + Vector2.Up * .99f);
        var farWorker = AddWorker(world, at + Vector2.Down * 1.01f);
        var hurtWorker = AddWorker(world, at + Vector2.Down * .5f);
        var nearWolf = StillWolf(world, Vector2.Right * .99f);
        var farWolf = StillWolf(world, Vector2.Left * 1.01f);
        var hurtWolf = StillWolf(world, Vector2.Left * .5f);
        var tree = world.Add(ThingKind.Tree, at + new Vector2(-.5f, -.5f), World.TreeWood);

        FireUntilMisfire(world, gun, () => {
            // The clearances here are for the instant of the shot, not where actors walked between shots.
            nearWorker.Pos = at + Vector2.Up * .99f;
            farWorker.Pos = at + Vector2.Down * 1.01f;
            hurtWorker.Pos = at + Vector2.Down * .5f;
            nearWolf.Pos = at + Vector2.Right * .99f;
            farWolf.Pos = at + Vector2.Left * 1.01f;
            hurtWolf.Pos = at + Vector2.Left * .5f;
            // The shotgun may not misfire before dawn, when valley wolves leave and workers heal.
            if (!world.Wolves.Contains(nearWolf)) PlaceWolf(world, nearWolf);
            if (!world.Wolves.Contains(farWolf)) PlaceWolf(world, farWolf);
            if (!world.Wolves.Contains(hurtWolf)) PlaceWolf(world, hurtWolf);
            ShutDens(world);
            nearWolf.Howl = farWolf.Howl = hurtWolf.Howl = 5;
            hurtWorker.HealthLost = 60;
            hurtWolf.Health = 70;
        });

        Require(nearWorker.Health == 50 && farWorker.Health == 100, "a worker inside 1 m should lose 50 health and a worker outside should lose none");
        Require(nearWolf.Health == 80 && farWolf.Health == 160, "a wolf inside 1 m should lose 80 health and a wolf outside should lose none");
        Require(!world.Workers.Contains(hurtWorker) && WoundOfTheBodyNear(world, hurtWorker.Pos) == Wound.None, "the injured worker should die without losing any limbs");
        Require(!world.Wolves.Contains(hurtWolf) && CarcassNear(world, hurtWolf.Pos).Wound == Wound.None, "the injured wolf should die without losing any limbs");
        Require(world.Find(tree.Id) == tree && tree.Remaining == World.TreeWood, "the blast should not harm the nearby tree");
    }

    private static void CheckAnUndergroundMisfireKillsAnotherPlayersDenWolfAndCanBeSaved(GameData data) {
        var (world, gun) = ArmedInACave(data);
        Give(world, Shotguns.Shell, 512);
        var hunted = world.Arrive("cave-misfire-guest", 7);
        var guard = world.As(hunted, () => CaveSteps.OutOfTheCrawl(world, 1));
        var from = world.Player;
        var huntedAt = from + Vector2.Left * 1.6f;
        Require(ValleyCaves.Map.Stand(huntedAt, world.Caves.Floor, out var huntedSpot), "the other player should have a spot to stand on the same floor");
        WarpIntoCave(hunted, new Vector3(huntedAt.X, huntedSpot.Floor, huntedAt.Y), 0);
        var wolfAt = from + Vector2.Left * .75f;
        CombatImpact? impact = null;
        world.CombatImpacted = hit => { if (hit.Kind == CombatantKind.Wolf) impact = hit; };

        FireUntilMisfire(world, gun, () => {
            guard.Pos = wolfAt;
            guard.Stagger = 5;
            guard.Health = 70;
        });

        Require(!world.Wolves.Contains(guard) && guard.Health == -10, "a misfire should kill an injured den wolf hunting someone else");
        Require(impact is { Fatal: true } hit && hit.Direction.Dot(Vector2.Left) > .99f, "the wolf should reel away from the shotgun, not away from the player it hunted");
        Require(CarcassNear(world, wolfAt).CaveFloor is not null, "the wolf should leave its body on the cave floor");
        int casings = CasingsOnTheGround(world);
        Require(casings >= 8, "the reloads before the blast should leave spent casings in the cave");

        var loaded = WorldSteps.EmptyWorld(data);
        loaded.Deserialize(world.Serialize());

        Require(CasingsOnTheGround(loaded) == casings, "a saved cave misfire should not lose the casings left in earlier reloads");
        Require(loaded.Things.Count(part => ShotgunParts.Is(part.Kind) && part.CaveFloor is not null) == 7, "a saved cave misfire should keep all seven parts on the cave floor");
    }
}
