using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunAudioUIChecks() {
        await TestClean(CheckSoundsRotateAndMatchTheWolfHowl);
        await TestClean(CheckMusicRotatesCrossfadesAndResumes);
    }

    /// <summary>Sounds rotate through variants, and a howl plays as long as a wolf holds it.</summary>
    private Task CheckSoundsRotateAndMatchTheWolfHowl() {
        Require(Sounds.Names.All(name => sounds.VariantCount(name) > 0), "Every sound must load.");
        Require(sounds.VariantCount("footsteps_default") == 6, "Numbered footstep files must group as six variants.");
        Require(sounds.VariantCount("chop_tree") == 1, "A single chop file must count as one variant.");
        Require(Math.Abs(sounds.Length("wolf_howl") - world.Data.LoneHowlSeconds) < .1 && Math.Abs(sounds.Length("wolf_howl_group") - world.Data.PackHowlSeconds) < .1,
            "A wolf must hold its howl as long as the howl recording plays.");
        // Random picks can keep to two of the three variants, about once in a thousand runs: a seed makes them the same every run.
        sounds.Reseed(1);
        var picks = Enumerable.Range(0, 12).Select(_ => { sounds.Play("anvil_work"); return sounds.LastVariant("anvil_work"); }).ToArray();
        Require(picks.Zip(picks.Skip(1)).All(p => p.First != p.Second) && picks.Distinct().Count() == 3, "Repeated sounds must rotate through their variants without repeating the previous one.");
        Require(sounds.Next("anvil_work").Pitch == 1, "Anvil strikes must play at their recorded pitch.");
        return Task.CompletedTask;
    }

    /// <summary>Both playlists advance and wrap, crossfade at nightfall and dawn, and resume when their time of day returns.</summary>
    private async Task CheckMusicRotatesCrossfadesAndResumes() {
        sounds.UpdateMusic(Sounds.MusicFadeSeconds);
        Require(sounds.DayMusicPlaying && !sounds.NightMusicPlaying && sounds.DayMusicTrack == "path_to_lake_land",
            "Daytime must start with Path to Lake Land and no night music.");
        foreach (string name in new[] { "mystic_theme", "jazz_jazz_music", "jazz_bar", "lofi_soul", "groove_soul", "path_to_lake_land" }) {
            sounds.SkipToDayTrackEnd();
            await Until(() => sounds.DayMusicPlaying && sounds.DayMusicTrack == name, $"day music advancing to {name}", 5);
        }
        sounds.SkipToDayTrackEnd();
        await Until(() => sounds.DayMusicTrack == "mystic_theme" && sounds.DayMusicPosition > .2f,
            "Mystic Theme playing long enough to resume", 5);
        RunUntilNight(Hosted);
        await Until(() => world.Night, "the night reaching the window", 2);
        sounds.UpdateMusic(Sounds.MusicFadeSeconds / 2);
        Require(sounds.DayMusicPlaying && sounds.NightMusicPlaying, "Nightfall must crossfade the day music into the night music.");
        sounds.UpdateMusic(Sounds.MusicFadeSeconds);
        Require(!sounds.DayMusicPlaying && sounds.NightMusicPlaying, "Day music must stop once faded out.");
        float dayStoppedAt = sounds.DayMusicPosition;
        Require(dayStoppedAt > .2f, "Nightfall must keep the day music's position.");
        Require(sounds.NightMusicTrack == "forest", "Night music must start with Forest.");
        sounds.SkipToNightTrackEnd();
        await Until(() => sounds.NightMusicPlaying && sounds.NightMusicTrack == "soft_jazz", "Soft Jazz following Forest", 5);
        await Until(() => sounds.NightMusicPosition > .2f, "Soft Jazz playing long enough to resume", 5);
        RunUntilMorning(Hosted);
        await Until(() => !world.Night, "the morning reaching the window", 2);
        sounds.UpdateMusic(Sounds.MusicFadeSeconds / 2);
        Require(sounds.DayMusicPlaying && sounds.NightMusicPlaying, "Dawn must crossfade the night music into the day music.");
        Require(sounds.DayMusicTrack == "mystic_theme" && sounds.DayMusicPosition >= dayStoppedAt,
            "The next day must resume the same track where it stopped.");
        sounds.UpdateMusic(Sounds.MusicFadeSeconds);
        float nightStoppedAt = sounds.NightMusicPosition;
        Require(sounds.DayMusicPlaying && !sounds.NightMusicPlaying, "Night music must stop once faded out.");
        Require(nightStoppedAt > .2f, "Dawn must keep the night music's position.");
        RunUntilNight(Hosted);
        await Until(() => world.Night, "the next night reaching the window", 2);
        sounds.UpdateMusic(.1f);
        Require(sounds.NightMusicPlaying && sounds.NightMusicTrack == "soft_jazz" && sounds.NightMusicPosition >= nightStoppedAt,
            "The next night must resume the same track where it stopped.");
        sounds.SkipToNightTrackEnd();
        await Until(() => sounds.NightMusicPlaying && sounds.NightMusicTrack == "forest", "night music wrapping from Soft Jazz to Forest", 5);
        RunUntilMorning(Hosted);
        await Until(() => !world.Night, "the morning reaching the window", 2);
        sounds.UpdateMusic(Sounds.MusicFadeSeconds * 2);
    }

    /// <summary>A sound is loudest at the player and fades to silence over its reach, whatever the zoom.</summary>
    private async Task CheckSoundsFadeWithDistanceFromThePlayerAtAnyZoom() {
        float zoom = view.Zoom;
        // Zoomed out, every spot played here is on screen; zoomed in, only the nearest is.
        foreach (float level in new[] { .55f, 1.6f }) {
            view.Zoom = level; await Frames(1);
            sounds.Play("anvil_work", world.Player);
            Require(sounds.LastFade == 1, $"A sound at the player must play at full volume at zoom {level}.");
            Require(!sounds.LastPlaced, "A sound at the player's own spot must stay centred as they walk on, not play from where it started.");
            sounds.Play("anvil_work", world.Player + new Vector2(4, 0)); float near = sounds.LastFade;
            Require(sounds.LastPlaced, "A sound away from the player must play from its place.");
            sounds.Play("anvil_work", world.Player + new Vector2(12, 0)); float far = sounds.LastFade;
            Require(Math.Abs(near - .5625f) < .001f && Math.Abs(far - .0625f) < .001f,
                $"A sound 4 metres from the player must play at 9/16 of its volume and one 12 metres away at 1/16, at zoom {level}: {near}, {far}.");
            int heard = sounds.Played; sounds.Play("anvil_work", world.Player + new Vector2(17, 0));
            Require(sounds.Played == heard, $"A sound 17 metres from the player must stay silent at zoom {level}.");
        }
        view.Zoom = zoom;
        int played = sounds.Played; sounds.Play("wolf_growl_distance", world.Player + new Vector2(world.Data.WolfSightRange, 0));
        Require(sounds.Played == played + 1, "A wolf's growl as it breaks into its sprint must carry to the player from where it starts.");
        sounds.Play("wolf_howl", world.Player + new Vector2(5, 0)); float close = sounds.LastFade;
        sounds.Play("wolf_howl", world.Player + new Vector2(40, 0)); float distant = sounds.LastFade;
        Require(close < 1 && distant > 0 && distant < close, "A howl must carry further than other sounds and fade with distance from the player.");
        played = sounds.Played; sounds.Play("wolf_howl", world.Player + new Vector2(world.Data.HowlRadius + 1, 0));
        Require(sounds.Played == played, "A howl beyond the howl radius must stay silent.");
    }
}
