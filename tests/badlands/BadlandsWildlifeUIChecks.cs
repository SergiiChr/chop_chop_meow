using System.Threading.Tasks;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private Task RunBadlandsWildlifeUIChecks() => TestClean(CheckTheWindowReceivesTheBoarBracingForItsCharge);

    private async Task CheckTheWindowReceivesTheBoarBracingForItsCharge() {
        const int index = 2;
        var home = Hosted.Player;
        await WarpAndWait(BadlandsSteps.DryApproach(Hosted, index, 4));
        try {
            Hosted.Tick(.02f);
            var bracing = Hosted.BadlandsAnimalAt(index);
            Require(bracing.Mode == BoarMode.Bracing, "the server's boar should brace when the player comes into reach");
            Settle();
            Require(world.BadlandsAnimalAt(index) == bracing,
                "the window should receive where the boar braced, which way it turned and when it will charge");
        } finally {
            await WarpAndWait(home);
        }
    }
}
