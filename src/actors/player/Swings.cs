using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Players' swings in <paramref name="world"/> land where the player aims when the animation brings the blow down.
/// Damage is dealt to every animal, worker or other player the blow touches.
/// A bug net swung to catch firebugs deals no damage.
/// </summary>
public sealed class Swings(World world) {
    /// <summary>
    /// What each swing passes over as it lands, measured on the player's model: the overhead chop comes down on a strip
    /// straight ahead to the height of a wolf's back, the sideways sweep crosses from behind the left shoulder all the way
    /// round the front to the right at chest height, over a wolf on the ground, the torch arm sweeps across in front, bent
    /// over to bring the flame down to a wolf, and the right fist reaches out a little to the right.
    /// The highest point includes the working edge, flame or knuckles beyond the measured centre.
    /// </summary>
    public static readonly SwingShape Chop = new(.5f, 1.35f, 10, 8, .7f, 2.1f),
        Sweep = new(.5f, 1.3f, 138, 62, 1.05f, 1.52f), Torch = new(0, 1, 52, 33, .65f, 1.25f),
        Punch = new(0, .7f, -10, 35, High: 1.4f);
    /// <summary>
    /// What a bug net's hoop passes over at the height a firebug flies, measured on the player's model.
    /// The hoop comes down on a slant from behind the right shoulder to the ground at the left; from 50 degrees right
    /// of the aim to 50 left its middle is 1.15 to 1.25 m out and 1.6 to 0.9 m off the ground, and the hoop is 0.17 m to its rim.
    /// It counts at any height, since a firebug flies at the height the hoop crosses the front at.
    /// </summary>
    public static readonly SwingShape Net = new(.98f, 1.42f, 55, 55);
    /// <summary>What a punch and a torch take off a target's health, and an axe for each unit of its speed.</summary>
    public const float PunchDamage = 10, TorchDamage = 20, AxeDamage = 30;
    /// <summary>How far either side of its damage a blow can land: each one is weaker or stronger by up to this much.</summary>
    public const float PunchSpread = 2, TorchSpread = 4, AxeSpread = 10, WeaponSpread = 4;
    /// <summary>Seconds a player waits between one swing and the next.</summary>
    public const float Cooldown = .6f;
    /// <summary>How many round sections along a wolf's body, from the root of its tail to its nose, a swing is tried against.</summary>
    private const int BodySections = 7;
    /// <summary>Heights of people above their feet as they stand, bend, sit or lie down.</summary>
    internal const float StandingTop = 1.75f;
    private const float BentTop = 1.3f, SeatedTop = 1.15f, LowTop = .65f;

    /// <summary>How high a player's body stands in the way of a swing or a shot: lying, crawling, bent under a low ceiling or upright.</summary>
    internal static float TopOf(PlayerState player) => player.Prone ? LowTop : Caves.StanceOf(player) switch {
        CaveStance.Bent => BentTop,
        CaveStance.Crawling => LowTop,
        _ => StandingTop
    };

    /// <summary>The same for a worker, seated or upright.</summary>
    internal static float TopOf(Worker worker) => worker.WorkState is WorkerWorkState.Resting or WorkerWorkState.Perching ? SeatedTop : StandingTop;
    // Seeded, so a recording of a fight plays the same every time.
    private readonly Random rolls = new(7919);
    private readonly Random friendlyRolls = new(7927);
    private readonly Random deerRolls = new(7939);

    /// <summary>The ground a swing passes over as it lands; nothing for an action that is not a swing.</summary>
    public static SwingShape Shape(ActorAction action) => action switch {
        ActorAction.AxeSwing or ActorAction.SteelAxeSwing => Chop,
        ActorAction.AxeSweep or ActorAction.SteelAxeSweep => Sweep,
        ActorAction.TorchSwing => Torch,
        ActorAction.Attack => Punch,
        _ => default
    };

    /// <summary>Whether an action is a free swing, including one that misses or uses a bug net.</summary>
    internal static bool IsSwing(ActorAction action) =>
        Shape(action).Far > 0 || action == ActorAction.NetSwing || WeaponSwing.Of(action) != null;

    /// <summary>
    /// Whether a swing roots its player until its blow has landed and they have recovered: every swing that strikes.
    /// A torch is waved, and a net swept for firebugs, on the move.
    /// </summary>
    internal static bool Roots(ActorAction action) => IsSwing(action) && action is not (ActorAction.TorchSwing or ActorAction.NetSwing);

    /// <summary>The share of an overhead chop from the top of its swing to just past its blow, through which its blade can land.</summary>
    private const float ChopFrom = .3f, ChopUntil = .56f;
    /// <summary>
    /// How far round its middle an axe's head reaches, which both its metal boxes fit within, and how thick its handle
    /// is, in metres. The handle counts from the fist to the head: a wolf nearer than the blade comes down is struck by it.
    /// </summary>
    public const float BladeRadius = .14f, HandleRadius = .04f;
    private const int HandlePoints = 4;
    /// <summary>
    /// How near a wolf an overhead chop or a weapon's working end has to come to land, in metres: seen from above, a blow
    /// that close cannot be told from one that touches. A sweep gets it only at the wolf's shoulders, neck and head, which
    /// stand at its blade's height, so it still passes over the back it clears.
    /// </summary>
    public const float NearMiss = .12f;

    /// <summary>The part of an axe swing, in seconds, through which its blade can land: the downstroke of a chop, or the forward stroke of a sweep.</summary>
    public static (float From, float Until) BladeStroke(ActorAction action) {
        float duration = ActorAnimation.Duration(action);
        return IsAxeSweep(action) ? (duration * ActorAnimation.AxeSweepWindup, duration * ActorAnimation.AxeSweepThrough)
            : (duration * ChopFrom, duration * ChopUntil);
    }

    /// <summary>
    /// How far an axe's blade stays from the wolf as drawn (<see cref="WolfBodies.GapTo"/>) between two moments of a swing
    /// from <paramref name="player"/> along <paramref name="aim"/>, a unit vector, in metres: zero or less when it touches,
    /// and endless outside its stroke. The axe is followed where the swing's pose has it, so it lands where it is drawn:
    /// a chop comes down on what is under it, and a sweep clips the shoulders, neck and head, carried at its height, and
    /// passes over the back behind them. The wolf's ground lies <paramref name="rise"/> metres above the player's.
    /// </summary>
    public static float BladeGap(ActorAction action, Vector2 player, Vector2 aim, Wolf wolf, float from, float until, float rise = 0) {
        var (start, end) = BladeStroke(action);
        from = Math.Max(from, start);
        until = Math.Min(until, end);
        if (from > until) return float.PositiveInfinity;
        var side = BodySide.Out(aim, BodySide.Left);
        bool sweep = IsAxeSweep(action);
        // How far a part of the axe, this thick, stays from the wolf.
        float From(Vector3 part, float thick) {
            var at = player + side * part.X + aim * part.Z;
            float whole = WolfBodies.GapTo(wolf, at, part.Y - rise) - thick;
            return sweep ? Math.Min(whole, WolfBodies.GapTo(wolf, at, part.Y - rise, WolfBodies.Shoulders) - thick - NearMiss) : whole - NearMiss;
        }
        float gap = float.PositiveInfinity;
        int steps = Math.Max(1, (int)MathF.Ceiling((until - from) * 120));
        for (int step = 0; step <= steps; step++) {
            var pose = ActorAnimation.PoseAt(action, Mathf.Lerp(from, until, step / (float)steps), false);
            Vector3 fist = ArmReach.InRightHand(pose, Vector3.Zero), blade = ArmReach.InRightHand(pose, ActorRig.AxeHeadPoint);
            gap = Math.Min(gap, From(blade, BladeRadius));
            for (int i = 0; i < HandlePoints; i++) gap = Math.Min(gap, From(fist.Lerp(blade, i / (float)HandlePoints), HandleRadius));
        }
        return gap;
    }

    internal static bool IsAxe(ActorAction action) =>
        action is ActorAction.AxeSwing or ActorAction.SteelAxeSwing or ActorAction.AxeSweep or ActorAction.SteelAxeSweep;

    /// <summary>
    /// Whether a swing from <paramref name="from"/> along <paramref name="aim"/>, a unit vector, touches a wolf's body,
    /// whose feet stand <paramref name="rise"/> metres above the swinger's.
    /// </summary>
    public static bool Touches(SwingShape shape, Vector2 from, Vector2 aim, Wolf wolf, float rise = 0) {
        var (tail, nose) = WolfBodies.Body(wolf);
        float top = WolfBodies.Top(wolf);
        for (int i = 0; i < BodySections; i++)
            if (shape.Touches(from, aim, tail.Lerp(nose, i / (BodySections - 1f)), WolfBodies.WolfHalfWidth, rise + top, rise)) return true;
        return false;
    }

    /// <summary>What a swing takes off a target's health, and how far either side of that a blow can land.</summary>
    private static (float Damage, float Spread) Blow(ActorAction action) => action switch {
        ActorAction.NetSwing => (0, 0),
        ActorAction.Attack => (PunchDamage, PunchSpread),
        ActorAction.TorchSwing => (TorchDamage, TorchSpread),
        _ => WeaponSwing.Of(action) is WeaponSwing weapon ? (weapon.Damage, WeaponSpread) : (AxeDamage, AxeSpread)
    };

    /// <summary>
    /// The acting player starts a swing along <paramref name="aim"/>, a unit vector; it lands when its animation does.
    /// <paramref name="strength"/> is the speed of the axe swung, which multiplies its damage.
    /// </summary>
    internal void Start(ActorAction action, Vector2 aim, float strength = 1) {
        var (damage, spread) = Blow(action);
        world.S.Actor.SwingHits.Clear();
        world.S.Actor.Swing = new Swing(action, aim, damage * strength, spread, 0);
    }

    /// <summary>Counts the acting player's swing down and lands it; one who went down or indoors meanwhile lands nothing.</summary>
    internal void Tick(float dt) {
        if (world.S.Actor.Swing is not Swing swing) return;
        if (world.Downed || world.S.Sheltered != 0) { world.S.Actor.Swing = null; return; }
        float elapsed = swing.Elapsed + dt;
        if (IsAxeSweep(swing.Action)) { SweepThrough(swing, elapsed); return; }
        var shape = Shape(swing.Action);
        var weapon = WeaponSwing.Of(swing.Action);
        if (weapon != null) {
            if (elapsed >= weapon.ActiveFrom) Land(swing, shape, weapon, elapsed);
            world.S.Actor.Swing = elapsed < weapon.ActiveUntil ? swing with { Elapsed = elapsed } : null;
        } else if (IsAxe(swing.Action) && !world.Caves.Underground) {
            // The blade lands on a wolf wherever its downstroke meets one, and on people as it comes down in front.
            LandOnWolves(swing, shape, null, elapsed);
            float contact = ActorAnimation.Contact(swing.Action);
            if (swing.Elapsed < contact && elapsed >= contact && swing.Damage > 0) {
                LandOnDeer(swing, shape, null, elapsed);
                LandOnPeople(swing, shape, null, elapsed);
            }
            world.S.Actor.Swing = elapsed < BladeStroke(swing.Action).Until ? swing with { Elapsed = elapsed } : null;
        } else if (elapsed < ActorAnimation.Contact(swing.Action)) {
            world.S.Actor.Swing = swing with { Elapsed = elapsed };
        } else {
            world.S.Actor.Swing = null;
            Land(swing, shape, null, elapsed);
        }
    }

    private static bool IsAxeSweep(ActorAction action) => action is ActorAction.AxeSweep or ActorAction.SteelAxeSweep;

    /// <summary>The angle of the axe head from the fixed aim, positive to the left.</summary>
    internal static float SweepBearing(ActorAction action, float time) => SweepBearing(SweepHead(action, time));

    private static float SweepBearing(Vector2 head) =>
        Mathf.Clamp(Mathf.RadToDeg(MathF.Atan2(head.X, head.Y)), -Sweep.Right, Sweep.Left);

    private static Vector2 SweepHead(ActorAction action, float time) {
        var pose = ActorAnimation.PoseAt(action, time, false);
        var blade = ArmReach.InRightHand(pose, ActorRig.AxeHeadPoint);
        return new Vector2(blade.X, blade.Z);
    }

    /// <summary>The radial band the metal head can reach in this part of the sweep, approximated by a padded chord.</summary>
    private static SwingShape AtSweepHead(SwingShape slice, Vector2 from, Vector2 to) {
        // The handle does not count as the blade.
        var closest = Geometry2D.GetClosestPointToSegment(Vector2.Zero, from, to);
        return slice with {
            Near = Math.Max(slice.Near, closest.Length() - BladeRadius),
            Far = Math.Min(slice.Far, Math.Max(from.Length(), to.Length()) + BladeRadius)
        };
    }

    /// <summary>The blade passes one part of the fan at a time during its forward stroke.</summary>
    private void SweepThrough(Swing swing, float elapsed) {
        float duration = ActorAnimation.Duration(swing.Action);
        float start = duration * ActorAnimation.AxeSweepWindup, finish = duration * ActorAnimation.AxeSweepThrough;
        if (elapsed >= start) {
            float from = Math.Max(start, swing.Elapsed), to = Math.Min(finish, elapsed);
            var head = SweepHead(swing.Action, from);
            float left = from <= start ? Sweep.Left : SweepBearing(head);
            // Even a long simulation tick visits the left of the stroke before the right.
            const float step = .5f / World.TicksPerSecond;
            do {
                float next = Math.Min(from + step, to);
                var nextHead = SweepHead(swing.Action, next);
                float right = next >= finish ? -Sweep.Right : SweepBearing(nextHead);
                var slice = Sweep with { Left = left, Right = -right };
                Land(swing, slice, null, next, AtSweepHead(slice, head, nextHead));
                head = nextHead;
                left = right;
                from = next;
            } while (from < to);
        }
        world.S.Actor.Swing = elapsed < finish ? swing with { Elapsed = elapsed } : null;
    }

    /// <summary>Deals damage to those the swing touches, or uses a net to catch firebugs.</summary>
    private void Land(Swing swing, SwingShape shape, WeaponSwing? weapon, float elapsed, SwingShape? peopleShape = null) {
        if (swing.Action == ActorAction.NetSwing && !world.Caves.Underground) world.Firebugs.Sweep(swing.Aim);
        else LandOnWolves(swing, shape, weapon, elapsed);
        var people = peopleShape ?? shape;
        if (swing.Damage > 0 && people.Near <= people.Far) {
            if (!world.Caves.Underground) LandOnDeer(swing, people, weapon, elapsed);
            LandOnPeople(swing, people, weapon, elapsed);
        }
    }

    private void LandOnDeer(Swing swing, SwingShape shape, WeaponSwing? weapon, float elapsed) {
        var hits = world.S.Actor.SwingHits;
        var from = world.Player;
        float reach = (weapon?.ReachToPerson ?? shape.Far) + .9f;
        foreach (var deer in world.Deer.Herd) {
            if (deer.Activity == DeerActivity.Downed || hits.Contains(deer) || deer.Pos.DistanceSquaredTo(from) > reach * reach) continue;
            var forward = Vector2.FromAngle(deer.Heading);
            float rise = ValleyGround.CliffHeight(deer.Pos) - world.Footing.Of(world.S.Actor);
            float size = deer.Antlers ? 1 : DeerBody.HindSize;
            foreach (var section in DeerBody.Sections(deer.Activity)) {
                var at = deer.Pos + forward * (section.Along * size);
                float radius = section.Radius * size;
                float top = rise + section.Height * size + radius, bottom = top - 2 * radius;
                bool touches = weapon != null ? weapon.TouchesDuring(from, swing, at, bottom, top - bottom, elapsed, bent: false, radius)
                    : shape.Touches(from, swing.Aim, at, radius, top, bottom);
                if (!touches) continue;
                hits.Add(deer);
                if (weapon?.IsBucket == true) world.Play("bucket_hit", deer.Pos);
                world.Deer.Strike(deer, Damage(swing, deerRolls), from);
                break;
            }
        }
    }

    /// <summary>
    /// Each wolf touched takes its own roll of the damage and is knocked back.
    /// A torch leaves alone a wolf in the air in a throat leap or feeding, and sends the ones it burns running.
    /// </summary>
    private void LandOnWolves(Swing swing, SwingShape shape, WeaponSwing? weapon, float elapsed) {
        bool torch = swing.Action == ActorAction.TorchSwing;
        bool traced = weapon != null || IsAxe(swing.Action);
        // Under a low ceiling a tool is swung bent over.
        bool bent = world.Caves.Underground && world.Caves.Stance == CaveStance.Bent;
        var hits = world.S.Actor.SwingHits;
        var wolves = world.S.Wolves;
        // A wolf that falls leaves the list, so it is walked from its end.
        for (int i = wolves.Count - 1; i >= 0; i--) {
            var wolf = wolves[i];
            if (!Shotguns.Level(world.S.Actor.CaveFloor, wolf.CaveFloor)) continue;
            if (torch && (wolf.Leap > 0 && WolfSnap.InAir(wolf) || wolf.Feeding)) continue;
            if (traced && hits.Contains(wolf)) continue;
            // A swing is followed from the player's feet, and the wolf's may be higher or lower: on other ground, or in a jump.
            float rise = world.Footing.Of(wolf) - world.Footing.Of(world.S.Actor);
            bool touches = weapon != null ? weapon.GapDuring(world.Player, swing.Aim, wolf, swing.Elapsed, elapsed, bent, rise) <= 0
                : IsAxe(swing.Action) ? BladeGap(swing.Action, world.Player, swing.Aim, wolf, swing.Elapsed, elapsed, rise) <= 0
                : Touches(shape, world.Player, swing.Aim, wolf, rise);
            if (!touches) continue;
            if (traced) hits.Add(wolf);
            if (weapon?.IsBucket == true) world.Play("bucket_hit", wolf.Pos);
            world.Strike(wolf, Damage(swing, rolls), burnt: torch);
            if (torch && wolf.DenHunt != null) CaveDens.Burnt(wolf);
            else if (torch) wolf.Flee = World.FleeSeconds;
        }
    }

    /// <summary>Every worker or other player the swing reaches can take damage, including bystanders.</summary>
    private void LandOnPeople(Swing swing, SwingShape shape, WeaponSwing? weapon, float elapsed) {
        var attacker = world.S.Actor;
        var from = world.Player;
        var hits = attacker.SwingHits;
        float? floor = attacker.CaveFloor;
        bool bent = floor != null && world.Caves.Stance == CaveStance.Bent;
        float reach = weapon?.ReachToPerson ?? shape.Far + CaveMap.BodyRadius;
        float startHeight = world.Footing.Of(attacker);
        bool Touches(Vector2 at, float footing, float top) {
            if (from.DistanceSquaredTo(at) > reach * reach) return false;
            float feet = footing - startHeight;
            return weapon != null ? weapon.TouchesDuring(from, swing, at, feet, top, elapsed, bent)
                : shape.Touches(from, swing.Aim, at, CaveMap.BodyRadius, top + feet, feet);
        }

        foreach (var player in world.Players) {
            if (player == attacker || player.RespawnIn > 0 || Doorways.Indoors(player) || hits.Contains(player)) continue;
            if (floor.HasValue != player.CaveFloor.HasValue ||
                (floor, player.CaveFloor) is (float here, float there) && Math.Abs(here - there) >= CaveMap.StepHeight) continue;
            float top = TopOf(player), footing = world.Footing.Of(player);
            bool touched = false;
            for (int part = 0; part < (player.Mauled ? World.BodyParts : 1) && !touched; part++) touched = Touches(world.BodyPart(player, part), footing, top);
            if (!touched) continue;
            hits.Add(player);
            if (weapon?.IsBucket == true) world.Play("bucket_hit", player.Pos);
            world.HurtByPlayer(player, Damage(swing, friendlyRolls));
        }
        if (floor != null) return;
        var workers = world.Workers;
        // A worker killed by this swing leaves the list.
        for (int i = workers.Count - 1; i >= 0; i--) {
            var worker = workers[i];
            // A worker boarding a ferry, aboard it or coming off it is out of a swing's way, as one in Town is.
            if (worker.Passage is Passage.None or Passage.ToLanding) Hit(worker);
        }
        if (world.GeologicalSurveys.Outside is Worker geologist) Hit(geologist);

        void Hit(Worker worker) {
            if (hits.Contains(worker) || !Touches(worker.Pos, world.Footing.Of(worker), TopOf(worker))) return;
            hits.Add(worker);
            if (weapon?.IsBucket == true) world.Play("bucket_hit", worker.Pos);
            world.HurtByPlayer(worker, Damage(swing, friendlyRolls));
        }
    }

    private static float Damage(Swing swing, Random random) => swing.Damage + ((float)random.NextDouble() * 2 - 1) * swing.Spread;
}
