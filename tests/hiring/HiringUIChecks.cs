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
        SetCoins(Hosted, before + 430);
        foreach (var (tier, downpayment, wage) in new[] { ("Base", 60, 18), ("Motivated", 120, 25), ("Skilled", 250, 50) }) {
            await ClickOn(post);
            await Click("hardhat");
            Require(panel.FindChildren("hire_*", "Button", true, false).Select(node => node.Name.ToString())
                .SequenceEqual(["hire_base", "hire_motivated", "hire_skilled"]),
                "The trading post should show one direct hire button for each tier, in tier order.");
            string offer = $"hire_{tier.ToLowerInvariant()}";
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
