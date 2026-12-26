using System.Threading.Tasks;
using Godot;
using static Checks;
using static FishNetSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene FishNetNetScene => new("fish-net", null, HostSharesFishNet, GuestSetsAndRetrievesFishNet);

    private async Task HostSharesFishNet(PlayerState guest) {
        var guestStart = guest.Pos;
        var pier = PlaceFinishedPier(Hosted);
        var boat = Hosted.Boats.PlaceDocked(pier, 2);
        Warp(guest, pier.ToWorld(new Vector2(1, 10.95f)));
        Hosted.As(guest, () => Give(Hosted, FishNets.Item));
        Require(Hosted.As(guest, () => Hosted.Boats.Board(boat)), "the guest should board the docked boat");
        await Until(() => guest.BoatStep == BoatStep.None, "the guest taking their seat");
        Hosted.As(guest, () => SkipVoyage(Hosted, boat));
        Signal("guest-near-sea-school");
        await HoldFishNetHandling(guest, collecting: false);
        await Signaled("guest-saw-fish-net");
        guest.FishNetHandling = null;
        Require(Hosted.FishNets.Deployed.Count == 1 && guest.Backpack[FishNets.Item] == 0,
            "the host should store the deployed net and spend it from the guest's backpack");
        SkipClock(Hosted, Hosted.Data.HourSeconds);
        await HoldFishNetHandling(guest, collecting: true);
        await Signaled("guest-saw-fish-catch");
        guest.FishNetHandling = null;
        Require(Hosted.FishNets.Deployed.Count == 0 && guest.Backpack[FishingRod.RawFish] == 4 && guest.Backpack[FishNets.Item] == 1,
            "the host should remove the float and put the net and catch in the guest's backpack");
        boat.Pos = Hosted.Boats.DockPoint(pier, 2);
        Require(Hosted.As(guest, () => Hosted.Boats.Leave()), "the guest should be able to disembark alongside the dock");
        await Until(() => guest.BoatId == 0, "the guest stepping ashore");
        var chest = Hosted.Add(ThingKind.Chest, guest.Pos);
        Hosted.As(guest, () => {
            Hosted.Transfer(Hosted.Backpack, chest.Inventory, FishingRod.RawFish, 4);
            Hosted.Transfer(Hosted.Backpack, chest.Inventory, FishNets.Item, 1);
        });
        RemoveThings(Hosted, t => t == boat || t == pier || t == chest);
        Warp(guest, guestStart);
    }

    /// <summary>
    /// Keeps a throw or haul at its start.
    /// Either lasts about a second, so a guest that stalls would only see the net after it.
    /// </summary>
    private async Task HoldFishNetHandling(PlayerState guest, bool collecting) {
        await Until(() => guest.FishNetHandling?.Collecting == collecting, collecting ? "the guest hauling the net in" : "the guest throwing the net");
        guest.FishNetHandling = guest.FishNetHandling!.Value with { StartedAt = Hosted.Time + Hosted.Data.HourSeconds };
    }

    private async Task GuestSetsAndRetrievesFishNet() {
        await CloseWithEsc();
        await Signaled("guest-near-sea-school");
        await Until(() => world.Me.BoatId != 0 && world.Player.DistanceTo(School) < 3 && world.Backpack[FishNets.Item] == 1,
            "the guest seeing the school within reach and the net in their backpack");
        world.SelectInHand(FishNets.Item);
        // The camera follows the drawn rider. Wait for rendering to catch up with the fixture's jump from the dock.
        await Until(() => {
            var feet = view.PlayerRig.Root.GlobalPosition;
            return new Vector2(feet.X, feet.Z).DistanceTo(world.Player) < .35f;
        }, "the drawn rower reaching the school before aiming at it");
        await RightClick(School, Beach.LevelAtTide(world.Beach.Tide));
        await Until(() => world.FishNets.Deployed.Count == 1 && world.Backpack[FishNets.Item] == 0,
            "the guest seeing their net set by real right mouse input");
        var net = world.FishNets.Deployed[0];
        Require(world.Me.FishNetHandling is { Collecting: false } cast && cast.NetId == net.Id && cast.Position == net.Position,
            "the guest's player update should describe the throw at the deployed net");
        Signal("guest-saw-fish-net");
        await Until(() => world.FishNets.Ready(net), "the guest seeing the net's fill time elapse");
        var band = FishNetView.FloatPose(world, net.Position, still: false) * FishNetShape.FloatPick;
        await RightClick(new Vector2(band.X, band.Z), band.Y);
        await Until(() => world.FishNets.Deployed.Count == 0 && world.Backpack[FishingRod.RawFish] == 4 && world.Backpack[FishNets.Item] == 1,
            "the guest lifting the float and receiving the batch by real right mouse input");
        Require(world.Me.FishNetHandling is { Collecting: true } haul && haul.NetId == net.Id && haul.Position == net.Position,
            "the guest's player update should describe the haul from the former float");
        Signal("guest-saw-fish-catch");
        await Until(() => world.Me.BoatId == 0, "the guest seeing the return to shore");
    }
}
