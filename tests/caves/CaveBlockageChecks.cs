using System.Linq;
using Godot;
using ChopChopMeow;
using static Checks;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

/// <summary>Mining the shared stone deposit that closes the far cave exit.</summary>
public static class CaveBlockageChecks {
    public static void Run(GameData data) {
        Test(CheckTheDepositNeedsAPickaxeAndYieldsExactlyOneHundredStone, data);
        Test(CheckMiningAndClearingComeBackFromASave, data);
        Test(CheckWorkersCannotBeAssignedToTheDeposit, data);
        Test(CheckAFullBackpackLeavesTheDepositIntact, data);
        Test(CheckTwoPlayersShareTheLastStone, data);
        Test(CheckTheWholeSkeletonLiesOnOpenFloorBeforeTheStone);
        Test(CheckTheRockFitsItsPickingAndCollisionBounds);
        Test(CheckRollingKeepsTheStoneShapeAndLeavesTheWalkingLineClear);
        Test(CheckThePlayerPassesTheSkeletonAndStopsAtTheStoneFace, data);
        Test(CheckAPositionNearTheStoneComesBackUnchangedFromASave, data);
    }

    private static void CheckRollingKeepsTheStoneShapeAndLeavesTheWalkingLineClear() {
        var rock = new CaveBlockageProp();
        try {
            int count = rock.Body.GetChildCount();
            var before = new Transform3D[count];
            for (int i = 0; i < count; i++) before[i] = ((MeshInstance3D)rock.Body.GetChild(i)).Transform;
            var stone = new Thing { Kind = ThingKind.Stone, CaveFloor = CaveBlockage.At.Y, Remaining = 100 };
            rock.Pose(stone, 0, false, 1);
            stone.Remaining = 0;
            stone.Progress = 1;
            rock.Pose(stone, 0, true, 1);
            for (int i = 0; i < count; i++)
                Require(((MeshInstance3D)rock.Body.GetChild(i)).Transform.IsEqualApprox(before[i]),
                    "the first rolling frame must begin exactly at the seated stone's transform");
            for (int frame = 1; frame <= 90; frame++) {
                rock.Pose(stone, 1f / 60, true, 1 + frame / 60f);
                for (int i = 0; i < count; i++) {
                    var basis = ((MeshInstance3D)rock.Body.GetChild(i)).Basis;
                    Require(Mathf.IsEqualApprox(basis.X.Length(), before[i].Basis.X.Length())
                        && Mathf.IsEqualApprox(basis.Y.Length(), before[i].Basis.Y.Length())
                        && Mathf.IsEqualApprox(basis.Z.Length(), before[i].Basis.Z.Length()),
                        "a turning stone must keep its own width, height and depth");
                }
            }
            for (int i = 0; i < count; i++) {
                var stoneMesh = (MeshInstance3D)rock.Body.GetChild(i);
                var box = stoneMesh.Transform * stoneMesh.Mesh!.GetAabb();
                Require(box.Position.X > CaveMap.BodyRadius || box.End.X < -CaveMap.BodyRadius,
                    "the settled boulders must leave the player's whole walking line clear");
                Require(box.Position.Y >= -.001f && box.Position.Y < .02f,
                    "a settled boulder must rest on the floor rather than hover or sink");
            }
        } finally { rock.Root.Free(); }
    }

    private static void CheckTheRockFitsItsPickingAndCollisionBounds() {
        var rock = new CaveBlockageProp();
        try {
            var box = WorldModels.Bounds(rock.Body);
            Require(box.Position.X >= -CaveBlockage.HalfWidth && box.End.X <= CaveBlockage.HalfWidth,
                $"the rock's width must fit its selectable face, but spans {box.Position.X} to {box.End.X}");
            Require(box.Position.Z >= -CaveBlockage.HalfDepth && box.End.Z <= CaveBlockage.HalfDepth,
                $"the physical walking barrier must enclose the rock, but its depth spans {box.Position.Z} to {box.End.Z}");
            Require(box.End.Y <= CaveBlockage.Height, $"the rock's top must stay in its selectable face, but reaches {box.End.Y}");
        } finally { rock.Root.Free(); }
    }

    private static void CheckTheWholeSkeletonLiesOnOpenFloorBeforeTheStone() {
        var model = CaveRemainsModel.Build(CaveRemains.Skeleton);
        try {
            var box = WorldModels.Bounds(model);
            var back = ValleyCaves.FarSideBack;
            var at = ValleyCaves.OnFloor(ValleyCaves.FarSide, back, CaveBlockage.SkeletonAlong, .3f, .8f);
            var place = new Transform3D(new Basis(Vector3.Up, Mathf.Atan2(back.X, back.Y)), at);
            for (int x = 0; x < 2; x++)
                for (int z = 0; z < 2; z++) {
                    var corner = place * new Vector3(x == 0 ? box.Position.X : box.End.X, box.Position.Y,
                        z == 0 ? box.Position.Z : box.End.Z);
                    var ground = ValleyCaves.Ground(corner);
                    Require(ValleyCaves.Map.Stand(ground, at.Y, out var floor),
                        "the skull and both feet must rest on open cave floor");
                    Require(corner.Y >= floor.Floor - .04f && corner.Y <= floor.Floor + .15f,
                        "the skeleton must neither sink into nor float above its floor");
                    float ahead = (ground - ValleyCaves.Ground(CaveBlockage.At)).Dot(back);
                    Require(ahead > CaveBlockage.HalfDepth + .6f,
                        "the whole skeleton must lie before the rock face with room to stand between them");
                }
        } finally { model.Free(); }
    }

    private static void CheckThePlayerPassesTheSkeletonAndStopsAtTheStoneFace(GameData data) {
        var world = new World(data);
        var back = ValleyCaves.FarSideBack;
        var approach = ValleyCaves.FarSide + new Vector3(back.X, 0, back.Y) * (CaveBlockage.SkeletonAlong + 1.6f);
        var aside = back.Orthogonal() * -.6f;
        PutInCave(world, approach + new Vector3(aside.X, 0, aside.Y));
        CaveSteps.Walk(world, -back, 7);
        float fromFace = (world.Player - ValleyCaves.Ground(CaveBlockage.At)).Dot(back);
        Require(fromFace >= CaveBlockage.HalfDepth + CaveMap.BodyRadius - .02f && fromFace < 1.4f,
            "walking past the whole skeleton must stop at the visible stone face, still in mining reach");
        Require(world.Caves.Underground, "the blocked passage must not take the player outside");
    }

    private static void CheckAPositionNearTheStoneComesBackUnchangedFromASave(GameData data) {
        var world = new World(data);
        var back = ValleyCaves.FarSideBack;
        PutInCave(world, CaveBlockage.At + new Vector3(back.X, 0, back.Y) * 1.3f);
        var at = world.Player;
        string saved = world.Serialize();
        world.Player += back * 3;
        world.Deserialize(saved);
        Require(world.Caves.Underground && world.Player.DistanceTo(at) < .001f,
            "a saved mining position must come back unchanged on this branch");
        Require(world.Things.Single(CaveBlockage.Is).Pos.DistanceTo(ValleyCaves.Ground(CaveBlockage.At)) < .001f,
            "the stone must keep its saved physical position");
    }

    private static void CheckAFullBackpackLeavesTheDepositIntact(GameData data) {
        var world = EmptyWorld(data);
        var stone = world.Add(ThingKind.Stone, ValleyCaves.Ground(CaveBlockage.At), 100);
        stone.CaveFloor = CaveBlockage.At.Y;
        PutInCave(world, CaveBlockage.At);
        Give(world, "steel_pick", 1);
        Give(world, "wood", 24 * 64);
        Require(world.Backpack.Room("stone") == 0, "the backpack fixture must have no room for stone");
        world.Gather(stone, 3);
        Require(stone.Remaining == 100 && world.Caves.ExitBlocked,
            "mining with a full backpack must leave every stone blocking the exit");
    }

    private static void CheckTwoPlayersShareTheLastStone(GameData data) {
        var (world, guest, _) = Hosted(data);
        var stone = world.Add(ThingKind.Stone, ValleyCaves.Ground(CaveBlockage.At), 1);
        stone.CaveFloor = CaveBlockage.At.Y;
        PutInCave(world, CaveBlockage.At);
        Give(world, "steel_pick", 1);
        world.As(guest, () => {
            PutInCave(world, CaveBlockage.At);
            Give(world, "steel_pick", 1);
            world.Gather(stone, .5f);
        });
        world.Gather(stone, 3);
        world.As(guest, () => world.Gather(stone, 3));
        Require(stone.Remaining == 0 && world.Backpack["stone"] + guest.Backpack["stone"] == 1,
            "two people mining the same last stone must receive only that one stone between them");
        Require(world.Caves.ExitBlocked, "the last shared stone must still play its final collapse");
        world.Tick(1.5f);
        world.As(guest, () => Require(!world.Caves.ExitBlocked, "the cleared exit must open for the guest too"));
    }

    private static void CheckWorkersCannotBeAssignedToTheDeposit(GameData data) {
        var world = new World(data);
        var stone = world.Things.Single(CaveBlockage.Is);
        var worker = AddWorker(world, stone.Pos);
        world.Assign(worker, stone);
        world.SetDuty(worker, stone, JobKind.Gather, true);
        Require(worker.Jobs.Count == 0 && stone.Remaining == 100,
            "neither assignment control may give a worker the underground deposit");
    }

    private static void CheckTheDepositNeedsAPickaxeAndYieldsExactlyOneHundredStone(GameData data) {
        var world = new World(data);
        var stone = world.Things.Single(CaveBlockage.Is);
        PutInCave(world, CaveBlockage.At);
        world.Gather(stone, 3);
        Require(stone.Remaining == 100 && world.Caves.ExitBlocked, "bare hands must leave the full deposit blocking the exit");
        Give(world, "steel_pick", 1);
        for (int i = 0; i < 100; i++) world.Gather(stone, 3);
        Require(stone.Remaining == 0 && world.Backpack["stone"] == 100, "mining must yield exactly 100 stone");
        Require(world.Caves.ExitBlocked, "the exit must stay closed while the final stones fall");
        world.Tick(1.5f);
        Require(!world.Caves.ExitBlocked, "the exit must open after the final stones have fallen");
    }

    private static void CheckMiningAndClearingComeBackFromASave(GameData data) {
        var world = new World(data);
        var stone = world.Things.Single(CaveBlockage.Is);
        PutInCave(world, CaveBlockage.At);
        Give(world, "steel_pick", 1);
        world.Gather(stone, 3);
        string saved = world.Serialize();
        world.Gather(stone, 3);
        var loaded = new World(data, false);
        loaded.Deserialize(saved);
        Require(loaded.Things.Single(CaveBlockage.Is).Remaining == 96 && loaded.Caves.ExitBlocked,
            "a save must restore the deposit's shared mining progress");
        stone = loaded.Things.Single(CaveBlockage.Is);
        for (int i = 0; i < 24; i++) loaded.Gather(stone, 3);
        loaded.Tick(1.5f);
        saved = loaded.Serialize();
        stone.Remaining = 1;
        loaded.Deserialize(saved);
        Require(!loaded.Caves.ExitBlocked, "a cleared exit must stay open after loading");
    }
}
