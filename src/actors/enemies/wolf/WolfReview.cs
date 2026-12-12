using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Developer review fixture for <c>--wolf-scene</c>: wolves by a cabin at dusk, moved by a script and run by the game's own
/// rules, for a look at how they turn on a patrol, turn to a player they smell and howl, feed on one they brought down,
/// eat a worker's body left by a fight, follow one who waved a torch at them, charge through a campfire as a pack, fight one with an axe,
/// bite at one who weaves, steps aside or runs straight, and come at one who cannot be hurt, by daylight.
/// </summary>
public sealed partial class WolfReview : Node {
    /// <summary>The scenes <c>--wolf-scene</c> takes.</summary>
    public static readonly string[] Scenes = { "patrol", "howl", "feast", "body", "follow", "campfire", "rout", "stand", "fight", "weave", "dodge", "flee", "meet", "practice", "circle", "hits" };
    public World World = null!;
    public WorldView View = null!;
    public Thing Cabin = null!;
    public string Scene = "";
    private (float At, Action Do)[] script = Array.Empty<(float, Action)>();
    private int next;
    private float time;
    /// <summary>The wolf the player walks at, and how near to it they stop; no wolf while they stand.</summary>
    private Wolf? walkAt;
    private float walkUntil;

    public override void _Ready() {
        if (!Scenes.Contains(Scene)) throw new ArgumentException($"--wolf-scene takes {string.Join(", ", Scenes)}, not {Scene}");
        DoorwayReview.Stage(World, View, Cabin, true);
        heldTime = World.S.Time;
        var door = Doorways.DoorPoint(Cabin);
        var open = door + new Vector2(0, 5.5f);
        script = Scene switch {
            // A wolf patrols past the cabin, whose player is behind a locked door: it bears off a little, comes about, doubles back and bears off again.
            "patrol" => new (float, Action)[] {
                (0, () => { StayIn(); Patrol(door + new Vector2(-5, 6), 0); }),
                (2, () => Head(50)), (4, () => Head(160)), (6.5f, () => Head(-20)), (9, () => Head(-80)),
            },
            // Two wolves patrol out of sight of the cabin, one walking away from it and one across; the player steps out, and each turns to them and howls.
            "howl" => new (float, Action)[] {
                (0, () => { StayIn(); Patrol(door + new Vector2(-3, 15.5f), 90); Patrol(door + new Vector2(-1, 18.5f), 0); }),
                (2, () => { World.S.Sheltered = 0; Cabin.Locked = false; World.Player = door + new Vector2(0, 3); }),
            },
            // A badly hurt player stands out in the open with four wolves round them: one leaps and pins them, and the others feed.
            "feast" => new (float, Action)[] {
                (0, () => { World.Player = door + new Vector2(0, 5); World.S.Health = 40; }),
                (.2f, () => Hunters(new Vector2(2.5f, .5f), new Vector2(-3, 1.5f), new Vector2(1, 4), new Vector2(-1.5f, -3.5f))),
            },
            // A worker killed in a fight lies in the open while the player is in the cabin: two patrolling wolves smell the body and eat it.
            "body" => new (float, Action)[] {
                (0, () => {
                    StayIn();
                    World.CombatCorpses.Leave(new Worker { Pos = door + new Vector2(0, 7) }, Vector2.Right);
                    Patrol(door + new Vector2(-6, 12), 0); Patrol(door + new Vector2(7, 13), 180);
                }),
            },
            // Three wolves come at a player with a lit torch from one side; a wave of it puts them in follow mode, and they spread round the player and keep circling.
            "follow" => new (float, Action)[] {
                (0, () => { Torch(open); Hunters(new Vector2(7, 1), new Vector2(7.5f, -1), new Vector2(8, 2.5f)); }),
                (.8f, () => World.UseTorch(Vector2.Right)),
            },
            "campfire" => new (float, Action)[] { (0, () => Campfire(open)) },
            // One wolf follows a player with a torch; they walk at it, it stands braced, and at 2 m it runs out of their sight.
            "rout" => new (float, Action)[] {
                (0, () => { Torch(open); Hunters(new Vector2(6, 0)); }),
                (.8f, () => World.UseTorch(Vector2.Right)),
                (5, () => WalkAt(1.8f)),
            },
            // Two wolves follow a player with a torch; they walk up to one, which stands braced and growls, then on at it, and both turn on them.
            "stand" => new (float, Action)[] {
                (0, () => { Torch(open); Hunters(new Vector2(6, .5f), new Vector2(6.5f, -1)); }),
                (.8f, () => World.UseTorch(Vector2.Right)),
                (6, () => WalkAt(2.6f)), (11, () => WalkAt(1.8f)),
            },
            // A player sprints from two wolves, swapping between two diagonals of a wide circle: the wolves' bites land where the player was heading.
            "weave" => new (float, Action)[] { (0, () => Chased(open)) },
            // A player sprints from two wolves in a straight line and is bitten.
            "flee" => new (float, Action)[] { (0, () => Chased(open)) },
            // Lit as by day, a wolf walks round in a circle beside a player with a steel axe and a steel pickaxe, and never turns
            // on them: a target to try swings on, left to whoever holds the keys. --wolf-track writes down every frame of it.
            "circle" => new (float, Action)[] {
                (0, () => {
                    Daylit(open);
                    circleCentre = open + new Vector2(CircleRadius + 1.2f, 0);
                    Patrol(circleCentre + new Vector2(-CircleRadius, 0), 90);
                }),
            },
            // A wolf stands in one place after another round a player who swings at it, a chop and a sweep of a steel axe and a
            // stroke of a steel pickaxe at each: every swing's verdict is said and logged, to look at beside the picture.
            "hits" => new (float, Action)[] { (0, () => { World.Player = open; World.S.Backpack.Add("steel_axe", 1); World.S.Backpack.Add("steel_pick", 1); Patrol(open + Vector2.Right * 2, 0); }) },
            // A player with a steel axe meets two wolves and is left to whoever holds the keys.
            "meet" => new (float, Action)[] {
                (0, () => { World.Player = open; World.S.Backpack.Add("steel_axe", 1); Hunters(new Vector2(7, .5f), new Vector2(9, -2.5f)); }),
            },
            // Lit as by day, two wolves come at a player with a steel axe and a steel pickaxe on the hotbar, whose health
            // never drops: a fight to practise on, left to whoever holds the keys.
            "practice" => new (float, Action)[] { (0, () => { Daylit(open); Hunters(new Vector2(7, .5f), new Vector2(9, -2.5f)); }) },
            // A player with a steel axe stands up to two wolves: a step aside from each bite once the wolf snarls, and a chop at a wolf that staggers after missing.
            "dodge" => new (float, Action)[] {
                (0, () => { World.Player = open; World.S.Backpack.Add("steel_axe", 1); Hunters(new Vector2(6, .5f), new Vector2(9, -2.5f)); }),
            },
            // A player with a steel axe and no torch meets two wolves: each runs in and snaps, and the player swings at
            // them, the overhead chop and the sideways sweep in turn; the sweep clips a head in its way and passes over a back.
            _ => new (float, Action)[] {
                (0, () => { World.Player = open; World.S.Backpack.Add("steel_axe", 1); Hunters(new Vector2(5, .5f), new Vector2(5.5f, -1.5f)); }),
                (.75f, Swing), (1.45f, Swing), (2.15f, Swing), (2.85f, Swing), (3.55f, Swing), (4.25f, Swing), (4.95f, Swing), (5.65f, Swing), (6.35f, Swing), (7.05f, Swing),
            },
        };
    }

    /// <summary>Puts the player inside the cabin behind a locked door, where no wolf smells them.</summary>
    private void StayIn() { World.Player = Doorways.DoorPoint(Cabin); World.S.Sheltered = Cabin.Id; Cabin.Locked = true; }

    /// <summary>
    /// Lights the scene as by day and stands the player at a spot with a steel axe and a steel pickaxe on the hotbar, the axe in hand.
    /// The world's clock stays at dusk, when wolves are out, and only the light is the day's.
    /// </summary>
    private void Daylit(Vector2 at) {
        View.LitAt = World.Data.DaySeconds * .45f;
        World.Player = at; World.S.Backpack.Add("steel_axe", 1); World.S.Backpack.Add("steel_pick", 1);
        World.SetHotbar(1, "steel_pick"); World.SetHotbar(0, "steel_axe");
    }

    /// <summary>Sets a wolf patrolling from a spot on a heading in degrees, east at 0 and south at 90, leaving the cabin alone.</summary>
    private void Patrol(Vector2 from, float degrees) => World.S.Wolves.Add(new Wolf { Pos = from, Heading = Mathf.DegToRad(degrees), Tried = { Cabin.Id } });

    /// <summary>Turns every patrolling wolf onto a heading in degrees.</summary>
    private void Head(float degrees) { foreach (var wolf in World.S.Wolves) wolf.Heading = Mathf.DegToRad(degrees); }

    /// <summary>Puts wolves that hunt the player at spots from where the player stands.</summary>
    private void Hunters(params Vector2[] from) { foreach (var spot in from) World.S.Wolves.Add(new Wolf { Pos = World.Player + spot, Target = World.Me.Id }); }

    /// <summary>Four hunters circle a fire while a fifth closes on the ring from farther out.</summary>
    private void Campfire(Vector2 open) {
        World.Player = open;
        World.Add(ThingKind.Campfire, open + new Vector2(.9f, -.65f)).Burn = World.Data.CampfireSeconds;
        World.S.Backpack.Remove("steel_axe", World.S.Backpack["steel_axe"]);
        Hunters(new(-5.8f, 1), new(-2.7f, -5.6f), new(5.7f, -2), new(2.6f, 5.7f), new(-4, 15));
    }

    /// <summary>Stands the player at a spot with a lit torch in hand, selected on the hotbar so whoever holds the keys can swing it.</summary>
    private void Torch(Vector2 at) {
        World.Player = at; World.S.Backpack.Add("torch", 1); World.SetHotbar(8, "torch");
        World.UseTorch(Vector2.Zero); World.Tick(World.KindleSeconds);
    }

    /// <summary>Sends the player walking at the first wolf until they are a distance from it.</summary>
    private void WalkAt(float until) { if (World.S.Wolves.Count > 0) { walkAt = World.S.Wolves[0]; walkUntil = until; } }

    /// <summary>The player swings the axe at the nearest wolf.</summary>
    private void Swing() {
        if (World.S.Wolves.Count > 0) World.Attack(World.S.Wolves.MinBy(wolf => wolf.Pos.DistanceTo(World.Player))!.Pos - World.Player);
    }

    /// <summary>Seconds between a weaving player's swaps of diagonal.</summary>
    private const float WeaveBeat = .35f;
    /// <summary>The seconds a player fighting back steps aside for, how long after the snarl, and how near a staggering wolf they chop from.</summary>
    private const float StepSeconds = .14f, StepAfter = .25f, ChopFrom = 1.15f;
    private float stepLeft, stepIn = -1, swingRest;
    private Key stepKey = Key.W;
    private Wolf? steppedFrom;

    /// <summary>The middle of the circle the wolf of <c>circle</c> walks, and its radius in metres.</summary>
    private Vector2 circleCentre;
    private const float CircleRadius = 2.2f;

    /// <summary>
    /// Keeps the wolf of <c>circle</c> walking round its circle whatever is done to it: a blow makes it wince and reel,
    /// then it walks on, unhurt and with no mind to its player.
    /// </summary>
    private void Circle() {
        World.S.Time = heldTime;
        Track();
        ReportSwings();
        foreach (var wolf in World.S.Wolves) {
            wolf.Health = World.Data.WolfHealth;
            wolf.Target = 0; wolf.Aggressive = false; wolf.Follow = FollowStage.None; wolf.Threaten = wolf.Howl = wolf.HowlIn = wolf.Circle = 0;
            if (!wolf.Shunned.Contains(World.Me.Id)) wolf.Shunned.Add(World.Me.Id);
            // Along the circle, leaning back in toward it when knocked off it.
            var fromCentre = wolf.Pos - circleCentre;
            float off = fromCentre.Length() - CircleRadius;
            wolf.Heading = fromCentre.Angle() + Mathf.Pi / 2 + Math.Clamp(off, -1, 1) * .8f;
        }
    }

    /// <summary>Seconds each swing of <c>hits</c> gets, and how far into them it starts.</summary>
    private const float HitSeconds = 1.3f, HitSwingAt = .1f;
    /// <summary>Where the wolf of <c>hits</c> stands for each pair of swings: metres from the player, degrees off the aim, and degrees it is turned from facing the player.</summary>
    private static readonly (float Distance, float Bearing, float Turn)[] HitCases = [
        (.9f, 0, 0), (.9f, 0, 90), (.9f, 30, 0), (.9f, -30, 90), (1.3f, 0, 0), (1.3f, 0, 90), (1.3f, 0, 180), (1.3f, 30, 0), (1.3f, -30, 90),
        (1.7f, 0, 0), (1.7f, 0, 90), (1.7f, 0, 180), (1.7f, 20, 0), (1.7f, -20, 90), (.6f, 0, 180), (.6f, 0, 90), (2.1f, 0, 0), (1.1f, 60, 0)
    ];
    private int hitSwing = -1;
    /// <summary>The time of day the scene starts at, which <c>hits</c>, <c>circle</c> and <c>practice</c> hold so their wolves stay out and night does not fall.</summary>
    private float heldTime;

    /// <summary>
    /// Stands the wolf of <c>hits</c> where each case has it and swings at it, each place aimed a way of its own on the
    /// screen so every case is seen from another side.
    /// </summary>
    private void Hits() {
        World.S.Time = heldTime;
        int swing = (int)(time / HitSeconds), which = swing / 3 % HitCases.Length;
        var (distance, bearing, turn) = HitCases[which];
        var aim = Vector2.Right.Rotated(which * Mathf.Pi * 3 / 4);
        var at = World.Player + aim.Rotated(Mathf.DegToRad(bearing)) * distance;
        foreach (var wolf in World.S.Wolves) {
            wolf.Health = World.Data.WolfHealth;
            wolf.Target = 0; wolf.Aggressive = false; wolf.Follow = FollowStage.None; wolf.Threaten = wolf.Howl = wolf.HowlIn = wolf.Circle = wolf.Stagger = 0;
            if (!wolf.Shunned.Contains(World.Me.Id)) wolf.Shunned.Add(World.Me.Id);
            wolf.Pos = at; wolf.Heading = wolf.Facing = (World.Player - at).Angle() + Mathf.DegToRad(turn);
        }
        if (swing != hitSwing && time - swing * HitSeconds >= HitSwingAt && World.S.Wolves.Count > 0) {
            hitSwing = swing;
            // A chop, a sweep and a pickaxe at each place.
            int kind = swing % 3;
            World.Me.SweepNext = kind == 1;
            var action = kind switch { 0 => ActorAction.SteelAxeSwing, 1 => ActorAction.SteelAxeSweep, _ => WeaponSwing.ForItem("steel_pick")!.Action };
            var weapon = WeaponSwing.Of(action);
            // When the tool comes nearest the wolf, to find the frame that shows it.
            var (from, until) = weapon != null ? (weapon.ActiveFrom, weapon.ActiveUntil) : Swings.BladeStroke(action);
            float nearestAt = from, nearestGap = float.MaxValue;
            for (float t = from; t < until; t += 1 / 120f) {
                float gap = weapon?.GapDuring(World.Player, aim, World.S.Wolves[0], t, t + 1 / 120f)
                    ?? Swings.BladeGap(action, World.Player, aim, World.S.Wolves[0], t, t + 1 / 120f);
                if (gap < nearestGap) { nearestGap = gap; nearestAt = t; }
            }
            string name = kind switch { 0 => "chop", 1 => "sweep", _ => "pick" };
            string line = FormattableString.Invariant($"swing {swing} {name} wolf {distance} m, {bearing} off aim, turned {turn}: {(nearestGap <= 0 ? "HIT" : "miss")} gap {Math.Max(0, nearestGap):0.00} nearest at frame {Engine.GetProcessFrames() + (ulong)MathF.Round(nearestAt * 60 / (float)Engine.TimeScale)}");
            GD.Print("HITCASE " + line);
            World.Say(line);
            World.Attack(aim, kind == 2 ? "steel_pick" : null);
        }
    }

    private System.IO.StreamWriter? track;
    /// <summary>The mouse buttons and Space pressed since the last frame written down, and the last of them, which asked for the swing that follows.</summary>
    private readonly System.Collections.Generic.List<string> presses = new();
    private string lastPress = "nothing";

    public override void _Input(InputEvent input) {
        string? press = input switch {
            InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } button => button.ButtonIndex + " click",
            InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Space } => "Space",
            _ => null
        };
        if (press == null) return;
        lastPress = press;
        if (track != null) presses.Add(press);
    }

    /// <summary>
    /// Writes a line for this frame of <c>circle</c> to the file <c>--wolf-track</c> names: where the player and the wolf
    /// are and face and where the wolf is drawn, the keys held, the mouse buttons and Space pressed since the frame before, the pointer, the swing in hand and how near its tool is to the wolf.
    /// Angles are in degrees on the ground, east at 0 and south at 90.
    /// </summary>
    private void Track() {
        if (Launch.Value("--wolf-track") is not string file || World.S.Wolves.Count == 0) return;
        if (track == null) {
            track = new System.IO.StreamWriter(file) { AutoFlush = true };
            track.WriteLine("seconds,frame,player_x,player_y,facing,step,keys,pressed,pointer_x,pointer_y,pointer_on_wolf,swing,swing_seconds,aim,tool_gap,wolf_x,wolf_y,wolf_heading,wolf_stagger,hit,wolf_drawn_x,wolf_drawn_y");
        }
        var wolf = World.S.Wolves[0];
        string keys = HeldWays()
            + (Input.IsPhysicalKeyPressed(Key.Shift) ? "+Shift" : "") + (Input.IsPhysicalKeyPressed(Key.Space) ? "+Space" : "");
        string pressed = string.Join("+", presses);
        presses.Clear();
        var screen = GetViewport().GetMousePosition();
        var pointer = View.ToWorld(screen);
        float facing = Mathf.RadToDeg(ActorAnimation.Forward(View.PlayerRig.Root.Rotation.Y).Angle());
        var drawn = View.DrawnAt(wolf) ?? wolf.Pos;
        string swing = ",,,";
        if (World.Me.Swing is Swing now) {
            // Since the frame before, or over this swing's first moment.
            float from = watched is Swing before && before.Action == now.Action && before.Elapsed <= now.Elapsed ? before.Elapsed : now.Elapsed;
            float? gap = ToolGap(now, wolf, from);
            swing = FormattableString.Invariant($"{now.Action},{now.Elapsed:0.000},{Mathf.RadToDeg(now.Aim.Angle()):0.0},{gap:0.000}");
        }
        track.WriteLine(FormattableString.Invariant($"{time:0.000},{Engine.GetProcessFrames()},{World.Player.X:0.000},{World.Player.Y:0.000},{facing:0.0},{World.Me.Step},{keys},{pressed},{pointer.X:0.00},{pointer.Y:0.00},{(View.PickWolf(screen) != null ? 1 : 0)},{swing},{wolf.Pos.X:0.000},{wolf.Pos.Y:0.000},{Mathf.RadToDeg(wolf.Heading):0.0},{wolf.Stagger:0.00},{(trackedHit ? 1 : 0)},{drawn.X:0.000},{drawn.Y:0.000}"));
        trackedHit = false;
    }

    /// <summary>
    /// How near a swing's tool came to a wolf's body between two of its moments, in metres, at or below zero when it
    /// lands; null for a swing that is not traced, such as a fist's.
    /// </summary>
    private float? ToolGap(Swing swing, Wolf wolf, float from) =>
        WeaponSwing.Of(swing.Action) is WeaponSwing weapon ? weapon.GapDuring(World.Player, swing.Aim, wolf, from, swing.Elapsed)
        : Swings.IsAxe(swing.Action) ? Swings.BladeGap(swing.Action, World.Player, swing.Aim, wolf, from, swing.Elapsed) : null;

    /// <summary>The swing seen on the frame before, and what is known of it so far: where the wolf was as it started, how it was asked for, and how near the wolf its tool has come, with where the wolf was then.</summary>
    private Swing? watched;
    private string swingStart = "", swingAsked = "", nearestAt = "";
    private float nearest;
    private bool swingHit, trackedHit, listening;

    /// <summary>The movement keys held now, as their letters.</summary>
    private static string HeldWays() => string.Concat(new[] { Key.W, Key.A, Key.S, Key.D }.Where(Input.IsPhysicalKeyPressed).Select(key => key.ToString()));

    /// <summary>Where the wolf is from the player against a swing's aim: metres to its middle and degrees off the aim, positive to the left.</summary>
    private string Against(Vector2 aim) {
        if (World.S.Wolves.Count == 0) return "no wolf";
        var to = World.S.Wolves[0].Pos - World.Player;
        float degrees = Mathf.RadToDeg(MathF.Atan2(to.Dot(BodySide.Out(aim, BodySide.Left)), to.Dot(aim)));
        return FormattableString.Invariant($"{to.Length():0.00} m, {degrees:0} degrees off the aim");
    }

    /// <summary>
    /// Says on screen and writes to the log what each swing of <c>circle</c> did: its kind, where the wolf was against its
    /// aim as it started and as it landed, and whether it touched the wolf.
    /// </summary>
    private void ReportSwings() {
        if (!listening) { listening = true; World.CombatImpacted += hit => { if (hit.Kind == CombatantKind.Wolf) swingHit = trackedHit = true; }; }
        var swing = World.Me.Swing;
        if (swing is Swing started && watched == null) {
            swingStart = Against(started.Aim); swingHit = false; nearest = float.PositiveInfinity; nearestAt = "";
            // How the swing was asked for, and whether the body is drawn facing the way the game aims it.
            float drawn = Mathf.RadToDeg(ActorAnimation.Forward(View.PlayerRig.Root.Rotation.Y).AngleTo(started.Aim));
            var pointer = View.ToWorld(GetViewport().GetMousePosition()) - World.Player;
            swingAsked = FormattableString.Invariant($"by {lastPress}, keys held [{HeldWays()}], body drawn {drawn:0} degrees off the aim, pointer {Mathf.RadToDeg(pointer.AngleTo(started.Aim)):0} degrees off the aim at {pointer.Length():0.0} m, pointer on wolf {View.PickWolf(GetViewport().GetMousePosition()) != null}");
        }
        // A weapon's working end is traced through the part of its swing that strikes: note how near the wolf it came, and where the wolf was then.
        if (swing is Swing now && watched is Swing before && WeaponSwing.Of(now.Action) is WeaponSwing weapon && World.S.Wolves.Count > 0) {
            float gap = weapon.GapDuring(World.Player, now.Aim, World.S.Wolves[0], before.Elapsed, now.Elapsed);
            if (gap < nearest) { nearest = gap; nearestAt = Against(now.Aim); }
        }
        if (swing == null && watched is Swing ended) {
            bool sweep = ended.Action is ActorAction.AxeSweep or ActorAction.SteelAxeSweep;
            string kind = sweep ? "Sweep (clips shoulders, neck and head, passes over a back)" : ended.Action.ToString();
            string landing = float.IsFinite(nearest)
                ? FormattableString.Invariant($"nearest, its working end was {Math.Max(0, nearest):0.00} m from the wolf's body, with the wolf {nearestAt}")
                : $"at the landing the wolf was {Against(ended.Aim)}";
            float facing = Mathf.RadToDeg(ActorAnimation.Forward(View.PlayerRig.Root.Rotation.Y).AngleTo(ended.Aim));
            string line = $"{kind}: {(swingHit ? "HIT" : "miss")}. Wolf at the start {swingStart}; {landing}. Asked {swingAsked}; at the end the body is drawn {facing:0} degrees off the aim.";
            World.Say(line);
            GD.Print("SWING " + line);
        }
        watched = swing;
    }

    /// <summary>The four movement keys, each with the keys to its left and right, as (x, y) on screen.</summary>
    private static readonly (Key Key, int X, int Y)[] Ways = { (Key.W, 0, -1), (Key.D, 1, 0), (Key.S, 0, 1), (Key.A, -1, 0) };
    /// <summary>The key the player of <c>weave</c> and <c>flee</c> holds to run: the one with the longest open ground ahead.</summary>
    private int runKey;
    private readonly System.Collections.Generic.HashSet<Key> held = new();

    /// <summary>The way on the ground a movement key walks the player.</summary>
    private Vector2 WayOf(int way) => View.OverheadCamera.RotateGround(PlayerControl.KeyDirection(Ways[way].X, Ways[way].Y));

    /// <summary>Holds a key down or lets it go, as the player's keyboard would, so the scene's player moves as a played one does.</summary>
    private void Hold(Key key, bool down) {
        if (down ? !held.Add(key) : !held.Remove(key)) return;
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });
    }

    public override void _ExitTree() {
        foreach (var key in held.ToArray()) Hold(key, false);
        track?.Dispose();
    }

    /// <summary>Stands the player at a spot with two wolves behind them, facing the longest run of open ground a key leads along.</summary>
    private void Chased(Vector2 at) {
        World.Player = at;
        float Clear(int way) {
            float run = 0;
            while (run < 80 && World.CanStand(at + WayOf(way) * (run + .5f))) run += .5f;
            return run;
        }
        runKey = Enumerable.Range(0, Ways.Length).MaxBy(Clear);
        Hunters(-WayOf(runKey).Rotated(.1f) * 7, -WayOf(runKey).Rotated(-.2f) * 8.5f);
    }

    /// <summary>
    /// Holds Shift and the run key: alone for <c>flee</c>, and for <c>weave</c> with the keys to its left and right in turn.
    /// </summary>
    private void Run() {
        Hold(Key.Shift, true); Hold(Ways[runKey].Key, true);
        if (Scene != "weave") return;
        bool left = (int)(time / WeaveBeat) % 2 == 0;
        Hold(Ways[(runKey + 3) % 4].Key, left); Hold(Ways[(runKey + 1) % 4].Key, !left);
    }

    /// <summary>The player steps aside a moment after a wolf snarls, and walks up to and chops a wolf that staggers after missing.</summary>
    private void Dodge(float dt) {
        swingRest -= dt;
        var biting = World.S.Wolves.FirstOrDefault(wolf => WolfSnap.Winding(wolf) && wolf != steppedFrom);
        if (biting != null && stepIn < 0 && stepLeft <= 0) {
            steppedFrom = biting; stepIn = StepAfter;
            // The key that takes them most squarely off the wolf's line.
            var line = Vector2.FromAngle(biting.Heading);
            Hold(stepKey, false);
            stepKey = Ways[Enumerable.Range(0, Ways.Length).MaxBy(way => Math.Abs(WayOf(way).Cross(line)))].Key;
        }
        if (stepIn >= 0 && (stepIn -= dt) < 0) stepLeft = StepSeconds;
        bool stepping = stepLeft > 0;
        Hold(Key.Shift, stepping); Hold(stepKey, stepping);
        if (stepping) { stepLeft -= dt; return; }
        if (steppedFrom != null && !WolfSnap.Active(steppedFrom)) steppedFrom = null;
        var staggering = World.S.Wolves.Where(wolf => wolf.Recover > 0 && !WolfSnap.Bounding(wolf)).MinBy(wolf => wolf.Pos.DistanceTo(World.Player));
        if (staggering == null || stepIn >= 0) return;
        var to = staggering.Pos - World.Player;
        if (to.Length() > ChopFrom) World.MovePlayer(to.Normalized() * Math.Min(to.Length() - ChopFrom, dt * World.PlayerSpeed));
        else if (swingRest <= 0) { World.Attack(to); swingRest = .7f; }
    }

    /// <summary>Runs the script up to this frame, walks the player at the wolf they were sent at, and keeps the camera on the wolves, or on the player they come for.</summary>
    public override void _Process(double delta) {
        float dt = Math.Min((float)delta, .1f);
        time += dt;
        while (next < script.Length && script[next].At <= time) script[next++].Do();
        if (Scene == "feast" && !World.S.Mauled) return;
        if (Scene is "patrol" or "howl" or "body") {
            var middle = Vector2.Zero;
            foreach (var wolf in World.S.Wolves) middle += wolf.Pos / World.S.Wolves.Count;
            if (World.S.Wolves.Count > 0) View.CameraOn = middle;
            return;
        }
        // A scene keeps its player alive, so the wolves on them can be looked at for longer than the game gives them;
        // all but the feast keep them above half health too, where no wolf leaps for the throat.
        World.S.Health = Math.Max(World.S.Health, Scene == "feast" ? DoorwayReview.KeptAlive : World.TakedownHealth + 10);
        // The practice fight's player is as good as new after every bite.
        if (Scene == "practice") { World.S.Time = heldTime; World.S.Health = FoodEffects.NormalLimit; }
        if (Scene == "circle") { Circle(); return; }
        if (Scene == "hits") { Hits(); return; }
        if (Scene is "weave" or "flee") Run();
        if (Scene == "dodge") Dodge(dt);
        // The player stops once the wolf they walk at has run or turned on them.
        if (walkAt == null || walkAt.Follow is FollowStage.Routed or FollowStage.Bold || !World.S.Wolves.Contains(walkAt)) return;
        var to = walkAt.Pos - World.Player;
        if (to.Length() > walkUntil) World.MovePlayer(to.Normalized() * Math.Min(to.Length() - walkUntil, dt * World.Data.MoveSpeed(false)));
    }
}
