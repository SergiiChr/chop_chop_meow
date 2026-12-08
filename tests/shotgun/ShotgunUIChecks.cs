using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of the shotgun: the red dot, facing the pointer, shooting, reloading, the butt and the sprint.</summary>
    private async Task RunShotgunUIChecks() {
        await TestClean(CheckThePointerIsARedDotOverTheWorldWithTheShotgunSelected);
        await TestClean(CheckARightClickShootsWhereThePointerIsAndThePlayerFacesIt);
        await TestClean(CheckRReloadsTheShotgunAndItsCasingsArePickedUpWithAnotherSlot);
        await TestClean(CheckSpaceHitsWithTheShotgunsButt);
        await TestClean(CheckASprintLowersTheShotgun);
    }

    private async Task CheckThePointerIsARedDotOverTheWorldWithTheShotgunSelected() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            await Hover(view.Screen(home + PlayerControl.KeyDirection(1, 0) * 3));
            await Until(() => aimDot.Shown, "the pointer turning into a red dot over the world", 3);
            await Hover(hotbar.Buttons[0]);
            await Until(() => !aimDot.Shown, "the pointer going back to an arrow over the hotbar", 3);
            await Hover(view.Screen(home + PlayerControl.KeyDirection(1, 0) * 3));
            await KeyStroke(Key.Key1);
            await Until(() => !aimDot.Shown, "the pointer going back to an arrow with another slot selected", 3);
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>A wolf 3 m off under the pointer: the player turns to it with the gun at the shoulder, and a right click on it kills it.</summary>
    private async Task CheckARightClickShootsWhereThePointerIsAndThePlayerFacesIt() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            var aim = PlayerControl.KeyDirection(0, 1);
            var wolf = WolfSteps.StillWolf(Hosted, aim * 3);
            await Hover(view.Screen(wolf.Pos, ShotgunView.AimHeight));
            await Until(() => view.PlayerAnimation == ActorAction.Aim && Facing(aim) > .97f, "the player facing the pointer with the shotgun up", 4);
            Require(view.ShotgunShown(world.Me.Id), "the shotgun should show in the player's hands");
            int before = sounds.Played;
            await RightClick(wolf.Pos, ShotgunView.AimHeight);
            await Until(() => !Hosted.Wolves.Contains(wolf), "the shot killing the wolf under the pointer", 4);
            await Until(() => LoadedShells(armed) == 1 && sounds.Heard("shotgun_shot", before), "one shell spent with a bang", 3);
            Require(world.Health == armed.Health, "the shot should not hurt its shooter");
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>R after one shot loads the empty barrel and drops its casing, which another hotbar slot's right click picks up.</summary>
    private async Task CheckRReloadsTheShotgunAndItsCasingsArePickedUpWithAnotherSlot() {
        var home = Hosted.Player;
        var armed = await SelectShotgun(spare: 2);
        try {
            await RightClick(home + PlayerControl.KeyDirection(1, 0) * 4);
            await Until(() => LoadedShells(armed) == 1, "the first shell fired", 3);
            await KeyStroke(Key.R);
            await Until(() => LoadedShells(armed) == 2 && world.Backpack[Shotguns.Shell] == 1 && !Shotguns.Reloading(world.Me), "the reload taking one shell from the backpack and closing the barrels", 8);
            await Until(() => world.ThingsOf(ThingKind.SpentCasing).Count == 1, "the spent casing lying on the ground", 3);
            var heap = world.ThingsOf(ThingKind.SpentCasing)[0];
            Require(heap.Remaining == 1 && heap.Pos.DistanceTo(home) < 1, "one casing should lie by the player's feet");
            await RightClick(heap.Pos, .05f);
            await Until(() => LoadedShells(armed) == 1, "a right click on the casings shooting, with the shotgun still selected", 3);
            Require(world.Find(heap.Id) != null, "the casings should stay on the ground while the shotgun is selected");
            await KeyStroke(Key.Key1);
            await Until(() => player.ArmedWith == null, "another slot selected", 3);
            await RightClick(heap.Pos, .05f);
            await Until(() => world.Backpack[Shotguns.Casing] == 1 && world.Find(heap.Id) == null, "the casing picked up with another slot selected", 5);
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>Space is a blow with the butt toward the pointer: it hurts a wolf an arm's length off and spends no shell.</summary>
    private async Task CheckSpaceHitsWithTheShotgunsButt() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            var aim = PlayerControl.KeyDirection(1, 0);
            var wolf = WolfSteps.StillWolf(Hosted, aim * 1.05f);
            await Hover(view.Screen(wolf.Pos, ShotgunView.AimHeight));
            await Until(() => Facing(aim) > .97f, "the player facing the wolf", 4);
            await KeyStroke(Key.Space);
            await Until(() => view.PlayerAnimation == ActorAction.ShotgunStrike, "the butt stroke starting", 3);
            await Until(() => wolf.Health < Hosted.Data.WolfHealth, "the butt landing on the wolf", 3);
            Require(wolf.Health >= Hosted.Data.WolfHealth - 34 && LoadedShells(armed) == 2, "the butt should hurt far less than a shot and spend no shell");
            await Until(() => view.PlayerAnimation != ActorAction.ShotgunStrike, "the butt stroke finishing", 3);
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>Sprinting, the player faces the way they run with the gun lowered, and a right click fires nothing.</summary>
    private async Task CheckASprintLowersTheShotgun() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            var run = PlayerControl.KeyDirection(1, 0);
            // The pointer stays behind the runner, so facing the run shows the gun no longer follows it.
            await Hover(view.Screen(home - run * 3));
            await Holding(Key.Shift, () => Holding(Key.D, async () => {
                await Until(() => view.PlayerAnimation == ActorAction.Run && Facing(run) > .9f, "the sprinting player facing the way they run", 4);
                await RightClick(world.Player - run * 3);
                await Frames(6);
                Require(LoadedShells(armed) == 2, "a sprinting player should not fire");
            }));
            await Until(() => view.PlayerAnimation == ActorAction.Aim, "the shotgun coming back up once the sprint ends", 4);
        } finally { await PutShotgunAway(armed, home); }
    }
}
