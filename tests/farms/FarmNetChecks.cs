using System.Globalization;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene FarmCleanupNetScene => new("farm-cleanup", null, HostUpdatesTheRememberedFarm, GuestSeesTheRememberedFarmChange);

    private async Task HostUpdatesTheRememberedFarm(PlayerState guest) {
        var start = (Host: Hosted.Player, Guest: guest.Pos);
        await WarpAndWait(Terrain.Spawn);
        var farm = Hosted.Add(ThingKind.Farm, Terrain.Spawn + new Vector2(3, 3));
        farm.FarmStage = FarmStage.Ripe;
        Warp(guest, Terrain.Spawn);
        Signal("farm-planted", farm.Id.ToString(CultureInfo.InvariantCulture));
        await Signaled("farm-seen");

        var cliff = Cliff.Of(ThingKind.Iron);
        Warp(guest, cliff.MineSpot + cliff.Face * 3);
        await Signaled("farm-out-of-sight");
        FarmSteps.DamageRipeWheat(Hosted, farm);
        await Signaled("farm-remains-seen");
        Hosted.Farms.Clear(farm, Hosted.Farms.HarvestSeconds);
        await Signaled("farm-cleared-seen");

        RemoveThings(Hosted, t => t == farm);
        Warp(guest, start.Guest);
        await WarpAndWait(start.Host);
    }

    private async Task GuestSeesTheRememberedFarmChange() {
        int id = int.Parse(await Signaled("farm-planted"), CultureInfo.InvariantCulture);
        var ripe = FarmShape.Field(Farms.RipeLook, id % 3);
        await Until(() => view.PropOf(id) is FarmProp { Look.Live: true } farm && farm.Crop.Mesh == ripe, "the guest seeing ripe wheat");
        Signal("farm-seen");
        await Until(() => view.PropOf(id) is FarmProp { Look.Live: false } farm && farm.Crop.Mesh == ripe, "the guest remembering ripe wheat from outside sight");
        Signal("farm-out-of-sight");

        var remains = FarmShape.Field(Farms.FirstRemainsLook + 1, id % 3);
        await Until(() => view.PropOf(id) is FarmProp { Look.Live: false } farm && farm.Crop.Mesh == remains, "the guest seeing the host's shared memory of the spoiled wheat");
        Signal("farm-remains-seen");
        await Until(() => view.PropOf(id) is FarmProp { Look.Live: false } farm && farm.Crop.Mesh == null && !farm.Rows.Visible,
            "the guest seeing the host's shared memory of the cleared plot");
        Signal("farm-cleared-seen");
    }
}
