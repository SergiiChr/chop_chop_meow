using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Wolves in <paramref name="world"/> chase, bite and pin a player or the visiting geologist.</summary>
public sealed class WolfHunt(World world) {
    /// <summary>How far the player a wolf runs at may move before it looks for a new way around what blocks it.</summary>
    private const float RouteSlack = 2;
    private const float FeastSpeed = 5.5f;
    private const float ThreatenSeconds = .48f;
    private const float CircleSeconds = .75f, CircleClearance = .65f;

    /// <summary>The share of its trot a wolf creeps in at behind torchlight.</summary>
    private const float CreepPace = .35f;
    /// <summary>
    /// Metres a second above which a wolf's body faces the way it goes, closing in and following; slower, as when it backs
    /// off, it faces its player.
    /// </summary>
    private const float FacesItsWayFrom = 1.5f, FollowsItsWayFrom = .3f;

    /// <summary>Whether a saved wolf's snarl, circling, miss and skid clocks are within the times used in a fight.</summary>
    internal static bool ValidSavedReaction(Wolf wolf) =>
        wolf.Threaten is >= 0 and <= ThreatenSeconds && wolf.Circle is >= -CircleSeconds and <= CircleSeconds &&
        wolf.Recover is >= 0 and <= WolfSnap.MissRecovery && wolf.Skid is >= 0 and <= WolfSnap.SkidSeconds;

    internal float RunSpeed => world.Data.WalkSpeed * world.Data.WolfChase;

    /// <summary>The share of their own pace below which a player's move counts as standing still.</summary>
    private const float StandingPace = .25f;
    /// <summary>
    /// Seconds a player has to stand before their run counts as over: longer than the gap between two of their window's
    /// reports, since the server's copy moves only as those come in while a bite goes by the newest of them.
    /// </summary>
    private const float CourseHeld = .12f;

    /// <summary>
    /// A wolf in pursuit can match a faster player's pace and still close the gap.
    /// It goes by the player's pace on dry ground: water slows the wolf where the wolf wades, as it slows the player where they do.
    /// </summary>
    internal float ChaseSpeed => Math.Max(RunSpeed, world.DryPlayerSpeed * world.Data.WolfChase);

    /// <summary>The first hit turns a surviving wolf on its attacker, if it hasn't got prey to let go of.</summary>
    internal bool ReactToHit(Wolf wolf, bool burnt) {
        if (wolf.Aggressive) return false;
        wolf.Aggressive = true;
        wolf.Threaten = burnt ? 0 : ThreatenSeconds;
        wolf.Howl = wolf.HowlIn = 0;
        if (wolf.Follow == FollowStage.Routed) wolf.Flee = 0;
        wolf.Follow = FollowStage.Bold;
        if (wolf.Mode != WolfMode.Home && !world.Downed && !Doorways.Indoors(world.S.Actor) &&
            !wolf.Tugging && !wolf.Pinning && wolf.Side == 0) {
            if (wolf.Mode == WolfMode.Geologist) wolf.Mode = WolfMode.Patrol;
            WolfDeer.HitByPlayer(wolf);
            wolf.Target = world.S.Actor.Id;
            bool outside = wolf.DoorCheck == DoorCheckStage.None && world.S.Actor.Door == Doorway.None;
            wolf.EndDoorCheck();
            if (outside && !burnt && world.WolfCounter.Start(wolf, world.Player)) {
                wolf.Threaten = 0;
                return true;
            }
        }
        return false;
    }

    /// <summary>Holds a wolf in place through the stagger and the stance that follows the first hit.</summary>
    internal bool RecoverFromHit(Wolf wolf, float dt) {
        if (wolf.Stagger > 0) {
            // It hops back off the blow over the first moment of its stagger, at an even pace, the way it faces away from.
            // One on a player it pinned or on a body it eats keeps its hold and reels where it stands.
            float into = World.StaggerSeconds - wolf.Stagger;
            float hop = Math.Clamp(into + dt, 0, World.KnockBackSeconds) - Math.Clamp(into, 0, World.KnockBackSeconds);
            if (hop > 0 && !wolf.Toppled && !wolf.Pinning && !wolf.Feeding) wolf.Pos = world.Slide(wolf.Pos, -Vector2.FromAngle(wolf.Heading) * (World.KnockBackDistance * hop / World.KnockBackSeconds));
            wolf.Stagger = Math.Max(0, wolf.Stagger - dt); wolf.Galloping = false;
            if (wolf.Stagger == 0 && wolf.Threaten > 0) {
                wolf.Growled = wolf.Sprinted = true;
                world.Play("wolf_growl_approaching", wolf.Pos);
            }
            return true;
        }
        if (wolf.Threaten <= 0) return false;
        wolf.Threaten = Math.Max(0, wolf.Threaten - dt);
        return true;
    }

    /// <summary>Picks the side to run around the prey after landing short, giving way to a nearby obstacle.</summary>
    internal void CircleOnMiss(Wolf wolf, Vector2 prey) {
        var away = AwayFrom(wolf, prey);
        int way = (wolf.Id & 1) == 0 ? 1 : -1;
        if (!world.CanStand(wolf.Pos + away.Rotated(way * Mathf.Pi / 4) * CircleClearance)) way = -way;
        wolf.Circle = way * CircleSeconds;
        wolf.Route.Clear();
    }

    /// <summary>
    /// Runs diagonally out from the prey and curves around them before coming back in for the next bite.
    /// </summary>
    private void Circle(Wolf wolf, Vector2 prey, float dt, float speed) {
        float left = Math.Abs(wolf.Circle), way = Math.Sign(wolf.Circle);
        float turn = Mathf.Lerp(Mathf.Pi / 4, Mathf.Pi * .63f, 1 - left / CircleSeconds);
        var delta = AwayFrom(wolf, prey).Rotated(way * turn) * (dt * speed);
        wolf.Pos = world.Slide(wolf.Pos, delta);
        wolf.Circle = way * Math.Max(0, left - dt);
    }
    /// <summary>Moves the pack hunting the acting player.</summary>
    internal void TickWolves(float dt, List<Wolf> hunters) {
        // A wolf that let go, such as one heading home before dawn, frees the player it pinned.
        if (world.S.Mauled && !world.Dead && !AnyPinning(hunters)) { world.S.Mauled = false; world.S.Actor.DownedToward = Vector2.Zero; }
        // A sheltered player is out of reach: the pack goes to the cabin's door, or gives up and patrols on away from a cabin it leaves alone.
        if (Doorways.Indoors(world.S.Actor)) {
            var cabin = world.Find(world.S.Sheltered != 0 ? world.S.Sheltered : world.S.Actor.DoorCabin);
            foreach (var wolf in hunters) if (!world.DoorCheck.Follow(wolf, cabin)) WolfPatrols.Patrol(wolf, AwayFromPlayer(wolf).Angle());
            return;
        }
        if (world.S.Mauled) world.S.Actor.DownedFor += dt;
        var fire = world.FireLighting(world.Player);
        bool torch = world.Torchlit, pack = (fire != null || torch) && world.FullPackAt(fire?.Pos ?? world.Player);
        var packHold = fire != null ? pack ? LightHold.ChargesThrough : LightHold.CirclesFire
            : torch && !pack ? LightHold.HeldByTorch : LightHold.None;
        if (pack && !world.S.Actor.PackAttack) world.Say("The pack has you surrounded. They attack!");
        world.S.Actor.PackAttack = pack;
        if (packHold is LightHold.CirclesFire or LightHold.HeldByTorch)
            world.WolfFollow.Arrange(hunters, packHold == LightHold.CirclesFire ? fire : null);
        var player = world.S.Actor;
        bool followed = player.Door == Doorway.None && player.LastHuntPosition is { } last && last.Warp == player.Warp;
        var moved = followed ? player.Pos - player.LastHuntPosition!.Value.Pos : Vector2.Zero;
        // The server's copy of a player who has stopped still creeps toward their last report: that is no run.
        float slowest = dt * world.PlayerSpeed * StandingPace;
        if (moved.LengthSquared() >= slowest * slowest) { player.HuntCourse = moved.Normalized(); player.HuntStood = 0; } else if (!followed || (player.HuntStood += dt) > CourseHeld) player.HuntCourse = Vector2.Zero;
        var course = player.HuntCourse;
        player.LastHuntPosition = (player.Pos, player.Warp);
        TickPack(dt, hunters, new WolfPrey(world), course, packHold);
    }

    /// <summary>Chases the visitor with the same bites, missed leaps and holds as a player in the open.</summary>
    internal void TickGeologist(float dt, List<Wolf> hunters, Worker geologist) {
        var surveys = world.GeologicalSurveys;
        if (surveys.Visit.Escape is { PinYaw: not null } escape)
            surveys.SetEscape(AnyPinning(hunters) ? escape with { DownedFor = escape.DownedFor + dt } : new GeologistEscape(false));
        if (hunters.Count == 0) return;
        var light = world.FireLighting(geologist.Pos) != null ? LightHold.ChargesThrough : LightHold.None;
        TickPack(dt, hunters, new WolfPrey(world, geologist), surveys.Course, light);
    }

    private void TickPack(float dt, List<Wolf> hunters, WolfPrey prey, Vector2 course, LightHold packHold) {
        // A wounded player invites a leap for the throat. While light holds the pack back, only a wolf that turned on them leaps.
        if (!prey.Downed && prey.Vulnerable && !prey.Tugged && !AnyLeaping(hunters)) {
            Wolf? hunter = null;
            var mark = prey.BitePosition;
            float closest = World.LeapRange * World.LeapRange;
            foreach (var wolf in hunters) {
                float distance = wolf.Pos.DistanceSquaredTo(mark);
                if (distance < WolfSnap.ThroatLandingGap * WolfSnap.ThroatLandingGap || distance >= closest ||
                    wolf.Jump != null || WolfSnap.Active(wolf) || wolf.Attack > 0 || wolf.Follow == FollowStage.Routed ||
                    HoldOf(wolf, packHold) is var hold && (hold is LightHold.CirclesFire or LightHold.HeldByTorch
                        || hold == LightHold.None && world.Protected(wolf.Pos)) ||
                    wolf.Howl > 0 || wolf.HowlIn > 0 || wolf.Flee > 0 || wolf.Stagger > 0 ||
                    wolf.Threaten > 0 || wolf.Recover > 0 || wolf.Circle != 0 || WolfCounter.Active(wolf)) continue;
                hunter = wolf; closest = distance;
            }
            if (hunter != null) {
                bool leaping = world.WolfSnap.Commit(hunter, course, throat: true, prey);
                if (leaping && prey.Player) world.Say("A wolf goes for your throat!");
            }
        }
        float speed = world.Data.WolfTrot, chase = prey.Player ? ChaseSpeed : Math.Max(RunSpeed, world.GeologicalSurveys.DryRunSpeed * world.Data.WolfChase);
        foreach (var wolf in hunters) {
            // A wolf by a blow that has just landed holds still for a moment, as it is drawn: its tick is that much shorter.
            float own = dt - world.HitStopLeft(wolf.Pos);
            if (wolf.Jump != null || own <= 0) continue;
            var from = wolf.Pos;
            wolf.Attack = Math.Max(0, wolf.Attack - own);
            var hold = HoldOf(wolf, packHold);
            bool attacking = WolfSnap.Active(wolf);
            // Water slows a wolf as it slows its player, so in the same water it closes on them as fast as on dry ground.
            float pace = world.WadingPace(wolf.Pos);
            Hunt(wolf, own, hold, speed * pace, chase * pace, course, prey);
            if (!prey.Player && world.GeologicalSurveys.Outside == null) return;
            if (!WolfSnap.Landed(wolf, attacking)) Face(wolf, from, own, KeepsRound(wolf, hold), prey.Pos);
        }
        world.WolfBodies.KeepApart(hunters, dt, packHold == LightHold.CirclesFire, prey);
        if (prey.Mauled && (!prey.Player || !world.Dead)) {
            int feeding = 0;
            Wolf? feeder = null;
            foreach (var w in hunters) if (w.Feeding) { feeding++; feeder ??= w; }
            bool show = prey.Player ? world.Time >= world.S.Actor.NextMaulingImpact : world.Time >= world.GeologicalSurveys.NextMaulingImpact;
            if (show) {
                if (prey.Player) world.S.Actor.NextMaulingImpact = world.Time + .55f;
                else world.GeologicalSurveys.NextMaulingImpact = world.Time + .55f;
            }
            prey.Hurt(feeder?.Pos ?? prey.Pos, prey.Pos, dt * (16 + 8 * feeding), .27f, show);
        }
    }
    /// <summary>What a torch or a lit campfire by its player makes a hunting wolf do this tick.</summary>
    private enum LightHold {
        /// <summary>No light holds it back, though it still goes round a campfire in its way.</summary>
        None,
        /// <summary>It circles the campfire's light at its edge.</summary>
        CirclesFire,
        /// <summary>The torch keeps it in follow mode or creeping in until a swing scares it off.</summary>
        HeldByTorch,
        /// <summary>A full pack, or a wolf that turned on its player, goes straight through the light.</summary>
        ChargesThrough
    }

    /// <summary>
    /// A wolf that turned on its player charges through any light.
    /// The rest do what the light at their player makes the pack do.
    /// </summary>
    private static LightHold HoldOf(Wolf wolf, LightHold packHold) => wolf.IgnoresFire ? LightHold.ChargesThrough : packHold;

    /// <summary>Whether the wolf goes round in follow mode: round a campfire, or round its player behind a torch.</summary>
    private static bool KeepsRound(Wolf wolf, LightHold hold) =>
        hold == LightHold.CirclesFire || hold == LightHold.HeldByTorch && wolf.Following;

    /// <summary>
    /// Moves one wolf hunting the acting player through this tick: at a doorway, howling, in the air, feeding, reeling,
    /// snapping, running off, or closing in as the light and the torch let it.
    /// </summary>
    private void Hunt(Wolf wolf, float dt, LightHold hold, float speed, float chase, Vector2 course, WolfPrey prey) {
        // A wolf stands braced only for as long as follow mode keeps finding its player close.
        bool braced = wolf.Follow == FollowStage.Braced;
        if (braced) wolf.Follow = FollowStage.Circling;
        if (prey.Player && (wolf.Tugging && world.DoorTug.Tug(wolf, dt) || world.DoorTug.Hold(wolf, dt))) return;
        if (WolfCounter.Active(wolf)) {
            if (prey.Downed || prey.Tugged) WolfCounter.Clear(wolf);
            else world.WolfCounter.Tick(wolf, dt);
            return;
        }
        if (RecoverFromHit(wolf, dt)) return;
        if (world.DoorCheck.WalkOut(wolf, dt)) return;
        if (world.TreeFalls.Escape.Run(wolf, dt)) return;
        if (wolf.HowlIn > 0) {
            wolf.HowlIn = Math.Max(0, wolf.HowlIn - dt);
            if (wolf.HowlIn == 0) world.WolfPatrols.Howl(wolf);
            return;
        }
        if (wolf.Howl > 0) { wolf.Howl = Math.Max(0, wolf.Howl - dt); return; }
        // While another wolf tugs the player out through a cabin's door, the rest wait where they stand until the player's
        // whole body is out past the door frame, clear of the cabin.
        if (!WolfSnap.Active(wolf) && prey.Tugged && world.DoorTug.InDoorFrame()) return;
        if (hold == LightHold.CirclesFire && WolfSnap.Winding(wolf)) wolf.Snap = wolf.Leap = 0;
        if (prey.Mauled) {
            wolf.Snap = wolf.Leap = wolf.Recover = wolf.Skid = wolf.Circle = 0;
            if (wolf.Pinning) {
                if (prey.Player) Pinned(wolf);
                else if (world.GeologicalSurveys.Visit.Escape is { } escape)
                    wolf.Pos = OverThroat(prey.Pos, escape.Toward, escape.DownedFor);
                return;
            }
            // The rest of the pack goes round the lying body to a spot of its own, and faces back in there after a blow (WolfFeeding).
            // One that finds no spot left clear of the others goes back to patrolling.
            if (world.WolfFeeding.BodyOf(wolf) is not { } body) return;
            if (world.WolfFeeding.TakeSpot(wolf, body)) wolf.Feeding = WolfFeeding.Seat(wolf, body, dt * FeastSpeed);
            else WolfPatrols.Patrol(wolf, WolfFeeding.AwayFrom(body, wolf.Pos));
        } else if (WolfSnap.Active(wolf)) {
            world.WolfSnap.Tick(wolf, dt, prey);
        } else if (wolf.Recover > 0) {
            world.WolfSnap.Recover(wolf, dt);
        } else if (wolf.Skid > 0) {
            world.WolfSnap.Skid(wolf, dt);
        } else if (wolf.Flee > 0) {
            // A burnt wolf runs off for a moment; one routed gallops until the player has lost sight of it.
            wolf.Flee -= dt; wolf.Galloping = false;
            float pace = wolf.Aggressive || wolf.Follow == FollowStage.Routed ? RunSpeed : speed;
            wolf.Pos = world.Slide(wolf.Pos, AwayFromPlayer(wolf) * dt * pace);
            if (wolf.Follow == FollowStage.Routed && (wolf.Flee <= 0 || !world.Sees(wolf.Pos))) world.WolfFollow.GiveUp(wolf);
        } else if (KeepsRound(wolf, hold)) {
            wolf.Circle = 0;
            world.WolfFollow.Follow(wolf, braced, dt, speed * WolfPatrols.PatrolPace);
            if (hold != LightHold.CirclesFire) Growl(wolf, prey.Pos);
        } else if (hold != LightHold.ChargesThrough && world.WolfFollow.SkirtFire(wolf, prey.BitePosition,
            dt * (hold == LightHold.HeldByTorch ? speed * CreepPace : wolf.Aggressive || wolf.Galloping ? chase : speed))) {
            wolf.Circle = 0;
        } else if (hold == LightHold.HeldByTorch) {
            wolf.Galloping = false;
            Close(wolf, dt * speed * CreepPace, dt, prey);
            Growl(wolf, prey.Pos);
            world.WolfSnap.Start(wolf, course, prey);
        } else if (wolf.Circle != 0) {
            wolf.Galloping = true;
            Circle(wolf, prey.Pos, dt, RunSpeed);
        } else if (!wolf.Aggressive && !wolf.Galloping
            && wolf.Pos.DistanceTo(prey.Pos) > world.Data.WolfSightRange) {
            // Out of the light a wolf closes in unseen, then sprints once it is near enough to see the player.
            Pursue(wolf, prey.Pos, dt * speed, dt * speed);
        } else {
            if (!wolf.Sprinted) { wolf.Sprinted = true; world.Play("wolf_growl_distance", wolf.Pos); }
            wolf.Galloping = true;
            var offset = wolf.Pos - prey.Pos;
            const float inside = WolfBodies.StandOff - .01f;
            if (wolf.Attack > 0 && course == Vector2.Zero && prey.Door == Doorway.None && !prey.Tugged
                && offset.LengthSquared() < inside * inside && offset != Vector2.Zero && world.WolfJumps.SameLevel(wolf.Pos, prey.Pos)) {
                // At contact with a stationary player, step round them while staying within reach.
                float turn = ((wolf.Id & 1) == 0 ? 1 : -1) * dt * WolfBodies.BackOffSpeed / WolfBodies.StandOff;
                wolf.Pos = world.Slide(wolf.Pos, offset.Rotated(turn) - offset);
            } else Close(wolf, dt * chase, dt, prey);
            Growl(wolf, prey.Pos);
            world.WolfSnap.Start(wolf, course, prey);
        }
    }

    /// <summary>Takes a wolf up to <paramref name="step"/> metres toward biting distance of the acting player, round what is in its way.</summary>
    private void Close(Wolf wolf, float step, float dt, WolfPrey prey) {
        var at = prey.Approach;
        // When the prey stands just across a ledge, keep moving toward the jump even at biting distance.
        float direct = wolf.Pos.DistanceSquaredTo(at) <= WolfSnap.Trigger * WolfSnap.Trigger && !world.WolfJumps.SameLevel(wolf.Pos, at)
            ? step : WolfBodies.Closing(wolf, at, step, dt);
        if (direct < 0 && !prey.Tugged) {
            // Make room to leap when the player is inside reach: a wolf that turned on them at a run, another at a walk.
            var from = wolf.Pos;
            var away = from == at ? Vector2.Right : (from - at).Normalized();
            var retreat = away * (wolf.Aggressive || from == at ? Math.Min(step, WolfBodies.StandOff - from.DistanceTo(at)) : -direct);
            wolf.Pos = world.Slide(from, retreat);
            if (wolf.Pos == from) {
                // Something is behind it. Run outward along the first side that has room.
                float turn = (wolf.Id & 1) == 0 ? Mathf.Pi / 3 : -Mathf.Pi / 3;
                wolf.Pos = world.Slide(from, retreat.Rotated(turn));
                if (wolf.Pos == from) wolf.Pos = world.Slide(from, retreat.Rotated(-turn));
            }
        } else Pursue(wolf, at, direct, step);
    }

    /// <summary>Takes a wolf toward its player round what is in its way, or straight at them when it finds no way.</summary>
    private void Pursue(Wolf wolf, Vector2 at, float direct, float step) {
        if (!world.Travel(wolf, at, direct, step, RouteSlack)) world.WolfJumps.Approach(wolf, at, step);
    }

    /// <summary>A wolf closing in growls once as it comes near.</summary>
    private void Growl(Wolf wolf, Vector2 prey) {
        if (!wolf.Growled && wolf.Pos.DistanceTo(prey) < 6) { wolf.Growled = true; world.Play("wolf_growl_approaching", wolf.Pos); }
    }

    /// <summary>
    /// Turns a wolf's body the way it went this tick when it ran, and to its player while it stands, creeps or backs off.
    /// One reeling from a blow keeps facing the way it did, one snapping the way it leapt, and one holding or eating a
    /// player the way that hold turns it, and one that went back to patrolling the way it set off.
    /// <paramref name="following"/> tells that it is in follow mode: scared, with a torch holding it back.
    /// </summary>
    private static void Face(Wolf wolf, Vector2 from, float dt, bool following, Vector2 prey) {
        if (WolfCounter.Active(wolf) || wolf.Stagger > 0 || wolf.Threaten > 0 || WolfSnap.Active(wolf)
            || wolf.Recover > 0 || wolf.Pinning || wolf.Skid > 0 || wolf.Tugging || wolf.Side != 0 || wolf.Feeding || wolf.Target == 0 && wolf.Mode != WolfMode.Geologist) return;
        var went = wolf.Pos - from;
        // A following wolf walks round its player, slower than that, and still faces its way.
        float pace = following ? FollowsItsWayFrom : FacesItsWayFrom;
        var toward = went.LengthSquared() > dt * dt * pace * pace ? went : prey - wolf.Pos;
        if (toward.LengthSquared() > 1e-8f) wolf.Heading = toward.Angle();
    }

    /// <summary>Pins the acting player under a wolf, standing over them, or lunging onto their throat from <paramref name="lungeFrom"/> of it once it has tugged them back out of a doorway.</summary>
    internal void Pin(Wolf wolf, Vector2 lungeFrom = default) => Pin(wolf, new WolfPrey(world), lungeFrom);

    internal void Pin(Wolf wolf, WolfPrey prey, Vector2 lungeFrom = default) {
        wolf.Leap = wolf.Snap = wolf.Recover = 0; wolf.LungeFrom = lungeFrom;
        wolf.Feeding = wolf.Pinning = true;
        // A player pulled out of a cabin faces the door. In the open both victims fall away from the wolf.
        var toward = lungeFrom != Vector2.Zero ? -world.Doorways.OutOfDoorAt(world.S.Actor.DoorCabin)
            : wolf.Pos != prey.Pos ? (wolf.Pos - prey.Pos).Normalized() : -Vector2.FromAngle(wolf.Heading);
        if (prey.Player) {
            world.S.Mauled = true;
            var p = world.S.Actor;
            p.NextMaulingImpact = 0; p.DownedFor = 0; p.DownedToward = toward;
            world.Say("You are pinned and can't move.");
        } else {
            world.GeologicalSurveys.NextMaulingImpact = 0;
            world.GeologicalSurveys.Visit.Geologist!.Shove = null;
            world.GeologicalSurveys.SetEscape(new GeologistEscape(false, toward.Angle()));
        }
        wolf.PinFrom = wolf.Pos;
        wolf.Heading = wolf.Facing = (-toward).Angle();
        if (lungeFrom != Vector2.Zero) wolf.Heading = wolf.Facing = (-lungeFrom).Angle();
        world.Play("wolf_bite", prey.Pos); world.Play("takedown_scream", prey.Pos);
    }
    /// <summary>
    /// How far behind a player's throat, along the way it faces, a pinning wolf stands with its jaws on it; how far beside a
    /// fallen player's throat a wolf that tugged them out waits while they fall; and the shares of <see cref="Knockdown.Seconds"/>
    /// over which it then lunges onto the throat.
    /// </summary>
    public const float PinReach = .55f, LungeWait = 1.2f, LungeStart = .74f, LungeEnd = .92f;

    /// <summary>
    /// Keeps a pinning wolf at the throat of the player it holds down as they go over backward (<see cref="Knockdown"/>), as
    /// it is drawn: one that leapt at them stands over them, following the throat down; one that tugged them out of a
    /// doorway springs back off them to their side, then lunges onto the throat as they land.
    /// </summary>
    private void Pinned(Wolf wolf) {
        var p = world.S.Actor;
        float fell = p.DownedFor / Knockdown.Seconds;
        if (wolf.LungeFrom == Vector2.Zero) {
            wolf.Pos = OverThroat(world.Player, p.DownedToward, p.DownedFor);
            return;
        }
        var lying = world.Player + Ground(Knockdown.Throat(Vector3.Zero, p.DownedToward, float.MaxValue));
        var wait = lying + wolf.LungeFrom * LungeWait;
        // It springs back off the yanked body at once, then slows as it comes round.
        float off = Math.Min(1, fell / LungeStart);
        wolf.Pos = fell < LungeStart ? wolf.PinFrom.Lerp(wait, 1 - (1 - off) * (1 - off))
            : wait.Lerp(lying + wolf.LungeFrom * PinReach, Mathf.SmoothStep(LungeStart, LungeEnd, fell));
    }

    /// <summary>
    /// Where a wolf that leapt at a player at <paramref name="player"/>, facing <paramref name="toward"/> it, stands with its
    /// jaws at their throat <paramref name="downedFor"/> seconds into their fall, and once they lie.
    /// </summary>
    public static Vector2 OverThroat(Vector2 player, Vector2 toward, float downedFor) =>
        player + Ground(Knockdown.Throat(Vector3.Zero, toward, Math.Min(downedFor, Knockdown.Seconds))) + toward * PinReach;

    private static Vector2 Ground(Vector3 at) => new(at.X, at.Z);

    internal Vector2 AwayFromPlayer(Wolf wolf) => AwayFrom(wolf, world.Player);

    /// <summary>Gives a wolf room to back off even when standing right on its prey.</summary>
    internal static Vector2 AwayFrom(Wolf wolf, Vector2 prey) => wolf.Pos == prey ? Vector2.Right : (wolf.Pos - prey).Normalized();
    private static bool AnyLeaping(List<Wolf> wolves) {
        foreach (var w in wolves) if (w.Leap > 0) return true;
        return false;
    }
    private static bool AnyPinning(List<Wolf> wolves) {
        foreach (var w in wolves) if (w.Pinning) return true;
        return false;
    }
}
