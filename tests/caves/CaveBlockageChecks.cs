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
        Test(CheckTheFinalBlowScattersLargeAndSmallStonesAcrossTheFloor);
        Test(CheckRollingKeepsTheStoneShapeAndSettlesOnTheFloor);
        Test(CheckTheSettledStonesLeaveRoomToWalkThrough);
        Test(CheckThePlayerPassesTheSkeletonAndStopsAtTheStoneFace, data);
        Test(CheckAPositionNearTheStoneComesBackUnchangedFromASave, data);
    }

    private static void CheckTheFinalBlowScattersLargeAndSmallStonesAcrossTheFloor() {
        var rock = new CaveBlockageProp();
        try {
            var deposit = new Thing { Kind = ThingKind.Stone, Remaining = 1 };
            rock.Pose(deposit, 0, false, 1);
            var stones = rock.Body.GetChildren().Cast<MeshInstance3D>().ToArray();
            var starts = stones.Select(stone => stone.Position).ToArray();
            var widths = stones.Select(stone => (stone.Transform * stone.Mesh!.GetAabb()).Size.X).ToArray();
            Require(widths.Max() > 2 * widths.Min(), "the pile must contain visibly different sizes of stone");
            deposit.Remaining = 0;
            deposit.Progress = 1;
            rock.Pose(deposit, 0, true, 3);
            var travel = stones.Select((stone, i) => stone.Position - starts[i]).ToArray();
            Require(travel.Any(v => v.Z > .7f && v.Z > Mathf.Abs(v.X))
                && travel.Any(v => v.Z < -.7f && -v.Z > Mathf.Abs(v.X))
                && travel.Any(v => v.X > .7f && v.X > Mathf.Abs(v.Z))
                && travel.Any(v => v.X < -.7f && -v.X > Mathf.Abs(v.Z)),
                "the final blow must scatter stones into and out of the passage as well as across it");
            Require(stones.Count(stone => Mathf.Abs(stone.Position.X) < .35f) >= 4,
                "some of the loose stones must come to rest across the middle of the floor");
        } finally { rock.Root.Free(); }
    }

    private static void CheckRollingKeepsTheStoneShapeAndSettlesOnTheFloor() {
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
            var origin = CaveBlockage.At;
            for (int i = 0; i < count; i++) {
                var stoneMesh = (MeshInstance3D)rock.Body.GetChild(i);
                var points = stoneMesh.Mesh!.GetFaces().Select(p => stoneMesh.Transform * p).ToArray();
                var at = ValleyCaves.Ground(origin + CaveBlockage.Facing * stoneMesh.Position);
                Require(ValleyCaves.Map.Spot(at, origin.Y, out var spot), "every stone must settle inside the passage");
                float floor = ValleyCaves.Map.FloorAt(at, spot) - origin.Y;
                Require(Mathf.Abs(points.Min(p => p.Y) - floor) < .02f, "the lowest face must settle on the cave floor");
            }
        } finally { rock.Root.Free(); }
    }

    private static void CheckTheSettledStonesLeaveRoomToWalkThrough() {
        var rock = new CaveBlockageProp();
        try {
            rock.Pose(new Thing { Remaining = 0 }, 0, false, CaveBlockage.CollapseSeconds);
            var obstacles = rock.Body.GetChildren().Cast<MeshInstance3D>()
                .Select(stone => stone.Mesh!.GetFaces().Select(p => stone.Transform * p).ToArray())
                .Where(points => points.Max(p => p.Y) - points.Min(p => p.Y) > .32f)
                .Select(points => Geometry2D.ConvexHull(points.Select(p => new Vector2(p.X, p.Z)).ToArray()))
                .Select(hull => Geometry2D.OffsetPolygon(hull, CaveMap.BodyRadius, Geometry2D.PolyJoinType.Round)[0])
                .ToArray();

            // Trace a player's width through the middle two metres of floor, allowing the route to bend.
            const int columns = 21;
            var reachable = new bool[columns];
            reachable[columns / 2] = true;
            for (int row = -32; row <= 33; row++) {
                var next = new bool[columns];
                for (int column = 0; column < columns; column++) {
                    if (!(reachable[column] || column > 0 && reachable[column - 1]
                        || column + 1 < columns && reachable[column + 1])) continue;
                    var at = new Vector2((column - columns / 2) * .1f, row * .1f);
                    next[column] = !obstacles.Any(polygon => Geometry2D.IsPointInPolygon(at, polygon));
                }
                reachable = next;
            }
            Require(reachable[columns / 2], "a player must fit through the scattered boulders from one end to the other");
        } finally { rock.Root.Free(); }
    }

    private static void CheckTheRockFitsItsPickingAndCollisionBounds() {
        var rock = new CaveBlockageProp();
        try {
            // A turned stone has empty space in the corners of its mesh bounding box.
            var vertices = rock.Body.GetChildren().Cast<MeshInstance3D>()
                .SelectMany(stone => stone.Mesh!.GetFaces().Select(p => stone.Transform * p));
            var box = vertices.Aggregate(new Aabb(), (bounds, point) => bounds.Expand(point));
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
