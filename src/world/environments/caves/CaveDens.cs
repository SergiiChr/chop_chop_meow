using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The guards of the dens the caves reach, in <paramref name="world"/>: each den's guard stays at its den, and comes out
/// at the nearest player crawling toward it, after one who comes nearer.
/// A player crawling toward a den hears growls from it, and nearer still its guard comes out after them: it bites, and
/// drags a badly hurt player back into the den, by the leg when they have their back to it and by the arm when they face it.
/// Kicks at a wolf behind them and punches at one in front drive it back, and out of the crawl it fights a player on their feet.
/// </summary>
public sealed class CaveDens(World world) {
    /// <summary>Metres of crawl left to a den at which its wolf starts growling, and at which it comes out.</summary>
    public const float GrowlDistance = 6, ChaseDistance = 4;
    public const float KickSeconds = .55f, BiteSeconds = .52f;
    public const int KicksToRepel = 4;
    private const float BiteReach = 1.22f, KickLands = .18f;
    /// <summary>
    /// Metres a player on hands and knees has their head ahead of the place the game has them at.
    /// A wolf in front of them keeps that much further off than one at their heels.
    /// </summary>
    public const float HeadAhead = .6f;
    /// <summary>Metres a second the wolf gives ground to a player who crawls or turns into it.</summary>
    private const float BackOffSpeed = .8f;
    /// <summary>Metres a second the wolf comes down the crawl, drags a player, hauls them the last of the way in and goes back.</summary>
    private const float ChaseSpeed = 2.5f, PullSpeed = .67f, DragSpeed = 1.7f, RetreatSpeed = 2.2f;
    private const float GrowlSeconds = 3;
    /// <summary>How tall a wolf keeps itself in a crawl, as a share of its height standing.</summary>
    public const float CrawlHeight = .86f;
    /// <summary>Seconds a den's guard reels from a kick or punch.</summary>
    internal const float StaggerSeconds = .4f;
    /// <summary>The share of a bite in the crawl, and of one on the player's feet, from which the guard drives at them.</summary>
    internal const float BiteDrives = .58f, StandingDrives = .52f;
    /// <summary>Seconds before a guard can bite again on the player's feet at which its last bite ends, and how long that bite's strike takes.</summary>
    internal const float StandingBiteFrom = .57f, StandingStrike = .4f;
    /// <summary>Metres from a player on their feet at which the wolf stops, and at which its bite lands.</summary>
    private const float StandOff = .92f, StandingBite = 1.06f;

    private static CaveMap Map => ValleyCaves.Map;

    /// <summary>The den guard after the acting player, or null.</summary>
    public Wolf? Hunter => HunterOf(world.S.Actor);

    /// <summary>What the den guard after the acting player is doing to them, or null.</summary>
    public CaveHunt? Hunt => Hunter?.DenHunt;

    /// <summary>The den guard after a player, or null.</summary>
    internal Wolf? HunterOf(PlayerState player) {
        foreach (var wolf in world.S.Wolves) if (wolf.DenHunt != null && wolf.Target == player.Id) return wolf;
        return null;
    }

    private static CaveTunnel Crawl(int den) => Map.Tunnels[ValleyCaves.DenCrawls[den]];

    /// <summary>Metres of a den's crawl between a spot and the den, or infinity for a spot off that crawl.</summary>
    internal static float FromDen(int den, CaveSpot spot) =>
        spot.Tunnel == ValleyCaves.DenCrawls[den] ? Crawl(den).Length - spot.Metres : float.PositiveInfinity;

    /// <summary>A point on the floor of a den's crawl, a distance out from the den.</summary>
    private static Vector2 OnCrawl(int den, float fromDen) => ValleyCaves.Ground(CrawlAt(den, fromDen));

    /// <summary>A point on the floor of a den's crawl, a distance out from the den, with the floor's height.</summary>
    private static Vector3 CrawlAt(int den, float fromDen) => Crawl(den).At(Math.Clamp(Crawl(den).Length - fromDen, 0, Crawl(den).Length));

    /// <summary>Puts a guard at a point on the cave floor.</summary>
    private static void Put(Wolf guard, Vector3 at) => (guard.Pos, guard.CaveFloor) = (ValleyCaves.Ground(at), at.Y);

    /// <summary>Puts a guard at a place on a cave floor near <paramref name="floor"/>, at that floor's own height there.</summary>
    private static void Put(Wolf guard, Vector2 at, float floor) {
        guard.Pos = at;
        if (Map.Spot(at, floor, out var spot)) guard.CaveFloor = spot.Floor;
    }

    /// <summary>
    /// The acting player strikes at the wolf on them: a punch when they face it, a kick back at it when they do not.
    /// A blow that lands interrupts its bite and hurts it.
    /// </summary>
    public void Kick() {
        if (!world.Caves.Underground || world.Downed || world.Forwarded(Verb.CaveKick) || Hunt is not { KickTime: 0 } hunt
            || hunt.Stage is not (CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull)
            // A leg just caught takes a second to pull free enough to kick.
            || hunt.Stage == CaveDenStage.Pull && hunt.StageAge < 1) return;
        hunt.KickTime = .001f;
    }

    /// <summary>
    /// Takes the wolves of the caves a moment on: each den's guard at home comes out at the nearest player crawling toward
    /// it, every wolf fighting a player underground goes on after them, and a wolf in the valley whose player has gone
    /// into the caves runs to the way in and follows them.
    /// </summary>
    internal void Tick(float dt) {
        for (int den = 0; den < WolfPatrols.Dens.Length; den++) {
            if (world.WolfPatrols.Destroyed(den) || GuardOf(den) is not { } guard) continue;
            var nearest = NearestCrawler(den, out float left);
            if (guard.DenHunt is not { } hunt) {
                // A guard at home comes out at a player in growling reach; one out in the valley is the pack's to move.
                if (guard.CaveFloor == null || world.S.Wolves.Contains(guard) || nearest == null) continue;
                hunt = ComeOut(guard, nearest);
            }
            // It goes after whoever is nearest along the crawl, but keeps hold of one it has in its jaws.
            if (nearest != null && nearest.Id != guard.Target && !hunt.Held && hunt.Stage is not (CaveDenStage.Standing or CaveDenStage.Retreat)
                && (world.PlayerById(guard.Target) is not { } current || left < FromDenOf(current, den))) guard.Target = nearest.Id;
        }
        fighting.Clear();
        foreach (var wolf in world.S.Wolves) if (wolf.CaveFloor != null) fighting.Add(wolf);
        foreach (var wolf in fighting) {
            // One already sent back into its den this tick, or killed, is gone.
            if (!world.S.Wolves.Contains(wolf)) continue;
            if (wolf.DenHunt is { } hunt) Fight(wolf, hunt, dt);
            else if (!FeedsWithItsGuard(wolf)) Rouse(wolf);
            // One struck while it feeds reels where it is, and feeds on.
            else wolf.Stagger = Math.Max(0, wolf.Stagger - dt);
        }
        for (int i = world.S.Wolves.Count - 1; i >= 0; i--)
            if (world.S.Wolves[i] is { CaveFloor: null, DenHunt: null } wolf && wolf.Target != 0
                && world.PlayerById(wolf.Target) is { CaveFloor: not null, RespawnIn: <= 0 }) GoIn(wolf, dt);
    }
    private readonly System.Collections.Generic.List<Wolf> fighting = new();

    /// <summary>Whether a wolf of a den's pack feeds on a player beside its den's guard, which is still feeding on them.</summary>
    private bool FeedsWithItsGuard(Wolf wolf) {
        if (!wolf.Feeding || wolf.Guard) return false;
        foreach (var other in world.S.Wolves)
            if (other.Guard && other.Den == wolf.Den && other.DenHunt is { Stage: CaveDenStage.Feeding } && other.Target == wolf.Target) return true;
        return false;
    }

    /// <summary>
    /// A wolf in the caves with no fight of its own, such as one left feeding after its guard was killed, or one struck
    /// while it fed: it turns on a living player in the caves it is after, else goes back into its den.
    /// </summary>
    private void Rouse(Wolf wolf) {
        wolf.Feeding = false;
        if (world.PlayerById(wolf.Target) is { CaveFloor: not null, RespawnIn: <= 0 }) wolf.DenHunt = new CaveHunt { Stage = CaveDenStage.Standing };
        else world.WolfPatrols.GoInside(wolf, wolf.Den);
    }

    /// <summary>Takes a wolf fighting a player in the caves a moment on, after its player wherever they are.</summary>
    private void Fight(Wolf wolf, CaveHunt hunt, float dt) {
        int den = wolf.Den;
        if (world.PlayerById(wolf.Target) is not { } prey) {
            if (wolf.Guard) SendFeedersIn(den);
            GoBack(wolf, hunt, dt);
            return;
        }
        // A player who got out of the caves alive has it after them out into the valley.
        if (prey.CaveFloor == null) {
            if (wolf.Guard) SendFeedersIn(den);
            // One it killed and fed on is up again elsewhere, not got away.
            if (prey.RespawnIn > 0 || !hunt.WolfOut || hunt.Stage is CaveDenStage.Retreat or CaveDenStage.Feeding) GoBack(wolf, hunt, dt);
            else FollowOut(wolf, dt);
            return;
        }
        // The wolves feed on a player they have killed until the player is back on their feet elsewhere.
        if (prey.RespawnIn > 0) {
            if (hunt.Stage != CaveDenStage.Feeding) GoBack(wolf, hunt, dt);
            return;
        }
        using (world.ActAs(prey)) Tick(wolf, hunt, dt);
    }

    /// <summary>
    /// A wolf of the pack whose player has gone into the caves runs to X1 and in after them, where it fights them as a
    /// den's guard does on their feet.
    /// </summary>
    private void GoIn(Wolf wolf, float dt) {
        var outside = ValleyCaves.Entrance - ValleyCaves.Inward * OutOfMouth;
        float step = world.WolfHunt.RunSpeed * dt;
        var from = wolf.Pos;
        world.Travel(wolf, outside, step, step);
        if (wolf.Pos != from) wolf.Heading = wolf.Facing = (wolf.Pos - from).Angle();
        if (wolf.Pos.DistanceTo(outside) > 1) return;
        wolf.Jump = null;
        wolf.Route.Clear();
        Put(wolf, ValleyCaves.Mouth);
        wolf.DenHunt = new CaveHunt { Stage = CaveDenStage.Standing };
    }

    /// <summary>A den's guard, at home or out, or null once it has been killed and not yet replaced.</summary>
    private Wolf? GuardOf(int den) {
        foreach (var wolf in world.S.DenWolves) if (wolf.Guard && wolf.Den == den) return wolf;
        foreach (var wolf in world.S.Wolves) if (wolf.Guard && wolf.Den == den) return wolf;
        return null;
    }

    /// <summary>The living player crawling nearest to a den within its growling reach, and how far they are from it; null for none.</summary>
    private PlayerState? NearestCrawler(int den, out float left) {
        PlayerState? nearest = null;
        left = float.PositiveInfinity;
        foreach (var player in world.Players) {
            if (player.RespawnIn > 0 || player.Health <= 0) continue;
            float from = FromDenOf(player, den);
            if (from <= GrowlDistance && from < left) (nearest, left) = (player, from);
        }
        return nearest;
    }

    /// <summary>Metres of a den's crawl between a player and the den, or infinity for one off that crawl.</summary>
    private static float FromDenOf(PlayerState player, int den) =>
        player.CaveFloor is float floor && Map.Spot(player.Pos, floor, out var spot) ? FromDen(den, spot) : float.PositiveInfinity;

    /// <summary>The guard leaves its place inside the den and starts after a player, growling from out of sight first.</summary>
    private CaveHunt ComeOut(Wolf guard, PlayerState prey) {
        world.S.DenWolves.Remove(guard);
        Put(guard, CrawlAt(guard.Den, 0));
        guard.Target = prey.Id;
        guard.DenHunt = new CaveHunt();
        world.S.Wolves.Add(guard);
        return guard.DenHunt;
    }

    /// <summary>
    /// A guard whose player has got out of the caves runs the passages after them to the way out nearer it, and out of
    /// it into the valley, where it hunts them as any wolf of the pack does until it loses them and goes home.
    /// </summary>
    private void FollowOut(Wolf guard, float dt) {
        float floor = guard.CaveFloor ?? 0;
        if (!Map.Spot(guard.Pos, floor, out var at)) return;
        var (way, outside) = WayOut(at);
        if (!Map.Spot(ValleyCaves.Ground(way), way.Y, out var mouth)) return;
        var from = guard.Pos;
        Put(guard, Map.Walk(at, mouth, world.WolfHunt.RunSpeed * dt));
        if (guard.Pos != from) guard.Heading = guard.Facing = (guard.Pos - from).Angle();
        if (guard.Pos.DistanceTo(ValleyCaves.Ground(way)) > .3f) return;
        guard.DenHunt = null;
        guard.CaveFloor = null;
        guard.Pos = outside;
        guard.Mode = WolfMode.Patrol;
        guard.Aggressive = true;
    }

    /// <summary>The way out of the caves nearer a spot, by the passages, and where a wolf comes out of it into the open.</summary>
    private (Vector3 Floor, Vector2 Outside) WayOut(CaveSpot from) {
        (Vector3, Vector2) valley = (ValleyCaves.Mouth, ValleyCaves.Entrance - ValleyCaves.Inward * OutOfMouth);
        (Vector3, Vector2) far = (ValleyCaves.FarSide, BadlandsTerrain.Mouth - BadlandsTerrain.Inward * OutOfMouth);
        return !world.Caves.ExitBlocked && Map.Spot(ValleyCaves.Ground(ValleyCaves.FarSide), ValleyCaves.FarSide.Y, out var farSpot)
            && Map.Spot(ValleyCaves.Ground(ValleyCaves.Mouth), ValleyCaves.Mouth.Y, out var valleySpot)
            && Map.Route(from, farSpot) < Map.Route(from, valleySpot) ? far : valley;
    }

    /// <summary>Metres out from a way out of the caves that a wolf comes out into the open.</summary>
    private const float OutOfMouth = 1.5f;

    /// <summary>A guard whose player has gone backs off home, and goes back inside once there.</summary>
    private void GoBack(Wolf guard, CaveHunt hunt, float dt) {
        if (hunt.WolfOut && hunt.Stage != CaveDenStage.Retreat) hunt.Change(CaveDenStage.Retreat);
        var from = guard.Pos;
        if (!hunt.WolfOut || Retreat(guard, dt)) { world.WolfPatrols.GoInside(guard, guard.Den); return; }
        if (guard.Pos != from) guard.Heading = guard.Facing = (guard.Pos - from).Angle();
    }

    /// <summary>Takes a guard a moment on against the acting player, its prey, who stands at a spot in the caves.</summary>
    private void Tick(Wolf guard, CaveHunt hunt, float dt) {
        if (world.Caves.Spot is not { } spot) return;
        var from = guard.Pos;
        Fight(guard, hunt, spot, dt);
        // It faces the player it is after, and going home the way it goes; holding or feeding on them it faces as it holds them.
        if (hunt.Held && hunt.Stage != CaveDenStage.Chase) return;
        var way = hunt.Stage is CaveDenStage.Retreat or CaveDenStage.Home ? guard.Pos - from : world.Player - guard.Pos;
        if (way.LengthSquared() > 1e-8f) guard.Heading = guard.Facing = way.Angle();
    }

    /// <summary>The guard's part in its fight with the acting player for a moment.</summary>
    private void Fight(Wolf guard, CaveHunt hunt, CaveSpot spot, float dt) {
        var person = world.S.Actor;
        int den = guard.Den;
        // A bite broken off leaves the body back over its feet.
        if (hunt.Lunge != 0 && hunt.Stage is not (CaveDenStage.Bite or CaveDenStage.Standing)) Surge(guard, hunt, 0);
        hunt.StageAge += dt;
        if (hunt.KickTime == 0 && hunt.Stage is CaveDenStage.Approach or CaveDenStage.Chase or CaveDenStage.Bite)
            hunt.Front = world.Caves.Heading.Dot(guard.Pos - world.Player) > 0;
        float left = FromDen(den, spot);
        bool crawling = spot.Stance == CaveStance.Crawling && float.IsFinite(left);
        // Its reach is measured from the end of the player that is toward it.
        float gap = guard.Pos.DistanceTo(world.Player) - Ahead(hunt);
        hunt.BiteTime = Math.Max(0, hunt.BiteTime - dt);
        if (hunt.KickTime > 0) {
            float before = hunt.KickTime;
            hunt.KickTime += dt;
            if (before < KickLands && hunt.KickTime >= KickLands && BlowTouches(guard, hunt)) {
                hunt.Kicks++;
                float health = guard.Health;
                guard.Health -= world.Data.WolfHealth / 5;
                world.ReportCombatImpact(CombatantKind.Wolf, guard.Id, guard.Pos, .28f, guard.CaveFloor,
                    world.Player, health, guard.Health, canKill: false);
                guard.Stagger = StaggerSeconds;
                world.Play("wolf_hit", guard.Pos);
                // A punch with a lit torch in the fist is fire in its face: it goes home at once, as from a torch swung at it.
                if (hunt.Kicks >= KicksToRepel || hunt.Front && world.TorchLit) { hunt.Change(CaveDenStage.Retreat); world.Say("The wolf retreats into its den."); } else if (hunt.Stage != CaveDenStage.Pull) hunt.Change(CaveDenStage.Chase);
                else hunt.BiteTime = Math.Max(.5f, hunt.BiteTime);
            }
            if (hunt.KickTime >= KickSeconds) hunt.KickTime = 0;
        }
        if (guard.Stagger > 0) { guard.Stagger = Math.Max(0, guard.Stagger - dt); return; }
        // Out of the crawl the player is on their feet, and so the fight is.
        if (!crawling && hunt.Stage is CaveDenStage.Chase or CaveDenStage.Bite) hunt.Change(CaveDenStage.Standing);
        if (crawling && hunt.Stage == CaveDenStage.Standing) hunt.Change(CaveDenStage.Chase);
        switch (hunt.Stage) {
            case CaveDenStage.Approach:
                if (left > GrowlDistance) { world.WolfPatrols.GoInside(guard, den); break; }
                if ((hunt.WarningTime -= dt) <= 0) { world.Play("wolf_growl_distance", guard.Pos); hunt.WarningTime = GrowlSeconds; }
                if (left <= ChaseDistance) { hunt.Change(CaveDenStage.Chase); world.Play("wolf_growl_approaching", guard.Pos); }
                break;
            case CaveDenStage.Chase:
                float wolfLeft = Crawl(den).Length - (Map.Spot(guard.Pos, spot.Floor, out var wolfSpot) && float.IsFinite(FromDen(den, wolfSpot)) ? wolfSpot.Metres : Crawl(den).Length);
                float keeps = Math.Max(0, left - BiteReach - Ahead(hunt));
                Put(guard, CrawlAt(den, Mathf.MoveToward(wolfLeft, keeps, (keeps > wolfLeft ? ChaseSpeed : BackOffSpeed) * dt)));
                if (gap <= BiteReach + .04f && hunt.BiteTime == 0) hunt.Change(CaveDenStage.Bite);
                break;
            case CaveDenStage.Bite:
                Surge(guard, hunt, Lunge(Math.Min(1, hunt.StageAge / BiteSeconds), BiteDrives));
                if (hunt.StageAge < BiteSeconds) break;
                Surge(guard, hunt, 0);
                if (gap <= BiteReach + .2f) Bite(guard, kills: false);
                if (person.Health < World.TakedownHealth) {
                    hunt.Change(CaveDenStage.Pull);
                    hunt.BiteTime = 1;
                    world.Play("tug_scream", world.Player);
                } else { hunt.Change(CaveDenStage.Chase); hunt.BiteTime = .72f; }
                break;
            case CaveDenStage.Pull:
                if (hunt.StageAge <= dt) Hold(guard, hunt, Pull(den, left));
                Drag(person, guard, hunt, left, PullSpeed * dt);
                if (hunt.BiteTime <= 0) { Bite(guard, kills: false); hunt.BiteTime = 1; }
                // With one bite left in them, or at the den, the wolf has them.
                if (person.Health <= world.Data.WolfBite || left < .5f) hunt.Change(CaveDenStage.DragIn);
                break;
            case CaveDenStage.DragIn:
                Drag(person, guard, hunt, left, DragSpeed * dt);
                if (left < .1f) {
                    hunt.Change(CaveDenStage.Feeding);
                    world.Play("wolf_bite", world.Player);
                    world.S.Mauled = true;
                    world.HurtByWolf(guard.Pos, world.Player, person.Health, .25f);
                    Feed(guard, den);
                }
                break;
            case CaveDenStage.Standing:
                // A bite on their feet drives in over its last .4 seconds before it lands.
                Surge(guard, hunt, hunt.BiteTime > StandingBiteFrom ? Lunge(Math.Clamp(1 - (hunt.BiteTime - StandingBiteFrom) / StandingStrike, 0, 1), StandingDrives) : 0);
                var toward = (world.Player - guard.Pos).Normalized();
                // In the player's own passage it closes straight in; from another it runs the passages to them.
                if (Map.Spot(guard.Pos, guard.CaveFloor ?? spot.Floor, out var wolfAt) && wolfAt.Tunnel != spot.Tunnel)
                    Put(guard, Map.Walk(wolfAt, spot, world.WolfHunt.RunSpeed * dt));
                else if (gap > StandOff) Put(guard, Map.Slide(guard.Pos, spot.Floor, toward * Math.Min(gap - StandOff, world.WolfHunt.RunSpeed * dt), out _), spot.Floor);
                if (gap <= StandingBite && hunt.BiteTime <= 0) { Bite(guard, kills: true); hunt.BiteTime = .97f; }
                break;
            case CaveDenStage.Retreat:
                if (Retreat(guard, dt)) hunt.Change(CaveDenStage.Home);
                break;
            case CaveDenStage.Home:
                if (left > GrowlDistance) world.WolfPatrols.GoInside(guard, den);
                break;
        }
    }

    /// <summary>Moves a guard back toward its den; tells whether it got there.</summary>
    private static bool Retreat(Wolf guard, float dt) {
        int den = guard.Den;
        var home = OnCrawl(den, 0);
        if (guard.Pos.DistanceTo(home) <= .05f) return true;
        float floor = guard.CaveFloor ?? 0;
        if (!Map.Spot(guard.Pos, floor, out var at)) return false;
        // In the crawl it backs down the middle; from outside it runs the passages to the crawl first.
        if (float.IsFinite(FromDen(den, at))) Put(guard, CrawlAt(den, Math.Max(0, FromDen(den, at) - RetreatSpeed * dt)));
        else if (Map.Spot(OnCrawl(den, Crawl(den).Length), CrawlAt(den, Crawl(den).Length).Y, out var crawl)) Put(guard, Map.Walk(at, crawl, RetreatSpeed * dt));
        return false;
    }

    /// <summary>
    /// Whether the acting player's kick or punch reaches the guard through its stroke up to the moment it lands: where
    /// their boot or fist is drawn meets the wolf's body as drawn (<see cref="WolfBodies.GapTo"/>), as a weapon's blade does.
    /// </summary>
    private bool BlowTouches(Wolf guard, CaveHunt hunt) {
        // Held, the wolf's jaws are on the boot that kicks, or on the wrist beside the fist that punches its muzzle.
        if (hunt.Stage is CaveDenStage.Pull or CaveDenStage.DragIn) return true;
        float feet = world.Footing.Of(world.S.Actor), wolfFeet = world.Footing.Of(guard);
        // On hands and knees the player faces the way they crawl.
        var ahead = world.Caves.Heading;
        var left = BodySide.Out(ahead, BodySide.Left);
        var target = CrawlBlows.Target(guard, world.Player, ahead, feet, wolfFeet, hunt.Front);
        float radius = hunt.Front ? CrawlBlows.FistRadius : CrawlBlows.BootRadius;
        int steps = (int)MathF.Ceiling(KickLands * 120);
        for (int step = 0; step <= steps; step++) {
            float progress = KickLands * step / steps / KickSeconds;
            float blow = Mathf.SmoothStep(.02f, .33f, progress) * (1 - Mathf.SmoothStep(.37f, .95f, progress));
            var limb = hunt.Front ? CrawlBlows.Fist(blow, world.TorchLit, target) : CrawlBlows.Boot(blow, target);
            var at = world.Player + left * limb.X + ahead * limb.Z;
            if (WolfBodies.GapTo(guard, at, feet + limb.Y - wolfFeet) - radius - Swings.NearMiss <= 0) return true;
        }
        return false;
    }

    /// <summary>
    /// How far a guard's body surges forward of its feet at the end of a bite, in metres: as far as a snapping wolf's
    /// jaws reach past those of its pose (<see cref="WolfModel.Snap"/>).
    /// </summary>
    public const float LungeReach = .0572f;

    /// <summary>
    /// How far a guard's body has surged forward of its feet <paramref name="strike"/> of the way through a bite that
    /// drives from <paramref name="drivesFrom"/> on, as its snap is drawn: it draws back as it gathers, then drives forward.
    /// </summary>
    internal static float Lunge(float strike, float drivesFrom) {
        float gather = Mathf.SmoothStep(0, 1, strike), drive = Mathf.SmoothStep(0, 1, Mathf.SmoothStep(drivesFrom, 1, strike));
        return Mathf.Lerp(Mathf.Lerp(0, -.14f, gather), LungeReach, drive);
    }

    /// <summary>Carries the guard's body as far forward as its bite has surged, and back once the bite is over.</summary>
    private static void Surge(Wolf guard, CaveHunt hunt, float lunge) {
        guard.Pos += Vector2.FromAngle(guard.Facing) * (lunge - hunt.Lunge);
        hunt.Lunge = lunge;
    }

    /// <summary>Metres the end of a player toward the wolf is ahead of the place the game has them at.</summary>
    internal static float Ahead(CaveHunt hunt) => hunt.Front && hunt.Stage != CaveDenStage.Standing ? HeadAhead : 0;

    private void Bite(Wolf guard, bool kills) {
        world.HurtByWolf(guard.Pos, world.Player, world.Data.WolfBite, kills ? .76f : .25f, canKill: kills);
        world.Play("wolf_bite", world.Player);
    }

    /// <summary>
    /// The wolf backs toward its den with the player's boot or arm in its jaws, standing where its jaws reach that grip
    /// as both are drawn (<see cref="DenDrag"/>) and facing back along the pull.
    /// </summary>
    private void Drag(PlayerState person, Wolf guard, CaveHunt hunt, float left, float metres) {
        if (!float.IsFinite(left)) return;
        float pulled = Math.Min(metres, left);
        hunt.PullDistance += pulled;
        world.Player = OnCrawl(guard.Den, left - pulled);
        // The move is the wolf's, not the player's own, so their window takes it.
        person.Warp++;
        Hold(guard, hunt, Pull(guard.Den, left - pulled));
    }

    /// <summary>Stands a guard holding the acting player, who is pulled along <paramref name="pull"/>, where its jaws reach its grip.</summary>
    private void Hold(Wolf guard, CaveHunt hunt, Vector2 pull) {
        Put(guard, DenDrag.GuardAt(world.Player, pull, hunt.Front, hunt.PullDistance, hunt.Kick, hunt.StageAge), guard.CaveFloor ?? 0);
        guard.Heading = guard.Facing = (-pull).Angle();
    }

    /// <summary>The way along a den's crawl toward the den, at a distance out from it.</summary>
    private static Vector2 Pull(int den, float fromDen) => (OnCrawl(den, Math.Max(0, fromDen - .1f)) - OnCrawl(den, fromDen + .1f)).Normalized();

    /// <summary>How far ahead of a feeding wolf its jaws tear at the body, and how high, in metres.</summary>
    public const float FeedReach = .7f, FeedJawsUp = .18f;

    /// <summary>
    /// The guard and its den's pack still inside feed on a player dragged in: the guard at their head or feet toward the
    /// den, and the others at their sides, each facing the part of the body it tears at.
    /// </summary>
    private void Feed(Wolf guard, int den) {
        var pull = Pull(den, 0);
        var across = new Vector2(pull.Y, -pull.X);
        var body = world.Player;
        guard.Pos = body + pull * .56f;
        guard.Heading = guard.Facing = (-pull).Angle();
        foreach (var (at, jaws) in (ReadOnlySpan<(Vector2, Vector2)>)[(body - across * .52f - pull * .61f, body - pull * 1.04f), (body + across * .53f - pull * .25f, body - pull * .79f)]) {
            int inside = world.S.DenWolves.FindIndex(wolf => wolf.Den == den && !wolf.Guard);
            if (inside < 0) break;
            var wolf = world.S.DenWolves[inside];
            world.S.DenWolves.RemoveAt(inside);
            wolf.Pos = at;
            wolf.CaveFloor = guard.CaveFloor;
            wolf.Heading = wolf.Facing = (jaws - at).Angle();
            wolf.Target = world.S.Actor.Id;
            wolf.Feeding = true;
            world.S.Wolves.Add(wolf);
        }
    }

    /// <summary>The pack wolves feeding on a player in a den go back inside once its guard has gone.</summary>
    private void SendFeedersIn(int den) {
        for (int i = world.S.Wolves.Count - 1; i >= 0; i--)
            if (world.S.Wolves[i] is { Guard: false, Feeding: true, CaveFloor: not null } wolf && wolf.Den == den) world.WolfPatrols.GoInside(wolf, den);
    }

    /// <summary>A guard struck by a torch it can see goes home at once.</summary>
    internal static void Burnt(Wolf guard) {
        if (guard.DenHunt is { Stage: CaveDenStage.Standing } hunt) hunt.Change(CaveDenStage.Retreat);
    }
}
