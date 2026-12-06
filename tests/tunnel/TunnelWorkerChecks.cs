using ChopChopMeow;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class TunnelWorkerChecks {
    public static void Run(GameData data) {
        TunnelRubbleChecks.Run(data);
        TunnelCrewChecks.Run(data);
        Test(CheckTwoWorkersCanDigTheUtilityTunnel, data);
        Test(CheckPickaxeWorkersPlantForAFullSwingBeforeAdvancing, data);
        Test(CheckAPlayerDigsAtTheAdvancingFaceWithAPickaxe, data);
        Test(CheckAUtilityWorkerFetchesAPickaxeAndWalksToTheFace, data);
        Test(CheckWorkersCarryRubbleFromTheFaceToStorage, data);
        Test(CheckALoneWorkerDeliversToStorageOnTheClearedSide, data);
        Test(CheckAStackTakesFiveFullTripsAndOnePartialTrip, data);
        Test(CheckAnotherWorkerRecoversTheFinalLoadAfterDismissal, data);
        Test(CheckAWorkerHaulsLiningMaterialsAndThePlayerPoursWater, data);
        Test(CheckTheTunnelTakesPipedWaterAndClosesWhenSupplied, data);
        Test(CheckReleasingTheLastSupplyStackStartsLining, data);
        Test(CheckLiningWorkersNeedASteelHammer, data);
        Test(CheckAWorkerWalksFromTheValleyToFinishLining, data);
        Test(CheckAllFiveMasonsCanWorkWithoutCrowding, data);
        Test(CheckMasonsStepBetweenCompleteStrokesAtSeparateWalls, data);
    }

    private static void CheckAPlayerDigsAtTheAdvancingFaceWithAPickaxe(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        world.Player = world.Tunnel.DigStand;
        world.Gather(site, 1);
        Require(site.Progress == 0, "a player cannot excavate without a pickaxe");
        Give(world, "steel_pick");
        world.Player = TunnelProject.Marker;
        world.Gather(site, 1);
        Require(site.Progress == 0, "the survey marker is too far from the rock face to dig");
        world.Player = world.Tunnel.DigFace + TunnelTerrain.Inward * .2f;
        world.Gather(site, 1);
        Require(site.Progress == 0, "standing beyond the rock face cannot dig through solid rock");
        world.Player = world.Tunnel.DigFace - TunnelTerrain.Inward * .2f + TunnelTerrain.Side;
        world.Gather(site, 1);
        Require(site.Progress == 0, "a swing from the solid side of the wall cannot dig the face");
        world.Player = world.Tunnel.DigStand;
        var before = world.GatherAt(site, world.Player);
        world.Gather(site, 15);
        Require(site.Progress == 15 && world.GatherAt(site, world.Player).DistanceTo(before) > .25f,
            "manual digging must advance the same rock face as the workers");
        site.Progress = world.Tunnel.StageSeconds - .25f;
        world.Player = world.Tunnel.DigStand;
        world.Gather(site, .25f);
        Require(world.Tunnel.Stage == TunnelStage.RigExplosives && world.ThingsOf(ThingKind.TunnelSpot).Count > 0,
            "the last manual stroke must break through and reveal the charge spots");
        world.Gather(site, 1);
        Require(site.Progress == 0, "holding the pick beyond breakthrough cannot work the next stage");
    }

    private static void CheckTwoWorkersCanDigTheUtilityTunnel(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var first = AddWorker(world, site.Pos);
        var second = AddWorker(world, site.Pos);
        var third = AddWorker(world, site.Pos);
        world.SetDuty(first, site, JobKind.TunnelWork, true);
        world.SetDuty(second, site, JobKind.TunnelWork, true);
        world.Assign(third, site);
        Require(World.HasDuty(first, site.Id, JobKind.TunnelWork) && World.HasDuty(second, site.Id, JobKind.TunnelWork),
            "the tunnel accepts two utility workers");
        Require(!World.HasDuty(third, site.Id, JobKind.TunnelWork), "the third worker cannot join a full utility crew");
        world.SetDuty(first, site, JobKind.TunnelWork, false);
        world.SetDuty(third, site, JobKind.TunnelWork, true);
        Require(World.HasDuty(third, site.Id, JobKind.TunnelWork), "another worker can take a freed slot");
    }

    private static void CheckPickaxeWorkersPlantForAFullSwingBeforeAdvancing(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.Progress = world.Tunnel.StageSeconds * .12f;
        var crew = new Worker[2];
        for (int i = 0; i < crew.Length; i++) {
            var at = world.Tunnel.WorkSpot(TunnelStage.UtilityTunnel, .12f, i) - TunnelTerrain.Inward * (.6f + .35f * i);
            crew[i] = AddWorker(world, at);
            crew[i].Tool = "steel_pick";
            world.SetDuty(crew[i], site, JobKind.TunnelWork, true);
        }
        var digging = new int[2];
        var steps = new int[2];
        for (int frame = 0; frame < 900; frame++) {
            var before = (crew[0].Pos, crew[1].Pos);
            world.Tick(1f / 60);
            for (int i = 0; i < crew.Length; i++) {
                var miner = crew[i];
                if (miner.WorkState == WorkerWorkState.Digging) {
                    Require(miner.Pos.DistanceTo(i == 0 ? before.Item1 : before.Item2) < .001f,
                        "each miner must plant both feet while swinging");
                    Require(world.Tunnel.OpenLength - TunnelTerrain.Along(miner.Pos) < 1.08f,
                        "the miner must step into pickaxe reach before swinging");
                    digging[i]++;
                } else if (digging[i] > 0) {
                    Require(digging[i] >= 47, "a miner must finish at least one full steel-pick swing before stepping again");
                    steps[i]++;
                    digging[i] = 0;
                }
            }
        }
        Require(steps[0] >= 2 && steps[1] >= 2, "both workers must advance again as successive swings open the face");
    }

    private static void CheckAUtilityWorkerFetchesAPickaxeAndWalksToTheFace(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var worker = AddWorker(world, site.Pos);
        world.SetDuty(worker, site, JobKind.TunnelWork, true);
        Work(world, 4);
        Require(site.Progress == 0 && worker.Status.Contains("pickaxe"), "the worker must wait for a pickaxe without digging");
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, TunnelTerrain.At(-5, 1)));
        rack.Inventory.Add("steel_pick", 1);
        Work(world, 40, () => site.Progress > 0);
        Require(worker.Tool == "steel_pick" && rack.Inventory["steel_pick"] == 0, "the worker must pick up the rack's pickaxe");
        Require(site.Progress > 0 && worker.Pos.DistanceTo(site.Pos) > 1, "digging must start at the face, away from the marker");
    }

    private static void CheckWorkersCarryRubbleFromTheFaceToStorage(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var worker = TunnelWorkerSteps.CollectRubble(world, site);
        Require(worker.Bag["stone"] == 12 && worker.Pos.DistanceTo(site.Pos) > 1,
            $"a shovel worker must gather one 12-stone load at the face, not at the marker: {worker.Status}");
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        world.Assign(worker, null);
        Require(chest.Inventory["stone"] == 0, "rubble must not appear in storage before the worker gets there");
        Work(world, 30, () => chest.Inventory["stone"] > 0);
        Require(worker.Bag["stone"] == 0 && chest.Inventory["stone"] == 12,
            $"the worker must walk the rubble to settlement storage after reassignment: {worker.Status}");
    }

    private static void CheckAStackTakesFiveFullTripsAndOnePartialTrip(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var worker = TunnelWorkerSteps.CollectRubble(world, site);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        world = loaded;
        worker = world.Workers[0];
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        foreach (int expected in new[] { 12, 24, 36, 48, 60, 64 }) {
            int before = chest.Inventory["stone"];
            Work(world, 45, () => chest.Inventory["stone"] > before);
            Require(chest.Inventory["stone"] == expected,
                $"expected {expected} stone after a trip to storage, got {chest.Inventory["stone"]}: {worker.Status}");
        }
    }

    private static void CheckALoneWorkerDeliversToStorageOnTheClearedSide(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 1);
        site.Progress = 22 * data.HourSeconds - .25f;
        var worker = crew[0];
        worker.Pos = world.Tunnel.WorkSpot(site.TunnelStage, world.Tunnel.ClearingProgress, 0);
        var valley = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-7)));
        var badlands = TakeEverything(world, world.Add(ThingKind.Chest, BadlandsTerrain.Point(0, 2)));
        Require(worker.Pos.DistanceTo(badlands.Pos) < worker.Pos.DistanceTo(valley.Pos),
            "the nearer chest must be across the remaining rubble");
        Work(world, 90, () => valley.Inventory["stone"] > 0);
        Require(valley.Inventory["stone"] == 12 && badlands.Inventory["stone"] == 0,
            $"a lone carrier must deliver on the cleared side so they can resume digging: {worker.Status}");
        site.Progress = world.Tunnel.StageSeconds;
        Work(world, 90, () => badlands.Inventory["stone"] > 0);
        Require(badlands.Inventory["stone"] == 12,
            $"when the bank opens, the next load can use the nearer Badlands chest: {worker.Status}");
    }

    private static void CheckAnotherWorkerRecoversTheFinalLoadAfterDismissal(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var carrier = TunnelWorkerSteps.CollectRubble(world, site);
        site.Progress = world.Tunnel.StageSeconds;
        world.Fire(carrier);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        world = loaded;
        site = world.Find(site.Id)!;
        Work(world, 1);
        Require(site.TunnelStage == TunnelStage.ClearRubble, "loads at the face and in a recovery box must survive a reload");
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        var replacement = AddWorker(world, site.Pos);
        world.SetDuty(replacement, site, JobKind.TunnelWork, true);
        Work(world, 45, () => chest.Inventory["stone"] > 0);
        Require(site.TunnelStage == TunnelStage.ClearRubble && chest.Inventory["stone"] == 12,
            $"the replacement must recover the dropped load but the face still has rubble: {replacement.Status}");
        Work(world, 180, () => site.TunnelStage != TunnelStage.ClearRubble);
        Require(site.TunnelStage == TunnelStage.SupplyMaterials && chest.Inventory["stone"] == 64,
            $"clearing cannot finish until all 64 stone reach storage after the reload: {replacement.Status}");
    }

    private static void CheckAWorkerHaulsLiningMaterialsAndThePlayerPoursWater(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.SupplyMaterials;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        chest.Inventory.Add("stone_brick", 24);
        chest.Inventory.Add(Beach.Sand, 24);
        var held = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-3, -1)));
        held.Inventory.Add("stone_brick", 12);
        world.Hold(held.Inventory, 0, 12);
        var worker = AddWorker(world, site.Pos);
        world.SetDuty(worker, site, JobKind.Haul, true);
        Work(world, 40, () => site.Inventory["stone_brick"] == 24 && site.Inventory[Beach.Sand] == 24);
        Require(chest.Inventory.Count == 0 && site.Inventory["stone_brick"] == 24 && site.Inventory[Beach.Sand] == 24,
            $"the hauler must fetch and carry both lining materials: {worker.Status}");
        Require(held.Inventory.Free("stone_brick") == 0 && held.Inventory["stone_brick"] == 12,
            "haulers should pass over a fully held stack and collect the free bricks in the other chest");
        world.Release();
        world.Player = site.Pos;
        string bottle = GiveVessel(world, Water.Empty, Water.Liquid, 3);
        Require(world.Transfer(world.Backpack, site.Inventory, bottle, 1) == 1 && site.Inventory[Water.Liquid] == 3 && world.Carried(Water.Liquid) == 0,
            "a player can pour a bottle into the tunnel without handing over the bottle");
    }

    private static void CheckTheTunnelTakesPipedWaterAndClosesWhenSupplied(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.SupplyMaterials;
        site.Inventory.Add("stone_brick", 400);
        site.Inventory.Add(Beach.Sand, 100);
        site.Inventory.Add(Water.Liquid, 299);
        var barrel = TunnelWorkerSteps.WaterLine(world, site);
        SafeTick(world, 12);
        Require(site.TunnelStage == TunnelStage.BuildLining, "the last piped liter should unlock lining");
        int retained = site.Inventory[Water.Liquid];
        int left = barrel.Inventory[Water.Liquid];
        SafeTick(world, 2);
        Require(site.Inventory[Water.Liquid] == retained && barrel.Inventory[Water.Liquid] == left,
            "the finished delivery must close the tunnel's inlet");
    }

    private static void CheckReleasingTheLastSupplyStackStartsLining(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.SupplyMaterials;
        site.TunnelBlasts = world.Tunnel.SpotCount;
        site.Inventory.Add("stone_brick", 400);
        site.Inventory.Add(Beach.Sand, 100);
        site.Inventory.Add(Water.Liquid, 299);
        world.Hold(site.Inventory, site.Inventory.Layout.FindIndex(slot => slot.Item == "stone_brick"), 1);
        string bottle = GiveWater(world, 1);
        Require(world.Tunnel.Supply(site, bottle, 1) == 1 && world.Held != null
            && site.TunnelStage == TunnelStage.SupplyMaterials && site.Inventory[Water.Liquid] == 300,
            "holding a delivered brick must allow the last liter to arrive and preserve the held brick");
        string saved = world.Serialize();
        world.Release();
        world.Tick(.1f);
        Require(site.TunnelStage == TunnelStage.BuildLining && site.Inventory.Count == 0,
            "letting go of the delivered brick must start lining and spend the full order");
        world.Deserialize(saved);
        world.Tick(.1f);
        Require(world.Tunnel.Site is { TunnelStage: TunnelStage.BuildLining, Inventory.Count: 0 },
            "loading the completed delivery must also release the held brick and begin lining");
    }

    private static void CheckLiningWorkersNeedASteelHammer(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.BuildLining;
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, TunnelTerrain.At(-5, 1)));
        rack.Inventory.Add("wood_hammer", 1);
        var worker = AddWorker(world, site.Pos);
        world.SetDuty(worker, site, JobKind.TunnelWork, true);
        Work(world, 8);
        Require(site.Progress == 0 && rack.Inventory["wood_hammer"] == 1 && worker.Status.Contains("steel hammer"),
            "a wooden hammer must stay on the rack and do no lining work");
        rack.Inventory.Add("steel_hammer", 1);
        Work(world, 40, () => site.Progress > 0);
        Require(site.Progress > 0 && worker.Tool == "steel_hammer", $"the worker must fetch a steel hammer and begin lining: {worker.Status}");
    }

    private static void CheckAWorkerWalksFromTheValleyToFinishLining(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.BuildLining;
        site.TunnelBlasts = world.Tunnel.SpotCount;
        site.Progress = world.Tunnel.StageSeconds - 2;
        var worker = AddWorker(world, TunnelTerrain.At(-8, 2));
        worker.Tool = "steel_hammer";
        world.SetDuty(worker, site, JobKind.TunnelWork, true);
        Work(world, 90, () => site.TunnelStage == TunnelStage.Complete);
        Require(TunnelTerrain.Along(worker.Pos) > TunnelTerrain.Length - 2,
            $"the lining worker must walk from the valley to the far face: {worker.Pos}, {worker.Status}");
        Require(site.TunnelStage == TunnelStage.Complete && world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Completed,
            $"hammering at the far face must finish lining and complete the goal: {worker.Status}");
        Require(!World.HasDuty(worker, site.Id), "the finished tunnel must free its mason for other jobs");
    }

    private static void CheckMasonsStepBetweenCompleteStrokesAtSeparateWalls(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.BuildLining;
        site.Progress = world.Tunnel.StageSeconds * .15f;
        const float dt = 1f / 30;
        var crew = new Worker[5];
        var hammered = new int[crew.Length];
        var transitions = new int[crew.Length];
        for (int i = 0; i < crew.Length; i++) {
            var stand = world.Tunnel.WorkSpot(site.TunnelStage, .15f, i);
            crew[i] = AddWorker(world, stand - TunnelTerrain.Inward * .9f);
            crew[i].Tool = "steel_hammer";
            world.SetDuty(crew[i], site, JobKind.TunnelWork, true);
        }
        for (int frame = 0; frame < 540; frame++) {
            var before = System.Array.ConvertAll(crew, worker => worker.Pos);
            world.Tick(dt);
            for (int i = 0; i < crew.Length; i++) {
                var worker = crew[i];
                if (worker.WorkState == WorkerWorkState.Hammering) {
                    Require(worker.Pos.DistanceTo(before[i]) < .001f, "masons must keep both boots planted during a stroke");
                    var contact = TunnelProject.LiningStrike(worker.Pos);
                    float wall = TunnelTerrain.Across(new Godot.Vector2(contact.X, contact.Z));
                    Require(System.Math.Abs(wall) > 1.9f && System.Math.Abs(wall - TunnelTerrain.Across(worker.Pos)) is > .70f and < 1.0f,
                        "each hammer must be within reach of the wall it is fitting");
                    for (int j = 0; j < i; j++)
                        Require(worker.Pos.DistanceTo(crew[j].Pos) > .82f, "each mason must have room to swing");
                    hammered[i]++;
                } else if (hammered[i] > 0) {
                    Require(worker.WorkState == WorkerWorkState.TunnelStepping && hammered[i] * dt >= ActorAnimation.Duration(ActorAction.Hammer) - dt,
                        "the mason must recover from a full hammer swing before stepping to the next brick");
                    transitions[i]++;
                    hammered[i] = 0;
                }
            }
        }
        foreach (int shifts in transitions) Require(shifts >= 2, "all five masons must walk on as the lining advances");
    }

    private static void CheckAllFiveMasonsCanWorkWithoutCrowding(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.BuildLining;
        site.TunnelBlasts = world.Tunnel.SpotCount;
        for (int i = 0; i < 5; i++) {
            var worker = AddWorker(world, TunnelTerrain.At(-8 - i * .85f));
            worker.Tool = "steel_hammer";
            world.SetDuty(worker, site, JobKind.TunnelWork, true);
        }
        // Let the crew walk in and settle at its work places before measuring.
        SafeTick(world, 45, .1f);
        var working = new int[5];
        for (int step = 0; step < 180; step++) {
            SafeTick(world, .1f, .1f);
            for (int i = 0; i < working.Length; i++)
                if (world.Workers[i].WorkState == WorkerWorkState.Hammering) working[i]++;
        }
        foreach (int ticks in working)
            Require(ticks >= 120,
                $"each of the five masons can work at least two thirds of the time: got {string.Join(", ", working)} ticks of 180");
    }
}
