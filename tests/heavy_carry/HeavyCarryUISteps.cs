using System.Linq;
using Godot;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>Compares the four rendered palms with their contacts on the shared load after it has been raised.</summary>
    private bool BothCarriersHold(Thing load) {
        if (view.PropOf(load.Id) is not HeavyCarryProp { Lift: >= .99f } model) return false;
        var worker = world.Workers.FirstOrDefault(w => w.HeavyCarryId == load.Id);
        if (worker == null) return false;
        var first = view.PlayerRig;
        var second = view.WorkerRig(worker.Id);
        bool far = (world.Player - load.Pos).Dot(Vector2.FromAngle(load.Rotation)) > 0;
        return AtGrip(first, model, far, true) && AtGrip(first, model, far, false) &&
            AtGrip(second, model, !far, true) && AtGrip(second, model, !far, false);
    }

    private static bool AtGrip(ActorRig rig, HeavyCarryProp model, bool far, bool left) =>
        rig.Root.ToGlobal(rig.Fist(left)).DistanceTo(model.Grip(far, left)) <= .12f;
}
