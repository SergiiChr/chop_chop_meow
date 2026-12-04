using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>A free visible spot for a wolf far enough off the line of the desired walk to distinguish the two directions.</summary>
    private Vector2 SpotForWolfOffToTheSide(Vector2 direction) {
        foreach (var at in SpotsNearby()) {
            if (world.Player.DirectionTo(at).Dot(direction) > .25f || !world.CanStand(at)) continue;
            var screen = view.Screen(at, .65f);
            if (GetViewport().GetVisibleRect().HasPoint(screen) && Uncovered(screen) &&
                view.Pick(screen) == null && view.PickWorker(screen) == null) return at;
        }
        Require(false, "There must be a visible, open spot for the wolf away from the walking direction.");
        return default;
    }

    /// <summary>Uses the drawn wolf's rib cage to click the world through the same input as a player.</summary>
    private async Task ClickVisibleWolf(Wolf wolf) {
        WolfModel? model = null;
        await Until(() => world.Wolves.FirstOrDefault(w => w.Id == wolf.Id) is Wolf local &&
            (model = view.ModelOf(local)) is { Root.Visible: true }, "the wolf in sight", 2);
        var body = WolfRibCage(model!);
        var point = view.Screen(new Vector2(body.X, body.Z), body.Y);
        Require(Uncovered(point) && view.Pick(point) == null && view.PickWorker(point) == null,
            "The wolf must have a clear point on its body to click.");
        await Click(point);
    }

    private static Vector3 WolfRibCage(WolfModel model) {
        Span<(Vector3 At, float Radius)> volumes = stackalloc (Vector3, float)[WolfModel.VolumeCount];
        model.Volumes(volumes);
        return model.Root.ToGlobal(volumes[2].At);
    }

    private readonly record struct WorldStrikePose(Vector3 Left, Vector3 Right, Vector3 AxeHead) {
        public WorldStrikePose Lerp(WorldStrikePose to, float weight) =>
            new(Left.Lerp(to.Left, weight), Right.Lerp(to.Right, weight), AxeHead.Lerp(to.AxeHead, weight));
    }

    private async Task<WorldStrikePose> ObserveWorldStrike(ActorAction action, Camera3D camera) {
        await KeyStroke(Key.Space);
        await Until(() => view.PlayerAnimation == action, $"the player starting {action}", 2);
        var rig = view.PlayerRig;
        var earlier = DrawnWorldStrike(rig);
        float earlierTime = view.PlayerAnimationTime;
        float contact = ActorAnimation.Contact(action);
        await Until(() => {
            if (view.PlayerAnimation != action) return false;
            if (view.PlayerAnimationTime >= contact) return true;
            earlierTime = view.PlayerAnimationTime;
            earlier = DrawnWorldStrike(rig);
            return false;
        }, $"the player's {action} reaching contact", 2);

        // The view may crop an arm. It must still draw both original arm meshes, not paint different hands at the lens.
        var arms = AllMeshes(rig.Root).Where(IsArm).ToArray();
        Require(arms.Length == 2 && arms.All(arm => arm.IsVisibleInTree() && (arm.Layers & camera.CullMask) != 0 &&
            arm.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly),
            $"The player's own two arms must draw during {action} in both camera views.");
        Require(!AllMeshes(camera).Any(IsArm), $"The camera must not carry another set of arms for {action}.");
        Require(rig.ToolShown == (action == ActorAction.Attack ? null : "steel_axe"),
            $"The player's own rig must show the right held tool for {action}.");

        float step = view.PlayerAnimationTime - earlierTime;
        // Compare the same beat even when the two render frames straddle it at different times.
        var pose = earlier.Lerp(DrawnWorldStrike(rig), step > 0 ? (contact - earlierTime) / step : 1);
        await Until(() => !Swings.IsSwing(view.PlayerAnimation), $"the player's {action} recovering", 2);
        return pose;
    }

    private static bool IsArm(MeshInstance3D part) => part.Name == "HumanArmLeft" || part.Name == "HumanArmRight";

    private static WorldStrikePose DrawnWorldStrike(ActorRig rig) => new(rig.Fist(true), rig.Fist(false), rig.AxeHead);

    private static void RequireSharedStrike(WorldStrikePose overhead, WorldStrikePose firstPerson, ActorAction action) {
        float gripGap = Mathf.Max(overhead.Left.DistanceTo(firstPerson.Left), overhead.Right.DistanceTo(firstPerson.Right));
        Require(gripGap < .08f, $"{action} must use the same world arm pose in both views, but the hands differed by {gripGap:0.00} m.");
        if (action == ActorAction.Attack) return;
        float axeGap = overhead.AxeHead.DistanceTo(firstPerson.AxeHead);
        Require(axeGap < .08f, $"{action} must swing the same world blade in both views, but the axe head differed by {axeGap:0.00} m.");
    }
}
