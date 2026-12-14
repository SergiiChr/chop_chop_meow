using System.Globalization;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene IrrigationNetScene => new("farm-irrigation", null, HostSharesTheFarmValve, GuestClosesTheFarmValve);

    private async Task HostSharesTheFarmValve(PlayerState guest) {
        var farm = Hosted.Add(ThingKind.Farm, guest.Pos + Vector2.Right * 4.5f);
        farm.PlumbingSlot!.Add("steel_pipe", 10);
        farm.Inventory.Add(Water.Liquid, 14);
        Signal("irrigation-farm", farm.Id.ToString(CultureInfo.InvariantCulture));
        await Until(() => farm.FarmValveClosed, "the host receiving the guest's close request", 6);
        await Signaled("irrigation-closed");
        RemoveThings(Hosted, t => t == farm);
    }

    private async Task GuestClosesTheFarmValve() {
        int id = int.Parse(await Signaled("irrigation-farm"), CultureInfo.InvariantCulture);
        var farm = await Until(() => world.Find(id), t => t is { PlumbingInstalled: true } && world.Farms.Soaked(t),
            "the guest receiving the farm's installed plumbing and soaked soil", 6);
        Require(farm != null && world.Reaches(farm), "the guest should be able to reach the farm valve");
        world.Farms.SetValve(farm, closed: true);
        await Until(() => world.Find(id) is { FarmValveClosed: true }, "the guest receiving the valve's closed state", 6);
        Signal("irrigation-closed");
    }
}
