using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static PlayerSteps;
using static CabinSteps;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>
    /// The UI checks of wolves at a cabin door: how a tugging wolf is drawn and the window onto a door being pried.
    /// </summary>
    private async Task RunWolfUIChecks() {
        await TestClean(CheckAWolfAtATuggedPlayersArmIsDrawnOnTheSideItHolds);
        await TestClean(CheckTheInsideWindowOpensWhenAWolfPriesAtTheDoor);
        await TestClean(CheckABittenPlayerIsKnockedAStepAndCannotWalkForAMoment);
        await TestClean(CheckACalmWolfTurnsToTheWayItWalksAtAnyFrameRate);
        await TestClean(CheckWolvesHoldingAPlayerAreDrawnWhereTheGameHasThem);
    }

    /// <summary>
    /// A cabin's door faces down the map, so a player stepping in faces up it with their left arm to the west.
    /// A wolf holding that arm while another tugs them is drawn to the west of them with its jaws on that forearm, and the
    /// one holding their right arm to the east.
    /// </summary>
    private async Task CheckAWolfAtATuggedPlayersArmIsDrawnOnTheSideItHolds() {
        var home = Hosted.Player;
        await CloseWithEsc();
        float health = world.Health; RunUntilNight(Hosted);
        var at = Terrain.Spawn - new Vector2(30, 30);
        RemoveThings(Hosted, t => t.Pos.DistanceTo(at) < 12);
        var hut = Hosted.Add(ThingKind.Hut, at + new Vector2(0, -4));
        await WarpAndWait(Doorways.DoorPoint(hut));
        var tugger = WolfSteps.StepIntoBite(Hosted, hut, Vector2.Right * .8f);
        await Until(() => world.Door == Doorway.Tugged, "the first wolf tugging the player out of the doorway", 3);
        var pack = new[] { new Vector2(-1, .2f), new Vector2(1, .2f) }
            .Select(from => PlaceWolf(Hosted, new Wolf { Pos = Hosted.Player + from })).ToList();
        pack.Add(tugger);
        await Until(() => world.Door == Doorway.Tugged && world.Wolves.Count(w => w.Side != 0 && view.ModelOf(w) is { Motion: WolfMotion.Rear, Settled: >= 1 }) == 2,
            "a wolf taking each arm of a player another wolf tugs out of a doorway", 3);
        var rig = view.RigOf(world.Me.Id)!;
        foreach (var wolf in world.Wolves.Where(w => w.Side != 0)) {
            var model = view.ModelOf(wolf)!;
            bool left = wolf.Side == BodySide.Left;
            float elbowOut = rig.Elbow(left).X * wolf.Side;
            Require(elbowOut > .30f, $"A latched wolf must draw the player's elbow out to its side, only {elbowOut:0.00} m from the centre.");
            float east = model.Root.GlobalPosition.X - rig.Root.GlobalPosition.X;
            Require(left ? east < -.3f : east > .3f, $"A wolf holding a player's {(left ? "left" : "right")} arm must be drawn on that side of them, not {east:0.00} m to their east.");
            Vector3 jaws = model.Root.GlobalTransform * model.Bite;
            var arm = rig.Root.GlobalTransform * rig.Elbow(left).Lerp(rig.Fist(left), .5f);
            float held = jaws.DistanceTo(arm), other = jaws.DistanceTo(rig.Root.GlobalTransform * rig.Elbow(!left).Lerp(rig.Fist(!left), .5f));
            Require(held < .15f && held < other, $"A wolf holding a player's {(left ? "left" : "right")} arm must be drawn with its jaws on that forearm, not {held:0.00} m from it and {other:0.00} m from the other. Jaws {jaws}, arm {arm}, pitch {model.Shown.Pitch}.");
        }
        RemoveWolves(Hosted, pack.Contains);
        await Until(() => world.Sheltered == 0 && world.Door == Doorway.None, "a player nobody tugs any more standing free outside the cabin", 4);
        RemoveThings(Hosted, t => t == hut); RunUntilMorning(Hosted); SetNeeds(Hosted, health: health);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    /// <summary>The window onto the door from inside stays shut while a wolf scratches, opens as it pries, and shuts once the wolf is gone.</summary>
    private async Task CheckTheInsideWindowOpensWhenAWolfPriesAtTheDoor() {
        var home = Hosted.Player;
        await CloseWithEsc();
        float health = world.Health; RunUntilNight(Hosted);
        // Only this check's wolf comes to the door.
        RemoveWolves(Hosted, _ => true); ShutDens(Hosted);
        var at = Terrain.Spawn - new Vector2(30, 30);
        RemoveThings(Hosted, t => t.Pos.DistanceTo(at) < 12);
        await WarpAndWait(at);
        var hut = Hosted.Add(ThingKind.Hut, at + new Vector2(0, -4));
        StepInside(Hosted, hut);
        await Until(() => world.Sheltered == hut.Id, "the player being inside the cabin", 3);
        var wolf = PatrolWolf(Hosted, new Wolf { Pos = Doorways.DoorPoint(hut) + Doorways.OutOfDoor * 3 });
        await Until(() => world.Wolves.Any(w => w.DoorCheck == DoorCheckStage.Scratching), "a wolf passing the cabin coming to scratch at its door", 6);
        // Let the view process the scratching update before checking that it kept the window shut.
        await NextFrame();
        Require(!view.InsideDoorPOV.Showing && !view.InsideDoorPOV.Visible, "The window onto the door from inside must stay shut while a wolf only scratches.");
        await Until(() => world.Wolves.Any(w => w.DoorCheck == DoorCheckStage.Prying), "the wolf prying at the unlocked door", 6);
        await Until(() => view.InsideDoorPOV.Showing && view.InsideDoorPOV.Visible, "the window onto the door from inside opening as the wolf pries", 2);
        RemoveWolves(Hosted, w => w == wolf);
        await Until(() => !view.InsideDoorPOV.Showing && !view.InsideDoorPOV.Visible, "the window onto the door from inside shutting once the wolf is gone", 2);
        Hosted.Doorways.Leave();
        await Until(() => world.Sheltered == 0 && world.Door == Doorway.None, "the player stepping out of the cabin again", 4);
        RemoveThings(Hosted, t => t == hut); RunUntilMorning(Hosted); SetNeeds(Hosted, health: health);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    /// <summary>
    /// A wolf's bite knocks the player a step away from it and takes their feet: a key held toward the wolf does not
    /// walk them back until the stagger is over.
    /// </summary>
    private async Task CheckABittenPlayerIsKnockedAStepAndCannotWalkForAMoment() {
        var home = Hosted.Player;
        await CloseWithEsc();
        float health = world.Health; RunUntilNight(Hosted);
        // The wolf stands to the right on screen, the way the D key walks.
        var toWolf = PlayerControl.KeyDirection(1, 0);
        var wolf = PlaceWolf(Hosted, new Wolf { Pos = Hosted.Player + toWolf * WolfBodies.StandOff });
        var stood = world.Player;
        await Until(() => world.Health < health, "the wolf's bite landing on a player who stands still", 3);
        await Holding(Key.D, () => Seconds(PlayerControl.KnockSeconds + .03));
        float away = (stood - world.Player).Dot(toWolf);
        RemoveWolves(Hosted, w => w == wolf); RunUntilMorning(Hosted); SetNeeds(Hosted, health: health);
        Require(away > PlayerControl.KnockLength * .6f,
            $"a bitten player should be knocked a step away from the wolf with the key toward it held, not be {away:0.00} m further from it");
        await WarpAndWait(home);
    }

    /// <summary>
    /// A calm wolf that sets off the opposite way from where its body faces turns round where it stands and walks off, drawn
    /// all the while where the game has it, at any frame rate: with time slowed to half, each frame moves it half as far,
    /// as at twice the frame rate.
    /// </summary>
    private async Task CheckACalmWolfTurnsToTheWayItWalksAtAnyFrameRate() {
        var home = Hosted.Player;
        await CloseWithEsc();
        float health = world.Health; RunUntilNight(Hosted);
        RemoveWolves(Hosted, _ => true); ShutDens(Hosted);
        var at = Terrain.Spawn - new Vector2(30, 30);
        RemoveThings(Hosted, t => t.Pos.DistanceTo(at) < 12);
        Warp(Hosted, at); await Frames(4);
        Engine.TimeScale = .5;
        // Drawn at first facing the player to its west, it patrols east and leaves the player alone.
        var start = at + new Vector2(2, 0);
        var wolf = PatrolWolf(Hosted, new Wolf { Pos = start, Heading = 0, Facing = Mathf.Pi, Shunned = { world.Me.Id } });
        // The window's own copy of the wolf, the only one out, against where its view draws it.
        float apart = 0;
        await Until(() => {
            if (world.Wolves.SingleOrDefault() is Wolf copy && view.DrawnAt(copy) is Vector2 drawn) apart = Math.Max(apart, drawn.DistanceTo(copy.Pos));
            return wolf.Pos.DistanceTo(start) > 1.5f;
        }, "a patrolling wolf walking 1.5 m east", 12);
        float faced = ActorAnimation.Forward(view.ModelOf(world.Wolves.Single())!.Yaw).Dot(Vector2.Right);
        RemoveWolves(Hosted, w => w == wolf);
        Engine.TimeScale = 1;
        Require(faced > .9f, $"a calm wolf that walked 1.5 m east should be drawn facing east at half the game's speed, not {faced:0.00} of the way");
        Require(apart < .01f, $"a calm wolf turning round should be drawn where the game has it, not {apart:0.00} m from it");
        await Frames(2);
        RunUntilMorning(Hosted); SetNeeds(Hosted, health: health);
        Warp(Hosted, home); await Frames(4);
    }

    /// <summary>
    /// Every wolf at a badly hurt player stepping into a cabin is drawn where the game has it: the one tugging them back
    /// out, the two holding their arms, the one that takes them down as the tug ends, and the pack feeding on them.
    /// </summary>
    private async Task CheckWolvesHoldingAPlayerAreDrawnWhereTheGameHasThem() {
        var home = Hosted.Player;
        await CloseWithEsc();
        float health = world.Health; RunUntilNight(Hosted);
        // Only the check's wolves come.
        RemoveWolves(Hosted, _ => true); ShutDens(Hosted);
        var at = Terrain.Spawn - new Vector2(30, 30);
        RemoveThings(Hosted, t => t.Pos.DistanceTo(at) < 12);
        var hut = Hosted.Add(ThingKind.Hut, at + new Vector2(0, -4));
        Warp(Hosted, Doorways.DoorPoint(hut));
        SetNeeds(Hosted, health: 45);
        await Frames();
        var tugger = WolfSteps.StepIntoBite(Hosted, hut, Vector2.Right * .8f);
        var pack = new[] { new Vector2(-1, .2f), new Vector2(1, .2f) }.Select(from => PlaceWolf(Hosted, new Wolf { Pos = Hosted.Player + from })).ToList();
        pack.Add(tugger);
        // The window's own copies of the wolves against where its view draws them, until the pack has fed for two seconds.
        var apart = new Dictionary<string, float>();
        float fed = 0, fellApart = 0;
        await Until(() => {
            foreach (var copy in world.Wolves)
                if (view.ModelOf(copy) is { Root.Visible: true } && view.DrawnAt(copy) is Vector2 drawn) {
                    string doing = copy.Tugging ? "tugging" : copy.Side != 0 ? "holding an arm" : copy.Pinning ? copy.LungeFrom != Vector2.Zero ? "lunging to pin" : "pinning" : copy.Feeding ? "feeding" : "closing in";
                    apart[doing] = Math.Max(apart.GetValueOrDefault(doing), drawn.DistanceTo(copy.Pos));
                    // Once it has lunged in, the tugging wolf's jaws hold the waist as the player is drawn.
                    if (copy.Tugging && world.Door == Doorway.Tugged && world.Me.DoorTime is > .4f and < 1.4f && view.ModelOf(copy) is WolfModel tugger && view.RigOf(world.Me.Id) is ActorRig held) {
                        var jaws = tugger.Root.GlobalTransform * tugger.Bite;
                        var waist = new Vector2(held.Root.GlobalPosition.X, held.Root.GlobalPosition.Z) - ActorAnimation.Forward(held.Root.Rotation.Y) * DoorTug.WaistBehind;
                        apart["tugging, its jaws off the waist"] = Math.Max(apart.GetValueOrDefault("tugging, its jaws off the waist"), new Vector2(jaws.X, jaws.Z).DistanceTo(waist));
                    }
                }
            if (world.Mauled) fed += (float)GetProcessDeltaTime();
            // The window's copy of the player goes over the way the game has them, which the wolves on them are placed by.
            if (world.Mauled && Hosted.Mauled) fellApart = Math.Max(fellApart, world.Me.DownedToward.DistanceTo(Hosted.Me.DownedToward));
            // The player lives through the meal, so the check leaves no body behind.
            if (Hosted.Health < 20) SetNeeds(Hosted, health: 40);
            return fed > 2;
        }, "a wolf tugging a badly hurt player out of a doorway, taking them down and the pack feeding", 12);
        RemoveWolves(Hosted, pack.Contains);
        RemoveThings(Hosted, t => t == hut); RunUntilMorning(Hosted); SetNeeds(Hosted, health: health);
        await Until(() => !world.Mauled && world.Door == Doorway.None, "the player getting up once the wolves are gone", 4);
        Warp(Hosted, home); await Frames(4);
        float jaws = apart.Remove("tugging, its jaws off the waist", out float off) ? off : float.NaN;
        Require(apart.Values.All(gap => gap < .01f), $"every wolf at a player should be drawn where the game has it, not as far from it as {string.Join(", ", apart.Select(pair => $"{pair.Value:0.00} m {pair.Key}"))}");
        Require(jaws < .15f, $"a wolf tugging a player should be drawn with its jaws at their waist, not {jaws:0.00} m from it");
        Require(fellApart < .01f, $"the window should draw a pinned player going over the way the game has them, not {fellApart:0.00} off it");
    }
}
