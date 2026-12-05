using ChopChopMeow;
using static Checks;
using static SetupSteps;

internal static class TunnelRubbleChecks {
    internal static void Run(GameData data) {
        Test(CheckFallenRockClosesTheViewFromFloorToRoof);
        Test(CheckClearingTheLastBankLetsLightOverTheRemainingStone, data);
        Test(CheckTheBlastedPassageIsBlockedAtBothMouths, data);
        Test(CheckClearingOpensOnlyTheFloorBehindItsAdvancingFace, data);
        Test(CheckRollingBlastsBlockOnlyTheWidenedSpan, data);
        Test(CheckLoadingMovesEmbeddedPlayersAndWorkersToClearFloor, data);
    }

    private static void CheckFallenRockClosesTheViewFromFloorToRoof() {
        foreach (int seed in new[] { 71, 67 }) {
            using var mesh = TunnelRubbleShape.Collapse(seed);
            var faces = mesh.GetFaces();
            foreach (float x in new[] { -1.85f, -.89f, 0, .93f, 1.85f }) {
                float toe = TunnelRubbleSteps.SurfaceDepth(faces, x, .14f);
                float shoulder = TunnelRubbleSteps.SurfaceDepth(faces, x, 1.5f);
                Require(toe is > -1 and < .75f && shoulder > toe + .55f && shoulder < 2.5f,
                    $"the rock must slope back from its foot and fill the passage at shoulder height, got {toe}, {shoulder}");
            }
            for (float y = .1f; y <= 3.4f; y += .17f)
                for (float x = -2; x <= 2; x += .19f)
                    if (TunnelShape.InOpening(x, y, true))
                        Require(float.IsFinite(TunnelRubbleSteps.SurfaceDepth(faces, x, y)),
                            $"the collapse must close the view through the tunnel at {x}, {y}");
        }
    }

    private static void CheckClearingTheLastBankLetsLightOverTheRemainingStone(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var project = world.Tunnel;
        site.TunnelStage = TunnelStage.ClearRubble;
        site.Progress = project.StageSeconds * .8f;
        Require(project.BadlandsDaylightOpening == 0, "the far daylight must be hidden while the cave-in fills the arch");
        float previous = 0;
        foreach (float progress in new[] { .9f, .95f, .98f }) {
            site.Progress = project.StageSeconds * progress;
            float opening = project.BadlandsDaylightOpening;
            Require(opening > previous && opening < 1 && !world.CanStand(TunnelTerrain.At(TunnelTerrain.Length - .4f)),
                "more daylight must enter over the last bank while it still blocks the floor");
            previous = opening;
            foreach (int seed in new[] { 67, 71 }) {
                using var mesh = TunnelRubbleShape.Collapse(seed, project.RemainingRubbleLayers, advancing: seed == 71);
                var faces = mesh.GetFaces();
                float height = (1 - opening) * TunnelTerrain.WideCeiling;
                float rise = 0;
                // A single boulder can jut out from the bank. Sample the incline across the walking floor.
                foreach (float x in new[] { -1.2f, -.6f, 0, .6f, 1.2f }) {
                    float low = TunnelRubbleSteps.SurfaceDepth(faces, x, height * .18f);
                    float shoulder = TunnelRubbleSteps.SurfaceDepth(faces, x, height * .64f);
                    float sky = TunnelRubbleSteps.SurfaceDepth(faces, x, height + .45f);
                    Require(float.IsFinite(low) && float.IsFinite(shoulder) && float.IsPositiveInfinity(sky),
                        $"the bank at {progress:P0} must still block the floor with open sky above it at {x}: {low}, {shoulder}, {sky}");
                    rise += shoulder - low;
                }
                Require(rise / 5 > height * .2f, $"the slope below the opening should retain its depth at {progress:P0}");
            }
        }
        site.Progress = project.StageSeconds;
        Require(project.BadlandsDaylightOpening == 1 && world.CanStand(TunnelTerrain.At(TunnelTerrain.Length - .4f)),
            "finishing the last stones should open the whole arch and the path under it");
    }

    private static void CheckTheBlastedPassageIsBlockedAtBothMouths(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.ClearRubble;
        var valley = TunnelTerrain.At(-2);
        var badlands = TunnelTerrain.At(TunnelTerrain.Length + 2);
        Require(TunnelRubbleSteps.WalkGround(world, valley, TunnelTerrain.Inward) < 0,
            "a player approaching from the valley must stop before the entrance");
        Require(TunnelRubbleSteps.WalkGround(world, badlands, -TunnelTerrain.Inward) > TunnelTerrain.Length,
            "a player approaching from the Badlands must stop before the entrance");
        foreach (float side in new[] { -1.6f, 0, 1.6f })
            Require(!world.CanStand(TunnelTerrain.At(.5f, side)) && !world.CanStand(TunnelTerrain.At(TunnelTerrain.Length - .5f, side)),
                "rubble should fill the walking floor both along the middle and near the walls");
    }

    private static void CheckClearingOpensOnlyTheFloorBehindItsAdvancingFace(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.ClearRubble;
        site.Progress = world.Tunnel.StageSeconds * .2f;
        float front = TunnelTerrain.Length * .2f;
        Require(world.CanStand(TunnelTerrain.At(front - 1, 1.6f)) && !world.CanStand(TunnelTerrain.At(front + 1)),
            "clearing opens the widened floor behind the workface but leaves the rest blocked");
        float reached = TunnelRubbleSteps.WalkGround(world, TunnelTerrain.At(front - 2), TunnelTerrain.Inward);
        Require(reached > front - .5f && reached < front, "a walker can follow the cleared floor as far as the rubble");
        site.Progress = world.Tunnel.StageSeconds * .3f;
        float advanced = TunnelRubbleSteps.WalkGround(world, TunnelTerrain.At(reached), TunnelTerrain.Inward);
        Require(advanced > reached + 2, "removing rubble should let the same walker advance");
    }

    private static void CheckRollingBlastsBlockOnlyTheWidenedSpan(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.Blasting;
        Require(world.CanStand(TunnelTerrain.At(1)), "a burning fuse should not block floor before the first blast");
        site.TunnelBlasts = 1;
        Require(!world.CanStand(TunnelTerrain.At(1)) && world.CanStand(TunnelTerrain.At(3)),
            "one blast must block its own section without blocking the still-narrow floor ahead");
    }

    private static void CheckLoadingMovesEmbeddedPlayersAndWorkersToClearFloor(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.ClearRubble;
        site.TunnelBlasts = world.Tunnel.SpotCount;
        site.Progress = world.Tunnel.StageSeconds * .25f;
        float front = TunnelTerrain.Length * .25f;
        world.Player = TunnelTerrain.At(front + 1);
        var worker = AddWorker(world, TunnelTerrain.At(TunnelTerrain.Length - 1));
        worker.Bag.Add("stone", 12);
        world.Deserialize(world.Serialize());
        var safeWorker = world.Workers[0];
        Require(world.CanStand(world.Player) && TunnelTerrain.Along(world.Player) < front && !world.Dead,
            "a saved player inside the rubble should return safely to the nearby cleared edge");
        Require(world.CanStand(safeWorker.Pos) && TunnelTerrain.Along(safeWorker.Pos) > TunnelTerrain.Length && safeWorker.Bag["stone"] == 12,
            "a worker saved at the other end should stand outside that portal with their load");
    }
}
