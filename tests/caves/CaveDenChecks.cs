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
        Test(CheckTheGameSurgesAGuardAsFarAsItsSnapIsDrawn);
        Test(CheckEveryDenGrowlsAtSixMetresAndItsWolfComesOutAtFour, data);
        Test(CheckFourKicksSendTheWolfHome, data);
        Test(CheckFourPunchesAtAWolfInFrontSendItHome, data);
        Test(CheckAPlayerWhoDoesNotKickIsDraggedInAndEaten, data);
        Test(CheckAWolfInFrontTakesThePlayerByTheArm, data);
        Test(CheckOutOfTheCrawlTheWolfFightsThePlayerOnTheirFeet, data);
        Test(CheckABentShovelSwingReachesTheDenWolfAtWaistHeight, data);
        Test(CheckADenWolfBeatenOnThePlayersFeetFallsAsAValleyWolfDoes, data);
        Test(CheckADensGuardGoesAfterTheNearerCrawler, data);
        Test(CheckTheDensPackFeedsOnAPlayerDraggedIn, data);
        Test(CheckAGuardFollowsAPlayerOutOfTheCaves, data);
        Test(CheckADraggingGuardIsDrawnWithItsJawsOnTheGrip);
        Test(CheckAWolfFollowsItsPlayerIntoTheCaves, data);
        Test(CheckABlowLandsOnlyWhereTheLimbReachesTheWolf, data);
    }

    /// <summary>A wolf of the pack hunting a player who goes into the caves runs in after them and bites them there.</summary>
    private static void CheckAWolfFollowsItsPlayerIntoTheCaves(GameData data) {
        var world = NightWorld(data);
        var wayIn = ValleyCaves.Map.Tunnels[0];
        PutInCave(world, wayIn.At(5));
        var wolf = PlaceWolf(world, new Wolf { Pos = ValleyCaves.Entrance - ValleyCaves.Inward * 6, Target = world.Me.Id, Aggressive = true });
        Until(world, 15, () => wolf.CaveFloor != null, "the wolf should run to X1 and go in after the player");
        float health = world.Health;
        Until(world, 15, () => world.Health < health, "the wolf should come at the player in the caves and bite");
        // A game saved with it fighting in the caves loads again.
        world.Deserialize(world.Serialize());
        Require(world.Wolves.Any(copy => copy.Id == wolf.Id && copy.CaveFloor != null && copy.DenHunt != null), "a save with a wolf after a player in the caves should load with it there");
    }

    /// <summary>
    /// A kick reaches for the wolf as far as the leg stretches, and lands only when the drawn boot meets its body: on a
    /// wolf at its heels, not on one that keeps further off than a leg reaches.
    /// </summary>
    private static void CheckABlowLandsOnlyWhereTheLimbReachesTheWolf(GameData data) {
        foreach (var (apart, lands) in new[] { (1.1f, true), (1.9f, false) }) {
            var world = EmptyWorld(data);
            var guard = RouseDen(world, 1);
            var hunt = guard.DenHunt!;
            TurnBackOn(world, guard);
            var away = (guard.Pos - world.Player).Normalized();
            // Held where it stands, reeling, at the distance tried.
            guard.Pos = world.Player + away * apart;
            guard.Facing = (-away).Angle();
            guard.Stagger = 1;
            world.Tick(.05f);
            Require(!hunt.Front, "a player with their back to the wolf should kick at it");
            world.CaveDens.Kick();
            int before = hunt.Kicks;
            for (float t = 0; t < CaveDens.KickSeconds; t += .02f) { guard.Pos = world.Player + away * apart; guard.Stagger = 1; world.Tick(.02f); }
            Require((hunt.Kicks > before) == lands, $"a kick at a wolf {apart:0.0} m off should {(lands ? "" : "not ")}land, as far as the leg reaches");
        }
    }

    /// <summary>One guard serves a den, and it goes after whichever player crawls nearer to it.</summary>
    private static void CheckADensGuardGoesAfterTheNearerCrawler(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        var guard = RouseDen(world, den);
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        var guest = world.Arrive("crawler", 2);
        world.As(guest, () => PutInCave(world, crawl.At(crawl.Length - 2.5f)));
        Until(world, 2, () => guard.Target == guest.Id, "the guard should turn on the player crawling nearer its den");
        Require(world.Wolves.Count(wolf => wolf.Guard && wolf.Den == den) == 1 && world.CaveDens.HunterOf(world.Me) == null,
            "the den should have one guard, after the nearer player only");
    }

    /// <summary>The wolves lying in a den get up and feed on a player its guard drags in, where they are drawn, and lie down again after.</summary>
    private static void CheckTheDensPackFeedsOnAPlayerDraggedIn(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        var guard = RouseDen(world, den);
        TurnBackOn(world, guard);
        Until(world, 40, () => world.Dead, "the guard should drag the player in and kill them");
        var feeders = world.Wolves.Where(wolf => wolf.Den == den && !wolf.Guard).ToList();
        Require(feeders.Count == WolfPatrols.PackPerDen && feeders.All(wolf => wolf.Feeding && wolf.Pos.DistanceTo(world.Player) < 1.2f),
            $"the den's {WolfPatrols.PackPerDen} lying wolves should get up and feed beside the body, but {feeders.Count} did");
        for (float t = 0; t < data.RespawnSeconds + 1 && world.Dead; t += .1f) world.Tick(.1f);
        Until(world, 10, () => world.Wolves.Count == 0, "the wolves should go back into the den once the player is up elsewhere");
        Require(world.DenWolves.Count(wolf => wolf.Den == den) == WolfPatrols.PackPerDen + 1, "the den should hold its pack and guard again");
    }

    /// <summary>A guard keeps after a player who gets out of the caves, out into the valley, by day as by night.</summary>
    private static void CheckAGuardFollowsAPlayerOutOfTheCaves(GameData data) {
        var world = EmptyWorld(data);
        var guard = OutOfTheCrawl(world, 1);
        Caves.Leave(world.Me);
        world.Player = ValleyCaves.Entrance - ValleyCaves.Inward * 6;
        Until(world, 30, () => guard.CaveFloor == null, "the guard should run the passages out of X1 after the player");
        Require(world.Wolves.Contains(guard) && guard.Target == world.Me.Id && guard.DenHunt == null,
            "out of the caves the guard should hunt the player as any wolf does");
        float health = world.Health;
        Until(world, 15, () => world.Health < health, "the guard should come after the player in the valley by day");
    }

    /// <summary>
    /// The game stands a guard dragging a player where its jaws, as drawn tugging, reach the boot or wrist they are drawn
    /// held by: along the pull, through each stride of the drag and each heave of its tugs.
    /// </summary>
    private static void CheckADraggingGuardIsDrawnWithItsJawsOnTheGrip() {
        var rig = new ActorRig(ActorSkin.Player);
        var model = new WolfModel();
        try {
            var pull = Vector2.Right;
            float worst = 0;
            string at = "";
            foreach (bool byArm in new[] { false, true })
                foreach (float pulled in new[] { 0, .2f, .45f })
                    foreach (float kick in byArm ? new[] { 0f } : new[] { 0f, .35f })
                        foreach (float done in new[] { 0, .067f, .2f, .4f }) {
                            var hunt = new CaveHunt { Stage = CaveDenStage.Pull, Front = byArm, PullDistance = pulled, KickTime = kick * CaveDens.KickSeconds, StageAge = done * DenDrag.TugSeconds };
                            var guard = new Wolf { DenHunt = hunt, CaveFloor = 0, Facing = (-pull).Angle() };
                            guard.Pos = DenDrag.GuardAt(Vector2.Zero, pull, byArm, pulled, hunt.Kick, hunt.StageAge);
                            CaveDenView.Drag(rig, guard, Vector3.Zero, false);
                            for (int frame = 0; frame < 30; frame++) CaveDenView.Pose(model, guard, 0, 0, .3f, 1 / 60f);
                            var jaws = model.Root.Transform * model.Bite;
                            var grip = rig.Root.Transform * (byArm ? rig.Fist(false) : rig.BootSole(true).Heel);
                            float off = Math.Abs((jaws - grip).Dot(new Vector3(pull.X, 0, pull.Y)));
                            if (off > worst) { worst = off; at = $"{(byArm ? "the wrist" : "the boot")} {pulled:0.00} m into the drag, kick {kick:0.00}, {done:0.000} of the way through the tugs"; }
                        }
            Require(worst < .04f, $"a dragging guard's jaws should reach as far as the game stands it from its grip, not {worst:0.000} m off at {at}");
        } finally { rig.Root.Free(); model.Root.Free(); }
    }

    private static void CheckTheGameSurgesAGuardAsFarAsItsSnapIsDrawn() {
        float drawn = WolfSnap.JawsAhead - WolfModel.SnapBite;
        Require(Math.Abs(CaveDens.LungeReach - drawn) < .001f, $"a biting guard's body should surge as far as its snap is drawn surging, {drawn:0.0000} m, not {CaveDens.LungeReach:0.0000} m");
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
            var guard = world.CaveDens.Hunter;
            Require(guard?.DenHunt is { WolfOut: true }, $"den {den + 1}'s wolf should come out at a player within four metres");
            Require(guard!.Pos.DistanceTo(ValleyCaves.Ground(ValleyCaves.Map.Places[ValleyCaves.DenEnds[den]])) < 1, $"den {den + 1}'s wolf should start from the den");
        }
    }

    private static void CheckFourKicksSendTheWolfHome(GameData data) {
        var world = EmptyWorld(data);
        var said = Told(world);
        var guard = RouseDen(world, 1);
        var hunt = guard.DenHunt!;
        TurnBackOn(world, guard);
        world.Tick(.05f);
        Require(!hunt.Front, "a player with their back to the wolf should kick at it, not punch");
        StrikeFourTimes(world, guard, "kick");
        Require(hunt.Stage is CaveDenStage.Retreat or CaveDenStage.Home && said.Contains("The wolf retreats into its den."), "four kicks should send the wolf back to its den");
        Until(world, 8, () => hunt.Stage == CaveDenStage.Home, "the wolf should reach its den");
        Require(world.Health > 0 && !world.Downed, "a player who kicks the wolf off should live");
    }

    private static void CheckFourPunchesAtAWolfInFrontSendItHome(GameData data) {
        var world = EmptyWorld(data);
        var said = Told(world);
        // Crawling in, the player faces the den and the wolf that comes out of it.
        var guard = RouseDen(world, 1);
        var hunt = guard.DenHunt!;
        world.Tick(.05f);
        Require(hunt.Front, "a player facing the wolf should punch at it, not kick");
        StrikeFourTimes(world, guard, "punch");
        Require(hunt.Stage is CaveDenStage.Retreat or CaveDenStage.Home && said.Contains("The wolf retreats into its den."), "four punches should send the wolf back to its den, as four kicks do");
    }

    private static void CheckAPlayerWhoDoesNotKickIsDraggedInAndEaten(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        // Something to lose, since an empty recovery box does not stay.
        Give(world, "wood", 3);
        var guard = RouseDen(world, den);
        var hunt = guard.DenHunt!;
        TurnBackOn(world, guard);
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
        Require(!world.Dead && !world.Caves.Underground, "the player should wake on the surface");
        Until(world, 10, () => world.CaveDens.Hunt == null, "the den's wolf should go back into its den, no longer after the player");
        Require(world.Find(box.Id)?.CaveFloor != null, "the recovery box should stay in the cave for the player to come back for");
        Require(world.Find(corpse.Id)?.CaveFloor != null, "the corpse should remain underground after the player returns");
    }

    private static void CheckAWolfInFrontTakesThePlayerByTheArm(GameData data) {
        var world = EmptyWorld(data);
        const int den = 1;
        var guard = RouseDen(world, den);
        var hunt = guard.DenHunt!;
        Until(world, 20, () => hunt.Stage == CaveDenStage.Pull, "a wolf should take hold of a badly bitten player");
        Require(hunt.Front, "a wolf in front of the player should take them by the arm");
        // Turning the head away does not free the arm.
        TurnBackOn(world, guard);
        var end = ValleyCaves.Ground(ValleyCaves.Map.Places[ValleyCaves.DenEnds[den]]);
        float from = world.Player.DistanceTo(end);
        for (float t = 0; t < 1.1f; t += .05f) world.Tick(.05f);
        Require(hunt.Front && world.Player.DistanceTo(end) < from, "the wolf should go on dragging the player toward its den by the arm");
    }

    private static void CheckOutOfTheCrawlTheWolfFightsThePlayerOnTheirFeet(GameData data) {
        var world = EmptyWorld(data);
        var guard = OutOfTheCrawl(world, 1);
        var hunt = guard.DenHunt!;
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
            var guard = OutOfTheCrawl(world, 1);
            var hunt = guard.DenHunt!;
            var tunnel = ValleyCaves.Map.Tunnels[passage];
            PutInCave(world, tunnel.At(player));
            (guard.Pos, guard.CaveFloor) = (ValleyCaves.Ground(tunnel.At(wolf)), tunnel.At(wolf).Y);
            Require(world.Caves.Stance == (bent ? CaveStance.Bent : CaveStance.Standing), "the ceiling should set the player's stance");
            float health = guard.Health;
            world.Attack((guard.Pos - world.Player).Rotated(Mathf.DegToRad(-37)), "steel_shovel");
            world.Tick(.4f);
            Require((guard.Health < health) == bent, $"the shovel should reach the approaching wolf at waist height only when bent, but from {player} m to {wolf} m in passage {passage} its health went from {health} to {guard.Health}");
        }
    }

    private static void CheckADenWolfBeatenOnThePlayersFeetFallsAsAValleyWolfDoes(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "steel_axe", 1);
        var guard = OutOfTheCrawl(world, 1);
        var hunt = guard.DenHunt!;
        for (int swings = 0; swings < 30 && world.CaveDens.Hunt != null; swings++) {
            world.Attack(guard.Pos - world.Player);
            world.Tick(.45f);
        }
        Require(world.CaveDens.Hunt == null, $"the den's wolf should fall to the player's axe, but has {guard.Health} health left");
        var carcass = world.Things.SingleOrDefault(t => t.Kind == ThingKind.WolfCorpse);
        Require(carcass is { CaveFloor: not null, Remaining: World.WolfMeat }, "a den wolf beaten on the player's feet should leave a carcass with its meat on the cave floor");
        for (int cuts = 0; cuts < 20 && world.GatherBlock(carcass!) == null; cuts++) world.Gather(carcass!, data.GatherSeconds);
        Require(world.Backpack["raw_meat"] == World.WolfMeat, "the player should butcher the carcass in the caves for all its meat");
    }
}
