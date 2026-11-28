using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The caves in the window: steering with each camera, the pile's question and the cave's music.</summary>
    private async Task RunCaveUIChecks() {
        await TestClean(CheckTheCaveIsSteeredWithEitherCameraAndZoomsLikeTheValley);
        await TestClean(CheckThePileAsksYesOrNo);
        await TestClean(CheckCaveMusicRotatesAndCrossfadesAtTheFarExit);
    }

    private async Task CheckTheCaveIsSteeredWithEitherCameraAndZoomsLikeTheValley() {
        await CloseWithEsc();
        var home = world.Player;
        bool turned = view.CaveCameraTurns;
        float zoom = view.Zoom;
        try {
            view.CaveCameraTurns = true;
            WarpIntoCave(HostedMe, ValleyCaves.Map.Tunnels[0].At(8), ValleyCaves.Inward.Angle());
            await Until(() => world.Caves.Underground && view.TurnsWithPlayer, "the player in the cave with the camera behind them", 5);
            Require(view.Zoom == zoom, "walking into the cave must keep the zoom the player had outside");
            var center = GetViewport().GetVisibleRect().GetCenter();
            await Wheel(center, MouseButton.WheelUp);
            Require(view.Zoom > zoom, "the wheel must zoom in underground as it does outside");
            await Wheel(center, MouseButton.WheelDown);
            Require(Mathf.IsEqualApprox(view.Zoom, zoom), "the wheel must zoom back out underground");
            var before = world.Player;
            var ahead = world.Caves.Heading;
            await HoldKeyUntil(Key.A, () => ahead.Cross(world.Caves.Heading) < -.15f, "A turning the player left");
            Require(world.Player.DistanceTo(before) < .001f, "turning alone must not move the player");
            await HoldKeyUntil(Key.D, () => ahead.Cross(world.Caves.Heading) > .05f, "D turning the player right");
            // The turn eases to a stop before the walk is measured.
            await Seconds(.25);
            var facing = world.Caves.Heading;
            await HoldKeyUntil(Key.W, () => (world.Player - before).Dot(facing) > .12f, "W walking the player forward");
            var walked = world.Player;
            await HoldKeyUntil(Key.S, () => (world.Player - walked).Dot(facing) < -.12f, "S walking the player back");
            Require(world.Caves.Heading.Dot(facing) > .999f, "backing up must not turn the player round");

            view.CaveCameraTurns = false;
            await Frames();
            Require(!view.TurnsWithPlayer, "with the switch off the camera must stay as it is outside");
            var stood = world.Player;
            var up = PlayerControl.KeyDirection(0, -1);
            await HoldKeyUntil(Key.W, () => world.Player.DistanceTo(stood) > .12f, "W moving the player with the valley's camera");
            Require((world.Player - stood).Normalized().Dot(up) > .5f, "with the valley's camera W must move the player up the screen, as outside");
        } finally {
            view.CaveCameraTurns = turned;
            view.Zoom = zoom;
            WarpOutOfCave(HostedMe, home);
        }
        await Until(() => !world.Caves.Underground && world.Player.DistanceTo(home) < .01f, "the player back in the valley", 5);
    }

    private async Task CheckThePileAsksYesOrNo() {
        await CloseWithEsc();
        var home = world.Player;
        var pile = Hosted.ThingsOf(ThingKind.CrumpledPage).Single();
        try {
            Warp(HostedMe, pile.Pos + Terrain.Sideways * 1.2f);
            await Until(() => world.Player.DistanceTo(pile.Pos) < 2 && world.Find(pile.Id) != null, "the player beside the pile", 5);
            Require(view.Pick(view.Screen(pile.Pos, .1f)) is { } picked && picked.Id == pile.Id, "the pile must be something the pointer picks, like the other pages");
            await RightClick(pile.Pos, .1f);
            await Until(() => findPrompt.Visible, "the pile's question", 5);
            Require(HasLabel(findPrompt, "You find a pile of shit. There's a crumpled piece of paper next to it. Pick it up?"), "the pile must ask in the words it was given");
            var answers = findPrompt.FindChildren("*", nameof(Button), true, false).Cast<Button>().Where(button => button.Visible).Select(button => button.Text).ToArray();
            Require(answers.SequenceEqual(["Yes", "No"]), $"the pile must offer Yes and No, not {string.Join(", ", answers)}");
            await Click(findPrompt.FindChild("diary_leave", true, false) as Control ?? throw new InvalidOperationException("no No button"));
            await Until(() => !findPrompt.Visible && world.Me.DiaryFinding == DiaryFind.None, "No closing the question", 5);
            Require(Diary.Left(world.Me, DiaryFind.Droppings), "No must leave the page by the pile");
        } finally { Warp(HostedMe, home); }
        await Until(() => world.Player.DistanceTo(home) < .01f, "the player back where they started", 5);
    }

    private async Task CheckCaveMusicRotatesAndCrossfadesAtTheFarExit() {
        var home = world.Player;
        // Two spots on the passage to the blocked exit, a little outside and a little inside the twelve metres its music carries.
        var passage = ValleyCaves.Map.Tunnels.ToArray().Single(tunnel => tunnel.Bends[^1].Floor == ValleyCaves.FarSide);
        var end = ValleyCaves.Ground(ValleyCaves.FarSide);
        var before = passage.Bends.Last(bend => ValleyCaves.Ground(bend.Floor).DistanceTo(end) > 13).Floor;
        var near = passage.Bends.First(bend => ValleyCaves.Ground(bend.Floor).DistanceTo(end) < 11).Floor;
        try {
            WarpIntoCave(HostedMe, before, 0);
            // The window has to know its player is underground: the cave's music may still be fading out from a check before.
            await Until(() => world.Caves.Underground && sounds.CaveMusic == CaveMusicCue.Cave && sounds.CaveMusicPlaying, "the cave's music away from the blocked exit", 5);
            sounds.UpdateMusic(Sounds.MusicFadeSeconds);
            Require(sounds.CaveMusicIndex == 0 && !sounds.DayMusicPlaying && !sounds.NightMusicPlaying && !sounds.FarExitMusicPlaying,
                $"the cave must replace the valley's music with its first track, but the cave plays track {sounds.CaveMusicIndex}, day {sounds.DayMusicPlaying}, night {sounds.NightMusicPlaying}, far exit {sounds.FarExitMusicPlaying}");
            sounds.SkipToCaveTrackEnd();
            await Until(() => sounds.CaveMusicIndex == 1 && sounds.CaveMusicPlaying, "the cave's second track", 5);
            sounds.SkipToCaveTrackEnd();
            await Until(() => sounds.CaveMusicIndex == 0 && sounds.CaveMusicPlaying, "the cave's first track coming round again", 5);
            WarpIntoCave(HostedMe, near, 0);
            await Until(() => sounds.CaveMusic == CaveMusicCue.FarExit && sounds.FarExitMusicPlaying, "the far exit's music starting near the blocked exit", 5);
            sounds.UpdateMusic(Sounds.MusicFadeSeconds / 2);
            Require(sounds.CaveMusicPlaying && sounds.FarExitMusicPlaying, "both tracks must play during the fade");
            sounds.UpdateMusic(Sounds.MusicFadeSeconds);
            float pausedAt = sounds.CaveMusicPosition;
            Require(!sounds.CaveMusicPlaying && sounds.FarExitMusicPlaying, "only the far exit's track must play after the fade");
            WarpIntoCave(HostedMe, before, 0);
            await Until(() => sounds.CaveMusic == CaveMusicCue.Cave && sounds.CaveMusicPlaying, "the cave's music coming back after turning away from the exit", 5);
            Require(sounds.CaveMusicIndex == 0 && sounds.CaveMusicPosition >= pausedAt - .05f, "turning back must carry on the same cave track from where it paused");
        } finally { WarpOutOfCave(HostedMe, home); }
        await Until(() => !world.Caves.Underground && world.Player.DistanceTo(home) < .01f && sounds.CaveMusic == CaveMusicCue.Outside, "the player back in the valley", 5);
        sounds.UpdateMusic(Sounds.MusicFadeSeconds);
        Require(!sounds.FarExitMusicPlaying && !sounds.CaveMusicPlaying, "leaving the cave must give the music back to the valley");
    }
}
