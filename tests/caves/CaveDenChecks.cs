using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static CaveSteps;

/// <summary>Checks of the wolves in the dens the caves reach: the growl, the chase, kicks, the drag into the den and the fight out of the crawl.</summary>
public static class CaveDenChecks {
    public static void Run(GameData data) {
        Test(CheckEveryDenGrowlsAtSixMetresAndItsWolfComesOutAtFour, data);
        Test(CheckFourKicksSendTheWolfHome, data);
        Test(CheckAPlayerWhoDoesNotKickIsDraggedInAndEaten, data);
        Test(CheckOutOfTheCrawlTheWolfFightsThePlayerOnTheirFeet, data);
    }

    private static void CheckEveryDenGrowlsAtSixMetresAndItsWolfComesOutAtFour(GameData data) {
        for (int den = 0; den < WolfPatrols.Dens.Length; den++) {
            var world = EmptyWorld(data);
            var heard = Listen(world);
            PutInCave(world, ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]].At(1));
            CrawlToward(world, den, 6.3f);
            Require(world.CaveDens.Hunt == null && !heard.Contains("wolf_growl_distance"), $"den {den + 1} should be quiet for a player more than six metres from it");
            CrawlToward(world, den, 5.8f);
            world.Tick(.1f);
            Require(world.CaveDens.Hunt is { WolfOut: false } && heard.Contains("wolf_growl_distance"), $"den {den + 1} should growl at a player within six metres, with its wolf still inside");
            CrawlToward(world, den, 4.2f);
            Require(world.CaveDens.Hunt is { WolfOut: false }, $"den {den + 1}'s wolf should stay in for a player more than four metres away");
            CrawlToward(world, den, 3.9f);
            world.Tick(.1f);
            var hunt = world.CaveDens.Hunt;
            Require(hunt is { WolfOut: true }, $"den {den + 1}'s wolf should come out at a player within four metres");
            Require(hunt.Wolf.DistanceTo(ValleyCaves.Ground(ValleyCaves.Map.Places[ValleyCaves.DenEnds[den]])) < 1, $"den {den + 1}'s wolf should start from the den");
        }
    }

    private static void CheckFourKicksSendTheWolfHome(GameData data) {
        var world = EmptyWorld(data);
        var said = Told(world);
        var hunt = RouseDen(world, 1);
        for (int kick = 1; kick <= 4; kick++) {
            Until(world, 8, () => hunt.KickTime == 0 && hunt.Wolf.DistanceTo(world.Player) <= 1.3f, $"the wolf should close on the player again before kick {kick}");
            world.CaveDens.Kick();
            for (float t = 0; t < .6f; t += .05f) world.Tick(.05f);
            Require(hunt.Kicks == kick, $"kick {kick} should land on a wolf at the player's feet, but {hunt.Kicks} have");
        }
        Require(hunt.Stage is CaveDenStage.Retreat or CaveDenStage.Home && said.Contains("The wolf retreats into its den."), "four kicks should send the wolf back to its den");
        Until(world, 8, () => hunt.Stage == CaveDenStage.Home, "the wolf should reach its den");
        Require(world.Health > 0 && !world.Downed, "a player who kicks the wolf off should live");
    }

    private static void CheckAPlayerWhoDoesNotKickIsDraggedInAndEaten(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        // Something to lose, since an empty recovery box does not stay.
        Give(world, "wood", 3);
        var hunt = RouseDen(world, den);
        Until(world, 20, () => hunt.Stage == CaveDenStage.Pull, "a wolf should take a badly bitten player by the leg");
        float caught = world.Health;
        Require(caught < 50, $"the wolf should drag a player only below half health, but took them at {caught}");
        var from = world.Player;
        world.CaveDens.Kick();
        Require(hunt.KickTime == 0, "a leg just caught should not kick for a second");
        for (float t = 0; t < 1.1f; t += .05f) world.Tick(.05f);
        Require(Math.Abs(world.Health - (caught - data.WolfBite)) < .01f, $"the drag should do one bite of damage a second, but health went from {caught} to {world.Health}");
        var end = ValleyCaves.Ground(ValleyCaves.Map.Places[ValleyCaves.DenEnds[den]]);
        Require(world.Player.DistanceTo(end) < from.DistanceTo(end), "the wolf should drag the player toward its den");
        Until(world, 30, () => world.Dead, "the wolves should kill a player dragged all the way into the den");
        Require(world.Mauled, "a player pulled into the den should be eaten");
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(box.CaveFloor != null && box.Pos.DistanceTo(world.Player) < .01f, "the recovery box should lie in the cave where the player fell");
        for (float t = 0; t < data.RespawnSeconds + 1; t += .1f) world.Tick(.1f);
        Require(!world.Dead && !world.Caves.Underground && world.CaveDens.Hunt == null, "the player should wake on the surface with no wolf after them");
        Require(world.Find(box.Id)?.CaveFloor != null, "the recovery box should stay in the cave for the player to come back for");
    }

    private static void CheckOutOfTheCrawlTheWolfFightsThePlayerOnTheirFeet(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        var hunt = RouseDen(world, den);
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        var mouth = ValleyCaves.Ground(crawl.At(0));
        // Back out of the crawl the way they came, with the wolf biting at their heels.
        for (int steps = 0; steps < 400 && world.Caves.Stance == CaveStance.Crawling; steps++) {
            world.MovePlayer((mouth - world.Player).Normalized() * .04f);
            world.Tick(.05f);
        }
        Require(world.Caves.Stance != CaveStance.Crawling && !world.Downed, $"the player should get out of the crawl alive, but is {world.Caves.Stance} with health {world.Health}");
        world.Tick(.05f);
        Require(hunt.Stage == CaveDenStage.Standing, $"out of the crawl the wolf should fight the player on their feet, but it is in stage {hunt.Stage}");
        world.CaveDens.Kick();
        Require(hunt.KickTime == 0, "a player on their feet fights with what they hold, not with kicks");
        float health = world.Health;
        Until(world, 6, () => world.Health < health, "the wolf should follow the player out of the crawl and bite them");
    }
}
