using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunExplosiveUIChecks() {
        await TestClean(CheckAChargeIsPutDownFromTheHotbarAndStruckAlight);
        await TestClean(CheckABlastedDenLeavesAHollow);
    }

    private async Task CheckAChargeIsPutDownFromTheHotbarAndStruckAlight() {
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
        Require(light.Text == "Light the fuse" && !light.Disabled, "without a torch the Light the fuse button should still be offered");
        // The charge stands out of reach for flint and steel, so the click first walks the player up to it.
        Warp(Hosted, spot + (home - spot).Normalized() * 2.5f);
        await Until(() => world.Player.DistanceTo(spot) > Explosives.FlintReach, "the player standing a few steps from the charge", 4);
        await Click(light);
        await Until(() => world.Player.DistanceTo(spot) < Explosives.FlintReach && light.Disabled && !Explosives.IsLit(charge),
            "the player walking up to the charge and striking flint and steel at its fuse", 8);
        await Until(() => Explosives.IsLit(charge) && light.Disabled && Named("pick_up_charge")!.Disabled, "the fuse burning and the charge fixed to the ground", 6);
        // The check stops the fuse of the charge it placed: a blast here would fell the trees later checks stand by.
        Hosted.Find(charge.Id)!.Fuse = 0;
        await Until(() => !Named("pick_up_charge")!.Disabled, "the charge free to pick up again", 4);
        await Click(Named("pick_up_charge")!);
        await Until(() => world.Find(charge.Id) == null && world.Backpack[Explosives.Item] == 1, "the charge back in the backpack", 4);
        await CloseWithEsc();
        Drop(Hosted, Explosives.Item);
        SetHotbarSlot(Hosted, 8, previous);
        await WarpAndWait(home);
        await Until(() => world.HotbarItem(8) == previous && world.Backpack[Explosives.Item] == 0, "the old hotbar slot restored and the charge removed", 2);
    }

    private async Task CheckABlastedDenLeavesAHollow() {
        const int den = 1;
        var rock = (Node3D)view.FindChild("Den2", true, false);
        Require(rock.Visible, "a den's rock should be drawn while the den stands");
        Hosted.Add(ThingKind.ExplosiveCharge, WolfPatrols.Dens[den].Door).Fuse = .3f;
        await Until(() => world.WolfPatrols.Destroyed(den), "the charge bringing the den down", 6);
        await Until(() => !rock.Visible, "the den's rock gone, with the hollow cut into the slope", 4);
        // Later checks need every den: it stands again, and the slope is put back.
        StandDenAgain(Hosted, den);
        await Until(() => rock.Visible, "the den's rock drawn again", 4);
    }
}
