using ChopChopMeow;
using Godot;
using static Checks;

internal static class TunnelGeometryChecks {
    internal static void Run(GameData data) {
        Test(CheckTheUnfinishedTunnelKeepsTheWalkerClearOfItsRockFace, data);
        Test(CheckTheUtilityTunnelCanBeWalkedBothWays, data);
        Test(CheckTheWidenedTunnelKeepsTheCaveMouth, data);
        Test(CheckCaveFurnitureLeavesTheBadlandsTunnelOpen, data);
        Test(CheckTheBadlandsBluffCoversTheWidenedRoof);
        Test(CheckTheThresholdCoversTheExcavationUnderBothDoorways);
    }

    private static void CheckTheUnfinishedTunnelKeepsTheWalkerClearOfItsRockFace(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.Progress = world.Tunnel.StageSeconds * .05f;
        var face = TunnelTerrain.At(TunnelTerrain.Length * .05f);
        world.Player = TunnelTerrain.At(-2);
        for (int i = 0; i < 80; i++) world.MovePlayer(TunnelTerrain.Inward * .048f);
        Require(world.Player.DistanceTo(face) < 1.3f, "the open apron and passage should let a worker approach the face");
        for (int i = 0; i < 48; i++) world.MovePlayer(TunnelTerrain.Inward * .048f);
        float gap = world.Player.DistanceTo(face);
        Require(gap is >= .20f and < .36f, $"holding forward should stop close enough to dig, without pressing the player's body into the face, gap {gap}");
    }

    private static void CheckTheUtilityTunnelCanBeWalkedBothWays(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var middle = TunnelTerrain.At(TunnelTerrain.Length * .5f);
        Require(!world.CanStand(middle), "unexcavated rock must stop a walker");
        site.TunnelStage = TunnelStage.RigExplosives;
        Require(world.CanStand(TunnelTerrain.At(18, -.58f)) && world.CanStand(TunnelTerrain.At(18, .58f)),
            "two people can stand abreast in the utility tunnel");
        Require(!world.CanStand(TunnelTerrain.At(18, 1.3f)), "the short way still has a narrow wall");
        var valley = TunnelTerrain.At(-4);
        var badlands = TunnelTerrain.At(TunnelTerrain.Length + 3);
        Cross(world, valley, badlands);
        Cross(world, badlands, valley);
    }

    private static void CheckTheWidenedTunnelKeepsTheCaveMouth(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.Complete;
        foreach (float side in new[] { -1.55f, 1.55f }) {
            var valley = TunnelTerrain.At(-3, side);
            var badlands = TunnelTerrain.At(TunnelTerrain.Length + 3, side);
            Cross(world, valley, badlands);
            Cross(world, badlands, valley);
        }

        Require(TunnelTerrain.BadlandsEnd.DistanceTo(BadlandsTerrain.Mouth) >= 8,
            "each passage should have its own separate opening");
        world.Player = BadlandsTerrain.OutsideCave(1.1f);
        for (int i = 0; i < 13 && !world.Caves.Underground; i++) world.MovePlayer(BadlandsTerrain.Inward * .1f);
        Require(world.Caves.Underground, "walking toward the original cave from its Badlands approach still goes into that cave");
        for (int i = 0; i < 22 && world.Caves.Underground; i++) world.MovePlayer(-BadlandsTerrain.Inward * .1f);
        Require(!world.Caves.Underground && world.CanStand(world.Player), "the original cave should still lead out onto walkable Badlands");
    }

    private static void CheckCaveFurnitureLeavesTheBadlandsTunnelOpen(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        site.TunnelStage = TunnelStage.Complete;
        var at = ValleyCaves.Ground(ValleyCaves.FarSide);
        var guest = world.Arrive("Caver", WorldSteps.GuestId);
        world.As(guest, () => {
            SetupSteps.PutInCave(world, ValleyCaves.FarSide + Vector3.Forward * 1.5f);
            SetupSteps.Give(world, data.Buildings[ThingKind.Chest].Cost);
            var chest = world.Construction.Build(ThingKind.Chest, at);
            Require(chest is { CaveFloor: not null }, $"the chest must fit in the cave below the tunnel: {world.Construction.PlacementBlock(ThingKind.Chest, at)}");
            for (int i = 0; i < 30; i++) world.MovePlayer(Vector2.Down * .05f);
            float gap = world.Player.DistanceTo(at);
            Require(world.Caves.Underground && gap >= World.Footprint(ThingKind.Chest) && gap < .8f,
                $"the underground walker should stop at the chest, {gap} m from its centre");
        });
        Cross(world, at - TunnelTerrain.Inward * 1.5f, at + TunnelTerrain.Inward * 1.5f);

        // A surface chest forces a route search with its destination directly above the cave chest.
        world.Add(ThingKind.Chest, at + Vector2.Up);
        var worker = SetupSteps.AddWorker(world, at + Vector2.Up * 2.4f);
        float detour = 0;
        for (int i = 0; i < 240 && !world.Walk(worker, at, 1 / 60f, reach: .08f, exact: true); i++)
            detour = Mathf.Max(detour, Mathf.Abs(worker.Pos.X - at.X));
        Require(detour >= World.Footprint(ThingKind.Chest) && worker.Pos.DistanceTo(at) < .08f,
            $"the worker should go round the surface chest and reach the empty tunnel floor above the cave chest, reached {worker.Pos}");
    }

    private static void CheckTheThresholdCoversTheExcavationUnderBothDoorways() {
        foreach (bool valley in new[] { true, false }) {
            float mouth = valley ? 0 : TunnelTerrain.Length, outside = valley ? -1 : 1;
            using var floor = TunnelShape.Apron(mouth, outside);
            var faces = floor.GetFaces();
            foreach (float depth in new[] { -2.7f, -.6f, .4f, 1.5f }) {
                foreach (float side in new[] { -3.15f, -.9f, .08f, 1.01f, 3.15f }) {
                    var at = TunnelTerrain.At(mouth - outside * depth, side);
                    var eye = new Vector3(at.X, 1, at.Y);
                    float hit = float.PositiveInfinity;
                    for (int i = 0; i < faces.Length; i += 3)
                        if (NatureShape.Hit(eye, Vector3.Down, faces[i], faces[i + 1], faces[i + 2]) is float distance)
                            hit = Mathf.Min(hit, distance);
                    Require(hit is > .90f and < 1.08f, $"the ground must close the excavation at {at}");
                    if (Mathf.Abs(side) > 3)
                        Require(hit > 1, "the shoulders of the threshold must stay below the undisturbed soil");
                }
            }
            foreach (int side in new[] { -1, 1 }) {
                var at = TunnelTerrain.At(mouth - outside * 1.5f);
                var bank = at + side * TunnelTerrain.Side * (TunnelTerrain.WideHalfWidth + 1.65f);
                float height = valley ? ValleyGround.CliffHeight(bank) : BadlandsTerrain.Height(bank);
                if (height < .3f) continue;
                var eye = WorldView.To3(at, height * .5f);
                var direction = WorldView.To3(side * TunnelTerrain.Side);
                bool closed = false;
                for (int i = 0; i < faces.Length && !closed; i += 3)
                    closed = NatureShape.Hit(eye, direction, faces[i], faces[i + 1], faces[i + 2]) is >= 3 and < 4;
                Require(closed, "the cut beneath each sloping bank must hide the sky behind the doorway");
            }
        }
    }

    private static void CheckTheBadlandsBluffCoversTheWidenedRoof() {
        for (int depth = 2; depth <= 15; depth++)
            for (int side = -1; side <= 1; side++) {
                var at = TunnelTerrain.At(TunnelTerrain.Length - depth, side);
                Require(BadlandsTerrain.Height(at) > TunnelTerrain.WideCeiling + .12f,
                    $"the roof must stay buried {depth} metres behind the Badlands entrance at offset {side}");
            }
    }

    private static void Cross(World world, Vector2 from, Vector2 to) {
        world.Player = from;
        var direction = from.DirectionTo(to);
        for (int i = 0; i < 640 && world.Player.DistanceTo(to) > .12f; i++) {
            world.MovePlayer(direction * .12f);
            Require(Mathf.Abs((world.Player - from).Cross(direction)) < .05f,
                $"a walker crossing from {from} to {to} should stay in their lane at {world.Player}");
        }
        Require(!world.Caves.Underground && world.Player.DistanceTo(to) <= .14f,
            $"the tunnel should carry a walker from {from} to {to} without entering the cave, reached {world.Player}");
    }
}
