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

    /// <summary>Follows the drawn palm while the actor transfers weight over a single spot on the planks.</summary>
    internal struct PalmPlant {
        private Vector3 plant, previousPalm;
        private bool previousOverPlanks;
        private float startingHeight;
        private int frames;
        internal bool TookWeight { get; private set; }

        internal void Observe(ActorRig rig, bool left, World world, Vector2 edge, Vector2 intoDeck, string? crossing = null, int frame = 0) {
            var root = rig.Root.Transform;
            var palm = root * rig.HandPad(left);
            var floorPoint = new Vector2(palm.X, palm.Z);
            bool overPlanks = world.Piers.Height(floorPoint) == PierSite.DeckHeight;
            if (crossing != null && overPlanks)
                Require(palm.Y >= PierSite.DeckHeight - .018f, $"{crossing} frame {frame}: the free palm reaches through the planks to {palm.Y:F3} m");
            if (crossing != null && frame > 0 && (overPlanks || previousOverPlanks))
                Require(palm.DistanceTo(previousPalm) < .18f, $"{crossing} frame {frame}: the free palm jumps {palm.DistanceTo(previousPalm):F3} m at the lip");
            previousPalm = palm;
            previousOverPlanks = overPlanks;
            var elbow = root * rig.Elbow(left);
            var hips = root * ((rig.LegJoints(true).Hip + rig.LegJoints(false).Hip) / 2);
            var trunk = root * rig.Torso.GetParentNode3D().Transform * rig.Torso.Transform * rig.Chest.Transform;
            var shoulders = trunk * (Vector3.Up * ActorRig.ShoulderUp);
            var towardPalm = new Vector2(palm.X - hips.X, palm.Z - hips.Z).Normalized();
            float lean = new Vector2(shoulders.X - hips.X, shoulders.Z - hips.Z).Dot(towardPalm);
            // The heel of the hand sits on solid wood. The loaded forearm rises above it and the shoulders lean over it.
            bool touching = overPlanks && (floorPoint - edge).Dot(intoDeck) > .015f && Mathf.Abs(palm.Y - PierSite.DeckHeight) < .02f
                && elbow.Y > palm.Y + .10f && lean > .06f;
            if (!touching) { frames = 0; return; }
            if (frames == 0 || palm.DistanceTo(plant) > .025f) { plant = palm; startingHeight = hips.Y; frames = 0; }
            frames++;
            if (frames >= 8 && Mathf.Abs(hips.Y - startingHeight) >= .055f) TookWeight = true;
        }
    }

    internal static void CheckTorchAndAxeStayInHand(SurfaceStep surface, ActorRig rig, Pose pose) {
        pose = pose with { RaiseL = 30, OutL = 4, ElbowL = 60 };
        rig.Show(pose, "steel_axe", false, lit: true);
        var blade = rig.AxeHead;
        var torchHand = rig.Fist(true);
        rig.Show(surface.Brace(pose, rig.Root.Transform, leftFree: false, rightFree: false), "steel_axe", false, lit: true);
        Require(rig.AxeHead.IsEqualApprox(blade) && rig.Fist(true).IsEqualApprox(torchHand),
            "a walker carrying both the axe and torch must keep the grip on each");
    }

    /// <summary>The corners of both pieces of the steel axe head measured from its grip.</summary>
    internal static Vector3[] AxeHeadCorners() {
        var axe = ActorRig.Tool("steel_axe");
        try {
            return ModelSteps.AllMeshes(axe).Where(part => part.Mesh is BoxMesh)
                .SelectMany(part => part.Mesh.GetFaces().Select(vertex => part.Transform * vertex)).Distinct().ToArray();
        } finally { axe.Free(); }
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
