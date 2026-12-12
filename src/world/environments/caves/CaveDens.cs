using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The wolves of the dens the caves reach, in <paramref name="world"/>.
/// A player crawling toward a den hears growls from it, and nearer still a wolf comes out after them: it bites, and
/// drags a badly hurt player back into the den, by the leg when they have their back to it and by the arm when they face it.
/// Kicks at a wolf behind them and punches at one in front drive it back, and out of the crawl it fights a player on their feet.
/// </summary>
public sealed class CaveDens(World world) {
    /// <summary>Metres of crawl left to a den at which its wolf starts growling, and at which it comes out.</summary>
    public const float GrowlDistance = 6, ChaseDistance = 4;
    public const float KickSeconds = .55f, BiteSeconds = .52f;
    public const int KicksToRepel = 4;
    private const float BiteReach = 1.22f, KickReach = 1.48f, KickLands = .18f;
    /// <summary>
    /// Metres a player on hands and knees has their head ahead of the place the game has them at.
    /// A wolf in front of them keeps that much further off than one at their heels.
    /// </summary>
    public const float HeadAhead = .6f;
    /// <summary>Metres a second the wolf gives ground to a player who crawls or turns into it.</summary>
    private const float BackOffSpeed = .8f;
    /// <summary>Metres a second the wolf comes down the crawl, drags a player, hauls them the last of the way in and goes back.</summary>
    private const float ChaseSpeed = 2.5f, PullSpeed = .67f, DragSpeed = 1.7f, RetreatSpeed = 2.2f;
    private const float GrowlSeconds = 3, StaggerSeconds = .4f;
    /// <summary>Metres from a player on their feet at which the wolf stops, and at which its bite lands.</summary>
    private const float StandOff = .92f, StandingBite = 1.06f;

    private static CaveMap Map => ValleyCaves.Map;
    // Stands in for a wolf of the valley when a weapon's swing is tested against the den wolf.
    private readonly Wolf struck = new();

    /// <summary>The den wolf after the acting player, or null.</summary>
    public CaveHunt? Hunt => world.S.Actor.CaveHunt;

    private static CaveTunnel Crawl(int den) => Map.Tunnels[ValleyCaves.DenCrawls[den]];

    /// <summary>Metres of a den's crawl between a spot and the den, or infinity for a spot off that crawl.</summary>
    internal static float FromDen(int den, CaveSpot spot) =>
        spot.Tunnel == ValleyCaves.DenCrawls[den] ? Crawl(den).Length - spot.Metres : float.PositiveInfinity;

    /// <summary>A point on the floor of a den's crawl, a distance out from the den.</summary>
    private static Vector2 OnCrawl(int den, float fromDen) => ValleyCaves.Ground(Crawl(den).At(Crawl(den).Length - fromDen));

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

    /// <summary>Takes the den wolves a moment on for the acting player, who stands at a spot in the caves.</summary>
    internal void Tick(float dt, CaveSpot spot) {
        var person = world.S.Actor;
        if (person.CaveHunt is not { } hunt) {
            for (int den = 0; den < WolfPatrols.Dens.Length && person.CaveHunt == null; den++)
                if (!world.WolfPatrols.Destroyed(den) && FromDen(den, spot) <= GrowlDistance)
                    person.CaveHunt = new CaveHunt { Den = den, Health = world.Data.WolfHealth, Wolf = OnCrawl(den, 0) };
            if (person.CaveHunt is not { } started) return;
            hunt = started;
        }
        hunt.StageAge += dt;
        if (hunt.KickTime == 0 && hunt.Stage is CaveDenStage.Approach or CaveDenStage.Chase or CaveDenStage.Bite)
            hunt.Front = world.Caves.Heading.Dot(hunt.Wolf - world.Player) > 0;
        float left = FromDen(hunt.Den, spot);
        bool crawling = spot.Stance == CaveStance.Crawling && float.IsFinite(left);
        // Its reach is measured from the end of the player that is toward it.
        float gap = hunt.Wolf.DistanceTo(world.Player) - Ahead(hunt);
        hunt.BiteTime = Math.Max(0, hunt.BiteTime - dt);
        if (hunt.KickTime > 0) {
            float before = hunt.KickTime;
            hunt.KickTime += dt;
            if (before < KickLands && hunt.KickTime >= KickLands && gap <= KickReach) {
                hunt.Kicks++;
                float health = hunt.Health;
                hunt.Health -= world.Data.WolfHealth / 5;
                world.ReportCombatImpact(CombatantKind.DenWolf, hunt.Den, hunt.Wolf, .28f, person.CaveFloor,
                    world.Player, health, hunt.Health, canKill: false);
                hunt.Stagger = StaggerSeconds;
                world.Play("wolf_hit", hunt.Wolf);
                // A punch with a lit torch in the fist is fire in its face: it goes home at once, as from a torch swung at it.
                if (hunt.Kicks >= KicksToRepel || hunt.Front && world.TorchLit) { hunt.Change(CaveDenStage.Retreat); world.Say("The wolf retreats into its den."); } else if (hunt.Stage != CaveDenStage.Pull) hunt.Change(CaveDenStage.Chase);
                else hunt.BiteTime = Math.Max(.5f, hunt.BiteTime);
            }
            if (hunt.KickTime >= KickSeconds) hunt.KickTime = 0;
        }
        if (hunt.Stagger > 0) { hunt.Stagger = Math.Max(0, hunt.Stagger - dt); return; }
        // Out of the crawl the player is on their feet, and so the fight is.
        if (!crawling && hunt.Stage is CaveDenStage.Chase or CaveDenStage.Bite) hunt.Change(CaveDenStage.Standing);
        if (crawling && hunt.Stage == CaveDenStage.Standing) hunt.Change(CaveDenStage.Chase);
        switch (hunt.Stage) {
            case CaveDenStage.Approach:
                if (left > GrowlDistance) { person.CaveHunt = null; break; }
                if ((hunt.WarningTime -= dt) <= 0) { world.Play("wolf_growl_distance", hunt.Wolf); hunt.WarningTime = GrowlSeconds; }
                if (left <= ChaseDistance) { hunt.Change(CaveDenStage.Chase); world.Play("wolf_growl_approaching", hunt.Wolf); }
                break;
            case CaveDenStage.Chase:
                float wolfLeft = Crawl(hunt.Den).Length - (Map.Spot(hunt.Wolf, spot.Floor, out var wolfSpot) && float.IsFinite(FromDen(hunt.Den, wolfSpot)) ? wolfSpot.Metres : Crawl(hunt.Den).Length);
                float keeps = Math.Max(0, left - BiteReach - Ahead(hunt));
                hunt.Wolf = OnCrawl(hunt.Den, Mathf.MoveToward(wolfLeft, keeps, (keeps > wolfLeft ? ChaseSpeed : BackOffSpeed) * dt));
                if (gap <= BiteReach + .04f && hunt.BiteTime == 0) hunt.Change(CaveDenStage.Bite);
                break;
            case CaveDenStage.Bite:
                if (hunt.StageAge < BiteSeconds) break;
                if (gap <= BiteReach + .2f) Bite(hunt, kills: false);
                if (person.Health < World.TakedownHealth) {
                    hunt.Change(CaveDenStage.Pull);
                    hunt.BiteTime = 1;
                    world.Play("tug_scream", world.Player);
                } else { hunt.Change(CaveDenStage.Chase); hunt.BiteTime = .72f; }
                break;
            case CaveDenStage.Pull:
                Drag(person, hunt, left, PullSpeed * dt);
                if (hunt.BiteTime <= 0) { Bite(hunt, kills: false); hunt.BiteTime = 1; }
                // With one bite left in them, or at the den, the wolf has them.
                if (person.Health <= world.Data.WolfBite || left < .5f) hunt.Change(CaveDenStage.DragIn);
                break;
            case CaveDenStage.DragIn:
                Drag(person, hunt, left, DragSpeed * dt);
                if (left < .1f) {
                    hunt.Change(CaveDenStage.Feeding);
                    world.Play("wolf_bite", world.Player);
                    world.S.Mauled = true;
                    world.HurtByWolf(hunt.Wolf, world.Player, person.Health, .25f);
                }
                break;
            case CaveDenStage.Standing:
                var toward = (world.Player - hunt.Wolf).Normalized();
                if (gap > StandOff) hunt.Wolf = Map.Slide(hunt.Wolf, spot.Floor, toward * Math.Min(gap - StandOff, world.WolfHunt.RunSpeed * dt), out _);
                if (gap <= StandingBite && hunt.BiteTime <= 0) { Bite(hunt, kills: true); hunt.BiteTime = .97f; }
                break;
            case CaveDenStage.Retreat:
                var den = OnCrawl(hunt.Den, 0);
                float home = hunt.Wolf.DistanceTo(den);
                if (home <= .05f) { hunt.Change(CaveDenStage.Home); break; }
                // In the crawl it backs down the middle; from outside it heads for the crawl's mouth first.
                var goal = Map.Spot(hunt.Wolf, spot.Floor, out var at) && float.IsFinite(FromDen(hunt.Den, at))
                    ? OnCrawl(hunt.Den, Math.Max(0, FromDen(hunt.Den, at) - RetreatSpeed * dt)) : OnCrawl(hunt.Den, Crawl(hunt.Den).Length);
                var step = goal - hunt.Wolf;
                hunt.Wolf = step.Length() <= RetreatSpeed * dt ? goal : Map.Slide(hunt.Wolf, spot.Floor, step.Normalized() * RetreatSpeed * dt, out _);
                break;
            case CaveDenStage.Home:
                if (left > GrowlDistance) person.CaveHunt = null;
                break;
        }
    }

    /// <summary>Metres the end of a player toward the wolf is ahead of the place the game has them at.</summary>
    internal static float Ahead(CaveHunt hunt) => hunt.Front && hunt.Stage != CaveDenStage.Standing ? HeadAhead : 0;

    private void Bite(CaveHunt hunt, bool kills) {
        world.HurtByWolf(hunt.Wolf, world.Player, world.Data.WolfBite, kills ? .76f : .25f, canKill: kills);
        world.Play("wolf_bite", world.Player);
    }

    /// <summary>The wolf backs toward its den with the player's boot or arm in its jaws.</summary>
    private void Drag(PlayerState person, CaveHunt hunt, float left, float metres) {
        if (!float.IsFinite(left)) return;
        float pulled = Math.Min(metres, left);
        hunt.PullDistance += pulled;
        world.Player = OnCrawl(hunt.Den, left - pulled);
        hunt.Wolf = OnCrawl(hunt.Den, Math.Max(0, left - pulled - BiteReach - Ahead(hunt)));
        // The move is the wolf's, not the player's own, so their window takes it.
        person.Warp++;
    }

    /// <summary>The den's wolf falls as a valley wolf does and leaves its carcass on the cave floor.</summary>
    private void Falls(CaveHunt hunt, Wound wound, float? floor) {
        var carcass = world.Add(ThingKind.WolfCorpse, hunt.Wolf, World.WolfMeat);
        carcass.Wound = wound;
        world.Caves.Rest(carcass, floor);
        world.S.Actor.CaveHunt = null;
        world.Say(World.WolfFalls);
    }

    /// <summary>Pellets of the acting player's shot hit the wolf that fights them on their feet.</summary>
    internal void Shot(CaveHunt hunt, float damage, Wound wound) => Hurt(hunt, damage, "wolf_hit", wound);

    /// <summary>Hurts a den wolf that was close to the blast, even if it was hunting a different player.</summary>
    internal void HitByBlast(PlayerState hunted, CaveHunt hunt, Vector2 from, float floor, float damage) {
        using var acting = world.ActAs(hunted);
        Hurt(hunt, damage, "wolf_hit", from: from, floor: floor);
    }

    /// <summary>The wolf takes a blow, reels, and falls if that was its last; tells whether it still stands.</summary>
    private bool Hurt(CaveHunt hunt, float damage, string sound, Wound wound = Wound.None, Vector2? from = null, float? floor = null) {
        float health = hunt.Health;
        hunt.Health -= damage;
        world.ReportCombatImpact(CombatantKind.DenWolf, hunt.Den, hunt.Wolf, .48f, floor ?? world.S.Actor.CaveFloor,
            from ?? world.Player, health, hunt.Health, wound: wound);
        hunt.Stagger = StaggerSeconds;
        world.Play(sound, hunt.Wolf);
        if (hunt.Health <= 0) Falls(hunt, wound, floor);
        return hunt.Health > 0;
    }

    /// <summary>A swing of the acting player's weapon against the wolf that fights them on their feet.</summary>
    internal void Struck(Swing swing, SwingShape shape, WeaponSwing? weapon, float elapsed) {
        if (Hunt is not { Stage: CaveDenStage.Standing } hunt || world.S.Actor.SwingHits.Contains(struck) || hunt.Wolf.DistanceTo(world.Player) > 2) return;
        struck.Pos = hunt.Wolf;
        struck.SnapTo = world.Player;
        bool lands = weapon == null ? Swings.Touches(shape, world.Player, swing.Aim, struck)
            : weapon.TouchesDuring(world.Player, swing.Aim, struck, swing.Elapsed, elapsed, bent: world.Caves.Stance == CaveStance.Bent);
        if (!lands) return;
        // One swing hits once.
        world.S.Actor.SwingHits.Add(struck);
        if (Hurt(hunt, swing.Damage, weapon?.IsBucket == true ? "bucket_hit" : "wolf_hit") && swing.Action == ActorAction.TorchSwing) hunt.Change(CaveDenStage.Retreat);
    }
}
