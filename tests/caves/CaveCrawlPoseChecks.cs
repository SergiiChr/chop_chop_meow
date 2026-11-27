using ChopChopMeow;
using static Checks;

public static class CaveCrawlPoseChecks {
    public static void Run() => Test(CheckCrawlKeepsElbowsBesideTheTorso);

    private static void CheckCrawlKeepsElbowsBesideTheTorso() {
        var actor = new ActorRig(ActorSkin.Player);
        try {
            for (int step = 0; step < 20; step++)
                foreach (bool torch in new[] { false, true }) {
                    CaveReviewMotion.Show(actor, step * .024f, 1, 1, torch);
                    foreach (bool left in new[] { false, true }) {
                        float side = actor.Elbow(left).X * (left ? 1 : -1);
                        Require(side is >= .115f and <= .245f,
                            $"the crawling elbow should stay just beside its own shoulder, got {side:0.000} m");
                    }
                }
        } finally { actor.Root.Free(); }
    }
}
