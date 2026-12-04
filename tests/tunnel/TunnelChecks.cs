using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;

internal static class TunnelChecks {
    public static void Run(GameData data) {
        Test(CheckMarkingRequiresTheBadlandsAndTheExactSite, data);
        Test(CheckTheCavesCanSupplyTheTunnelAndEveryDen, data);
        Test(CheckAChargeIsSpentOnlyOnceAtEachSpot, data);
        Test(CheckLoadingResumesBlastsFromTheNextSpot, data);
        Test(CheckGuestsReceiveTheClearingCrewAndTheirPiles, data);
        TunnelPlaythroughChecks.Run(data);
        TunnelGeometryChecks.Run(data);
        TunnelCrewPoseChecks.Run(data);
    }

    private static void CheckMarkingRequiresTheBadlandsAndTheExactSite(GameData data) {
        var world = new World(data);
        var marker = TunnelProject.Marker;
        world.Player = marker;
        Require(world.Construction.Build(ThingKind.Tunnel, marker) == null, "a new settlement cannot mark the tunnel");
        world.Player = BadlandsTerrain.Point(0, 2);
        world.Look();
        Require(world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Active, "arriving in the Badlands should reveal Build a tunnel");
        world.Player = marker + Vector2.Right * 5;
        Require(world.Construction.Build(ThingKind.Tunnel, world.Player) == null, "another point in the valley cannot start the project");
        world.Player = marker;
        Require(world.Construction.Build(ThingKind.Tunnel, marker) != null, "the marked spot should open the utility tunnel job");
        Require(world.Construction.Build(ThingKind.Tunnel, marker) == null, "there can only be one tunnel project");
    }

    private static void CheckAChargeIsSpentOnlyOnceAtEachSpot(GameData data) {
        var world = TunnelSteps.BreakThrough(data);
        var spots = world.ThingsOf(ThingKind.TunnelSpot);
        Require(spots.Count > 1 && spots[0].Pos.DistanceTo(spots[1].Pos) is > 1.99f and < 2.01f,
            "the utility tunnel must have explosive spots two metres apart");
        Require(spots.All(spot => TunnelTerrain.Across(spot.Pos) > 1),
            "each explosive spot must be in the utility tunnel wall, clear of the floor the crew walks on");
        SetupSteps.Give(world, Explosives.Item, 2);
        world.Player = TunnelProject.Marker;
        var far = spots[^1];
        Require(!world.Tunnel.SupplySpot(far) && world.Backpack[Explosives.Item] == 2, "spots cannot be supplied from the valley entrance");
        world.Player = TunnelTerrain.At(TunnelTerrain.Along(far.Pos));
        Require(world.Tunnel.SupplySpot(far) && !world.Tunnel.SupplySpot(far) && world.Backpack[Explosives.Item] == 1,
            "supplying the same spot twice must spend just one charge");
        Require(world.ThingsOf(ThingKind.TunnelFuse).Count == 0, "the fuse cannot appear while spots still need charges");
    }

    private static void CheckLoadingResumesBlastsFromTheNextSpot(GameData data) {
        var world = TunnelSteps.BreakThrough(data);
        SetupSteps.Give(world, Explosives.Item, world.Tunnel.SpotCount);
        foreach (var spot in world.ThingsOf(ThingKind.TunnelSpot)) {
            world.Player = TunnelTerrain.At(TunnelTerrain.Along(spot.Pos));
            Require(world.Tunnel.SupplySpot(spot), "every marked spot should accept its charge");
        }
        var fuse = world.ThingsOf(ThingKind.TunnelFuse).Single();
        ExplosiveSteps.LightFuse(world, fuse);
        world.Player = Terrain.Spawn;
        ExplosiveSteps.Burn(world, Explosives.FuseSeconds + .45f);
        int blasted = world.Tunnel.BlastedSpots;
        Require(blasted > 0 && blasted < world.Tunnel.SpotCount, "blasts should advance one at a time along the gallery");
        for (int i = 0; i < blasted; i++)
            Require(world.Explosives.Recent[i].Pos.IsEqualApprox(world.Tunnel.Spot(i)), "each effect should start at its own charge spot");
        string saved = world.Serialize();
        ExplosiveSteps.Burn(world, 6);
        Require(world.Tunnel.Stage == TunnelStage.ClearRubble, "the last blast starts rubble clearing");
        world.Deserialize(saved);
        Require(world.Tunnel.Stage == TunnelStage.Blasting && world.Tunnel.BlastedSpots == blasted,
            "the saved sequence should resume at the first unfired spot");
        ExplosiveSteps.Burn(world, 6);
        Require(world.Tunnel.Stage == TunnelStage.ClearRubble && world.ThingsOf(ThingKind.TunnelSpot).Count == 0
            && world.Explosives.Recent.Count == world.Tunnel.SpotCount, "the saved sequence must fire every remaining spot exactly once");
    }

    private static void CheckGuestsReceiveTheClearingCrewAndTheirPiles(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 2);
        var host = new WorldUpdates();
        var guest = new WorldUpdates();
        var before = host.Capture(world);
        var snapshot = guest.Merge(null, host.Delta(before, null));
        WorldSteps.Work(world, 60, () => crew.Any(w => w.WorkState == WorkerWorkState.TunnelPicking)
            && crew.Any(w => w.WorkState == WorkerWorkState.TunnelShoveling));
        var after = host.Capture(world);
        snapshot = guest.Merge(snapshot, host.Delta(after, before));
        var remoteSite = WorldUpdates.Read<Thing>(snapshot[new EntryKey(EntryKey.Thing, site.Id)]);
        Require(remoteSite.TunnelRubbleAt == site.TunnelRubbleAt && remoteSite.TunnelRubble == site.TunnelRubble
            && remoteSite.TunnelRubbleSecond == site.TunnelRubbleSecond && remoteSite.TunnelRubbleSecond > 0,
            "a guest must see stone at both of the piles where the crew is working");
        var actions = WorldUpdates.Read<Dictionary<int, WorkerWorkState>>(snapshot[new EntryKey(EntryKey.Work, 0)]);
        Require(actions.ContainsValue(WorkerWorkState.TunnelPicking) && actions.ContainsValue(WorkerWorkState.TunnelShoveling),
            "a guest must see a worker lifting stone while another is shovelling");
        foreach (var worker in crew) {
            var copy = WorldUpdates.Read<Worker>(snapshot[new EntryKey(EntryKey.Worker, worker.Id)]);
            Require(copy.TunnelPile == worker.TunnelPile && copy.TunnelPile != 0
                && copy.TunnelWorkClock == worker.TunnelWorkClock && copy.TunnelWorkClock > 0,
                "each guest animation must follow the same pile and stroke as the server");
        }
    }

    private static void CheckTheCavesCanSupplyTheTunnelAndEveryDen(GameData data) {
        var world = new World(data);
        var deposits = world.ThingsOf(ThingKind.Saltpeter);
        int available = deposits.Sum(deposit => deposit.Remaining);
        var charge = data.Recipes[Explosives.Item];
        var powder = data.Recipes[Explosives.Powder];
        int spots = world.Tunnel.SpotCount, dens = WolfPatrols.Dens.Length;
        int charges = spots + dens;
        int chargeBatches = (charges + charge.Amount - 1) / charge.Amount;
        int powderNeeded = charge.Inputs[Explosives.Powder] * chargeBatches;
        int needed = ((powderNeeded + powder.Amount - 1) / powder.Amount) * powder.Inputs[Saltpeter.Item];
        GD.Print($"Tunnel supplies: {deposits.Count} saltpeter deposits hold {available}. {spots} tunnel spots and {dens} dens use {needed}.");
        Require(needed > 0 && available >= needed, $"the fresh caves should supply the tunnel and dens: {available} saltpeter for {needed}");
    }
}
