using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private Task AtMeleeBeat(ActorAction action, float seconds) => Until(
        () => view.PlayerAnimation == action && view.PlayerAnimationTime >= seconds, $"{action} reaching {seconds:0.00}s", 2);

    private static Vector3 EyeFist(Node3D elbow) => elbow.ToGlobal(new Vector3(0, -ActorRig.Forearm, ActorRig.Palm));

    private static Vector3 RequireEyeAxeGrip(Camera3D camera, Node3D axe, Node3D support, string beat) {
        var head = axe.ToGlobal(ActorRig.AxeHeadPoint);
        RequireMeleeInView(camera, axe, head, $"The axe during {beat}");
        var grip = axe.ToLocal(EyeFist(support));
        Require(new Vector2(grip.X, grip.Z).Length() < .025f && grip.Y is > -.19f and < -.06f,
            $"The supporting palm must stay on the axe handle during {beat}, but was at {grip}.");
        return head;
    }

    private async Task WatchEyeAxeStrike(Camera3D camera, Node3D axe, Node3D support, ActorAction action) {
        bool sweep = action == ActorAction.SteelAxeSweep;
        string stroke = sweep ? "sweep" : "chop";
        await AtMeleeBeat(action, .14f);
        float low = float.PositiveInfinity, high = float.NegativeInfinity, lastTime = 0, leastLead = 1;
        bool sawEdge = false;
        var prior = Vector3.Zero;
        await Until(() => {
            if (view.PlayerAnimation != action) return false;
            float time = view.PlayerAnimationTime;
            if (time <= lastTime) return time >= .55f;
            var head = RequireEyeAxeGrip(camera, axe, support, $"the first-person {stroke} at {time:0.00}s");
            var point = camera.UnprojectPosition(head);
            float travel = sweep ? point.X : point.Y;
            low = Mathf.Min(low, travel); high = Mathf.Max(high, travel);
            if (sweep && lastTime >= .30f && time <= .48f && (head - prior).LengthSquared() > .00000025f) {
                // The sharpened edge on the real axe faces its local -Z.
                leastLead = Mathf.Min(leastLead, -axe.GlobalBasis.Z.Dot((head - prior).Normalized()));
                sawEdge = true;
            }
            (lastTime, prior) = (time, head);
            return time >= .55f;
        }, $"the first-person {stroke} through contact and recovery", 2);
        var size = camera.GetViewport().GetVisibleRect().Size;
        float share = (high - low) / (sweep ? size.X : size.Y);
        Require(share >= .65f, $"The first-person {stroke} must cover at least 65% of the view's {(sweep ? "width" : "height")}, but reached {share:P0}.");
        if (sweep) Require(sawEdge && leastLead > .50f, $"The axe must lead with its cutting edge through the strike, but aligned by {leastLead:0.00}.");
    }

    private static void RequireMeleeInView(Camera3D camera, Node3D model, Vector3 point, string part) {
        var screen = camera.UnprojectPosition(point);
        Require(model.IsVisibleInTree() && camera.ToLocal(point).Z < -.28f &&
            camera.GetViewport().GetVisibleRect().Grow(-8).HasPoint(screen), $"{part} must stay in view away from the lens, but was at {screen}.");
    }
}
