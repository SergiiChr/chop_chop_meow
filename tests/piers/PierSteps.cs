using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

public static class PierSteps {
    /// <summary>The posed leg in a cross-section of the deck lip. Positive X is over the planks and Y is height above sand.</summary>
    internal readonly record struct LegAtLip(Vector2 Toe, Vector2 Heel, Vector2 Ankle, Vector2 Knee, Vector2 Hip, Vector2 GroundCenter) {
        internal bool OnSand => Mathf.Max(Toe.X, Heel.X) < 0 && Mathf.Abs(Mathf.Min(Toe.Y, Heel.Y)) < .035f;
        internal bool OnDeck => Mathf.Min(Toe.X, Heel.X) > 0 && Mathf.Abs(Mathf.Min(Toe.Y, Heel.Y) - PierSite.DeckHeight) < .035f;
        internal float Center => (Toe.X + Heel.X) / 2;

        internal void CheckClear(string crossing, int frame) {
            void Above(Vector2 a, Vector2 b, float radius, string part) {
                // A shin and thigh each have some thickness. Check the straight segments, including where they cross the edge.
                float lowest = Mathf.Min(a.Y, b.Y);
                Require(lowest >= radius - .018f, $"{crossing} frame {frame}: {part} intersects the sand");
                float face = -Mathf.Max(0, radius - .018f);
                if (a.X < face && b.X < face) return;
                float overDeck = a.X < face ? b.Y : b.X < face ? a.Y : lowest;
                if ((a.X - face) * (b.X - face) < 0)
                    overDeck = Mathf.Min(overDeck, Mathf.Lerp(a.Y, b.Y, (face - a.X) / (b.X - a.X)));
                Require(overDeck >= PierSite.DeckHeight + radius - .018f,
                    $"{crossing} frame {frame}: {part} reaches {overDeck:F3} m over the deck, from {a} to {b}");
            }
            Above(Hip, Knee, .04f, "thigh");
            Above(Knee, Ankle, .03f, "shin");
            Above(Heel, Toe, 0, "sole");
        }
    }

    internal static LegAtLip ShownLegAtLip(ActorRig rig, bool left, Transform3D root, Vector2 edge, Vector2 intoDeck) {
        Vector2 At(Vector3 local) {
            var point = root * local;
            return new((new Vector2(point.X, point.Z) - edge).Dot(intoDeck), point.Y);
        }
        var (toe, heel) = rig.BootSole(left);
        var (hip, knee, ankle) = rig.LegJoints(left);
        var center = root * ((toe + heel) / 2);
        return new(At(toe), At(heel), At(ankle), At(knee), At(hip), new(center.X, center.Z));
    }

    /// <summary>The corners of both pieces of the steel axe head measured from its grip.</summary>
    internal static Vector3[] AxeHeadCorners() {
        var axe = ActorRig.Tool("steel_axe");
        try {
            return ModelSteps.AllMeshes(axe).Where(part => part.Mesh is BoxMesh)
                .SelectMany(part => part.Mesh.GetFaces().Select(vertex => part.Transform * vertex)).Distinct().ToArray();
        } finally { axe.Free(); }
    }

    /// <summary>
    /// Walks a posed player or worker 1.5 m before the deck lip across it and 2.5 m on, one frame at a time, carrying the
    /// steel axe on gait phases past zero.
    /// Fails on a boot or leg through the sand or the planks, a boot jumping at the lip or the axe head under the planks.
    /// Gives the most frames in a row both boots stood still on different levels, and whether both ended on the far level.
    /// </summary>
    internal static (int LongestPlant, bool Landed) CrossTheDeckLip(World world, ActorRig rig, Vector3[] axeHead, Vector2 edge,
        Vector2 intoDeck, Vector2 direction, ActorAction gait, float speed, float gaitPhase, float? cameraTurn, string crossing) {
        bool up = direction.Dot(intoDeck) > 0;
        var start = edge - direction * 1.50f;
        world.Player = start;
        float yaw = ActorAnimation.Yaw(direction.Rotated(cameraTurn ?? 0), 0), time = gaitPhase * ActorAnimation.Duration(gait);
        var surface = new SurfaceStep();
        var previous = new LegAtLip[2];
        int planted = 0, longestPlant = 0;
        var landed = new bool[2];
        for (int frame = 0; frame < 300 && (world.Player - start).Dot(direction) < 4; frame++) {
            var lastAt = world.Player;
            if (frame > 0) world.MovePlayer(direction * (speed / 60), 1 / 60f);
            time += ActorAnimation.Advance(gait, 1 / 60f, world.Player.DistanceTo(lastAt));
            var pose = surface.Stand(world, ActorAnimation.PoseAt(gait, time, true), world.Player, yaw, 1 / 60f, cameraTurn.HasValue);
            bool armed = gaitPhase > 0;
            rig.Show(armed ? surface.CarryTool(pose) : pose, armed ? "steel_axe" : null, false);
            var at = world.Player + surface.Offset;
            var root = new Transform3D(new Basis(Vector3.Up, surface.Yaw), new Vector3(at.X, surface.Height, at.Y));
            rig.Root.Transform = root;
            surface.PlaceBoots(rig);
            // The extra stride on level ground is for observing both landings after the lip.
            if (armed && Mathf.Abs((world.Player - edge).Dot(intoDeck)) <= 1.5f) {
                foreach (var vertex in axeHead) {
                    var corner = root * rig.Holds(vertex);
                    var deck = world.Piers.Height(new Vector2(corner.X, corner.Z));
                    Require(deck == null || corner.Y >= deck - .015f,
                        $"{crossing} frame {frame}: the carried axe head reaches {corner.Y:F3} m over the planks");
                }
            }
            var left = ShownLegAtLip(rig, true, root, edge, intoDeck);
            var right = ShownLegAtLip(rig, false, root, edge, intoDeck);
            bool settled = true;
            for (int side = 0; side < 2; side++) {
                var foot = side == 0 ? left : right;
                foot.CheckClear(crossing, frame);
                if (frame > 0 && Mathf.Abs(foot.Center) < .70f) {
                    float lift = Mathf.Max(Mathf.Abs(foot.Toe.Y - previous[side].Toe.Y), Mathf.Abs(foot.Heel.Y - previous[side].Heel.Y));
                    Require(lift < .14f, $"{crossing} frame {frame}: boot jumped {lift:F3} m in one frame at the lip");
                }
                settled &= foot.GroundCenter.DistanceTo(previous[side].GroundCenter) < .009f;
                if (longestPlant > 0 && (up ? foot.OnDeck : foot.OnSand)) landed[side] = true;
                previous[side] = foot;
            }
            bool straddles = left.OnSand && right.OnDeck || right.OnSand && left.OnDeck;
            planted = settled && straddles && left.GroundCenter.DistanceTo(right.GroundCenter) > .34f ? planted + 1 : 0;
            longestPlant = Mathf.Max(longestPlant, planted);
        }
        return (longestPlant, landed[0] && landed[1]);
    }

    public static Thing MarkPier(World world, float across = 0) {
        var shore = PierSite.Snap(Terrain.Point(0, across));
        world.Player = shore - Terrain.Seaward * 3;
        var block = world.Construction.PlacementBlock(ThingKind.Pier, world.Player);
        Require(block == null, $"the open sea shore across {across} should take a Pier: {block}");
        var pier = world.Construction.Build(ThingKind.Pier, world.Player)!;
        Require(pier != null && pier.Pos.DistanceTo(shore) < .001f, "marking must anchor the Pier at the sea shore");
        return pier!;
    }

    public static void SupplyHull(World world, Thing pier) {
        world.Player = PierSite.Approach(pier);
        Give(world, world.Data.BoatMaterials);
        foreach (var (item, count) in world.Data.BoatMaterials) Require(world.Piers.Supply(pier, item, count) == count, $"the dry dock must take {count} {item}");
        world.Tick(.05f);
    }
}
