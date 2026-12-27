using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static DeerSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene DeerNetScene => new("valley-deer", null, HostSharesDeerVisit, GuestSeesDeerVisit);
    private NetScene DeerHuntingNetScene => new("deer-hunting", null,
        guest => HostSharesDownedDeer(guest, feed: false), () => GuestInspectsAndShootsDeer(feed: false));
    private NetScene WolfDeerNetScene => new("wolf-deer-feeding", null,
        guest => HostSharesDownedDeer(guest, feed: true), () => GuestInspectsAndShootsDeer(feed: true));
    private static readonly Vector2 DeerHuntingGround = Terrain.Point(105, 0);

    private async Task HostSharesDeerVisit(PlayerState guest) {
        var bush = PutBushInDeerHabitat(Hosted);
        var trail = UntilHoofprints(Hosted, bush);
        var deer = Hosted.Deer.Herd.First(d => d.Pos.DistanceTo(trail.Pos) < 1.5f);
        Signal("valley-deer-browsed", $"{deer.Id},{bush.Id}");
        await Signaled("valley-deer-seen");
        RemoveThings(Hosted, t => t == bush);
    }

    private async Task GuestSeesDeerVisit() {
        var ids = (await Signaled("valley-deer-browsed")).Split(',');
        int deerId = int.Parse(ids[0]), bushId = int.Parse(ids[1]);
        await Until(() => world.Deer.Find(deerId) is ValleyDeer deer && deer.Distance > 0 &&
            world.Find(bushId) is Thing { Remaining: 21 } bush &&
            world.Deer.Hoofprints.Any(mark => mark.Bush == bushId && mark.Pos.DistanceTo(bush.Pos) < 1.25f),
            "the guest receiving the moving deer, browsed bush and hoofprints", 8);
        Signal("valley-deer-seen");
    }

    private async Task HostSharesDownedDeer(PlayerState guest, bool feed) {
        var (home, guestHome, oldSlot, oldActive) = (Hosted.Player, guest.Pos, guest.HotbarSlots[8], guest.ActiveHotbar);
        string gun = GiveShotgun(Hosted, guest, Shotguns.Barrels);
        SetHotbarSlot(guest, 8, gun);
        guest.Pos = DeerHuntingGround - NetSwingAim * 5.4f; guest.Warp++;
        Hosted.Me.Pos = guest.Pos - NetSwingAim * 3; Hosted.Me.Warp++;
        RemoveThings(Hosted, thing => thing.Pos.DistanceSquaredTo(DeerHuntingGround) < 8 * 8 && !thing.IsPage);
        var deer = feed ? PlaceLoneDeer(Hosted) : Hosted.Deer.Herd[0];
        StandDeer(Hosted, deer, DeerHuntingGround);
        Signal("deer-hunting-target", deer.Id.ToString());
        await Until(() => deer.Activity == DeerActivity.Downed, "the guest's shot leaving a downed deer on the server", 10);
        await Until(() => world.Deer.Find(deer.Id)?.Activity == DeerActivity.Downed, "the downed deer in the host's window");
        await Signaled("deer-hunting-down");
        Drop(guest, gun); SetHotbarSlot(guest, 8, oldSlot);
        Hosted.As(guest, () => Hosted.SelectHotbar(oldActive));
        if (feed) await HostSharesTheWolfsMeal(guest, deer);
        guest.Pos = guestHome; guest.Warp++;
        Hosted.Me.Pos = home; Hosted.Me.Warp++;
        Signal("deer-hunting-home", GD.VarToStr(guestHome));
        await Signaled("deer-hunting-returned");
    }

    private async Task GuestInspectsAndShootsDeer(bool feed) {
        int id = int.Parse(await Signaled("deer-hunting-target"));
        await CloseWithEsc();
        await Until(() => world.Player.DistanceTo(DeerHuntingGround - NetSwingAim * 5.4f) < .1f &&
            Shotguns.Is(world.HotbarItem(8)) && world.Deer.Find(id)?.Pos == DeerHuntingGround,
            "the guest standing near the same deer with a loaded shotgun");
        await KeyStroke(Key.Key9);
        await Until(() => player.ArmedWith == world.HotbarItem(8) &&
            view.PickDeer(view.Screen(DeerHuntingGround, DeerBody.ChestHeight), float.MaxValue)?.Id == id,
            "the guest ready to shoot the deer drawn under the pointer");
        int posted = messages.Posted;
        await Click(view.Screen(DeerHuntingGround, DeerBody.ChestHeight));
        await Until(() => messages.Posted > posted && messages.Last == "Aggression: Low · Alone.", "the clicked deer showing its Aggression and reason");
        bool sawFatalImpact = false;
        void SawImpact(CombatImpact hit) {
            if (hit.Kind == CombatantKind.Deer && hit.Id == id && hit.Fatal && hit.Blood) sawFatalImpact = true;
        }
        net.CombatImpacted += SawImpact;
        try {
            await RightClick(DeerHuntingGround, DeerBody.ChestHeight);
            await Until(() => world.Deer.Find(id) is { Activity: DeerActivity.Downed, Health: 0 }, "the guest seeing that same deer downed", 10);
            await Until(() => sawFatalImpact, "the guest receiving the fatal deer impact", 4);
        } finally { net.CombatImpacted -= SawImpact; }
        Signal("deer-hunting-down");
        if (feed) await GuestSeesTheWolfsMeal(id);
        var home = GD.StrToVar(await Signaled("deer-hunting-home")).AsVector2();
        await Until(() => world.Player.DistanceTo(home) < .05f && player.ArmedWith == null,
            "the guest's window restoring their previous position and putting the shotgun away");
        Signal("deer-hunting-returned");
    }

    private async Task HostSharesTheWolfsMeal(PlayerState guest, ValleyDeer deer) {
        Hosted.Me.Pos = guest.Pos = WolfMealSteps.FarAway;
        Hosted.Me.Warp++; guest.Warp++;
        NourishEveryone(Hosted);
        RunUntilDawn(Hosted);
        NourishEveryone(Hosted);
        RunUntilNight(Hosted); ShutDens(Hosted); NourishEveryone(Hosted);
        var wolf = WolfDeerSteps.WolfAtDeer(Hosted);
        await Until(() => deer.MeatRemoved > 0 && wolf.Feeding, "the server's wolf feeding on the deer the guest shot", 8);
        Signal("deer-hunting-feeding", Hosted.Day.ToString());
        await Signaled("deer-hunting-feeding-seen");

        SafeTick(Hosted, Hosted.Data.HourSeconds + 2, step: .1f, until: () => deer.MeatLeft == 0);
        Require(deer.MeatLeft == 0 && wolf.Mode == WolfMode.Home, "the server should send the fed wolf home and leave no meat on the deer");
        guest.Pos = deer.Pos - NetSwingAim * 1.25f; guest.Warp++;
        Signal("deer-hunting-eaten", GD.VarToStr(guest.Pos));
        await Signaled("deer-hunting-eaten-seen");
        RemoveWolves(Hosted, w => w == wolf);
        RunUntilMorning(Hosted); NourishEveryone(Hosted);
    }

    private async Task GuestSeesTheWolfsMeal(int id) {
        int night = int.Parse(await Signaled("deer-hunting-feeding"));
        await Until(() => world.WolfPatrols.LastDeerFeedingNight == night && world.WolfPatrols.OpeningPhase < 17f / 24 &&
            world.Deer.Find(id) is { MeatRemoved: > 0 } &&
            world.Wolves.Any(wolf => wolf.DeerId == id && wolf.Feeding), "the guest receives the feeding wolf, the amount eaten and that night's result");
        Signal("deer-hunting-feeding-seen");

        var at = GD.StrToVar(await Signaled("deer-hunting-eaten")).AsVector2();
        await Until(() => world.Player.DistanceTo(at) < .1f && world.Deer.Find(id) is { MeatLeft: 0 } && player.ArmedWith == null &&
            view.PickDeer(view.Screen(DeerHuntingGround, .2f), float.MaxValue)?.Id == id, "the guest can see the fully eaten deer nearby");
        int posted = messages.Posted, meat = world.Backpack["raw_meat"];
        await RightClick(DeerHuntingGround, .2f);
        await Until(() => messages.Posted > posted && messages.Last == "No meat left on this deer.", "the server refuses to give the guest meat from an eaten deer");
        Require(world.Backpack["raw_meat"] == meat, "recovering from an eaten deer must give the guest no meat");
        Signal("deer-hunting-eaten-seen");
        await Until(() => world.Day == night + 1 && world.WolfPatrols.OpeningPhase == 17f / 24,
            "the guest receives the reset to 23:00 after dawn");
    }
}
