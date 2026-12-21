using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The caves in the window: steering and zoom, the pile's question and the cave's music.</summary>
    private async Task RunCaveUIChecks() {
        await TestClean(CheckTheCaveIsSteeredAndZoomedLikeTheValley);
        await TestClean(CheckATorchCanBeLitWhileWalkingBentOver);
        await TestClean(CheckDaylightAtTheValleyEntrance);
        await TestClean(CheckThePileAsksYesOrNo);
        await TestClean(CheckTheFarExitStoneCanBeSelected);
        await TestClean(CheckThePlayerStaysOnTheCaveFloorUnderTheSteppe);
        await TestClean(CheckCaveMusicRotatesAndCrossfadesAtTheFarExit);
        await TestClean(CheckADensGuardIsDrawnWhereTheGameHasIt);
    }

    /// <summary>
    /// A den's guard is one of the wolves every window is sent: the window draws its copy on the cave floor where that
    /// copy has it, coming down the crawl at this window's player.
    /// </summary>
    private async Task CheckADensGuardIsDrawnWhereTheGameHasIt() {
        const int den = 1;
        var home = world.Player;
        float health = Hosted.Health;
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        var at = crawl.At(crawl.Length - 3.6f);
        float flat = 0, up = 0;
        int frames = 0;
        try {
            WarpIntoCave(HostedMe, at, (ValleyCaves.Ground(crawl.At(crawl.Length)) - ValleyCaves.Ground(at)).Angle());
            await Until(() => {
                if (world.Wolves.FirstOrDefault(wolf => wolf.Guard && wolf.Den == den) is not { CaveFloor: float floor, DenHunt.WolfOut: true } copy
                    || view.ModelOf(copy) is not { Root.Visible: true } model) return false;
                var root = model.Root.GlobalPosition;
                var place = copy.Pos - Vector2.FromAngle(copy.Facing) * copy.DenHunt.Lunge;
                flat = Math.Max(flat, new Vector2(root.X, root.Z).DistanceTo(place));
                up = Math.Max(up, Math.Abs(root.Y - floor));
                return ++frames > 30;
            }, "the den's guard coming out at the player in its crawl, drawn for 30 frames", 8);
            Require(flat < .001f && up < .001f, $"the window should draw the guard on its cave floor where its copy of the game has it, not {flat:0.000} m off and {up:0.000} m up");
        } finally {
            // A guard would follow the player out of the caves: this one is taken away first.
            RemoveWolves(Hosted, wolf => wolf.Guard && wolf.Den == den);
            WarpOutOfCave(HostedMe, home);
            SetNeeds(Hosted, health: health);
        }
        await Until(() => !world.Caves.Underground && world.Wolves.Count(wolf => wolf.Guard) == 0, "the player out of the caves and the guard gone", 5);
    }

    private async Task CheckATorchCanBeLitWhileWalkingBentOver() {
        await CloseWithEsc();
        var home = Hosted.Player;
        int active = world.ActiveHotbar;
        string previous = world.HotbarItem(8);
        Give(Hosted, World.TorchItem);
        SetHotbarSlot(Hosted, 8, World.TorchItem);
        try {
            WarpIntoCave(HostedMe, ValleyCaves.Map.Tunnels[0].At(8), ValleyCaves.Inward.Angle());
            await Until(() => world.Caves.Stance == CaveStance.Bent && world.HotbarItem(8) == World.TorchItem,
                "the player bent over in the cave with a torch on the hotbar", 5);
            await KeyStroke(Key.Key9);
            var effects = view.FindChildren("*Effects", nameof(Node3D), true, false)
                .SelectMany(root => root.GetChildren()).OfType<MeshInstance3D>().ToArray();
            var stood = world.Player;
            await Holding(Key.W, async () => {
                await Until(() => world.Player.DistanceTo(stood) > .12f, "the player walking bent over", 2);
                int soundsBefore = sounds.Played;
                await ClickGround(MouseButton.Right);
                Require(world.TorchKindling > 0 && !world.TorchLit, "right-click while bent and walking should begin lighting the torch");
                int stepsBefore = sounds.Played;
                var from = world.Player;
                var rig = view.PlayerRig;
                var hands = rig.Fist(left: false) - rig.Fist(left: true);
                await Until(() => world.Caves.Stance == CaveStance.Bent && world.Player.DistanceTo(from) > .12f
                    && view.PlayerAnimation == ActorAction.Kindle && sounds.Heard("flint_strike", soundsBefore)
                    && (rig.Fist(left: false) - rig.Fist(left: true)).DistanceTo(hands) > .08f,
                    "the player moving both feet and striking flint and steel while bent over", 1.5);
                await Until(() => !world.TorchLit && effects.Any(p => p.IsVisibleInTree()
                    && p.GlobalPosition.DistanceTo(rig.Flame.GlobalPosition) < .35f),
                    "visible sparks flying from the torch head before the torch lights", .8);
                await Until(() => view.PlayerAnimation == ActorAction.Kindle && Sounds.Names.Any(name
                    => name.StartsWith("footsteps_", StringComparison.Ordinal) && sounds.Heard(name, stepsBefore)),
                    "footsteps while the bent player walks and lights the torch", 1);
            });
            await Until(() => world.TorchLit && view.PlayerRig.Flame.IsVisibleInTree(), "the torch catching in the cave", 3);
        } finally {
            Drop(Hosted, World.TorchItem, 1);
            SetHotbarSlot(Hosted, 8, previous);
            world.SelectHotbar(active);
            WarpOutOfCave(HostedMe, home);
        }
        await Until(() => !world.Caves.Underground && world.Player.DistanceTo(home) < .01f && !world.TorchLit,
            "the player back outside without the torch", 5);
    }

    private async Task CheckDaylightAtTheValleyEntrance() {
        var home = Hosted.Player;
        var before = Hosted.Time;
        try {
            // Check noon and midnight at the same entrance without running the settlement for half a day.
            SkipClock(Hosted, (Hosted.Day - 1 + .25f) * Hosted.Data.DaySeconds - before);
            WarpIntoCave(HostedMe, ValleyCaves.Map.Tunnels[0].At(2), ValleyCaves.Inward.Angle());
            await Until(() => world.Caves.Underground && view.EntranceDaylight
                && VisibleOpening(ValleyCaves.Entrance) != null, "sunlight inside the valley entrance", 5);
            Require(Hosted.Caves.ExitBlocked, "the valley entrance must admit light while the far exit is still blocked");
            SkipClock(Hosted, Hosted.Data.DaySeconds * .5f);
            await Until(() => world.MoonUpAt(world.Time) && !view.EntranceDaylight
                && VisibleOpening(ValleyCaves.Entrance) == null, "the valley entrance losing daylight at night", 5);
        } finally {
            SkipClock(Hosted, before - Hosted.Time);
            WarpOutOfCave(HostedMe, home);
        }
        await Until(() => !world.Caves.Underground && world.Player.DistanceTo(home) < .01f, "the player back outside", 5);
    }

    private async Task CheckTheFarExitStoneCanBeSelected() {
        await CloseWithEsc();
        var home = world.Player;
        var stone = Hosted.Things.Single(CaveBlockage.Is);
        try {
            WarpIntoCave(HostedMe, CaveBlockage.At + new Vector3(ValleyCaves.FarSideBack.X, 0,
                ValleyCaves.FarSideBack.Y) * 1.3f, 0);
            await Until(() => world.Caves.Underground && world.Find(stone.Id) != null, "the player beside the blocked exit", 5);
            var face = view.Screen(stone.Pos, stone.CaveFloor!.Value + 1);
            Require(view.Pick(face)?.Id == stone.Id, "the stones blocking the far exit must be selectable at their visible face");
            await ClickOn(world.Find(stone.Id)!);
            await Until(() => ShowsResourceStock("stone", "100"), "the stone deposit's remaining stock", 5);
            Require(HasLabel(panel, "Workers do not go underground."),
                "the deposit must explain why no worker can be assigned");
            await CloseWithEsc();
        } finally { WarpOutOfCave(HostedMe, home); }
        await Until(() => !world.Caves.Underground && world.Player.DistanceTo(home) < .01f, "the player back in the valley", 5);
    }

    private async Task CheckThePlayerStaysOnTheCaveFloorUnderTheSteppe() {
        var home = world.Player;
        var inside = ValleyCaves.FarSide + Vector3.Back * .9f;
        Require(BadlandsTerrain.Height(ValleyCaves.Ground(inside)) > .5f, "the steppe bluff must be above the cave here");
        try {
            WarpIntoCave(HostedMe, inside, 0);
            await Until(() => world.Caves.Underground && world.Player.DistanceTo(ValleyCaves.Ground(inside)) < .02f
                && view.PlayerRig.Root.Position.DistanceTo(inside) < .08f, "the player's feet on the floor below the bluff", 5);
        } finally { WarpOutOfCave(HostedMe, home); }
        await Until(() => !world.Caves.Underground && world.Player.DistanceTo(home) < .01f, "the player back in the valley", 5);
    }

    private async Task CheckTheCaveIsSteeredAndZoomedLikeTheValley() {
        await CloseWithEsc();
        var home = world.Player;
        float zoom = view.Zoom;
        try {
            WarpIntoCave(HostedMe, ValleyCaves.Map.Tunnels[0].At(8), ValleyCaves.Inward.Angle());
            await Until(() => world.Caves.Underground, "the player in the cave", 5);
            Require(view.Zoom == zoom, "walking into the cave must keep the zoom the player had outside");
            var center = GetViewport().GetVisibleRect().GetCenter();
            await Wheel(center, MouseButton.WheelUp);
            Require(view.Zoom > zoom, "the wheel must zoom in underground as it does outside");
            await Wheel(center, MouseButton.WheelDown);
            Require(Mathf.IsEqualApprox(view.Zoom, zoom), "the wheel must zoom back out underground");
            var stood = world.Player;
            var up = PlayerControl.KeyDirection(0, -1);
            await HoldKeyUntil(Key.W, () => world.Player.DistanceTo(stood) > .12f, "W moving the player");
            Require((world.Player - stood).Normalized().Dot(up) > .5f, "underground W must move the player up the screen, as outside");
        } finally {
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
            await Until(() => HostedMe.GatherTarget == 0, "the server receiving the finished right click on the pile", 5);
            await Click(findPrompt.FindChild("diary_leave", true, false) as Control ?? throw new InvalidOperationException("no No button"));
            await Until(() => !findPrompt.Visible && world.Me.DiaryFinding == DiaryFind.None && HostedMe.DiaryFinding == DiaryFind.None,
                "No closing the question on the window and server", 5);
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
