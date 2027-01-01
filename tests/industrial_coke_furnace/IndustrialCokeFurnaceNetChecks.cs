using System.Threading.Tasks;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene CokeFurnaceNetScene => new("industrial-coke-furnace", null, HostSharesFurnacePour, GuestPoursTheMold);

    private async Task HostSharesFurnacePour(PlayerState guest) {
        await Signaled("casting-guest-ready");
        var start = guest.Pos;
        float health = guest.Health;
        var furnace = Furnace(Hosted, CastingOutcome.Spill);
        // The simulation check covers melting. Start with a charge ready so the network check covers the guest's pour and incident.
        furnace.PotBars = 13;
        furnace.CokeSeconds = 60;
        furnace.Heat = World.SteelHeat;
        furnace.MeltSeconds = 2;
        furnace.Casting = new(CastingPhase.Molten);
        Warp(guest, IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour));
        await Until(() => furnace.Casting is { Phase: CastingPhase.Pouring, Worker: false } casting && casting.OperatorId == guest.Id,
            "the host starting the guest's pour");
        await Signaled("casting-guest-saw-spill");
        Require(furnace.PotBars == 6 && furnace.Casting is { Phase: CastingPhase.Defective, Bars: 6 } && furnace.Inventory[IndustrialCokeFurnace.Waste] == 1 && guest.Health == health - 28,
            "The host should apply the spill and the guest's burn once.");
        SetNeeds(guest, health: health);
        Warp(guest, start);
        RemoveThings(Hosted, t => t == furnace);
    }

    private async Task GuestPoursTheMold() {
        WorkerSafetyIncident? seen = null;
        int heard = sounds.Played;
        void See(WorkerSafetyIncident incident) => seen = incident;
        view.WorkerSafetyIncidentShown += See;
        try {
            Signal("casting-guest-ready");
            await Until(() => world.ThingsOf(ThingKind.IndustrialCokeFurnace) is { Count: 1 } furnaces
                && furnaces[0].Casting is { Phase: CastingPhase.Molten }
                && world.CokeFurnace.AtStand(furnaces[0], CastingAction.Pour), "the guest arriving at a molten charge");
            var furnace = world.ThingsOf(ThingKind.IndustrialCokeFurnace)[0];
            float health = world.Health;
            int workWarp = world.Me.Warp;
            world.CokeFurnace.Operate(furnace, CastingAction.Pour);
            await Until(() => furnace.Casting is { Phase: CastingPhase.Pouring } && furnace.Progress > 0, "the window receiving the visible pouring progress");
            await Until(() => seen?.Cue == IndustrialCokeFurnace.SpillCue
                && sounds.Heard(IndustrialCokeFurnace.IncidentSound, heard), "the window showing the spill and playing its sound");
            await Until(() => furnace.Casting is { Phase: CastingPhase.Tipping, Bars: 6, OperatorId: > 0 } && furnace.Progress > 0,
                "the guest working the mold lever after the spill");
            await Until(() => furnace.PotBars == 6 && furnace.Casting is { Phase: CastingPhase.Defective, Bars: 6 } && furnace.Inventory[IndustrialCokeFurnace.Waste] == 1 && world.Health == health - 28,
                "the window receiving the Steel waste and reduced health");
            Require(world.CokeFurnace.AtStand(furnace, CastingAction.Tip),
                "The burned operator must finish tipping without a second action or a shove away from the tap.");
            Signal("casting-guest-saw-spill");
            await Until(() => world.Me.Warp != workWarp && world.Health == health && world.Find(furnace.Id) == null,
                "the host restoring the guest and removing the furnace before the next scene", 5);
        } finally { view.WorkerSafetyIncidentShown -= See; }
    }
}
