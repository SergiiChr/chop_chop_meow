using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunSurfaceCrossingUIChecks() {
        await TestClean(CheckAClimbStowsAndRestoresTheSelectedTool);
        await TestClean(CheckAHandLandingRecoversToTheHeldMovement);
    }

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

    private async Task CheckAHandLandingRecoversToTheHeldMovement() {
        var home = Hosted.Player;
        var edge = Terrain.Spawn + new Vector2(9, 14);
        var direction = PlayerControl.KeyDirection(0, -1);
        var start = edge - direction * 1.45f;
        var serverPlatform = new SurfaceCrossingSteps.FlatSurface(edge) { Height = 1.60f };
        var clientPlatform = new SurfaceCrossingSteps.FlatSurface(edge) { Height = 1.60f };
        Hosted.WalkingSurfaces.Add(serverPlatform);
        world.WalkingSurfaces.Add(clientPlatform);
        try {
            foreach (bool movingOn in new[] { false, true }) {
                Warp(Hosted, start);
                await Until(() => world.Player.DistanceTo(start) < .05f, "the player waiting on the high platform", 3);
                await Holding(Key.W, async () => {
                    await Until(() => world.Me.SurfaceCrossing is { Crossing.Tier: SurfaceCrossingTier.HandLanding, MovingOn: true },
                        "the held key committing the player to the tall drop", 3);
                    if (!movingOn) return;
                    await Until(() => world.Me.SurfaceCrossing.Crossing == null, "the hand landing releasing into a stride", 3);
                    var landed = world.Player;
                    await Until(() => {
                        Require(view.PlayerAnimation is ActorAction.Walk or ActorAction.Jog or ActorAction.Run,
                            "keeping the key down must continue into gait without an idle stop");
                        return (world.Player - landed).Dot(direction) > .25f;
                    }, "the player moving on after the drop", 2);
                });
                if (movingOn) continue;
                await Until(() => world.Me.SurfaceCrossing is { Crossing: not null, MovingOn: false },
                    "the committed landing recognizing that the movement key was released", 2);
                await Until(() => world.Me.SurfaceCrossing.Crossing == null && view.PlayerAnimation == ActorAction.Idle,
                    "the player rising to stand on the lower ground after releasing the key", 3);
                var stood = world.Player;
                await Frames(4);
                Require(Mathf.Abs(world.WalkingHeight(stood)) < .02f && stood.DistanceTo(world.Player) < .025f,
                    "the player must recover to a stable stop on the lower ground");
            }
        } finally {
            Hosted.WalkingSurfaces.Remove(serverPlatform);
            world.WalkingSurfaces.Remove(clientPlatform);
            Warp(Hosted, home);
        }
        await Frames();
    }
}
