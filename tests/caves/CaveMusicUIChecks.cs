using System.Threading.Tasks;
using static Checks;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckCaveMusicRotatesAndCrossfadesAtTheFarExit() {
        var home = world.Player;
        var layout = ValleyCaves.Layout;
        var end = layout.AtNode(ValleyCaves.FarSide);
        var entry = new CaveLocation(ValleyCaves.EntryPassage, .5f);
        var before = layout.Towards(end, entry, 12.3f);
        var near = layout.Towards(end, entry, 11.7f);
        try {
            CaveValleySteps.Warp(Hosted, before);
            await Until(() => sounds.CaveMusicPlaying, "the cave music outside the far-exit approach", 5);
            sounds.UpdateMusic(Sounds.MusicFadeSeconds);
            Require(sounds.CaveMusicIndex == 0 && !sounds.DayMusicPlaying && !sounds.NightMusicPlaying
                && !sounds.FarExitMusicPlaying, "the cave should replace surface music with its first track");
            sounds.SkipToCaveTrackEnd();
            await Until(() => sounds.CaveMusicIndex == 1 && sounds.CaveMusicPlaying, "the second cave track", 5);
            sounds.SkipToCaveTrackEnd();
            await Until(() => sounds.CaveMusicIndex == 0 && sounds.CaveMusicPlaying, "the cave playlist wrapping", 5);
            CaveValleySteps.Warp(Hosted, near);
            await Until(() => sounds.FarExitMusicPlaying, "Quiet Perseverance starting near the blocked exit", 5);
            sounds.UpdateMusic(Sounds.MusicFadeSeconds / 2);
            Require(sounds.CaveMusicPlaying && sounds.FarExitMusicPlaying, "both tracks should play during the fade");
            sounds.UpdateMusic(Sounds.MusicFadeSeconds);
            float pausedAt = sounds.CaveMusicPosition;
            Require(!sounds.CaveMusicPlaying && sounds.FarExitMusicPlaying, "only the far-exit track should remain after the fade");
            CaveValleySteps.Warp(Hosted, before);
            await Until(() => sounds.CaveMusicPlaying, "the cave music resuming after turning back", 5);
            Require(sounds.CaveMusicIndex == 0 && sounds.CaveMusicPosition >= pausedAt - .05f,
                "turning back should resume the same cave track at its paused position");
        } finally { CaveValleySteps.Warp(Hosted, null, home); }
        await Until(() => world.CaveLocation == null, "the player back on the surface", 5);
        sounds.UpdateMusic(Sounds.MusicFadeSeconds);
        Require(sounds.DayMusicPlaying && !sounds.FarExitMusicPlaying && !sounds.CaveMusicPlaying,
            "exiting X1 should give the music back to the surface");
    }
}
