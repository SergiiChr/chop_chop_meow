using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene PierNetScene => new("remembered-pier", null, HostSuppliesMarkedPier, GuestSeesRememberedPierSupplies);

    private async Task HostSuppliesMarkedPier(PlayerState _) {
        var home = Hosted.Player;
        var pier = PierSteps.MarkPier(Hosted);
        Warp(Hosted, PierSite.Approach(pier));
        await Signaled("guest-sees-marked-pier");
        foreach (var (item, count) in Hosted.Data.PierMaterials) {
            Give(Hosted, item, count);
            Require(Hosted.Piers.Supply(pier, item, count) == count, $"The host should deliver {count} {item} to the Pier.");
        }
        await Signaled("guest-sees-supplied-pier");
        RemoveThings(Hosted, t => t == pier);
        Warp(Hosted, home);
    }

    private async Task GuestSeesRememberedPierSupplies() {
        Thing? pier = null;
        await Until(() => (pier = world.ThingsOf(ThingKind.Pier).FirstOrDefault(t => t.PierStage == PierStage.Marked)) != null
            && !world.Sees(pier.Pos), "the host marking a new Pier beyond the guest's sight");
        int id = pier!.Id;
        await Until(() => view.PropOf(id) is PierProp { Shown: true }, "the host revealing the marked Pier to the guest");
        var model = view.PropOf(id)!;
        var piles = model.Body.FindChildren("*", "MultiMeshInstance3D", owned: false).OfType<MultiMeshInstance3D>().ToArray();
        Require(piles.All(pile => !pile.IsVisibleInTree()), "The newly marked Pier should show no material piles.");
        Signal("guest-sees-marked-pier");
        await Until(() => piles.Count(pile => pile.IsVisibleInTree() && pile.Multimesh.VisibleInstanceCount > 0) == 2,
            "the delivered planks and stone bricks appearing in the guest's memory of the Pier", 8);
        Signal("guest-sees-supplied-pier");
    }
}
