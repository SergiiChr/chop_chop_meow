using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>
    /// The network scene of the shotgun: the guest aims and shoots at a wolf the host puts 3 m from it, the host decides what the pellets hit, and both windows see the shot and the wounded carcass.
    /// </summary>
    private NetScene ShotgunNetScene => new("shotgun", null, HostSeesTheGuestShootAWolf, GuestShootsAWolfThroughTheHost, Slow: true);

    private async Task HostSeesTheGuestShootAWolf(PlayerState guest) {
        string gun = GiveShotgun(Hosted, guest, Shotguns.Barrels);
        SetHotbarSlot(guest, 8, gun);
        // By day wolves are calmed and sent home at once.
        RunUntilNight(Hosted); ShutDens(Hosted); SetNeeds(guest, 100, 100, 100);
        var stood = GD.StrToVar(await Signaled("shotgun-ready")).AsVector2();
        await Until(() => guest.Pos.DistanceTo(stood) < .05f && guest.Selected == gun, "the host hearing that the guest holds the shotgun ready");
        // The host's own player stands three steps behind the guest, out of the shot, whatever the scene before left them.
        Hosted.Me.Pos = guest.Pos - NetSwingAim * 3; Hosted.Me.Warp++;
        var wolf = PlaceWolf(Hosted, new Wolf { Pos = guest.Pos + NetSwingAim * 3, Target = guest.Id, Heading = (-NetSwingAim).Angle(), Howl = 30, HowlLength = 30 });
        int seen = view.ShotsShown;
        Signal("shotgun-wolf", GD.VarToStr(wolf.Pos));
        await Until(() => view.OtherAnimation(guest.Id) == ActorAction.Aim && view.ShotgunShown(guest.Id), "the host seeing the guest aim the shotgun", 10);
        await Until(() => !Hosted.Wolves.Contains(wolf), "the guest's shot killing the wolf 3 m off", 20);
        var carcass = Hosted.ThingsOf(ThingKind.WolfCorpse).ToList().MinBy(thing => thing.Pos.DistanceTo(wolf.Pos))!;
        Require(carcass.Wound != Wound.None && Shotguns.Loaded(new InventoryView(guest.Backpack), gun) == 1,
            "one shell of the guest's should be spent and the wolf killed from 3 m should be wounded");
        await Until(() => view.ShotsShown > seen && world.Find(carcass.Id)?.Wound == carcass.Wound, "the host's window showing the guest's shot and the wounded carcass", 5);
        await Signaled("shotgun-fired");
        Drop(guest, gun); guest.HotbarSlots[8] = "";
        RemoveWolves(Hosted, _ => true); RemoveThings(Hosted, thing => thing == carcass);
        RunUntilMorning(Hosted); NourishEveryone(Hosted);
        Signal("shotgun-over");
    }

    private async Task GuestShootsAWolfThroughTheHost() {
        await CloseWithEsc();
        await Until(() => Shotguns.Is(world.HotbarItem(8)) && Shotguns.Loaded(world.Backpack, world.HotbarItem(8)) == Shotguns.Barrels, "the guest receiving a loaded shotgun on slot 9");
        string gun = world.HotbarItem(8);
        await KeyStroke(Key.Key9);
        await Until(() => player.ArmedWith == gun, "the guest holding the shotgun ready", 5);
        Signal("shotgun-ready", GD.VarToStr(world.Player));
        var at = GD.StrToVar(await Signaled("shotgun-wolf")).AsVector2();
        await Until(() => world.Wolves.Any(wolf => wolf.Pos.DistanceTo(at) < .5f), "the host's wolf showing up 3 m from the guest", 30);
        int seen = view.ShotsShown;
        await Hover(view.Screen(at, Shotguns.WolfMiddle));
        await Until(() => aimDot.Shown && view.PlayerAnimation == ActorAction.Aim, "the guest aiming at the wolf", 5);
        await RightClick(at, Shotguns.WolfMiddle);
        await Until(() => Shotguns.Loaded(world.Backpack, gun) == 1 && view.ShotsShown > seen, "the guest's window showing its own shot, one shell spent", 10);
        await Until(() => world.Wolves.Count == 0 && world.ThingsOf(ThingKind.WolfCorpse).Any(thing => thing.Wound != Wound.None), "the guest's window showing the wolf dead and wounded", 10);
        Signal("shotgun-fired");
        await Signaled("shotgun-over");
        await Until(() => world.Backpack[gun] == 0 && player.ArmedWith == null, "the guest's window showing the shotgun taken away again");
    }
}
