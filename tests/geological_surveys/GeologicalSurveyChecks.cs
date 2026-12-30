using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static GeologicalSurveySteps;
using static SetupSteps;
using static WorldSteps;

internal static class GeologicalSurveyChecks {
    internal static void Run(GameData data) {
        Test(CheckTheGeologistWalksAroundAndReturnsThroughTheTentDoor, data);
        Test(CheckTheTentLeavesRoomToWalkThroughTheFlaps);
        Test(CheckTheGeologistKeepsTheirFootingAndWritesInTheNotebook);
        Test(CheckAnUnownedSurveyZoneCanBeOrderedUsingTheBankFirst, data);
        Test(CheckAReportPublishesTheMinesInItsZoneAndSurvivesReload, data);
        Test(CheckTheGeologistStaysInAnOfferedCabinAndUsesOnePlaceUntilMorning, data);
        Test(CheckTheGeologistFleesOnSightAndWalksBackToTheTent, data);
        Test(CheckWolvesBiteThenPinTheGeologistBelowHalfHealth, data);
        Test(CheckALeapingWolfFinishesItsBiteAfterLoading, data);
        Test(CheckAWolfCirclesTheGeologistAfterMissingHim, data);
        Test(CheckKeepingTheCampfireLitProtectsTheGeologistInTheirTent, data);
        Test(CheckBuildingKeepsTheVisitingGeologistsTentClear, data);
        Test(CheckAWolfKillingTheGeologistFailsTheVisitAndRaisesThePriceTemporarily, GameData.Create(GeologicalSurveyReview.SampleSurcharge));
        Test(CheckABlastKillingTheGeologistInsideACabinFailsTheVisit, data);
    }

    private static void CheckTheGeologistWalksAroundAndReturnsThroughTheTentDoor(GameData data) {
        var world = EmptyWorld(data);
        OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        var center = world.GeologicalSurveys.Tent!.Value;
        var entrance = world.GeologicalSurveys.Outside!.Pos;
        var last = entrance;
        var fire = world.Add(ThingKind.Campfire, entrance + new Vector2(1.5f, .75f));
        bool explored = false, inside = false, returned = false;
        for (int frame = 0; frame < 30 * 30; frame++) {
            world.Tick(1f / 30);
            var at = world.GeologicalSurveys.Outside!.Pos;
            Require(world.GeologicalSurveys.Tent == center, "the tent must stay put while the geologist walks");
            Require(at.DistanceTo(last) < .08f, "the geologist must walk between observations without jumping");
            Require(at.DistanceTo(fire.Pos) > .65f, "the geologist should avoid walking into a fire beside the entrance");
            if (at.X < center.X - 1) explored = true;
            if (at.Y < center.Y + 1.1f) {
                Require(Mathf.Abs(at.X - center.X) < .35f, "the geologist should enter between the flaps");
                if (!inside) {
                    RequireReadsBackAs(new WorldUpdates().Capture(world), new EntryKey(EntryKey.Geologist, 0), world.GeologicalSurveys.Visit);
                    var resumed = EmptyWorld(data);
                    resumed.Deserialize(world.Serialize());
                    Require(resumed.GeologicalSurveys.Tent == center && resumed.GeologicalSurveys.Outside!.Pos == at,
                        "reloading inside the tent must restore both the visitor and the tent");
                    world = resumed;
                }
                inside = true;
            }
            if (inside && at.DistanceTo(entrance) < .1f) returned = true;
            last = at;
        }
        Require(explored && inside && returned, "the geologist should walk around the campsite, enter the tent and come out again");
    }

    private static void CheckTheTentLeavesRoomToWalkThroughTheFlaps() {
        var tent = GeologistTent.Make();
        try {
            var opening = new Aabb(new Vector3(-.32f, .05f, -.5f), new Vector3(.64f, 1.39f, 1.75f));
            foreach (var part in ModelSteps.AllMeshes(tent))
                foreach (var point in part.Mesh.GetFaces())
                    Require(!opening.HasPoint(part.Transform * point), "poles and canvas must leave the geologist room to duck through the opening");
            int triangles = ModelSteps.Triangles(tent);
            Require(triangles <= 2500, $"the geologist's tent has {triangles} triangles, over the building budget");
        } finally { tent.Free(); }
    }

    private static void CheckTheGeologistKeepsTheirFootingAndWritesInTheNotebook() {
        var rig = new ActorRig(ActorSkin.Geologist);
        try {
            var work = rig.Fieldwork!;
            bool wroteStanding = false, wroteWalking = false;
            Vector3? lastHeel = null;
            for (int frame = 0; frame < 24 * 60; frame++) {
                float time = frame / 60f;
                var at = GeologistWalk.At(time, 1);
                rig.Root.Position = WorldView.To3(at.Offset);
                work.Show(rig, time, 1, false);
                var pose = rig.ShownPose;
                Require(ArmReach.ToTrunk(pose, rig.Fist(true)).DistanceTo(work.NotebookGrip) < .003f,
                    $"the left hand should support the notebook at frame {frame}");
                Require(ArmReach.ToTrunk(pose, rig.Fist(false)).DistanceTo(work.PencilGrip) < .003f,
                    $"the right hand should keep its grip on the pencil at frame {frame}");
                if (work.TipOnPage) {
                    if (time < 3) wroteStanding = true;
                    if (time > 4.1f && time < 5.9f || time > 9.7f && time < 11.5f) wroteWalking = true;
                }
                var left = rig.BootSole(true);
                var right = rig.BootSole(false);
                Require(Mathf.Abs(Mathf.Min(left.Heel.Y, right.Heel.Y)) < .003f && left.Toe.Y > -.003f && right.Toe.Y > -.003f,
                    $"at least one foot should be planted without a boot sinking at frame {frame}");
                var heel = rig.Root.Transform * left.Heel;
                if (lastHeel is Vector3 planted && heel.Y < .0001f)
                    Require(heel.DistanceTo(planted) < .003f, $"the supporting boot must stay planted through frame {frame}");
                lastHeel = heel.Y < .0001f ? heel : null;
                if (at.Offset.Y < -.45f) {
                    var crown = ArmReach.FromTrunk(pose, rig.Head.Transform * new Vector3(0, .34f, 0));
                    Require(crown.Y < 1.53f, $"the geologist must duck under the fly at frame {frame}");
                }
            }
            Require(wroteStanding && wroteWalking, "the pencil should touch the page both at rest and while walking");
            int triangles = ModelSteps.Triangles(rig.Root, visibleOnly: true);
            Require(triangles <= 5000, $"the geologist taking notes has {triangles} triangles, over the person budget");
        } finally { rig.Root.Free(); }
    }

    private static void CheckAnUnownedSurveyZoneCanBeOrderedUsingTheBankFirst(GameData data) {
        var world = EmptyWorld(data);
        var point = BadlandsTerrain.Point(9, 35);
        const int fee = 100;
        Require(world.GeologicalSurveys.Price == fee, "the regular geological survey quote must be 100 coins");
        int zone = SurveyZone.At(point)!.Value.Id;
        Require(LandClaims.At(point) is LandClaim claim && !world.LandClaims.Owns(claim), "the survey point must be on State property");
        var bank = world.Add(ThingKind.Signpost, Terrain.Spawn + new Vector2(2, 2));
        SetCoins(world, 55);
        Require(world.Transfer(world.Backpack, bank.Wages!, Inventory.Coins, 40) == 40, "the bank needs 40 coins");
        Require(!world.GeologicalSurveys.Order(point, fee), "unexplored ground cannot be ordered");
        world.Player = point;
        world.Look();
        Require(!world.GeologicalSurveys.Order(point, fee) && world.WageCoins == 40 && world.Coins == 15 && world.GeologicalSurveys.Pending == null,
            "when the bank and backpack cannot cover the order, no coin is spent");
        Give(world, Inventory.Coins, 60);
        Require(!world.GeologicalSurveys.Order(point, fee - 1), "the displayed price must match the authoritative quote");
        Require(world.GeologicalSurveys.Order(point, fee) && world.WageCoins == 0 && world.Coins == 15,
            "ordering State property must take 40 coins from the bank and 60 from the buyer");
        Require(!world.GeologicalSurveys.Order(point, fee) && world.Coins == 15, "a repeated order must not be charged");
        var pending = new GeologicalSurveyOrder(zone, 1, fee);
        Require(world.GeologicalSurveys.Pending == pending && world.GeologicalSurveys.Report(zone).Length == 0, "the paid order must await publication");
        world.Construction.Build(ThingKind.Chest, point.Round());
        var purchase = LandClaims.At(point)!;
        Give(world, Inventory.Coins, purchase.Price);
        Require(world.LandClaims.Buy(purchase.Id, point), "the settlement can buy the claim while its survey is pending");

        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        Require(resumed.LandClaims.Owns(purchase), "the purchased claim must survive reloading alongside its pending survey");
        Require(resumed.GeologicalSurveys.Pending == pending && resumed.Coins == 15, "the paid pending order must survive a reload");
        Require(!resumed.GeologicalSurveys.Publish(pending), "a paid order cannot publish before the geologist survives the visit");
        RunUntilDawn(resumed);
        Require(resumed.GeologicalSurveys.Pending == pending, "the geologist arrives the next day with the report still pending");
        RunUntilDawn(resumed);
        Require(resumed.GeologicalSurveys.At(zone) is { Published: true }
            && resumed.GeologicalSurveys.Report(zone).Length == 0, "a published survey can confirm a zone has no mine sites");
    }

    private static void CheckAReportPublishesTheMinesInItsZoneAndSurvivesReload(GameData data) {
        var world = EmptyWorld(data);
        var iron = GeologicalSurveyReview.InlandIronCliff;
        Vector2 point = iron.MineSpot;
        const int fee = 100;
        int zone = SurveyZone.At(point)!.Value.Id;
        world.Player = point + iron.Face * 5;
        world.Look();
        Give(world, Inventory.Coins, fee);
        Require(world.GeologicalSurveys.Order(world.Player, fee), "the player must be able to pay for the Valley zone");
        var visit = world.GeologicalSurveys.Pending!.Value;
        Require(!world.GeologicalSurveys.Publish(visit with { OrderedDay = visit.OrderedDay + 1 }), "publication must match the order");
        RunUntilDawn(world);
        RunUntilDawn(world);
        Require(!world.GeologicalSurveys.Publish(visit) && world.GeologicalSurveys.Pending == null,
            "the visit must publish its pending report by the following morning, exactly once");

        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        var report = resumed.GeologicalSurveys.Report(zone);
        Require(report.Length == 3 && report.All(site => site.Position.X < 107.5f && site.Position.Y < 107.5f),
            "Zone 1 must contain the three inland mine entrances");
        var reserve = report.Single(site => site.Position.IsEqualApprox(point)).Reserve;
        Require(reserve.Count == 2 && reserve["iron_ore"] == 804 && reserve["coal"] == 268,
            "the saved report must give the inland iron mine's measured reserves of iron ore and coal");
        Require(resumed.GeologicalSurveys.Report(SurveyZone.At(Cliff.Of(ThingKind.Iron).MineSpot)!.Value.Id).Length == 0,
            "a published report must leave other zones hidden");
    }

    private static void CheckTheGeologistStaysInAnOfferedCabinAndUsesOnePlaceUntilMorning(GameData data) {
        var world = EmptyWorld(data);
        var cabin = world.Add(ThingKind.Hut, Terrain.Spawn + new Vector2(2, -4));
        var order = OrderGeologicalSurvey(world);
        Require(world.Goals.Status(GoalId.AccommodateGeologist) == GoalStatus.Active && world.GeologicalSurveys.Visit.Geologist == null,
            "paying should start Accommodate the geologist before the arrival");
        Require(world.GeologicalSurveys.OfferCabin(cabin), "the settlement can offer an unlocked cabin with room");
        RunUntilDawn(world);
        Require(world.GeologicalSurveys.Visit.Cabin == cabin.Id && world.GeologicalSurveys.Tent == null, "the geologist should take the offered cabin");
        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        var lodging = resumed.Find(cabin.Id)!;
        resumed.Player = Doorways.DoorPoint(lodging);
        Require(resumed.Doorways.Enter(lodging, false), "the other place in the geologist's cabin should remain available");
        resumed.Tick(Doorways.EnterSeconds + .1f);
        Require(resumed.Sheltered == cabin.Id && !resumed.Doorways.HasPlace(cabin.Id, null),
            "after restoring the save the geologist and player together occupy both places");
        Require(resumed.GeologicalSurveys.Report(order.ZoneId).Length == 0, "the report should be hidden during the visit");
        RunUntilDawn(resumed);
        Require(resumed.GeologicalSurveys.Visit.Geologist == null && resumed.Doorways.HasPlace(cabin.Id, null),
            "the geologist should leave and free the place at dawn");
        Require(resumed.GeologicalSurveys.Report(order.ZoneId).Length == 3 && resumed.Goals.Status(GoalId.AccommodateGeologist) == GoalStatus.Completed,
            "the geologist should publish the Valley report and complete the goal");
    }

    private static void CheckTheGeologistFleesOnSightAndWalksBackToTheTent(GameData data) {
        var world = EmptyWorld(data);
        OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        ShutDens(world);
        RunUntilNight(world);
        var entrance = world.GeologicalSurveys.Outside!.Pos;
        var tent = world.GeologicalSurveys.Tent;
        world.Player = entrance + Vector2.Right * 40;
        WolfApproachesTheTent(world, 9);
        for (int i = 0; i < 20; i++) world.Tick(.05f);
        var escaped = world.GeologicalSurveys.Outside!.Pos;
        Require(escaped.X < entrance.X - 2 && world.GeologicalSurveys.Tent == tent,
            "the geologist should run from a visible wolf before its first bite, leaving the tent in place");
        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        Require(resumed.GeologicalSurveys.Outside!.Pos == escaped, "loading must preserve where the geologist ran");
        RemoveWolves(resumed, _ => true);
        resumed.Tick(.05f);
        Require(resumed.GeologicalSurveys.Outside.Pos.DistanceTo(escaped) < .4f, "escaping danger must not teleport the geologist home");
        for (int i = 0; i < 120 && resumed.GeologicalSurveys.Outside.Pos != entrance; i++) resumed.Tick(.05f);
        Require(resumed.GeologicalSurveys.Outside.Pos == entrance, "when the wolves leave, the geologist must return to camp");
    }

    private static void CheckWolvesBiteThenPinTheGeologistBelowHalfHealth(GameData data) {
        var world = EmptyWorld(data);
        OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        ShutDens(world);
        RunUntilNight(world);
        var visitor = world.GeologicalSurveys.Outside!;
        world.Player = visitor.Pos + Vector2.Right * 40;
        visitor.HealthLost = Worker.FullHealth / 2;
        WolfApproachesTheTent(world, 2);
        var hunter = world.Wolves.Single();
        bool bitten = false, leapt = false;
        for (int frame = 0; frame < 900 && !hunter.Pinning; frame++) {
            world.Tick(1f / 60);
            if (hunter.Snap > 0) bitten = true;
            if (hunter.Leap > 0) {
                Require(bitten && visitor.Health < Worker.FullHealth / 2, "at half health the first attack must still be a normal bite");
                leapt = true;
            }
        }
        Require(leapt && hunter.Pinning && hunter.Feeding && visitor.Health > 0,
            "a wounded geologist should be knocked down alive and pinned by the wolf");
        RequireReadsBackAs(new WorldUpdates().Capture(world), new EntryKey(EntryKey.Geologist, 0), world.GeologicalSurveys.Visit);
        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        resumed.Tick(.1f);
        Require(resumed.Wolves.Single().Pinning && resumed.GeologicalSurveys.Outside!.Pos == visitor.Pos &&
            resumed.GeologicalSurveys.Outside.Health < visitor.Health, "a saved pin should hold and hurt the geologist after loading");
        Require(!resumed.Mauled && resumed.Me.Health == world.Me.Health, "the attack must leave the player alone");
        RemoveWolves(resumed, _ => true);
        var saved = resumed.GeologicalSurveys.Outside!;
        float health = saved.Health;
        for (int i = 0; i < 20; i++) resumed.Tick(.05f);
        Require(saved.Health == health && saved.Pos != visitor.Pos, "losing the pinning wolf should free the geologist");
    }

    private static void CheckALeapingWolfFinishesItsBiteAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        ShutDens(world);
        RunUntilNight(world);
        world.Player = world.GeologicalSurveys.Outside!.Pos + Vector2.Right * 40;
        WolfApproachesTheTent(world, 2);
        var wolf = world.Wolves.Single();
        for (int i = 0; i < 120 && !WolfSnap.InAir(wolf); i++) world.Tick(1f / 60);
        Require(WolfSnap.InAir(wolf), "the wolf must leap for the runner");
        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        Require(resumed.Wolves.Single().SnapTo == wolf.SnapTo, "an airborne wolf must remember the landing it chose");
        for (int i = 0; i < 20; i++) resumed.Tick(1f / 60);
        Require(resumed.GeologicalSurveys.Outside!.Health == 85, "the landing should deliver one bite after loading");
    }

    private static void CheckAWolfCirclesTheGeologistAfterMissingHim(GameData data) {
        var world = EmptyWorld(data);
        OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        ShutDens(world);
        RunUntilNight(world);
        var visitor = world.GeologicalSurveys.Outside!;
        world.Player = visitor.Pos + Vector2.Right * 40;
        var from = visitor.Pos + Vector2.Right * 3;
        var wolf = PatrolWolf(world, new Wolf { Pos = from, Mode = WolfMode.Geologist, Aggressive = true, Circle = .75f });
        world.Tick(.05f);
        Require(wolf.Pos.X > from.X && wolf.Pos.Y != from.Y,
            "after a miss the wolf should step diagonally out from the geologist, even with the player on the opposite side");
    }

    private static void CheckKeepingTheCampfireLitProtectsTheGeologistInTheirTent(GameData data) {
        var world = EmptyWorld(data);
        ShutDens(world);
        var order = OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        Require(world.GeologicalSurveys.Tent != null && world.GeologicalSurveys.Visit.Geologist is { } && world.GeologicalSurveys.Visit.Cabin == 0,
            "the geologist should pitch a tent with no cabin offered");
        var at = world.GeologicalSurveys.Visit.Geologist!.Pos;
        RunUntilNight(world);
        Require(world.GeologicalSurveys.Outside!.Pos == at, "the geologist must be back at the entrance by nightfall");
        var fire = world.Add(ThingKind.Campfire, at + Vector2.Up * 2);
        world.Player = fire.Pos + Vector2.Right;
        Give(world, "wood", 4);
        for (int log = 0; log < 4; log++) world.FuelFire(fire);
        Require(world.Protected(at), "feeding the campfire should light the tent");
        world.Player = at + Vector2.Right * 40;
        WolfApproachesTheTent(world, 2);
        int day = world.Day;
        while (world.Day == day) world.Tick(.25f);
        Require(world.GeologicalSurveys.At(order.ZoneId) is { Published: true } && world.GeologicalSurveys.Surcharge == null,
            "the geologist protected by a campfire should survive the night and publish at dawn");
    }

    private static void CheckBuildingKeepsTheVisitingGeologistsTentClear(GameData data) {
        var world = EmptyWorld(data);
        ShutDens(world);
        OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        var campsite = world.GeologicalSurveys.Tent!.Value;
        var entrance = world.GeologicalSurveys.Outside!.Pos;
        world.Player = campsite + Vector2.Right * 2;
        Give(world, "wood", 24);
        Give(world, "stone", 4);

        Require(world.Construction.Build(ThingKind.Chest, campsite) == null && world.Backpack["wood"] == 24,
            "trying to build inside the visitor's tent must leave it intact and cost nothing");
        Vector2 edge = campsite + Vector2.Left * (GeologistVisit.TentHalfWidth + .2f);
        Require(world.Construction.Build(ThingKind.Chest, edge) == null && world.Backpack["wood"] == 24,
            "a building outside the tent with an overlapping footprint must also be refused");
        Require(world.Construction.Build(ThingKind.Campfire, entrance.Round()) == null
            && world.Backpack["wood"] == 24 && world.Backpack["stone"] == 4,
            "placing a campfire at the geologist's standing point must be refused without spending materials");
        Require(world.Construction.Build(ThingKind.Campfire, campsite + Vector2.Down * 3) != null && world.Protected(entrance),
            "a campfire clear of the visitor must still be buildable and protect the tent");

        RunUntilDawn(world);
        Require(world.Construction.Build(ThingKind.Chest, campsite) != null,
            "the geologist's departure must make the ground where the tent stood buildable again");

        var campWithFire = EmptyWorld(data);
        campWithFire.Add(ThingKind.Campfire, entrance.Round());
        OrderGeologicalSurvey(campWithFire);
        RunUntilDawn(campWithFire);
        Require(campWithFire.GeologicalSurveys.Tent is { } newCampsite && newCampsite != campsite,
            "the geologist must choose a different campsite when an existing campfire would overlap the entrance");
    }

    private static void CheckAWolfKillingTheGeologistFailsTheVisitAndRaisesThePriceTemporarily(GameData data) {
        var world = EmptyWorld(data);
        ShutDens(world);
        var order = OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        RunUntilNight(world);
        var geologist = world.GeologicalSurveys.Visit.Geologist!;
        world.Player = geologist.Pos + Vector2.Right * 40;
        WolfApproachesTheTent(world, 1.2f);
        for (int frame = 0; frame < 320 && world.GeologicalSurveys.Pending != null; frame++) world.Tick(.05f);
        Require(world.GeologicalSurveys.At(order.ZoneId) is { Failed: true } && world.GeologicalSurveys.Tent == null,
            "a wolf should kill an unprotected geologist and fail the paid order");
        Require(world.GeologicalSurveys.Surcharge == (25, 4L) && world.GeologicalSurveys.Price == 125, "the example quote should add 25 coins until day four");
        Give(world, Inventory.Coins, 25);
        int coins = world.Coins;
        world.Player = GeologicalSurveyReview.InlandIronCliff.MineSpot + GeologicalSurveyReview.InlandIronCliff.Face * 5;
        Require(!world.GeologicalSurveys.Order(world.Player, 100) && world.Coins == coins, "a stale quote must leave the failed order and money alone");
        Require(world.GeologicalSurveys.Order(world.Player, 125) && world.GeologicalSurveys.Pending is { Paid: 125 },
            "the same zone should accept a new order at the active quote");
        var resumed = EmptyWorld(data);
        resumed.Deserialize(world.Serialize());
        Require(resumed.GeologicalSurveys.Surcharge == (25, 4L), "retrying and reloading must retain the surcharge");
        var remains = resumed.Things.Single(thing => thing.HumanCorpse?.ActorId == geologist.Id);
        RequireReadsBackAs(new WorldUpdates().Capture(resumed), new EntryKey(EntryKey.Thing, remains.Id), remains);
        var body = (HumanCorpseProp)WorldModels.Build(remains);
        try {
            float width = ModelSteps.AllMeshes(body.Rig.Head).Max(part => part.Mesh!.GetAabb().Size.X);
            Require(width > .4f, $"the geologist should still wear the broad field hat after a fatal bite and reload, found {width:0.00} m");
            int triangles = ModelSteps.Triangles(body.Rig.Root, visibleOnly: true);
            Require(triangles <= 5000, $"the geologist and worn equipment should fit the person budget, found {triangles} triangles");
        } finally { body.Root.Free(); }
        RunUntilDawn(resumed);
        Require(resumed.GeologicalSurveys.Price == 125 && resumed.GeologicalSurveys.Report(order.ZoneId).Length == 0,
            "the surcharge and withheld report must remain the morning after the loss");
        RunUntilDawn(resumed);
        Require(resumed.GeologicalSurveys.Price == 100 && resumed.GeologicalSurveys.Surcharge == null,
            "the surcharge should expire at the advertised dawn");
    }

    private static void CheckABlastKillingTheGeologistInsideACabinFailsTheVisit(GameData data) {
        var world = EmptyWorld(data);
        var cabin = world.Add(ThingKind.Hut, Terrain.Spawn + new Vector2(2, -4));
        var order = OrderGeologicalSurvey(world);
        Require(world.GeologicalSurveys.OfferCabin(cabin), "the geologist should be offered the cabin before they arrive");
        RunUntilDawn(world);
        var charge = ExplosiveSteps.PutDownCharge(world, (cabin.Pos + Vector2.Up * 3).Round());
        ExplosiveSteps.SetOff(world, charge, Terrain.Spawn + Vector2.Down * 6);
        Require(world.GeologicalSurveys.At(order.ZoneId) is { Failed: true } && world.GeologicalSurveys.Visit.LastFailureDay == world.Day,
            "a lethal blast should fail the survey even when the geologist is in a cabin");
        Require(world.Explosives.Recent.Single().Victims.Any(victim => victim.Kind == BlastVictimKind.Geologist),
            "the blast must show the geologist in their own clothes");
        RunUntilDawn(world);
        Require(world.GeologicalSurveys.Report(order.ZoneId).Length == 0, "the failed visit cannot publish at dawn");
    }
}
