using System.Threading.Tasks;
using Godot;

namespace ChopChopMeow;

public partial class Game {
    private async Task LiftInWorld(PlayerState patient) {
        var rig = (await Until(() => view.RigOf(patient.Id), rig => rig is { Root.Visible: true }, "the collapsed player's figure in view", 2))!;
        var chest = rig.Chest.GlobalPosition;
        await Click(view.Screen(new Vector2(chest.X, chest.Z), chest.Y));
        await Until(() => patient.RescueCarrier == world.Me.Id, "the guest seeing the host in their arms", 3);
    }
}
