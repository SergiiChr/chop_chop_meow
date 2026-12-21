using System.Threading.Tasks;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private Task RunBadlandsWildlifeUIChecks() => TestClean(CheckTheWindowShowsTheBoarBracingAndThePlayerRecovering);

    private async Task CheckTheWindowShowsTheBoarBracingAndThePlayerRecovering() {
        const int index = 2;
        var home = Hosted.Player;
        float health = Hosted.Health;
        await WarpAndWait(BadlandsSteps.DryApproach(Hosted, index, 4));
        try {
            Hosted.Tick(.02f);
            var bracing = Hosted.BadlandsAnimalAt(index);
            Require(bracing.Mode == BoarMode.Bracing, "the server's boar should brace when the player comes into reach");
            Settle();
            await Until(() => {
                var shown = world.BadlandsAnimalAt(index);
                return shown.Position.DistanceTo(bracing.Position) < .08f && (shown with { Position = bracing.Position }) == bracing;
            }, "the window showing where the boar braced, which way it turned and when it will charge");
            SetupSteps.SetNeeds(Hosted, health: 83);
            for (int i = 0; i < 36 && !Hosted.Me.BoarHit.HasValue; i++) Hosted.Tick(.05f);
            Require(Hosted.Me.BoarHit is { Knockdown: true }, "the server's boar should knock the player down");
            Hosted.Tick(.6f);
            Settle();
            await Until(() => world.Me.BoarHit is { Knockdown: true } && view.PlayerRig.Root.Rotation.X < -1,
                "the guest window drawing the fallen player after the boar charge");
            Hosted.Tick(1);
            Settle();
            await Until(() => !world.Me.BoarHit.HasValue && view.PlayerRig.Root.Rotation.X > -.1f,
                "the guest window drawing the player back on their feet");
        } finally {
            if (Hosted.Me.BoarHit.HasValue) Hosted.Tick(1.5f);
            SetupSteps.SetNeeds(Hosted, health: health);
            await WarpAndWait(home);
        }
    }
}
