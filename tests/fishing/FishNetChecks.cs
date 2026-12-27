using System.Text.Json;
using ChopChopMeow;
using Godot;
using static FishNetSteps;
using static Checks;
using static GatheringSteps;
using static SetupSteps;
using static WorldSteps;

internal static class FishNetChecks {
    internal static void Run(GameData data) {
        Test(CheckTwentyLengthsMakeOneNetThatCanHangOnARack, data);
        Test(CheckOnlyASeatedPlayerInSafeSeaWaterCanSetInASchool, data);
        Test(CheckReturnTripBringsHomeAndUnloadsABatchFromASavedNet, data);
        Test(CheckLiftingANetEarlyBringsInFewerFish, data);
        Test(CheckTheNetAndWholeCatchNeedSpaceTogether, data);
        Test(CheckDeployedNetCanBeLiftedAfterWadingScattersItsSchool, data);
        Test(CheckDeployedNetsAndLogSplitsTravelTogether, data);
        Test(CheckNetModelsFitTheirTriangleCeilings, data);
        Test(CheckNetLeadsWithOneEdgeAndGathersBelowTheLine);
    }

    private static void CheckTwentyLengthsMakeOneNetThatCanHangOnARack(GameData data) {
        const string net = FishNets.Item;
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, Terrain.Spawn);
        var rack = world.Add(ThingKind.Toolstation, bench.Pos + Vector2.Right * 2);
        world.Player = bench.Pos + Vector2.One;
        Give(world, FishingRod.NettleFishLine, 19);
        Require(world.BatchShort(bench, net) == "Missing 1 nettle fish line.", "nineteen lengths should be too few for a Nettle fish net");
        Give(world, FishingRod.NettleFishLine);
        world.QueueBatch(bench, net);
        SafeTick(world, 15, until: () => bench.Inventory[net] > 0);
        world.Collect(bench);
        Require(world.Backpack[net] == 1 && world.Backpack[FishingRod.NettleFishLine] == 0,
            "twenty Nettle fish line should make exactly one Nettle fish net");
        Require(world.Transfer(world.Backpack, rack.Inventory, net, 1) == 1 && world.StationsHold(net),
            "the tool rack should accept the net and offer it as a tool");
        Require(world.Transfer(rack.Inventory, world.Backpack, net, 1) == 1 && !world.StationsHold(net),
            "the player should be able to take the net back off the rack");
    }

    private static void CheckOnlyASeatedPlayerInSafeSeaWaterCanSetInASchool(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = DockBoat(world, pier);
        Give(world, FishNets.Item);
        world.SelectInHand(FishNets.Item);
        var coastal = Terrain.Point(Terrain.Waterline(-12) + 5, -12);
        world.Player = Terrain.Point(Terrain.Waterline(-12) - 1, -12);
        Require(!world.FishNets.Set(coastal), "standing on the shore should not allow setting a net in a school");
        world.Player = Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
        Require(!world.FishNets.Set(world.Player - Terrain.Seaward * 4), "the lake should not take a Nettle fish net");
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        Require(!world.FishNets.Set(coastal), "the Pier deck should not allow setting a net");
        Require(world.Boats.Board(boat) && !world.FishNets.Set(coastal), "the boarding step should not allow setting a net");
        world.Tick(Boats.StepSeconds + .01f);
        SkipVoyage(world, boat);
        Require(!world.FishNets.Set(School - Terrain.Seaward * 3), "open water alongside the school should not take the net");
        string message = "";
        world.Notify = note => message = note;
        boat.Pos = Terrain.Point(BoatHullPlan.RoughWaterLimit, -15);
        Require(!world.FishNets.Set(School) && message.Contains("too rough"), "a hull past its safe range should not handle a net");
        Require(world.Backpack[FishNets.Item] == 1 && world.FishNets.Deployed.Count == 0,
            "refused attempts should leave the net in the backpack");
    }

    private static void CheckReturnTripBringsHomeAndUnloadsABatchFromASavedNet(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = DockBoat(world, pier);
        Give(world, FishNets.Item);
        world.SelectInHand(FishNets.Item);
        Board(world, boat);
        RowToSchool(world, boat, pier);
        Require(world.FishNets.Set(School) && world.Backpack[FishNets.Item] == 0, "setting a net should leave it at the school");
        var net = world.FishNets.Deployed[0];
        var thrown = world.FishNets.Handling(world.Me);
        Require(thrown is { Collecting: false } cast && cast.NetId == net.Id && cast.Position == net.Position && cast.BoatId == boat.Id,
            "the cast should identify the net and where it lands");
        string duringThrow = world.Serialize();
        var reloaded = EmptyWorld(data);
        reloaded.Deserialize(duringThrow);
        Require(reloaded.Me.FishNetHandling == null && reloaded.FishNets.Deployed[0] == net,
            "a save made mid-throw should restore the deployed net without replaying the throw");
        RowToPier(world, boat, pier);
        Require(world.Me.FishNetHandling == null, "the throw should expire while the player rows back");
        string saved = world.Serialize();
        using (var json = JsonDocument.Parse(saved))
            Require(json.RootElement.GetProperty("Version").GetInt32() > 43, "a save with a deployed net needs a version newer than the builds that would discard it");
        SafeTick(world, data.HourSeconds);
        Require(world.FishNets.Ready(net), "the net should finish filling after time passes");
        world.Deserialize(saved);
        Require(world.FishNets.Deployed.Count == 1 && world.FishNets.Deployed[0] == net, "loading should restore the same net and fill time");
        SafeTick(world, data.HourSeconds);
        Require(!world.FishNets.Retrieve(net.Id), "a player ashore should not be able to retrieve a net");
        boat = world.Find(boat.Id)!;
        pier = world.Find(pier.Id)!;
        Board(world, boat);
        RowToSchool(world, boat, pier);
        Require(world.Backpack[FishingRod.RawFish] == 0 && world.FishNets.Ready(net), "nothing should reach the backpack until the player returns for the net");
        Require(world.FishNets.Retrieve(net.Id) && world.Backpack[FishingRod.RawFish] == 4 && world.Backpack[FishNets.Item] == 1,
            "retrieving the ready net should give the net back with one batch of four Raw fish");
        Require(world.FishNets.Handling(world.Me) is { Collecting: true } haul && haul.NetId == net.Id && haul.Position == net.Position,
            "a successful collection should start the haul where the float was");
        Require(!world.FishNets.Retrieve(net.Id) && world.FishNets.Deployed.Count == 0,
            "the same net should not pay out twice");
        RowToPier(world, boat, pier);
        var chest = world.Add(ThingKind.Chest, PierSite.Approach(pier));
        Require(world.Transfer(world.Backpack, chest.Inventory, FishingRod.RawFish, 4) == 4 && chest.Inventory[FishingRod.RawFish] == 4,
            "the player should unload the full catch after landing");
    }

    private static void CheckLiftingANetEarlyBringsInFewerFish(GameData data) {
        foreach (var (hours, fish) in new[] { (0f, 0), (.2f, 0), (.6f, 2), (.9f, 3) }) {
            var world = EmptyWorld(data);
            var boat = DockBoat(world, PlaceFinishedPier(world));
            Give(world, FishNets.Item);
            world.SelectInHand(FishNets.Item);
            Board(world, boat);
            SkipVoyage(world, boat);
            Require(world.FishNets.Set(School), "the player should be able to leave the net to fill");
            var net = world.FishNets.Deployed[0];
            SkipClock(world, hours * data.HourSeconds);
            Require(!world.FishNets.Ready(net) && world.FishNets.Retrieve(net.Id) && world.FishNets.Deployed.Count == 0,
                $"the net should come up after {hours} of an hour");
            Require(world.Backpack[FishNets.Item] == 1 && world.Backpack[FishingRod.RawFish] == fish,
                $"after {hours} of an hour the net should hold {fish} Raw fish, got {world.Backpack[FishingRod.RawFish]}");
            Require(world.FishNets.Handling(world.Me) is { Collecting: true } haul && haul.Caught == fish,
                "the haul should show how many fish came up");
        }
    }

    private static void CheckTheNetAndWholeCatchNeedSpaceTogether(GameData data) {
        var world = EmptyWorld(data);
        var boat = DockBoat(world, PlaceFinishedPier(world));
        Give(world, FishNets.Item);
        world.SelectInHand(FishNets.Item);
        Board(world, boat);
        SkipVoyage(world, boat);
        Require(world.FishNets.Set(School), "the player should be able to leave the net to fill");
        var net = world.FishNets.Deployed[0];
        SafeTick(world, data.HourSeconds);
        Give(world, "planks", (world.Backpack.Slots - 1) * world.Backpack.StackOf("planks"));
        Require(world.Backpack.Room(FishNets.Item) == 1 && world.Backpack.Room(FishingRod.RawFish) >= 4,
            "one empty cell should have enough room for either item alone");
        Require(!world.FishNets.Retrieve(net.Id) && world.FishNets.Deployed.Count == 1
            && world.Backpack[FishNets.Item] == 0 && world.Backpack[FishingRod.RawFish] == 0,
            "a refusal for lack of room should leave the net and the catch in the sea");
    }

    private static void CheckDeployedNetCanBeLiftedAfterWadingScattersItsSchool(GameData data) {
        var world = EmptyWorld(data);
        var boat = DockBoat(world, PlaceFinishedPier(world));
        Give(world, FishNets.Item);
        world.SelectInHand(FishNets.Item);
        Board(world, boat);
        HoldTide(world, 1);
        var coastal = Terrain.Point(Terrain.Waterline(-12) + 3.7f, -12);
        SkipVoyage(world, boat, coastal + Terrain.Seaward * 2);
        Require(world.FishNets.Set(coastal), "a seated player should be able to set a net in the coastal school");
        var net = world.FishNets.Deployed[0];

        var wader = world.Arrive("wader", 2);
        wader.Pos = WadingSteps.LowTideEdge(-12);
        world.Tick(.1f);
        Require(world.FishSchools.SchoolAt(FishingWater.Sea, coastal) == null, "a wader should still be able to scatter the school");
        world.Deserialize(world.Serialize());
        Require(world.FishNets.Deployed.Count == 1 && world.FishNets.Deployed[0] == net,
            "the deployed net and its fill time should survive saving while the school is away");
        SafeTick(world, data.HourSeconds);
        Require(world.FishSchools.SchoolAt(FishingWater.Sea, coastal) == null, "the school should still be away once the net is full");
        Require(world.FishNets.Retrieve(net.Id) && world.Backpack[FishNets.Item] == 1 && world.Backpack[FishingRod.RawFish] == 4,
            "a full net should come up with its catch after the school has left");
    }

    private static void CheckDeployedNetsAndLogSplitsTravelTogether(GameData data) {
        var world = EmptyWorld(data);
        var boat = DockBoat(world, PlaceFinishedPier(world));
        Give(world, FishNets.Item);
        world.SelectInHand(FishNets.Item);
        Board(world, boat);
        SkipVoyage(world, boat);
        Require(world.FishNets.Set(School), "the rower should set the net before the next update");

        var cutter = world.Arrive("woodcutter", 2);
        var log = world.Add(ThingKind.Log, cutter.Pos + Vector2.Right, 4);
        world.As(cutter, () => {
            Give(world, "steel_axe");
            HoldGather(world, log, 6);
        });
        Require(world.RecentLogSplits.Count == 1 && world.RecentLogSplits[0].Log == log.Id, "the axe should split the Log for the update");

        var update = new WorldUpdates().Capture(world);
        var nets = WorldUpdates.Read<FishNet[]>(update[new EntryKey(EntryKey.FishNets, 0)]);
        var splits = WorldUpdates.Read<LogSplit[]>(update[new EntryKey(EntryKey.LogSplits, 0)]);
        Require(nets is [var net] && net == world.FishNets.Deployed[0] && splits is [var split] && split == world.RecentLogSplits[0],
            "the same update should carry both the deployed net and the finishing axe stroke");
    }

    private static void CheckNetModelsFitTheirTriangleCeilings(GameData data) {
        var icon = WorldModels.IconModel(FishNets.Item, false, data)!;
        var rack = (RackProp)WorldModels.Build(new Thing { Kind = ThingKind.Toolstation });
        var spread = new FishNetMesh().Root;
        try {
            FishNetShape.Float(spread);
            foreach (var peg in rack.Pegs) peg[FishNets.Item].Show();
            int itemTriangles = ModelSteps.Triangles(icon);
            int spreadTriangles = ModelSteps.Triangles(spread);
            int rackTriangles = ModelSteps.Triangles(rack.Root, visibleOnly: true);
            Require(itemTriangles is > 0 and <= 1000, $"the net icon must fit the item model ceiling, got {itemTriangles}");
            Require(spreadTriangles is > 0 and <= 1000, $"the spread net must fit the item model ceiling, got {spreadTriangles}");
            Require(rackTriangles is > 0 and <= 2500, $"a rack full of nets must fit the building model ceiling, got {rackTriangles}");
        } finally { icon.Free(); rack.Root.Free(); spread.Free(); }
    }

    private static void CheckNetLeadsWithOneEdgeAndGathersBelowTheLine() {
        var net = new FishNetMesh();
        try {
            float radius = FishNetMesh.RadiusAt(3);
            var heldRim = new Vector3(.21f, -.30f, .86f);
            net.Cast(0, radius, heldRim, .32f);
            var held = net.StrandBounds();
            Require(held.End.Z > .84f && held.Position.Y < -.30f && held.Size.X > .46f,
                "the cloth should stretch to the leading fist and hang between the grips before the rim flies free");
            net.Cast(.20f, radius, heldRim, .32f);
            float stillRim = net.StrandBounds().End.Z;
            net.Cast(.20f, radius, heldRim, .32f, Vector3.Back);
            Require(net.StrandBounds().End.Z > stillRim + .15f, "the motion of the hand should carry the freed rim ahead of the slack twine");
            net.Cast(.35f, radius);
            var opening = net.StrandBounds();
            Require(opening.End.Z > -opening.Position.Z + .17f && opening.Size.Y > .25f,
                "the leading rim should open ahead of the trailing rim while the strands bow");
            net.Cast(.87f, radius);
            var open = net.StrandBounds();
            Require(open.Size.X > 2.9f && open.Size.X > 1.25f * open.Size.Z && open.Position.Y < -.03f && open.Size.Y < .19f,
                "the net should spread wide and oblong as the leading rim starts to sink");
            net.Cast(1, radius);
            var entering = net.StrandBounds();
            var water = new Vector3(35, 2, 72);
            var touch = FishNetLandingView.SinkPose(water, 0, 0) * entering;
            var under = FishNetLandingView.SinkPose(water, 0, .20f) * entering;
            var deep = FishNetLandingView.SinkPose(water, 0, .55f) * entering;
            Require(touch.End.Y >= water.Y - .01f && touch.Position.Y < water.Y - .15f && under.End.Y < water.Y - .20f &&
                deep.End.Y < water.Y - 1.5f && under.Size.X > 2.8f,
                "the rim should be below the surface first and the spread net should descend continuously under the float");
            net.Haul(1, 0);
            var gathered = net.StrandBounds();
            Require(gathered.Size.X < .4f && gathered.Position.Y < -.45f && gathered.End.Y < .02f,
                "the gathered net should hang narrow and below its center line");
        } finally { net.Root.Free(); }
    }
}
