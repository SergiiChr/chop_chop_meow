using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunSurfaceCrossingUIChecks() => await TestClean(CheckAClimbStowsAndRestoresTheSelectedTool);

    private async Task CheckAClimbStowsAndRestoresTheSelectedTool() {
        const string tool = "steel_axe";
        var home = Hosted.Player;
        var edge = Terrain.Spawn + new Vector2(9, 14);
        var direction = PlayerControl.KeyDirection(0, 1);
        var start = edge - direction * 1.45f;
        var serverPlatform = new SurfaceCrossingSteps.FlatSurface(edge) { Height = 1.08f };
        var clientPlatform = new SurfaceCrossingSteps.FlatSurface(edge) { Height = 1.08f };
        int slot = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        int count = Hosted.Carried(tool) + 1;
        Hosted.WalkingSurfaces.Add(serverPlatform);
        world.WalkingSurfaces.Add(clientPlatform);
        try {
            Give(Hosted, tool);
            SetHotbarSlot(Hosted, 8, tool);
            Warp(Hosted, start);
            await Until(() => world.Carried(tool) == count && world.HotbarItem(8) == tool && world.Player.DistanceTo(start) < .05f,
                "a player with an axe waiting at the practice ledge", 3);
            await KeyStroke(Key.Key9);
            await Until(() => view.PlayerRig.ToolShown == tool, "the player showing the selected axe before the climb", 2);
            int stowedFrames = 0;
            await Holding(Key.S, () => Until(() => {
                var motion = world.Me.SurfaceCrossing;
                if (motion.Crossing?.Tier == SurfaceCrossingTier.LegOver && motion.Phase is > .20f and < .80f) {
                    Require(view.PlayerRig.ToolShown == null && world.Carried(tool) == count && world.ActiveHotbar == 8,
                        "the player needs both hands to climb, but the selected axe must stay in their backpack");
                    stowedFrames++;
                }
                return (world.Player - edge).Dot(direction) > 1.15f;
            }, "the player climbing onto the platform", 5));
            Require(stowedFrames >= 4, "the player must visibly stow the axe through the climb");
            await Until(() => view.PlayerRig.ToolShown == tool && world.Carried(tool) == count,
                "the same selected axe returning to the player's hand after the climb", 2);
        } finally {
            Hosted.WalkingSurfaces.Remove(serverPlatform);
            world.WalkingSurfaces.Remove(clientPlatform);
            SetHotbarSlot(Hosted, 8, previous);
            Drop(Hosted, tool, 1);
            world.SelectHotbar(slot);
            Warp(Hosted, home);
        }
        await Frames();
    }
}
