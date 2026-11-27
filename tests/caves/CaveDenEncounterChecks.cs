using ChopChopMeow;
using static Checks;

public static class CaveDenEncounterChecks {
    public static void Run(GameData data) {
        Test(() => CheckTheWolfWarnsBeforeItComesOut(data));
        Test(() => CheckFourLandedKicksSendTheWolfBackToItsDen(data));
        Test(() => CheckTheWolfPullsAWeakPlayerInByTheLeg(data));
        Test(() => CheckTheTorchBurnsOnlyWhileCrawling(data));
    }

    private static void CheckTheWolfWarnsBeforeItComesOut(GameData data) {
        var world = new World(data, generate: false);
        int growls = 0;
        world.Sound = (name, _) => { if (name == "wolf_growl_distance") growls++; };
        world.BeginCaveDenReview(1);
        var den = world.CaveDen!;
        world.MovePlayer(den.Inward * (CaveDenEncounter.Mouth - CaveLayout.GrowlDistance - den.PlayerAt + .2f));
        world.Tick(.1f);
        Require(den.Stage == CaveDenStage.Approach && growls == 1, "the unseen wolf should growl before chasing");
        world.MovePlayer(den.Inward * 2);
        world.Tick(.1f);
        Require(den.Stage == CaveDenStage.Chase, "the wolf should come out two metres closer to the den");
    }

    private static void CheckFourLandedKicksSendTheWolfBackToItsDen(GameData data) {
        var world = CaveDenSteps.ReachChase(data);
        var den = world.CaveDen!;
        for (int i = 0; i < 4; i++) {
            CaveDenSteps.AdvanceUntil(world, () => den.Stage == CaveDenStage.Bite, 4);
            Require(den.Kick(), "a wolf winding up within reach should be kickable");
            CaveDenSteps.Advance(world, .57f);
            Require(den.Kicks == i + 1, "only a landed kick should count");
        }
        CaveDenSteps.AdvanceUntil(world, () => den.Stage == CaveDenStage.Home, 8);
        Require(world.Health == 100, "timed kicks should interrupt the attacks before they hurt the player");
    }

    private static void CheckTheWolfPullsAWeakPlayerInByTheLeg(GameData data) {
        var world = CaveDenSteps.ReachChase(data);
        var den = world.CaveDen!;
        CaveDenSteps.AdvanceUntil(world, () => den.Stage == CaveDenStage.Pull, 18);
        Require(world.Health is > 0 and < World.TakedownHealth, "the leg grab should start below half health");
        Require(!den.Kick(), "kicking should not work in the first second of a leg pull");
        float at = den.PlayerAt;
        CaveDenSteps.Advance(world, 1.10f);
        Require(den.PlayerAt > at && den.Kick(), "the wolf should drag the player and the player can kick after one second");
        CaveDenSteps.AdvanceUntil(world, () => den.Stage == CaveDenStage.Feeding, 20);
        Require(world.Dead && world.Health == 0 && den.PlayerAt >= CaveDenPath.Chamber + 1.05f,
            "if the player cannot fight the wolf off, the pack should pull them all the way into the den");
    }

    private static void CheckTheTorchBurnsOnlyWhileCrawling(GameData data) {
        var world = new World(data, generate: false);
        const string warning = "Torch burns you in tight spaces";
        int warnings = 0;
        world.Notify = text => { if (text == warning) warnings++; };
        world.BeginCaveDenReview(1, torch: true);
        var den = world.CaveDen!;
        CaveDenSteps.Advance(world, 1.5f);
        Require(world.Health == 100, "a lit torch should not hurt the standing player");
        world.MovePlayer(den.Inward * 1.52f);
        CaveDenSteps.Advance(world, .85f);
        Require(world.Health == 100, "the torch should wait a full second before burning the crawler");
        Require(warnings == 0, "the warning should not appear before the first burn");
        CaveDenSteps.Advance(world, .18f);
        Require(world.Health == 95 && warnings == 1, "the first burn should show the tight-space torch warning");
        CaveDenSteps.Advance(world, 1.12f);
        Require(world.Health == 90 && den.TorchBurns == 2 && warnings == 1,
            "later ticks should take 5 health without repeating the torch warning");
        world.MovePlayer(-den.Inward);
        CaveDenSteps.Advance(world, 1.5f);
        Require(world.Health == 90, "the torch should stop burning once the passage opens up again");
        world.MovePlayer(den.Inward);
        CaveDenSteps.Advance(world, 1.05f);
        Require(world.Health == 85 && warnings == 1, "returning to the crawl space should not repeat the warning");
    }
}
