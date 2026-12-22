using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A guest loads worms, casts, reels and restrings, and the server runs each step for them.</summary>
    private NetScene FishingRodNetScene => new("fishing-rod", null, HostRunsTheGuestsFishing, GuestFishesFromTheLakeBank, Slow: true);

    private static readonly Vector2 FishingBank = Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
    private static Vector2 FishingSchool => FishingBank - Terrain.Seaward * 4;

    private async Task HostRunsTheGuestsFishing(PlayerState guest) {
        var home = guest.Pos;
        // An earlier scene may have sent this school elsewhere, so it starts where it first lies.
        Hosted.S.FishSchoolRelocations.Clear();
        Require(Hosted.FishSchools.SchoolAt(FishingWater.Lake, FishingSchool) != null, "a lake school should lie off the fishing bank");
        string rod = Hosted.As(guest, () => GiveFishingRod(Hosted));
        Give(guest, FishingRod.Worm, 3);
        Give(guest, FishingRod.NettleFishLine);
        Warp(guest, FishingBank);
        Signal("fishing-ready", rod);
        await Until(() => guest.InHand == rod && Hosted.As(guest, () => Hosted.FishingRod.LoadedLure(rod)) == (FishingRod.Worm, 3),
            "the server putting the rod in the guest's hand and loading their worms into it", 8);
        await Until(() => guest.FishingCast is { Stage: FishingStage.Waiting or FishingStage.Bite, Water: FishingWater.Lake },
            "the server casting the guest's line into the school", 8);
        // A larger fish snaps the line instead of landing.
        await Until(() => guest.FishingCast == null && (guest.Backpack[FishingRod.RawFish] == 1 || guest.Backpack.Object(rod)!.LineSnapped),
            "the server judging the guest's reel during the bite", 12);
        guest.Backpack.Object(rod)!.LineSnapped = true;
        Signal("fishing-line-snapped");
        await Until(() => !guest.Backpack.Object(rod)!.LineSnapped && guest.Backpack[FishingRod.NettleFishLine] == 0,
            "the server restringing the guest's rod with their line", 8);
        await Signaled("fishing-done");
        Drop(guest, rod); Drop(guest, FishingRod.Worm); Drop(guest, FishingRod.RawFish);
        Warp(guest, home);
    }

    private async Task GuestFishesFromTheLakeBank() {
        string rod = await Signaled("fishing-ready");
        await Until(() => world.Backpack[rod] == 1 && world.Backpack[FishingRod.Worm] == 3 && world.Player.DistanceTo(FishingBank) < .1f,
            "the guest on the lake bank with a rod and worms", 10);
        world.SelectInHand(rod);
        world.FishingRod.MoveLure(rod, FishingRod.Worm, 3, true);
        await Until(() => world.FishingRod.LoadedLure(rod) == (FishingRod.Worm, 3), "the guest seeing the worms in their rod", 8);
        Require(world.FishingRod.CastAt(FishingSchool), "the guest's cast should go to the server");
        await Until(() => world.FishingRod.Cast is { Stage: FishingStage.Bite }, "a bite on the guest's line", 10);
        Require(world.FishingRod.Reel(), "the guest's reel should go to the server");
        await Until(() => world.FishingRod.Cast == null && (world.Backpack[FishingRod.RawFish] == 1 || world.FishingRod.LineSnapped(rod)),
            "the guest seeing the reel's outcome", 10);
        await Signaled("fishing-line-snapped");
        await Until(() => world.FishingRod.LineSnapped(rod), "the guest seeing the snapped line", 5);
        Require(world.FishingRod.Restring(), "the guest's restring should go to the server");
        await Until(() => !world.FishingRod.LineSnapped(rod) && world.Backpack[FishingRod.NettleFishLine] == 0,
            "the guest seeing their rod restrung", 8);
        world.SelectInHand("");
        Signal("fishing-done");
    }
}
