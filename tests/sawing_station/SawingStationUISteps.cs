namespace ChopChopMeow;

public partial class Game {
    /// <summary>Checks each fist against its rendered grip on the shared model.</summary>
    private bool BothOperatorsHoldTheJointSaw(Thing station) {
        if (!station.Sawing.Cutting || view.PropOf(station.Id) is not SawingStationProp saw) return false;
        int end = station.Sawing.End(world.Me.Id);
        if (end < 0) return false;
        int worker = -station.Sawing.Operator(1 - end);
        if (worker <= 0 || view.WorkerAnimation(worker) != ActorAction.SawAtStation) return false;
        return AtJointSawGrip(view.PlayerRig, saw, end, true) && AtJointSawGrip(view.PlayerRig, saw, end, false) &&
            AtJointSawGrip(view.WorkerRig(worker), saw, 1 - end, true) && AtJointSawGrip(view.WorkerRig(worker), saw, 1 - end, false);
    }

    private static bool AtJointSawGrip(ActorRig rig, SawingStationProp saw, int end, bool left) {
        var fist = rig.Root.ToGlobal(rig.Fist(left));
        return fist.DistanceTo(saw.GripPoint(end, left)) <= .12f;
    }
}
