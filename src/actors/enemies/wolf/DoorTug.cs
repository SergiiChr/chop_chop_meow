using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A wolf in <paramref name="world"/> that reaches a player out in the open in a cabin's doorway takes them by the waist
/// and tugs them back out of it, then lets go: a badly hurt player falls back and is pinned, anyone else is left standing
/// there, free to go for the cabin again.
/// While it tugs, one more wolf on each side of the player can take them by the arm, bite once and hold on until the tug
/// ends; any other wolf waits beside them.
/// </summary>
public sealed class DoorTug(World world) {
    /// <summary>Seconds a wolf takes to tug a player back out of a doorway.</summary>
    public const float TugSeconds = 1.5f;
    /// <summary>How far, in metres, a wolf tugs a player back out from a cabin's door, in how many tugs.</summary>
    public const float TugDistance = 1;
    public const int Tugs = 3;
    /// <summary>The share of each tug spent tugging; the wolf holds for the rest of it.</summary>
    public const float Heave = .4f;
    /// <summary>How far behind a tugged player a tugging wolf stands at most, with its jaws at their waist, and how far behind their hips the waist it holds is.</summary>
    public const float TugReach = .87f, WaistBehind = .12f;
    /// <summary>How high a tugged player's waist is drawn over the ground or the step they are on, as they are yanked back.</summary>
    public const float TuggedWaist = .7f;
    /// <summary>
    /// How far ahead of its middle a tugging wolf's jaws reach, for a waist each tenth of a metre higher from 0.7 m: with the
    /// wolf at rest between heaves, and at the height of a heave, the body rearing back (<see cref="WolfModel.Tug"/>).
    /// </summary>
    private static readonly (float Still, float Heave)[] TugBites = [(.749f, .554f), (.715f, .538f), (.655f, .476f), (.604f, .35f), (.528f, .216f)];

    /// <summary>
    /// How far ahead of its middle the jaws of a wolf <paramref name="done"/> of the way through its tug reach a waist
    /// <paramref name="waistUp"/> metres up.
    /// </summary>
    public static float TugBite(float waistUp, float done) {
        float at = Math.Clamp((waistUp - TuggedWaist) * 10, 0, TugBites.Length - 1);
        int below = Math.Min((int)at, TugBites.Length - 2);
        var (low, high) = (TugBites[below], TugBites[below + 1]);
        float heave = HeavePulse(TugPhase(done).U);
        return Mathf.Lerp(Mathf.Lerp(low.Still, low.Heave, heave), Mathf.Lerp(high.Still, high.Heave, heave), at - below);
    }
    /// <summary>
    /// How fast a wolf lunges in to take a player by the waist or the arm, in metres a second, and how many degrees a
    /// tugging wolf angles away from another tugging someone within <see cref="TuggersApart"/> of its player, so the two
    /// bodies keep clear.
    /// </summary>
    public const float LungeSpeed = 6, SplayTugger = 35, TuggersApart = 1.2f;
    /// <summary>
    /// How far further out a player tugged out of a doorway has their throat once they fall onto their back, and how far
    /// to the side of it the wolf that pins them stands.
    /// </summary>
    public const float FallenThroat = .66f, AsideReach = .7f;
    /// <summary>How far to a side of a tugged player a wolf that holds their arm stands, and how near them it has to come to take it.</summary>
    public const float SideReach = .8f, SideWithin = 1.3f;

    /// <summary>Seconds a tug out of a doorway lasts: a wounded player is taken down as the last tug lands, with no hold after it.</summary>
    public static float Seconds(PlayerState p) => p.Health <= World.TakedownHealth ? TugSeconds * (Tugs - 1 + Heave) / Tugs : TugSeconds;

    /// <summary>
    /// How much of the way a wolf has tugged a player, 0 to 1, <paramref name="done"/> of the way through the tug: each of
    /// its tugs jerks them back sharply, then holds while the wolf gets a new grip.
    /// </summary>
    public static float TugProgress(float done) {
        var (tug, u) = TugPhase(done);
        return (tug + Mathf.SmoothStep(0, 1, Math.Min(1, u / Heave))) / Tugs;
    }

    /// <summary>Which tug a tug <paramref name="done"/> of the way through is in, from 0, and how far through that tug, 0 to 1.</summary>
    public static (int Tug, float U) TugPhase(float done) {
        float tugs = Math.Clamp(done, 0, 1) * Tugs, tug = MathF.Min(MathF.Floor(tugs), Tugs - 1);
        return ((int)tug, tugs - tug);
    }

    /// <summary>How hard a tug is tugging <paramref name="u"/> of the way through it: rising and falling over its heave, then nothing while the wolf holds.</summary>
    public static float HeavePulse(float u) => u < Heave ? MathF.Sin(MathF.PI * u / Heave) : 0;

    /// <summary>Where the acting player's body stands during the tug.</summary>
    public Vector2 TuggedTo => BodyAt(world.S.Actor);

    /// <summary>Where a player is along the pull from where the wolf caught them to open ground.</summary>
    internal Vector2 BodyAt(PlayerState player) {
        if (player.Door is not (Doorway.Tugged or Doorway.TuggedOff)) return player.Pos;
        var outward = world.Doorways.OutOfDoorAt(player.DoorCabin);
        var end = player.Pos + outward * TugDistanceFrom(player.Pos, outward);
        return AtTime(player.DoorFrom, end, player.DoorTime);
    }

    internal static Vector2 AtTime(Vector2 from, Vector2 to, float time) =>
        from.Lerp(to, TugProgress(time / TugSeconds));

    /// <summary>
    /// How far a wolf tugs a player standing at <paramref name="from"/> straight out of a doorway: <see cref="TugDistance"/>, cut
    /// short where open ground ends, leaving room on it for the wolf behind them where there is any.
    /// </summary>
    private float TugDistanceFrom(Vector2 from, Vector2 outward) {
        if (from != measured.From || outward != measured.Outward || Math.Abs(world.Time - measured.At) > TugSeconds) {
            float both = OpenOut(from, outward, TugDistance + TugReach) - TugReach;
            measured = (from, outward, world.Time, both >= 0 ? both : OpenOut(from, outward, TugDistance));
        }
        return measured.Distance;
    }
    /// <summary>
    /// The distance last measured, from where and when: every wolf at a tug reads it several times a tick, and open
    /// ground does not change in the second and a half a tug lasts.
    /// </summary>
    private (Vector2 From, Vector2 Outward, float At, float Distance) measured = (new Vector2(float.NaN, float.NaN), default, 0, 0);

    /// <summary>How far open ground runs from <paramref name="from"/> straight out of a doorway, up to <paramref name="most"/> metres.</summary>
    private float OpenOut(Vector2 from, Vector2 outward, float most) {
        float open = 0;
        while (open < most && world.CanStand(from + outward * Math.Min(open + OpenStep, most))) open = Math.Min(open + OpenStep, most);
        return open;
    }
    private const float OpenStep = .05f;

    /// <summary>
    /// Brings a wolf tugging the acting player in behind them, <paramref name="seconds"/> of its lunge at most, to where it
    /// holds their waist (<see cref="HoldSpot"/>). With no open ground there, it stays where it stands.
    /// </summary>
    private void StandBehind(Wolf wolf, float seconds = float.PositiveInfinity) {
        var (spot, facing) = HoldSpot(wolf);
        wolf.Heading = wolf.Facing = facing;
        if (world.CanStand(spot)) wolf.Pos = wolf.Pos.MoveToward(spot, seconds * LungeSpeed);
    }

    /// <summary>
    /// Where a wolf tugging the acting player stands, and the way it faces as an angle on the ground: behind them with its
    /// jaws at their waist, at the height they are drawn at, up on the cabin's step or off it, facing the way they face, or
    /// angled away from another wolf tugging someone beside them.
    /// </summary>
    internal (Vector2 At, float Facing) HoldSpot(Wolf wolf) {
        var facing = Facing;
        float splay = 0;
        foreach (var other in world.S.Wolves)
            if (other != wolf && other.Tugging && world.PlayerById(other.Target) is PlayerState them && them != world.S.Actor
                && BodyAt(them).DistanceTo(TuggedTo) < TuggersApart) { splay = BodySide.Of(TuggedTo, facing, BodyAt(them)); break; }
        var ahead = facing.Rotated(-Mathf.DegToRad(SplayTugger) * splay);
        var p = world.S.Actor;
        float waistUp = TuggedWaist + (world.Find(p.DoorCabin) is Thing cabin ? CabinTreads.HeightAt((TuggedTo - Doorways.DoorPoint(cabin)).Rotated(-cabin.Rotation)) : 0);
        return (TuggedTo - facing * WaistBehind - ahead * TugBite(waistUp, p.DoorTime / TugSeconds), ahead.Angle());
    }

    /// <summary>
    /// Keeps the wolves that have taken hold of a player tugged out of a doorway, by the waist or an arm, on the body as this copy of the world has
    /// it, the way the game holds them there, so a copy behind the game's own updates still draws the jaws on the waist.
    /// </summary>
    internal void KeepHeld() {
        foreach (var wolf in world.S.Wolves)
            if ((wolf.Tugging || wolf.Side != 0) && world.PlayerById(wolf.Target) is { Door: Doorway.Tugged or Doorway.TuggedOff } held)
                using (world.ActAs(held)) {
                    var spot = wolf.Tugging ? HoldSpot(wolf).At : SideSpot(wolf.Side);
                    // A wolf still lunging in is left where the game has it.
                    if (wolf.Pos.DistanceTo(spot) < Held) wolf.Pos = spot;
                }
    }
    /// <summary>How near the spot where it holds a player a tugging wolf counts as holding on.</summary>
    private const float Held = .3f;

    /// <summary>The wolf tugging the acting player out of a doorway, or null.</summary>
    private Wolf? Tugger() {
        foreach (var w in world.S.Wolves) if (w.Tugging && w.Target == world.S.Actor.Id) return w;
        return null;
    }

    /// <summary>Whether a wolf is tugging the acting player out of a doorway, when only it may take them down.</summary>
    public bool Tugged => world.S.Actor.Door is Doorway.Tugged or Doorway.TuggedOff && Tugger() != null;

    /// <summary>A wolf whose bite or leap lands on a player in the open part of a doorway takes them by the waist to tug them back out of it; returns whether it did.</summary>
    public bool TugOut(Wolf wolf) {
        var p = world.S.Actor;
        if (p.Door is not (Doorway.Entering or Doorway.Following or Doorway.Knocking or Doorway.Aside) || Doorways.Indoors(p)) return false;
        Begin(wolf, p.Door is Doorway.Knocking or Doorway.Aside ? Doorway.TuggedOff : Doorway.Tugged, p.DoorCabin);
        return true;
    }

    /// <summary>A wolf takes the acting player by the waist on a tugged doorway stage at a cabin, and they scream through the whole tug.</summary>
    internal void Begin(Wolf wolf, Doorway stage, int cabin) {
        Doorways.Stage(world.S.Actor, stage, cabin);
        wolf.Tugging = true; wolf.Leap = wolf.Snap = wolf.Recover = 0;
        world.Play("tug_scream", world.Player);
    }

    /// <summary>
    /// Holds a tugging wolf at the waist of the player it tugs back, who is shown there; returns false once the tug has
    /// ended some other way, such as the player dying, and lets go. A wolf hit while it tugs is knocked back: the player
    /// stands free as far out as it got them.
    /// </summary>
    public bool Tug(Wolf wolf, float dt) {
        var p = world.S.Actor;
        if (p.Door is not (Doorway.Tugged or Doorway.TuggedOff)) { Release(wolf); return false; }
        if (wolf.Stagger > 0) {
            Release(wolf);
            LetGo(null);
            return false;
        }
        StandBehind(wolf, dt);
        wolf.Attack = 1;
        return true;
    }

    /// <summary>The way a tugged player faces: into the cabin they are tugged out of.</summary>
    private Vector2 Facing => -world.Doorways.OutOfDoorAt(world.S.Actor.DoorCabin);

    /// <summary>
    /// Where the left and the right forearm a wolf holds are drawn from the middle of a tugged player: out to their side and
    /// ahead of them; and how far ahead of its middle the jaws of a wolf reared up to hold each reach (<see cref="WolfModel.Rearing"/>).
    /// The right arm is drawn lower and further out than the left, so the wolf at it reaches further.
    /// </summary>
    private static readonly (float Out, float Ahead, float Bite) LeftArm = (.408f, .28f, .577f), RightArm = (.505f, .246f, .634f);

    /// <summary>
    /// Where a wolf holding the acting player's arm on a <see cref="BodySide"/> stands, and the way it faces: out at that
    /// side, turned in to the forearm, with its jaws on it.
    /// </summary>
    private (Vector2 At, float Facing) SideHold(int side) {
        var outward = BodySide.Out(Facing, side);
        var (armOut, armAhead, bite) = side == BodySide.Left ? LeftArm : RightArm;
        var arm = TuggedTo + outward * armOut + Facing * armAhead;
        var toward = (arm - (TuggedTo + outward * SideReach)).Normalized();
        return (arm - toward * bite, toward.Angle());
    }

    /// <summary>Where a wolf holding the acting player's arm on a <see cref="BodySide"/> stands.</summary>
    private Vector2 SideSpot(int side) => SideHold(side).At;

    /// <summary>
    /// A wolf that reaches the acting player while another wolf tugs them takes them by the arm on the side it is on, or on
    /// the other when that one is taken or has no open ground; returns whether it did.
    /// It bites as it takes hold, or as soon after as its last bite is a second behind it.
    /// A player tugged out through a cabin's door has to have their whole body out past its frame first.
    /// </summary>
    public bool TakeSide(Wolf wolf) {
        var p = world.S.Actor;
        if (Tugger() is not Wolf tugger || tugger == wolf || p.Door is not (Doorway.Tugged or Doorway.TuggedOff) || wolf.Pos.DistanceTo(TuggedTo) >= SideWithin) return false;
        if (InDoorFrame()) return false;
        int side = BodySide.Free(TuggedTo, Facing, wolf.Pos, Taken(BodySide.Left), Taken(BodySide.Right));
        if (side == 0) return false;
        wolf.Side = side; wolf.SideBitten = false; wolf.Leap = 0;
        BiteArm(wolf);
        return true;
    }

    /// <summary>Whether any of the tugged acting player's body is still in their cabin's door frame, or inside it.</summary>
    internal bool InDoorFrame() {
        if (world.Find(world.S.Actor.DoorCabin) is not Thing cabin) return false;
        float inFromDoorPoint = -(TuggedTo - Doorways.DoorPoint(cabin)).Rotated(-cabin.Rotation).Dot(Doorways.OutOfDoor);
        return inFromDoorPoint > CabinTreads.DoorDepth - CaveMap.BodyRadius;
    }

    /// <summary>A wolf holding the acting player's arm bites it once, when its last bite is a second behind it.</summary>
    private void BiteArm(Wolf wolf) {
        if (wolf.SideBitten || wolf.Attack > 0) return;
        wolf.SideBitten = true;
        world.HurtByWolf(wolf.Pos, world.Player, world.Data.WolfBite, 1.06f);
        world.Play("wolf_bite", world.Player);
    }

    /// <summary>Whether no wolf can take a side of the acting player: another holds it, or it has no open ground.</summary>
    private bool Taken(int side) => Holder(side) != null || !world.CanStand(SideSpot(side));

    /// <summary>The wolf holding the acting player's arm on a side, or null.</summary>
    private Wolf? Holder(int side) {
        foreach (var w in world.S.Wolves) if (w.Side == side && w.Target == world.S.Actor.Id) return w;
        return null;
    }

    /// <summary>
    /// Keeps a wolf that holds the acting player's arm at their side while they are tugged; returns false, letting go,
    /// once the tug is over or the wolf has been hit.
    /// </summary>
    public bool Hold(Wolf wolf, float dt) {
        if (wolf.Side == 0) return false;
        if (!Tugged || wolf.Stagger > 0) { wolf.LetGoOfArm(); wolf.Attack = 1; return false; }
        // It lunges in to the arm and holds it facing in from that side.
        var spot = SideSpot(wolf.Side);
        if (world.CanStand(spot)) wolf.Pos = wolf.Pos.MoveToward(spot, dt * LungeSpeed);
        wolf.Heading = wolf.Facing = SideHold(wolf.Side).Facing;
        BiteArm(wolf);
        // Once it has bitten it only holds on.
        if (wolf.SideBitten) wolf.Attack = 1;
        return true;
    }

    /// <summary>A wolf lets go of the player it tugged, which also ends the door check at a cabin that took them out of it.</summary>
    private static void Release(Wolf wolf) { wolf.Tugging = false; wolf.EndDoorCheck(); }

    /// <summary>
    /// Ends a tug that has run its time: the player is let go, a badly hurt one knocked down, anyone else left standing free.
    /// The wolf bites again no sooner than after any other bite.
    /// </summary>
    public void End() {
        var tugger = Tugger();
        if (tugger != null) { Release(tugger); tugger.Attack = 1; StandBehind(tugger); }
        LetGo(tugger != null && world.S.Health <= World.TakedownHealth ? tugger : null);
    }

    /// <summary>
    /// Ends the acting player's tug out of a doorway where it has got them: <paramref name="takedown"/>, the wolf that tugged
    /// them, pins them from the side of them it stands on as they fall back toward it; otherwise they stand free there.
    /// </summary>
    private void LetGo(Wolf? takedown) {
        var p = world.S.Actor;
        // The wolves at the player's sides let go with the one that tugged, and bite again no sooner than after any other bite.
        foreach (var w in world.S.Wolves) if (w.Side != 0 && w.Target == p.Id) { w.LetGoOfArm(); w.Attack = 1; }
        var at = TuggedTo;
        // If the wolf lets go inside the cabin blocker, return control at the doorstep.
        if (!world.CanStand(at)) at = p.Pos;
        world.Player = at; p.Warp++;
        if (takedown != null) world.WolfHunt.Pin(takedown, BodySide.Out(Facing, BodySide.Of(at, Facing, takedown.Pos)));
        p.Door = Doorway.None;
    }
}
