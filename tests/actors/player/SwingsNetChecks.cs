using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The way the guest steps before it swings: left on screen, away from the anvil.</summary>
    private static readonly Vector2 NetSwingAim = PlayerControl.KeyDirection(-1, 0);

    /// <summary>
    /// The network scene of a player's swings: the guest chops at wolves the host sets on it, and the host decides what
    /// the chop and the bites do.
    /// </summary>
    private NetScene SwingsNetScene => new("swings", null, CheckAGuestsFightIsDecidedOnTheHost, CheckAGuestFightsWolvesThroughTheHost, Slow: true);

    /// <summary>
    /// The host's half of the fight: two wolves on the guest, one where the guest's chop is aimed and one to its side.
    /// </summary>
    private async Task CheckAGuestsFightIsDecidedOnTheHost(PlayerState guest) {
        var stood = GD.StrToVar(await Signaled("fight")).AsVector2();
        await Until(() => guest.Pos.DistanceTo(stood) < .05f, "the host hearing where the guest stopped");
        // By day wolves are calmed and sent home at once.
        RunUntilNight(Hosted); ShutDens(Hosted); SetNeeds(guest, 100, 100, 100);
        // Both wolves are held where they stand, as howling wolves are, until the chop has landed: a wolf that bites walks
        // round a still player, and its bite knocks the guest a step and takes their feet, which would move the chop off
        // the wolf it was aimed at or swallow the swing. How soon the guest's window swings depends on the machine, so the
        // bite waits for the chop rather than racing it.
        var ahead = PlaceWolf(Hosted, HowlingAt(guest, guest.Pos + NetSwingAim * 1.2f));
        var beside = PlaceWolf(Hosted, HowlingAt(guest, guest.Pos + PlayerControl.KeyDirection(0, 1) * 1.2f));
        await Until(() => view.OtherAnimation(guest.Id) == ActorAction.SteelAxeSwing, "the host seeing the guest chop", 10);
        await Until(() => ahead.Health < Hosted.Data.WolfHealth, "the guest's chop landing on the wolf it was aimed at", 5);
        // A steel axe takes 44 to 64 off a wolf's 160.
        Require(ahead.Health is >= 96 and <= 116, $"One chop of a steel axe must take 44 to 64 off the wolf ahead, which has {ahead.Health} left.");
        Require(beside.Health == Hosted.Data.WolfHealth, "A chop must miss a wolf standing to the side of it.");
        // The wolf to the side ends its howl and goes for the guest.
        beside.Howl = 0;
        await Until(() => guest.Health <= 85, "a wolf's snap taking 15 health off a guest who stands still", 10);
        await Signaled("fought");
        RemoveWolves(Hosted, wolf => true);

        var stepAside = PlayerControl.KeyDirection(0, -1);
        var clearing = Enumerable.Range(1, 20).Select(i => guest.Pos + stepAside * (i * .5f))
            .First(at => Hosted.CanStand(at) && Hosted.CanStand(at - NetSwingAim * 2.7f)
                && Hosted.WolfSnap.ClearTo(at, at + stepAside * 2.8f) == at + stepAside * 2.8f);
        guest.Pos = clearing; guest.Warp++;
        SetNeeds(guest, health: 49);
        Signal("clearing", GD.VarToStr(clearing));
        await Signaled("at-clearing");
        var leaper = PlaceWolf(Hosted, new Wolf { Pos = clearing - NetSwingAim * 2.7f, Target = guest.Id });
        await Until(() => leaper.Recover > 0, "the throat leap landing after the guest's sprint to the side", 6);
        Require(guest.Health == 49 && !guest.Mauled, "the host should miss a guest who sprints aside once the wolf starts its leap");
        await Until(() => !WolfSnap.Bounding(leaper), "the wolf's run carrying it on past where it bit", 2);
        Signal("landing", GD.VarToStr(leaper.Pos));
        await Signaled("dodge-seen");
        guest.Pos = stood; guest.Warp++;

        RemoveWolves(Hosted, wolf => true); SetNeeds(guest, health: 100); RunUntilMorning(Hosted); NourishEveryone(Hosted);
        Signal("fight-over");
    }

    /// <summary>
    /// The guest's half of the fight: Space swings along the held movement key, the host decides what the chop touches,
    /// and the guest's window shows the wolf it hurt and the bite it took.
    /// </summary>
    private async Task CheckAGuestFightsWolvesThroughTheHost() {
        Signal("fight", GD.VarToStr(world.Player));
        await Until(() => world.Wolves.Count == 2, "the host's two wolves showing up beside the guest", 30);
        // The key for the left on screen aims the chop at the wolf there.
        await AimingAtTheSwingAim(() => KeyStroke(Key.Space));
        await Until(() => world.Wolves.Any(wolf => wolf.Health is >= 96 and <= 116), "the guest's window showing the wolf its chop hurt", 10);
        await Until(() => sounds.LastVariant("wolf_hit") >= 0, "the guest hearing its chop land", 5);
        await Until(() => world.Health <= 85, "the guest's window showing the bite it took", 10);
        Signal("fought");
        var clearing = GD.StrToVar(await Signaled("clearing")).AsVector2();
        await Until(() => world.Player.DistanceTo(clearing) < .03f && world.Health == 49, "arriving in the clearing");
        Signal("at-clearing");
        // The guest sprints aside as soon as the wolf starts its leap: under load this window can learn of it late in the flight.
        await Until(() => world.Wolves.Count == 1 && WolfSnap.Active(world.Wolves[0]),
            "the guest seeing the wolf start its leap for their throat", 10);
        await Holding(Key.Shift, () => Holding(Key.W, () => Until(() => world.Wolves[0].Recover > 0 || world.Mauled,
            "the wolf landing after the turn", 6)));
        var landing = GD.StrToVar(await Signaled("landing")).AsVector2();
        await Until(() => world.Wolves.Count == 1 && world.Wolves[0].Pos.DistanceTo(landing) < .025f,
            "the guest seeing the wolf stop where the host has it after its miss", 3);
        Require(world.Health == 49, "the guest should take no damage from the leap it got clear of");
        Signal("dodge-seen");
        await Signaled("fight-over");
        await Until(() => world.Wolves.Count == 0 && world.Health == 100, "the guest's window showing the wolves gone and its health back");
    }
}
