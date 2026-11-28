using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The diary in <paramref name="world"/>: each player finds its pages for themselves, and reads them back from their own diary.
/// A find stops its player with a pop-up until they take it.
/// A page lying in the world shows only to the player it is for: the one on the lake and the diary in the caves to everyone who has not taken them yet, and one fallen off a tree to the player who chopped.
/// The pile by the cave and the cold campfire in it stay where they are for everyone; only their page goes.
/// </summary>
public sealed class Diary(World world) {
    /// <summary>Chance that one gather of a kind that hides a page turns it up for a player who has not found it yet.</summary>
    public const float FindChance = .05f;
    /// <summary>Metres from where a tree's page lands to its trunk, at least and at most.</summary>
    public const float FallNear = .8f, FallFar = 1.8f;
    /// <summary>Metres from the lake's shore the floating page drifts between, inward, all within reach of a player wading in.</summary>
    public const float FloatsFrom = .6f, FloatsTo = 3;
    private const int Seed = 7351, FloatSeed = 7352;
    // Rolls for finds; seeded, and started again with each world, so a recorded game plays the same every time.
    private Random rolls = new(Seed);

    internal void Reset() => rolls = new Random(Seed);

    /// <summary>
    /// While set, no gather turns up a page.
    /// The checks set it, since a find's pop-up stops its player and a check that gathers would stop with it; the diary's own checks leave it off.
    /// </summary>
    public bool Quiet { get; set; }
    /// <summary>A player took the find that was waiting in their pop-up.</summary>
    internal event Action<DiaryFind>? Taken;

    /// <summary>
    /// Whether a thing is part of the diary lying in the world: a page floating on the lake, fallen off a tree, crumpled by
    /// the pile near the cave or half burned in the cave's campfire, or the diary itself beside the skeleton.
    /// </summary>
    public static bool IsPage(ThingKind kind) => kind is ThingKind.FloatingPage or ThingKind.FallenPage
        or ThingKind.CrumpledPage or ThingKind.CaveDiary or ThingKind.CaveAshes;

    /// <summary>The find that a gather of a kind can turn up, or none.</summary>
    internal static DiaryFind HiddenIn(ThingKind kind) => kind switch {
        ThingKind.Tree => DiaryFind.Tree,
        ThingKind.Berries => DiaryFind.Berries,
        ThingKind.LeafSpot => DiaryFind.Leaves,
        _ => DiaryFind.None,
    };

    /// <summary>Whether a player has found a day.</summary>
    public static bool Has(PlayerState p, int day) {
        foreach (var find in p.DiaryFinds)
            if (Array.IndexOf(DiaryFindDef.Of(find).Days, day) >= 0) return true;
        return false;
    }

    /// <summary>Whether a player has found any part of the diary.</summary>
    public static bool Started(PlayerState p) => p.DiaryFinds.Count > 0;

    /// <summary>How many days a player has found.</summary>
    public static int FoundDays(PlayerState p) {
        int found = 0;
        foreach (var day in DiaryDay.All) if (Has(p, day.Number)) found++;
        return found;
    }

    /// <summary>Whether a player has found a day and not opened it yet.</summary>
    public static bool Unread(PlayerState p, int day) => Has(p, day) && !p.DiaryRead.Contains(day);

    /// <summary>Whether a player has found a day they have not opened yet.</summary>
    public static bool AnyUnread(PlayerState p) {
        foreach (var day in DiaryDay.All) if (Unread(p, day.Number)) return true;
        return false;
    }

    /// <summary>
    /// Whether a saved player's diary holds only known finds, each once and none also waiting in its pop-up, and reads only days it has found,
    /// and whether what it points at as fallen for it is an id given out already, and is such a page and not one it has already, if it still lies there.
    /// </summary>
    internal static bool Valid(PlayerState p, SaveState save) {
        if (p.DiaryFinds == null || p.DiaryRead == null || !Enum.IsDefined(p.DiaryFinding) || p.DiaryFinds.Contains(p.DiaryFinding)) return false;
        foreach (var find in p.DiaryFinds) if (find == DiaryFind.None || !Enum.IsDefined(find)) return false;
        if (p.DiaryFinds.Distinct().Count() != p.DiaryFinds.Count || p.DiaryRead.Distinct().Count() != p.DiaryRead.Count) return false;
        foreach (int day in p.DiaryRead) if (!Has(p, day)) return false;
        if (p.FallenPage < 0 || p.FallenPage >= save.NextId) return false;
        return save.Things.Find(p.FallenPage) is not Thing page || page.Kind == ThingKind.FallenPage && !Holds(p, DiaryFind.Tree);
    }

    /// <summary>Whether a page lying in the world shows to a player and they can pick it up.</summary>
    public static bool ShowsTo(PlayerState p, Thing t) => t.Kind switch {
        ThingKind.FloatingPage => !Holds(p, DiaryFind.Lake),
        ThingKind.FallenPage => p.FallenPage == t.Id,
        ThingKind.CaveDiary => !Holds(p, DiaryFind.Book),
        // Once taken, the page in the ashes is gone for its player, and their clicks reach the campfire under it.
        ThingKind.CaveAshes => !Holds(p, DiaryFind.Ashes),
        _ => true,
    };

    /// <summary>Whether a find is still to come for a player: not taken, not waiting in its pop-up and not lying where it fell.</summary>
    private bool Missing(PlayerState p, DiaryFind find) => !Holds(p, find) && (find != DiaryFind.Tree || world.Find(p.FallenPage) == null);

    /// <summary>Whether a player has taken a find or has it waiting in its pop-up.</summary>
    private static bool Holds(PlayerState p, DiaryFind find) => p.DiaryFinds.Contains(find) || p.DiaryFinding == find;

    /// <summary>Whether a find's page still lies where it is found for a player.</summary>
    public static bool Left(PlayerState p, DiaryFind find) => !Holds(p, find);

    /// <summary>
    /// One gather by the acting player of what hides <paramref name="find"/>, <paramref name="at"/> a spot: one time in twenty, it turns up.
    /// A page off a tree falls beside the trunk for the player to pick up; any other comes up in its pop-up at once.
    /// Nothing turns up while another find waits in its pop-up, so that one is never replaced.
    /// </summary>
    internal void Roll(DiaryFind find, Vector2 at) {
        var p = world.S.Actor;
        if (Quiet || p.DiaryFinding != DiaryFind.None || !Missing(p, find) || rolls.NextDouble() >= FindChance) return;
        if (find != DiaryFind.Tree) { p.DiaryFinding = find; return; }
        if (world.StandSpotNear(rolls, at, FallNear, FallFar) is Vector2 spot) Drop(p, spot);
    }

    /// <summary>Lays a page fallen off a tree at a spot for a player, the only one it shows to.</summary>
    public Thing Drop(PlayerState p, Vector2 at) {
        var page = world.Add(ThingKind.FallenPage, at, 1);
        p.FallenPage = page.Id;
        return page;
    }

    /// <summary>Floats the lake's page at a spot of its own in the shallows, as a new world starts.</summary>
    internal void Float() {
        float angle = (float)(new Random(FloatSeed).NextDouble() * Math.Tau);
        world.Add(ThingKind.FloatingPage, Terrain.Lake + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * Terrain.Shore(angle), 1);
    }

    /// <summary>
    /// Where the lake's page floats at a time on the world's clock: it drifts to and fro along the shore and in and out from it,
    /// always <see cref="FloatsFrom"/> to <see cref="FloatsTo"/> metres in from the shore.
    /// Its thing lies on the shore where it drifts about.
    /// </summary>
    public static Vector2 FloatAt(Thing page, float time) {
        var from = page.Pos - Terrain.Lake;
        float angle = MathF.Atan2(from.Y, from.X) + .09f * MathF.Sin(time * .011f) + .05f * MathF.Sin(time * .029f + 1.3f);
        float inward = (FloatsFrom + FloatsTo) / 2 + (FloatsTo - FloatsFrom) / 2 * (.6f * MathF.Sin(time * .017f + .4f) + .4f * MathF.Sin(time * .043f + 2.1f));
        return Terrain.Lake + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (Terrain.Shore(angle) - inward);
    }

    /// <summary>Where a thing is now: the lake's page where it has drifted to, anything else where it lies.</summary>
    public Vector2 At(Thing t) => t.Kind == ThingKind.FloatingPage ? FloatAt(t, world.Time) : t.Pos;

    /// <summary>The acting player picks up a page in their reach that shows to them, which brings up its pop-up.</summary>
    internal void PickUp(Thing page) {
        var p = world.S.Actor;
        if (!ShowsTo(p, page)) return;
        switch (page.Kind) {
            case ThingKind.FloatingPage: p.DiaryFinding = DiaryFind.Lake; break;
            case ThingKind.FallenPage: p.DiaryFinding = DiaryFind.Tree; world.S.Things.Remove(page); break;
            case ThingKind.CaveDiary: p.DiaryFinding = DiaryFind.Book; break;
            // The pile stays once its page is gone, and has nothing more to give.
            case ThingKind.CrumpledPage when Left(p, DiaryFind.Droppings): p.DiaryFinding = DiaryFind.Droppings; break;
            case ThingKind.CaveAshes: p.DiaryFinding = DiaryFind.Ashes; break;
            default: return;
        }
        world.PlayerActed?.Invoke(ActorAction.PickUp, At(page));
    }

    /// <summary>The acting player takes the find in their pop-up into their diary, which ends the pop-up.</summary>
    public void Take() {
        if (world.Forwarded(Verb.TakePage)) return;
        var p = world.S.Actor;
        var find = p.DiaryFinding;
        if (find == DiaryFind.None) return;
        p.DiaryFinds.Add(find);
        p.DiaryFinding = DiaryFind.None;
        Taken?.Invoke(find);
    }

    /// <summary>The acting player leaves the crumpled page by the pile where it lies, which ends its pop-up; they can come back for it.</summary>
    public void Leave() {
        if (world.Forwarded(Verb.LeavePage)) return;
        if (world.S.Actor.DiaryFinding == DiaryFind.Droppings) world.S.Actor.DiaryFinding = DiaryFind.None;
    }

    /// <summary>
    /// The acting player has opened a day they found to read it.
    /// A guest sends it on whatever their copy says, since the day a find just taken opens on reaches their copy only with a later update.
    /// </summary>
    public void Read(int day) {
        if (world.Forwarded(Verb.ReadDiary, count: day)) return;
        var p = world.S.Actor;
        if (Unread(p, day)) p.DiaryRead.Add(day);
    }
}
