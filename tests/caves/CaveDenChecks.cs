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
        Test(CheckFourPunchesAtAWolfInFrontSendItHome, data);
        Test(CheckAPlayerWhoDoesNotKickIsDraggedInAndEaten, data);
        Test(CheckAWolfInFrontTakesThePlayerByTheArm, data);
        Test(CheckOutOfTheCrawlTheWolfFightsThePlayerOnTheirFeet, data);
        Test(CheckABentShovelSwingReachesTheDenWolfAtWaistHeight, data);
        Test(CheckADenWolfBeatenOnThePlayersFeetFallsAsAValleyWolfDoes, data);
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
        TurnBackOn(world, hunt);
        world.Tick(.05f);
        Require(!hunt.Front, "a player with their back to the wolf should kick at it, not punch");
        StrikeFourTimes(world, hunt, "kick");
        Require(hunt.Stage is CaveDenStage.Retreat or CaveDenStage.Home && said.Contains("The wolf retreats into its den."), "four kicks should send the wolf back to its den");
        Until(world, 8, () => hunt.Stage == CaveDenStage.Home, "the wolf should reach its den");
        Require(world.Health > 0 && !world.Downed, "a player who kicks the wolf off should live");
    }

    private static void CheckFourPunchesAtAWolfInFrontSendItHome(GameData data) {
        var world = EmptyWorld(data);
        var said = Told(world);
        // Crawling in, the player faces the den and the wolf that comes out of it.
        var hunt = RouseDen(world, 1);
        world.Tick(.05f);
        Require(hunt.Front, "a player facing the wolf should punch at it, not kick");
        StrikeFourTimes(world, hunt, "punch");
        Require(hunt.Stage is CaveDenStage.Retreat or CaveDenStage.Home && said.Contains("The wolf retreats into its den."), "four punches should send the wolf back to its den, as four kicks do");
    }

    private static void CheckAPlayerWhoDoesNotKickIsDraggedInAndEaten(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        // Something to lose, since an empty recovery box does not stay.
        Give(world, "wood", 3);
        var hunt = RouseDen(world, den);
        TurnBackOn(world, hunt);
        Until(world, 20, () => hunt.Stage == CaveDenStage.Pull, "a wolf should take hold of a badly bitten player");
        Require(!hunt.Front, "a wolf behind the player should take them by the leg");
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
        var corpse = world.ThingsOf(ThingKind.HumanCorpse).Single();
        Require(corpse.CaveFloor == world.Me.CaveFloor && corpse.Pos.DistanceTo(world.Player) < .01f,
            "the corpse should stay on the cave floor where the den wolf killed the player");
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(box.CaveFloor != null && box.Pos.DistanceTo(world.Player) < .01f, "the recovery box should lie in the cave where the player fell");
        for (float t = 0; t < data.RespawnSeconds + 1 && world.Dead; t += .1f) world.Tick(.1f);
        Require(!world.Dead && !world.Caves.Underground && world.CaveDens.Hunt == null, "the player should wake on the surface with no wolf after them");
        Require(world.Find(box.Id)?.CaveFloor != null, "the recovery box should stay in the cave for the player to come back for");
        Require(world.Find(corpse.Id)?.CaveFloor != null, "the corpse should remain underground after the player returns");
    }

    private static void CheckAWolfInFrontTakesThePlayerByTheArm(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        var hunt = RouseDen(world, den);
        Until(world, 20, () => hunt.Stage == CaveDenStage.Pull, "a wolf should take hold of a badly bitten player");
        Require(hunt.Front, "a wolf in front of the player should take them by the arm");
        // Turning the head away does not free the arm.
        TurnBackOn(world, hunt);
        var end = ValleyCaves.Ground(ValleyCaves.Map.Places[ValleyCaves.DenEnds[den]]);
        float from = world.Player.DistanceTo(end);
        for (float t = 0; t < 1.1f; t += .05f) world.Tick(.05f);
        Require(hunt.Front && world.Player.DistanceTo(end) < from, "the wolf should go on dragging the player toward its den by the arm");
    }

    private static void CheckOutOfTheCrawlTheWolfFightsThePlayerOnTheirFeet(GameData data) {
        var world = EmptyWorld(data);
        var hunt = OutOfTheCrawl(world, 1);
        world.CaveDens.Kick();
        Require(hunt.KickTime == 0, "a player on their feet fights with what they hold, not with kicks");
        float health = world.Health;
        Until(world, 6, () => world.Health < health, "the wolf should follow the player out of the crawl and bite them");
    }

    private static void CheckABentShovelSwingReachesTheDenWolfAtWaistHeight(GameData data) {
        // At 0.4 s the bent shovel's blade is 0.75 m high and 37 degrees right of the aim.
        // The upright shovel is still above the wolf.
        foreach (var (passage, player, wolf, bent) in new[] { (0, 8f, 9.9f, true), (0, 9.9f, 8f, true), (1, 4f, 5.9f, false) }) {
            var world = EmptyWorld(data);
            Give(world, "steel_shovel");
            var hunt = OutOfTheCrawl(world, 1);
            var tunnel = ValleyCaves.Map.Tunnels[passage];
            PutInCave(world, tunnel.At(player));
            hunt.Wolf = ValleyCaves.Ground(tunnel.At(wolf));
            Require(world.Caves.Stance == (bent ? CaveStance.Bent : CaveStance.Standing), "the ceiling should set the player's stance");
            float health = hunt.Health;
            world.Attack((hunt.Wolf - world.Player).Rotated(Mathf.DegToRad(-37)), "steel_shovel");
            world.Tick(.4f);
            Require((hunt.Health < health) == bent, $"the shovel should reach the approaching wolf at waist height only when bent, but from {player} m to {wolf} m in passage {passage} its health went from {health} to {hunt.Health}");
        }
    }

    private static void CheckADenWolfBeatenOnThePlayersFeetFallsAsAValleyWolfDoes(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "steel_axe", 1);
        var hunt = OutOfTheCrawl(world, 1);
        for (int swings = 0; swings < 30 && world.CaveDens.Hunt != null; swings++) {
            world.Attack(hunt.Wolf - world.Player);
            world.Tick(.45f);
        }
        Require(world.CaveDens.Hunt == null, $"the den's wolf should fall to the player's axe, but has {hunt.Health} health left");
        var carcass = world.Things.SingleOrDefault(t => t.Kind == ThingKind.WolfCorpse);
        Require(carcass is { CaveFloor: not null, Remaining: World.WolfMeat }, "a den wolf beaten on the player's feet should leave a carcass with its meat on the cave floor");
        for (int cuts = 0; cuts < 20 && world.GatherBlock(carcass!) == null; cuts++) world.Gather(carcass!, data.GatherSeconds);
        Require(world.Backpack["raw_meat"] == World.WolfMeat, "the player should butcher the carcass in the caves for all its meat");
    }
}
