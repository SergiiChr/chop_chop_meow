using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene CokeFurnaceNetScene => new("industrial-coke-furnace", null, HostSharesFurnacePour, GuestPoursTheMold, Slow: true);

    private async Task HostSharesFurnacePour(PlayerState guest) {
        await Signaled("casting-guest-ready");
        var start = guest.Pos;
        float health = guest.Health;
        // Other scenes leave buildings in the clearing. Allow a full walk around the mold and both sides of the pot.
        var ground = from radius in Enumerable.Range(4, 50)
                     from turn in Enumerable.Range(0, 16)
                     select (Terrain.Spawn + Vector2.FromAngle(turn * Mathf.Tau / 16) * radius).Round();
        var site = ground.First(at => Hosted.Things.All(thing => thing.Pos.DistanceTo(at) > 4.5f)
            && Enumerable.Range(-3, 7).All(x => Enumerable.Range(-3, 7).All(y => Hosted.CanStand(at + new Vector2(x, y)))));
        var furnace = Furnace(Hosted, CastingOutcome.Spill, site: site);
        // Start with two pieces on the tray and a hot pot so both walks happen in the connected game.
        furnace.PotBars = 9;
        furnace.CokeSeconds = 60;
        furnace.Heat = World.SteelHeat;
        furnace.MeltSeconds = 2;
        furnace.Casting = new(CastingPhase.Defective, Bars: 4);
        Warp(guest, Hosted.CokeFurnace.WorkSpot(furnace, CastingAction.Remelt));
        await Until(() => furnace.Casting is { Phase: CastingPhase.Remelting } && furnace.Progress == CastingReturn.SecondPiece
            && guest.Pos.DistanceTo(IndustrialCokeFurnace.OutputAt(furnace)) < 1.3f, "the guest walking back for the second piece", 16);
        await Until(() => furnace.PotBars == 13 && furnace.Casting?.Phase == CastingPhase.Molten, "both pieces back in the pot", 15);
        await Until(() => furnace.Casting is { Phase: CastingPhase.Pouring, Worker: false } casting && casting.OperatorId == guest.Id,
            "the host starting the guest's pour");
        await Signaled("casting-guest-saw-spill");
        Require(furnace.PotBars == 6 && Hosted.ThingsOf(ThingKind.SteelBeam).Count == 1 && furnace.Inventory[IndustrialCokeFurnace.Waste] == 1 && guest.Health == health - 28,
            "The host should apply the spill and the guest's burn once.");
        SetNeeds(guest, health: health);
        Warp(guest, start);
        RemoveThings(Hosted, t => t == furnace || t.Kind == ThingKind.SteelBeam && t.Pos == IndustrialCokeFurnace.OutputAt(furnace));
    }

    private async Task GuestPoursTheMold() {
        WorkerSafetyIncident? seen = null;
        int heard = sounds.Played;
        void See(WorkerSafetyIncident incident) => seen = incident;
        view.WorkerSafetyIncidentShown += See;
        try {
            Signal("casting-guest-ready");
            await Until(() => world.ThingsOf(ThingKind.IndustrialCokeFurnace) is { Count: 1 } furnaces
                && furnaces[0].Casting is { Phase: CastingPhase.Defective }
                && world.CokeFurnace.AtStand(furnaces[0], CastingAction.Remelt), "the guest arriving at the tray");
            var furnace = world.ThingsOf(ThingKind.IndustrialCokeFurnace)[0];
            float health = world.Health;
            int workWarp = world.Me.Warp;
            panel.Select(furnace);
            await Click("operate_coke_furnace");
            await Until(() => furnace.Casting is { Phase: CastingPhase.Remelting } && CastingReturn.Carrying(furnace.Progress),
                "the guest picking up the first piece", 5);
            await Until(() => furnace.PotBars == 13 && furnace.Casting?.Phase == CastingPhase.Molten, "the guest remelting the casting", 30);
            await Until(() => OnPage("pour_gauge") is Godot.Range { Visible: true }, "the pour gauge after remelting", 3);
            await Holding(Key.Space, async () => {
                await Until(() => furnace.Casting is { Phase: CastingPhase.Pouring } && furnace.Progress > 0, "the guest walking to the tap and pouring");
                await Until(() => sounds.Holding(IndustrialCokeFurnace.PourSound), "the guest hearing steel flow");
                await Until(() => sounds.Heard(IndustrialCokeFurnace.OverflowSound, heard), "the guest hearing steel run over the rim");
            });
            await Until(() => seen?.Cue == IndustrialCokeFurnace.SpillCue
                && sounds.Heard(IndustrialCokeFurnace.SplashSound, heard), "the window showing the spill and playing its sound");
            await Until(() => furnace.Casting is { Phase: CastingPhase.Tipping, Bars: 0, OperatorId: > 0 } && furnace.Progress > 0,
                "the guest working the mold lever after the spill");
            await Until(() => furnace.PotBars == 6 && world.ThingsOf(ThingKind.SteelBeam).Count == 1 && furnace.Inventory[IndustrialCokeFurnace.Waste] == 1 && world.Health == health - 28,
                "the window receiving the Steel waste and reduced health");
            Require(world.CokeFurnace.AtStand(furnace, CastingAction.Tip),
                "The burned operator must finish tipping without a second action or a shove away from the tap.");
            await CloseWithEsc();
            Signal("casting-guest-saw-spill");
            await Until(() => world.Me.Warp != workWarp && world.Health == health && world.Find(furnace.Id) == null,
                "the host restoring the guest and removing the furnace before the next scene", 5);
        } finally { view.WorkerSafetyIncidentShown -= See; }
    }
}
