using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private Task RunHiringUIChecks() => TestClean(CheckTheTradingPostOffersEveryTierAndShowsItOnTheWorkerPage);

    private async Task CheckTheTradingPostOffersEveryTierAndShowsItOnTheWorkerPage() {
        var post = Hosted.Add(ThingKind.Signpost, world.Player + new Vector2(2, 0));
        int before = Hosted.Coins;
        var existing = Hosted.Workers.Select(w => w.Id).ToHashSet();
        SetCoins(Hosted, before + 90);
        foreach (var (tier, downpayment, wage) in new[] { ("Base", 0, 26), ("Faster", 30, 22), ("Skilled", 60, 18) }) {
            await ClickOn(post);
            await Click("hardhat");
            await Click($"hire_tier_{tier.ToLowerInvariant()}");
            string offer = $"hire_{downpayment}";
            Require(Named(offer)?.Text == $"{tier}\n{wage} coins/day.\n{downpayment} coins downpayment.",
                $"The trading post should show {tier} and its separate pay terms on the offer.");
            await Click(offer);
            await Until(() => OnPage("worker_tier") is Label label && label.Text == tier, $"the new worker page showing {tier}", 4);
            await CloseWithEsc();
        }
        Require(Hosted.Coins == before, "Hiring three different tiers should cost exactly the downpayments on their offers.");
        foreach (var worker in Hosted.Workers.Where(w => !existing.Contains(w.Id)).ToArray()) Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == post);
    }
}
