using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunExplosiveUIChecks() {
        await TestClean(CheckAChargeIsPutDownFromTheHotbarAndLitWithATorch);
    }

    private async Task CheckAChargeIsPutDownFromTheHotbarAndLitWithATorch() {
        string previous = world.HotbarItem(8);
        Give(Hosted, Explosives.Item);
        SetHotbarSlot(Hosted, 8, Explosives.Item);
        await Until(() => world.HotbarItem(8) == Explosives.Item && world.Backpack[Explosives.Item] == 1, "the charge on the hotbar", 4);
        await KeyStroke(Key.Key9);
        var home = world.Player;
        var spot = SpotsNearby().First(p => p.DistanceTo(home) < 3.2f && Uncovered(view.Screen(p))
            && world.Construction.PlacementBlock(ThingKind.ExplosiveCharge, p, Explosives.Item) == null);
        await Click(view.Screen(spot));
        await Until(() => world.ThingsOf(ThingKind.ExplosiveCharge).Any(t => t.Pos == spot) && world.Backpack[Explosives.Item] == 0, "the charge standing on the ground", 4);
        var charge = world.ThingsOf(ThingKind.ExplosiveCharge).First(t => t.Pos == spot);
        await Until(() => view.Pick(view.Screen(spot, .15f))?.Id == charge.Id, "the charge becoming clickable", 4);
        await RightClick(spot, .15f);
        Require(panel.Selection.Thing == charge.Id && panel.HeadingTitle.Text == "Explosive charge", "a right click on a placed charge should show its panel");
        var light = Named("light_fuse")!;
        Require(light.Text == "Light the fuse" && light.Disabled && HasLabel(panel, "Requires a torch"),
            "without a burning torch the Light the fuse button should be greyed out and say it requires a torch");
        LightCaveTorch(Hosted);
        await Until(() => !light.Disabled && !HasLabel(panel, "Requires a torch"), "a burning torch making the fuse lightable", 4);
        await Click(light);
        await Until(() => Explosives.IsLit(charge) && light.Disabled && Named("pick_up_charge")!.Disabled, "the fuse burning and the charge fixed to the ground", 4);
        // The check stops the fuse of the charge it placed: a blast here would fell the trees later checks stand by.
        Hosted.Find(charge.Id)!.Fuse = 0;
        await Until(() => !Named("pick_up_charge")!.Disabled, "the charge free to pick up again", 4);
        await Click(Named("pick_up_charge")!);
        await Until(() => world.Find(charge.Id) == null && world.Backpack[Explosives.Item] == 1, "the charge back in the backpack", 4);
        await CloseWithEsc();
        Drop(Hosted, Explosives.Item); Drop(Hosted, World.TorchItem); Hosted.PutOutTorch();
        SetHotbarSlot(Hosted, 8, previous);
        await Frames();
    }
}
