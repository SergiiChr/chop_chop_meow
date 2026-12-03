using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene ChargeNetScene => new("charge", null, HostSeesTheGuestsChargeGoOff, GuestPutsDownAndLightsACharge);

    private async Task HostSeesTheGuestsChargeGoOff(PlayerState guest) {
        // Open ground with room for the charge and nothing built within reach of the blast, so nothing the session's other scenes use is lost.
        var open = Enumerable.Range(2, 40).SelectMany(far => Enumerable.Range(0, 16).Select(turn => (Terrain.Spawn + Vector2.FromAngle(turn * Mathf.Tau / 16) * far).Round()))
            .First(at => Hosted.Things.All(thing => thing.Pos.DistanceTo(at) > (thing.IsResource ? 3.5f : Explosives.BlastRadius + 4))
                && Enumerable.Range(0, 8).All(turn => Hosted.CanStand(at + Vector2.FromAngle(turn * Mathf.Tau / 8) * 3)));
        guest.Pos = open; guest.Warp++;
        Give(guest, Explosives.Item);
        Give(guest, World.TorchItem);
        guest.Torch = 30; guest.TorchLit = true;
        foreach (var cell in guest.Backpack.Layout) if (cell.Hotbar == 9) cell.Hotbar = 0;
        guest.HotbarSlots[8] = Explosives.Item;
        await Until(() => Hosted.ThingsOf(ThingKind.ExplosiveCharge).Any(Explosives.IsLit), "the guest lighting the fuse of the charge they put down", 30);
        var charge = Hosted.ThingsOf(ThingKind.ExplosiveCharge).First(Explosives.IsLit);
        Require(guest.Backpack[Explosives.Item] == 0 && Hosted.Backpack[Explosives.Item] == 0, "the charge on the ground should be the guest's own, and the host should have gained none");
        await Until(() => world.Find(charge.Id) is Thing seen && Explosives.IsLit(seen), "the host's window showing the guest's fuse burning");
        // Both get clear before it goes off, and the rest of the fuse is skipped.
        var clear = Enumerable.Range(0, 16).Select(turn => charge.Pos + Vector2.FromAngle(turn * Mathf.Tau / 16) * 9)
            .Where(at => Hosted.CanStand(at) && Hosted.CanStand(at + Vector2.Right)).ToArray();
        Require(clear.Length > 0, $"open ground should lie nine metres from the charge at {charge.Pos}");
        guest.Pos = clear[0]; guest.Warp++;
        Hosted.Me.Pos = clear[0] + Vector2.Right; Hosted.Me.Warp++;
        charge.Fuse = 1;
        await Until(() => Hosted.Find(charge.Id) == null, "the charge going off", 6);
        Require(guest.RespawnIn == 0 && Hosted.Me.RespawnIn == 0, "nine metres from the charge both players should live");
        await Until(() => world.Find(charge.Id) == null && world.Explosives.Recent.Any(blast => blast.Pos == charge.Pos), "the host's window showing the blast");
        Signal("charge-blown", GD.VarToStr(charge.Pos));
        await Signaled("charge-blast-seen");
        Drop(guest, World.TorchItem); guest.TorchLit = false; guest.Torch = 0;
    }

    private async Task GuestPutsDownAndLightsACharge() {
        await CloseWithEsc();
        await Until(() => world.HotbarItem(8) == Explosives.Item && world.Backpack[Explosives.Item] == 1 && world.TorchLit, "the guest receiving a charge and a burning torch");
        await Frames(4);
        await KeyStroke(Key.Key9);
        var home = world.Player;
        var spots = SpotsNearby().Where(p => p.DistanceTo(home) < 3.2f && Uncovered(view.Screen(p))
            && world.Construction.PlacementBlock(ThingKind.ExplosiveCharge, p, Explosives.Item) == null).Take(1).ToArray();
        Require(spots.Length > 0, $"the guest at {home} should find ground for the charge, but: " + string.Join(" | ", SpotsNearby().Where(p => p.DistanceTo(home) < 3.2f)
            .Select(p => $"{p} {(Uncovered(view.Screen(p)) ? "" : "covered ")}{world.Construction.PlacementBlock(ThingKind.ExplosiveCharge, p, Explosives.Item)}")));
        var spot = spots[0];
        await Click(view.Screen(spot));
        await Until(() => world.ThingsOf(ThingKind.ExplosiveCharge).Any(t => t.Pos == spot) && world.Backpack[Explosives.Item] == 0, "the guest's charge standing on the ground");
        var charge = world.ThingsOf(ThingKind.ExplosiveCharge).First(t => t.Pos == spot);
        await Until(() => view.Pick(view.Screen(spot, .15f))?.Id == charge.Id, "the charge becoming clickable");
        await RightClick(spot, .15f);
        await Until(() => Named("light_fuse") is { Disabled: false }, "the Light the fuse button for a guest with a burning torch");
        await Click(Named("light_fuse")!);
        await Until(() => Explosives.IsLit(charge), "the guest's fuse burning");
        var blown = GD.StrToVar(await Signaled("charge-blown")).AsVector2();
        await Until(() => world.Find(charge.Id) == null && world.Explosives.Recent.Any(blast => blast.Pos == blown), "the guest's window showing the blast");
        Require(!world.Dead && world.Player.DistanceTo(blown) > Explosives.BlastRadius, "the guest should have been moved clear of the blast and live");
        await CloseWithEsc();
        Signal("charge-blast-seen");
    }
}
