using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

public partial class Game {
    private static bool SupportsPatient(ActorRig carrier, ActorRig patient) {
        var back = patient.WornPackBody!.GlobalPosition;
        var knee = patient.Root.ToGlobal(patient.KneeJoint(false));
        var boot = patient.Root.ToGlobal(patient.BootTransform(false).Origin);
        return carrier.Root.ToGlobal(carrier.Fist(false)).DistanceTo(back) < .2f &&
            carrier.Root.ToGlobal(carrier.Fist(true)).DistanceTo(knee) < .2f &&
            patient.Head.GlobalPosition.Y > patient.Torso.GlobalPosition.Y + .2f && knee.Y > boot.Y + .25f;
    }

    private async Task LiftInWorld(PlayerState patient) {
        await Until(() => patient.RescueCarrier == 0 && world.Backpack[Barrel.Item] == 0, "the player on the ground and the guest's hands free", 3);
        await Frames();
        var rig = (await Until(() => view.RigOf(patient.Id), rig => rig is { Root.Visible: true }, "the collapsed player's figure in view", 2))!;
        var chest = rig.Chest.GlobalPosition;
        await Click(view.Screen(new Vector2(chest.X, chest.Z), chest.Y));
        await Until(() => patient.RescueCarrier == world.Me.Id, "the guest seeing the host in their arms", 3);
    }
}
