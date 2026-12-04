using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private Task AtMeleeBeat(ActorAction action, float seconds) => Until(
        () => view.PlayerAnimation == action && view.PlayerAnimationTime >= seconds, $"{action} reaching {seconds:0.00}s", 2);

    private static Vector3 EyeFist(Node3D elbow) => elbow.ToGlobal(new Vector3(0, -ActorRig.Forearm, ActorRig.Palm));

    private static void RequireMeleeInView(Camera3D camera, Node3D model, Vector3 point, string part) {
        var screen = camera.UnprojectPosition(point);
        Require(model.IsVisibleInTree() && camera.ToLocal(point).Z < -.28f &&
            camera.GetViewport().GetVisibleRect().Grow(-8).HasPoint(screen), $"{part} must stay in view away from the lens, but was at {screen}.");
    }
}
