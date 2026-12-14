using System;
using System.Collections.Generic;
using Godot;
using BitOperations = System.Numerics.BitOperations;

namespace ChopChopMeow;

/// <summary>
/// Valley wolves leave their dens on a schedule set by their deer meals, patrol for prey and head home before dawn.
/// Each den holds its wolves all day: its pack, lying at its back, and its guard, which always stays at the den.
/// A blast that reaches a den brings it down with every wolf inside, and no wolf comes out of it again.
/// </summary>
public sealed class WolfPatrols(World world) {
    /// <summary>The dens along the valley from its inland end, each dug into the range on one side.</summary>
    public static readonly Den[] Dens = { FootDen(17, 1), FootDen(56, -1), FootDen(92, 1), FootDen(166, -1), FootDen(211, 1) };
    private static Den FootDen(float along, int side) => new(Terrain.Point(along, side * (Terrain.HalfWidth(along, side) - 1)), Terrain.Sideways * -side);
    private static int DenMask => (1 << Dens.Length) - 1;
    internal static bool Valid(SaveState state, int day) =>
        (state.DensDestroyed & ~DenMask) == 0 && (state.DensOut & ~DenMask) == 0 &&
        state.ExtraDepartureSlot is >= 0 and <= ExtraDepartures &&
        state.MissedDeerNights >= 0 && state.MissedDeerNights < day &&
        state.LastDeerFeedingNight >= 0 && state.LastDeerFeedingNight <= day;

    /// <summary>Whether a blast has brought a den down.</summary>
    public bool Destroyed(int den) => (world.S.DensDestroyed >> den & 1) != 0;

    /// <summary>The den a wolf goes home to: its own while it stands, else the nearest that does.</summary>
    private int HomeOf(Wolf wolf) => Destroyed(wolf.Den) ? Home(wolf.Pos) : wolf.Den;

    /// <summary>The den a wolf at a place goes home to: the nearest that stands, or the nearest of all once none does.</summary>
    private int Home(Vector2 p) {
        int nearest = -1;
        bool anyStands = world.S.DensDestroyed != DenMask;
        for (int i = 0; i < Dens.Length; i++)
            if ((!anyStands || !Destroyed(i)) && (nearest < 0 || Dens[i].Door.DistanceTo(p) < Dens[nearest].Door.DistanceTo(p))) nearest = i;
        return nearest;
    }

    /// <summary>Where a den's crawl ends at the den, on the cave floor.</summary>
    internal static Vector3 CrawlEnd(int den) {
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        return crawl.At(crawl.Length);
    }

    /// <summary>Metres into a den's crawl, from the passage it leaves, that the rock fall lies once the den is down.</summary>
    internal const float CrawlFall = 1.5f;
    /// <summary>How near the middle of the fall a player in the crawl can come.</summary>
    internal const float FallKeep = .45f + CaveMap.BodyRadius;

    /// <summary>The fallen den whose crawl a place on the cave floor lies in, at its rock fall or past it, or -1.</summary>
    internal int Buries(CaveSpot spot) {
        for (int i = 0; i < Dens.Length; i++)
            if (Destroyed(i) && spot.Tunnel == ValleyCaves.DenCrawls[i] && spot.Metres > CrawlFall - FallKeep) return i;
        return -1;
    }

    /// <summary>
    /// A blast brings down each standing den it reaches: at its mouth above ground, or at the end of its crawl below.
    /// Its crawl falls in: its wolf is buried there, in the den or out of it, and whoever the blast left alive in the
    /// crawl is put out at the fall. Returns whether any den came down.
    /// </summary>
    internal bool Blast(Vector2 at, float? caveFloor) {
        int before = world.S.DensDestroyed;
        for (int i = 0; i < Dens.Length; i++) {
            if (Destroyed(i)) continue;
            var end = CrawlEnd(i);
            bool reached = caveFloor is float floor ? Math.Abs(floor - end.Y) <= Explosives.BlastRadius && at.DistanceTo(ValleyCaves.Ground(end)) <= Explosives.BlastRadius
                : at.DistanceTo(Dens[i].Mouth) <= Explosives.BlastRadius;
            if (!reached) continue;
            world.S.DensDestroyed |= 1 << i;
            var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[i]];
            world.S.DenWolves.RemoveAll(wolf => wolf.Den == i);
            world.S.Wolves.RemoveAll(wolf => wolf.Den == i && wolf.CaveFloor is float level && ValleyCaves.Map.Spot(wolf.Pos, level, out var spot) && Buries(spot) == i);
            foreach (var player in world.S.Players) {
                if (player.CaveFloor is not float level || !ValleyCaves.Map.Spot(player.Pos, level, out var spot) || Buries(spot) != i) continue;
                var outside = crawl.At(CrawlFall - FallKeep);
                (player.Pos, player.CaveFloor) = (ValleyCaves.Ground(outside), outside.Y);
            }
        }
        return world.S.DensDestroyed != before;
    }
    private readonly Random wolfRandom = new(1913);
    /// <summary>A wolf hunting nobody walks its patrol at this share of its trot.</summary>
    internal const float PatrolPace = .5f;
    /// <summary>From an hour before dawn every wolf gives up and heads back to the nearest den.</summary>
    public bool WolvesRetreat => world.DayPhase >= world.Data.WolfRetreatStarts;
    /// <summary>The day of the latest valley night when a wolf actually ate deer meat, or zero if none has.</summary>
    public int LastDeerFeedingNight => world.S.LastDeerFeedingNight;

    private const int OpeningMinutesAfterDawn = (23 - 6) * 60;
    private const int MinutesEarlierPerMiss = 15;
    private const float LastDepartureLead = 1f / GameData.MinutesPerDay;
    private const int ExtraDepartures = 8;

    /// <summary>The first departure due today, as a fraction of the day since dawn.</summary>
    public float OpeningPhase => Math.Max(0, OpeningMinutesAfterDawn - (long)world.S.MissedDeerNights * MinutesEarlierPerMiss) / (float)GameData.MinutesPerDay;
    /// <summary>Whether wolves are due to have left the dens this day.</summary>
    internal bool HasOpened => world.DayPhase >= OpeningPhase;

    /// <summary>Reviews the night that ended and clears its outdoor patrols before the new day's schedule begins.</summary>
    internal void AtDawn(int previousDay) {
        var s = world.S;
        int elapsedNights = world.Day - previousDay;
        s.MissedDeerNights = LastDeerFeedingNight == previousDay ? elapsedNights - 1 : s.MissedDeerNights + elapsedNights;
        InsideForTheDay();
        s.DensOut = s.ExtraDepartureSlot = 0;
        s.Howled = false;
    }

    /// <summary>Suppresses new departures today when a check or showcase has placed its own wolves.</summary>
    internal void KeepDensShut() {
        world.S.DensOut = DenMask;
        world.S.ExtraDepartureSlot = ExtraDepartures;
    }
    /// <summary>Whether a point lies within a den's outcrop: a mine's outcrop at the den's smaller size.</summary>
    public static bool InOutcrop(Vector2 p, float margin = 0) {
        foreach (var den in Dens) if (Mines.OutcropCovers((p - den.Spot) / Den.Scale, den.Face, margin / Den.Scale)) return true;
        return false;
    }
    public static bool NearDen(Vector2 p, float distance) {
        foreach (var den in Dens) if (den.Door.DistanceTo(p) < distance) return true;
        return false;
    }
    /// <summary>Whether a place is within a distance of the door of a den that still stands, which its wolves need clear.</summary>
    public bool NearStandingDen(Vector2 p, float distance) {
        for (int i = 0; i < Dens.Length; i++) if (!Destroyed(i) && Dens[i].Door.DistanceTo(p) < distance) return true;
        return false;
    }

    /// <summary>
    /// Lets due wolves out of unwatched dens and moves every wolf that hunts nobody.
    /// </summary>
    internal void TickDens(float dt) {
        var (s, data) = (world.S, world.Data);
        float phase = world.DayPhase, opening = OpeningPhase;
        if (phase >= opening && phase < data.WolfRetreatStarts) {
            float lastDeparture = data.WolfRetreatStarts - LastDepartureLead;
            LetOutDueWolves(Math.Min(1, (phase - opening) / (lastDeparture - opening)));
        }
        for (int i = s.Wolves.Count - 1; i >= 0; i--) {
            var wolf = s.Wolves[i];
            // A guard out after a player in the caves is its den's to move; one out in the valley goes home once it has lost them.
            if (wolf.CaveFloor != null) continue;
            if (WolvesRetreat && wolf.Mode != WolfMode.Home || wolf.Guard && wolf.Target == 0 && wolf.Mode != WolfMode.Home) GoHome(wolf);
            if (wolf.Target != 0 && wolf.Mode == WolfMode.EatDeer) world.WolfDeer.CheckGuard(wolf);
            // A wolf by a blow that has just landed holds still for a moment, as it is drawn: its tick is that much shorter.
            float own = dt - world.HitStopLeft(wolf.Pos);
            if (wolf.Target != 0 || wolf.Jump != null || own <= 0) continue;
            if (wolf.DoorCheck != DoorCheckStage.None) { world.DoorCheck.Tick(wolf, own); continue; }
            if (world.WolfHunt.RecoverFromHit(wolf, own)) continue;
            if (world.DoorCheck.WalkOut(wolf, own)) continue;
            float step = own * (wolf.Aggressive ? world.WolfHunt.RunSpeed : data.WolfTrot) * world.WadingPace(wolf.Pos);
            var from = wolf.Pos;
            switch (wolf.Mode) {
                case WolfMode.Patrol:
                    Wander(wolf, wolf.Aggressive ? step : step * PatrolPace);
                    LookForPrey(wolf, wolf.Pos - from);
                    break;
                case WolfMode.Called:
                    // A called wolf still noses the air on the way, so it does not run past a player or a cabin with someone inside.
                    if (!world.Travel(wolf, wolf.Call, step, step) || wolf.Pos.DistanceTo(wolf.Call) < 2) Patrol(wolf, wolf.Heading);
                    LookForPrey(wolf, wolf.Pos - from);
                    break;
                case WolfMode.Geologist:
                    if (Smell(wolf, data.SmellRadius, wolf.Pos - from)) break;
                    if (world.GeologicalSurveys.Outside is Worker geologist && CanHunt(wolf, geologist))
                        HuntGeologist(wolf, geologist, own);
                    else Patrol(wolf, wolf.Heading);
                    break;
                case WolfMode.Eat:
                    // An eating wolf watches for the living only as far as it sees.
                    world.WolfMeals.Tick(wolf, step);
                    break;
                case WolfMode.HuntDeer:
                    if (WolfSnap.InAir(wolf) || !Smell(wolf, data.WolfSightRange) && !world.DoorCheck.Smell(wolf)) world.WolfDeer.Hunt(wolf, own);
                    break;
                case WolfMode.EatDeer:
                    world.WolfDeer.ApproachCarcass(wolf, step);
                    break;
                case WolfMode.Home:
                    int home = HomeOf(wolf);
                    world.Travel(wolf, Dens[home].Door, step, step);
                    if (wolf.Pos.DistanceTo(Dens[home].Door) < 1) GoInside(wolf, home);
                    break;
            }
        }
        world.WolfMeals.Eat(dt);
        world.WolfDeer.Eat(dt);
    }

    /// <summary>The first departures belong to the individual dens, followed by available pack wolves from randomly picked dens.</summary>
    private void LetOutDueWolves(float portion) {
        var (s, data) = (world.S, world.Data);
        int standing = DenMask & ~s.DensDestroyed;
        if (standing == 0) return;
        // A den that already sent out wolves keeps its slot if it falls during patrols.
        int scheduled = standing | s.DensOut;
        int dens = BitOperations.PopCount((uint)scheduled);
        int extras = CountExtraDepartures(standing);
        int slot = (int)(portion * (dens + extras - 1));
        int dueDen = 0;
        for (int i = 0; i < Dens.Length && dueDen <= slot; i++) {
            if ((scheduled & 1 << i) == 0) continue;
            dueDen++;
            if ((s.DensOut & 1 << i) != 0 || !world.Unseen(Dens[i].Door)) continue;
            s.DensOut |= 1 << i;
            Refill(i);
            // Each wolf of a den sets off its own way.
            float heading = (float)wolfRandom.NextDouble() * MathF.Tau;
            for (int n = 0; n < data.WolvesPerDen; n++) LetOut(i, heading + n * MathF.Tau / data.WolvesPerDen);
        }
        int extra = slot - dens + 1;
        if (s.ExtraDepartureSlot < extra && RandomUnseenDen() is int den) {
            s.ExtraDepartureSlot = extra;
            LetOut(den, (float)wolfRandom.NextDouble() * MathF.Tau);
        }
    }

    /// <summary>Counts used extra departures and the pack wolves still available after each den's own departure.</summary>
    private int CountExtraDepartures(int standing) {
        var (s, data) = (world.S, world.Data);
        int extra = s.ExtraDepartureSlot;
        for (int den = 0; den < Dens.Length; den++) {
            int bit = 1 << den;
            if ((standing & bit) == 0) continue;
            var (inside, pack, guarded) = DenPopulation(den);
            if ((s.DensOut & bit) == 0) {
                if (guarded && pack < PackPerDen) inside++;
                inside -= data.WolvesPerDen;
            }
            extra += Math.Max(0, inside);
        }
        return Math.Min(ExtraDepartures, extra);
    }

    private void LookForPrey(Wolf wolf, Vector2 went) {
        if (Smell(wolf, world.Data.SmellRadius, went)) return;
        if (world.GeologicalSurveys.Outside is Worker geologist && CanHunt(wolf, geologist)) {
            Patrol(wolf, wolf.Heading);
            wolf.Mode = WolfMode.Geologist;
        } else if (!world.DoorCheck.Smell(wolf) && !world.WolfMeals.Find(wolf) && wolf.Tried.Count == 0 && wolf.Shunned.Count == 0)
            world.WolfDeer.Find(wolf);
    }

    private bool CanHunt(Wolf wolf, Worker geologist) =>
        wolf.Pos.DistanceSquaredTo(geologist.Pos) <= world.Data.SmellRadius * world.Data.SmellRadius
        && !world.FireDeters(wolf, geologist.Pos);

    private void HuntGeologist(Wolf wolf, Worker geologist, float dt) {
        wolf.Heading = (geologist.Pos - wolf.Pos).Angle();
        wolf.Attack = Math.Max(0, wolf.Attack - dt);
        wolf.Galloping = wolf.Pos.DistanceSquaredTo(geologist.Pos) > WolfSnap.JawsAhead * WolfSnap.JawsAhead;
        if (wolf.Galloping) {
            float step = dt * world.WolfHunt.RunSpeed * world.WadingPace(wolf.Pos);
            world.Travel(wolf, geologist.Pos, step, step);
        } else if (wolf.Attack <= 0) {
            wolf.Attack = WolfSnap.Windup + WolfSnap.Flight + WolfSnap.Rest;
            world.Play("wolf_bite", wolf.Pos);
            world.DamageWorker(geologist, world.Data.WolfBite, wolf.Pos, blood: true, Wound.None);
        }
    }
    /// <summary>Wolves of a den's pack, not counting its guard: how many it is brought back up to night by night.</summary>
    public const int PackPerDen = 2;

    /// <summary>Fills each standing den of a new world: its pack lying at its back, and its guard.</summary>
    internal void Stock() {
        for (int den = 0; den < Dens.Length; den++) {
            if (Destroyed(den)) continue;
            Bear(den, guard: true);
            for (int n = 0; n < PackPerDen; n++) Bear(den, guard: false);
        }
    }

    /// <summary>A den's nightly new wolf, at its first scheduled departure: a guard if its own was killed, else one more of its pack up to its full number.</summary>
    private void Refill(int den) {
        var (_, pack, guarded) = DenPopulation(den);
        if (!guarded) Bear(den, guard: true);
        else if (pack < PackPerDen) Bear(den, guard: false);
    }

    private (int Inside, int Pack, bool Guarded) DenPopulation(int den) {
        int inside = 0, outside = 0;
        bool guarded = false;
        foreach (var wolf in world.S.DenWolves) {
            if (wolf.Den != den) continue;
            if (wolf.Guard) guarded = true; else inside++;
        }
        foreach (var wolf in world.S.Wolves) {
            if (wolf.Den != den) continue;
            if (wolf.Guard) guarded = true; else outside++;
        }
        return (inside, inside + outside, guarded);
    }

    /// <summary>A new wolf inside a den, at full health.</summary>
    private void Bear(int den, bool guard) {
        var wolf = new Wolf { Den = den, Guard = guard, Health = world.Data.WolfHealth };
        LayDown(wolf, den);
        world.S.DenWolves.Add(wolf);
    }

    /// <summary>
    /// Puts a wolf inside its den: a guard at the den's end of its crawl, facing out along it, and one of its pack lying
    /// at the back beside the others.
    /// </summary>
    private void LayDown(Wolf wolf, int den) {
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        var end = crawl.At(crawl.Length);
        var inward = (ValleyCaves.Ground(end) - ValleyCaves.Ground(crawl.At(crawl.Length - 1))).Normalized();
        int lying = 0;
        foreach (var other in world.S.DenWolves) if (other.Den == den && !other.Guard) lying++;
        var spot = wolf.Guard ? ValleyCaves.Ground(end)
            : ValleyCaves.Ground(end) + inward * (LyingFrom + LyingApart * lying) + inward.Orthogonal() * (lying % 2 == 0 ? -LyingAside : LyingAside);
        wolf.Den = den;
        wolf.Pos = spot;
        wolf.CaveFloor = end.Y;
        wolf.Heading = wolf.Facing = (wolf.Guard ? -inward : inward).Angle();
        Calm(wolf);
        wolf.Mode = WolfMode.Patrol;
        wolf.Jump = null;
        wolf.DenHunt = null;
    }
    /// <summary>
    /// How far behind a den's end of its crawl the first of its pack lies, how much further each next one does, and how
    /// far to one side or the other, in metres.
    /// </summary>
    private const float LyingFrom = .9f, LyingApart = .55f, LyingAside = .2f;

    /// <summary>A wolf that has come home goes into the den, or, at a den a blast brought down, is gone.</summary>
    internal void GoInside(Wolf wolf, int den) {
        world.S.Wolves.Remove(wolf);
        if (Destroyed(den)) return;
        LayDown(wolf, den);
        world.S.DenWolves.Add(wolf);
    }

    /// <summary>
    /// By day, every wolf out in the valley is back in its den, its nearest for one of a pack; only a den's guard still
    /// after a player it chased out of the caves stays out.
    /// </summary>
    internal void InsideForTheDay() {
        for (int i = world.S.Wolves.Count - 1; i >= 0; i--)
            if (world.S.Wolves[i] is { CaveFloor: null } wolf && !(wolf.Guard && wolf.Target != 0)) GoInside(wolf, HomeOf(wolf));
    }

    /// <summary>
    /// The wolves in the valley that hunted a player who is up again elsewhere are back in their dens at once; those in
    /// the caves are their den's to send home.
    /// </summary>
    internal void SendHome(int player) {
        for (int i = world.S.Wolves.Count - 1; i >= 0; i--)
            if (world.S.Wolves[i] is { CaveFloor: null } wolf && wolf.Target == player) GoInside(wolf, HomeOf(wolf));
    }

    /// <summary>Whether any wolf is out in the valley, including a guard that chased a player out of the caves.</summary>
    internal bool AnyOut() {
        foreach (var wolf in world.S.Wolves) if (wolf.CaveFloor == null) return true;
        return false;
    }

    /// <summary>One of a den's pack still inside comes out of its door and sets off on a heading; none does from a den with none inside.</summary>
    private void LetOut(int den, float heading) {
        int inside = world.S.DenWolves.FindIndex(wolf => wolf.Den == den && !wolf.Guard);
        if (inside < 0) return;
        var wolf = world.S.DenWolves[inside];
        world.S.DenWolves.RemoveAt(inside);
        wolf.CaveFloor = null;
        wolf.Pos = Dens[den].Door;
        wolf.Heading = wolf.Facing = heading;
        world.S.Wolves.Add(wolf);
    }

    /// <summary>Whether a den has one of its pack inside to let out.</summary>
    private bool PackInside(int den) {
        foreach (var wolf in world.S.DenWolves) if (wolf.Den == den && !wolf.Guard) return true;
        return false;
    }

    /// <summary>One of the standing dens with one of its pack inside whose door no player sees, each as likely as the next, or null when there is none.</summary>
    private int? RandomUnseenDen() {
        int? pick = null; int unseen = 0;
        for (int i = 0; i < Dens.Length; i++) if (!Destroyed(i) && PackInside(i) && world.Unseen(Dens[i].Door) && wolfRandom.Next(++unseen) == 0) pick = i;
        return pick;
    }
    /// <summary>
    /// Walks a patrolling wolf on its heading; ground ahead nobody can stand on, a ledge too tall or deep for it, or
    /// firelight, turns it a new random way it can take.
    /// A wolf already in firelight, such as one let out of a den beside a camp, may walk on to get out of it.
    /// </summary>
    private void Wander(Wolf wolf, float step) {
        bool lit = world.Protected(wolf.Pos);
        var ahead = wolf.Pos + Vector2.Right.Rotated(wolf.Heading) * step;
        for (int tries = 0; !Open(ahead) && tries < 12; tries++) {
            wolf.Heading = (float)wolfRandom.NextDouble() * MathF.Tau;
            ahead = wolf.Pos + Vector2.Right.Rotated(wolf.Heading) * step;
        }
        if (Open(ahead)) wolf.Pos = ahead;

        // Ground ahead it can stand on and get to, past any ledge too tall or deep for it.
        bool Open(Vector2 p) => Roams(p, lit) && world.WolfJumps.WayOpen(wolf.Pos, p);
    }
    private bool Roams(Vector2 p, bool lit) => world.CanStand(p) && (lit || !world.Protected(p));
    /// <summary>Sends a wolf back to patrolling on a heading, hunting nobody.</summary>
    internal static void Patrol(Wolf wolf, float heading) {
        Calm(wolf); wolf.Mode = WolfMode.Patrol; wolf.Heading = heading;
    }
    /// <summary>Calls a wolf off whatever it is doing and sends it to the nearest den.</summary>
    internal static void GoHome(Wolf wolf) {
        Calm(wolf); wolf.Mode = WolfMode.Home;
    }
    /// <summary>Clears everything a wolf was doing to the player it hunted.</summary>
    private static void Calm(Wolf wolf) {
        wolf.Target = wolf.Round = 0; wolf.Follow = FollowStage.None;
        wolf.Howl = wolf.HowlIn = wolf.Flee = wolf.Stagger = 0; wolf.Galloping = false;
        wolf.Leap = wolf.Snap = wolf.Recover = wolf.Skid = wolf.Attack = 0;
        wolf.Threaten = wolf.Circle = 0; WolfCounter.Clear(wolf);
        wolf.Feeding = wolf.Pinning = wolf.Tugging = wolf.Growled = wolf.Sprinted = false; wolf.LungeFrom = Vector2.Zero; wolf.Route.Clear();
        wolf.Meal = wolf.FeedSpot = 0;
        wolf.DeerId = wolf.DeerSeat = 0;
        wolf.LetGoOfArm(); wolf.EndDoorCheck();
    }
    /// <summary>
    /// A wolf that smells a player out in the open <paramref name="within"/> metres takes them as its prey, dropping whatever it did at a
    /// cabin's door; returns whether it did.
    /// One that finds them out of its sight first turns to them from the way it <paramref name="went"/>, then howls before it goes after them.
    /// It leaves alone each player it ran from, until it has been out of smell range of that one.
    /// It leaves alone a pinned player with no spot left round them to feed at.
    /// </summary>
    internal bool Smell(Wolf wolf, float within, Vector2 went = default) {
        var (s, data) = (world.S, world.Data);
        for (int i = wolf.Shunned.Count - 1; i >= 0; i--)
            if (!InSmell(wolf, wolf.Shunned[i])) wolf.Shunned.RemoveAt(i);
        PlayerState? prey = null;
        foreach (var p in s.Players)
            if (p.RespawnIn <= 0 && p.CaveFloor == null && !Doorways.Indoors(p) && !wolf.Shunned.Contains(p.Id) && p.Pos.DistanceTo(wolf.Pos) <= within && (prey == null || p.Pos.DistanceTo(wolf.Pos) < prey.Pos.DistanceTo(wolf.Pos))
                && (!p.Mauled || world.WolfFeeding.RoomAt(wolf, p))) prey = p;
        if (prey == null) return false;
        Patrol(wolf, wolf.Heading);
        wolf.Target = prey.Id;
        if (prey.Pos.DistanceTo(wolf.Pos) <= data.WolfSightRange) return true;
        // A wolf that stood still turns as far as one facing away.
        float turn = went == Vector2.Zero ? MathF.PI : Math.Abs(went.AngleTo(prey.Pos - wolf.Pos));
        wolf.HowlIn = HowlTurnSeconds * MathF.Sqrt(turn / MathF.PI);
        if (wolf.HowlIn == 0) Howl(wolf);
        return true;
    }
    /// <summary>Whether the player with an id is still in the game and within smell range of a wolf.</summary>
    private bool InSmell(Wolf wolf, int player) => world.PlayerById(player) is { } p && p.Pos.DistanceTo(wolf.Pos) <= world.Data.SmellRadius;
    /// <summary>
    /// Seconds a wolf takes to turn half a turn where it stands, to face a player it smelled before it howls.
    /// A smaller turn takes the square root of its share of that: a wolf's body comes round fast at first and settles slowly.
    /// </summary>
    public const float HowlTurnSeconds = 1.3f;

    /// <summary>
    /// A wolf that has turned to the player it smelled howls, which calls every patrolling wolf within <see cref="GameData.HowlRadius"/> to where it stands.
    /// The night's first howl is a lone wolf; every later one sounds like the pack answering.
    /// The wolf holds its howl as long as the recording plays.
    /// </summary>
    internal void Howl(Wolf wolf) {
        var (s, data) = (world.S, world.Data);
        bool answer = s.Howled;
        wolf.HowlIn = 0; wolf.Howl = wolf.HowlLength = answer ? data.PackHowlSeconds : data.LoneHowlSeconds;
        world.Play(answer ? "wolf_howl_group" : "wolf_howl", wolf.Pos);
        s.Howled = true;
        foreach (var other in s.Wolves) {
            if (other.Target != 0 || other.Mode is WolfMode.Home or WolfMode.EatDeer || other.Pos.DistanceTo(wolf.Pos) > data.HowlRadius) continue;
            if (other.Mode == WolfMode.HuntDeer) {
                if (WolfSnap.InAir(other)) continue;
                Patrol(other, other.Heading);
            }
            other.Mode = WolfMode.Called; other.Call = wolf.Pos; other.Route.Clear();
        }
    }
}
