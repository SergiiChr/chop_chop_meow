using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// Shows each explosion once: its flash, fire, smoke and flying earth, the rock a blast in the pass throws and the stones that roll from it, and the
/// people and wolves it tears into parts that fly out, land and lie in their blood for a while.
/// </summary>
internal sealed class BlastView {
    /// <summary>A blast older than this when a window first sees it, such as one a loaded save still lists, is not shown.</summary>
    private const float Fresh = 1.5f;
    /// <summary>Seconds a part lies before it sinks away, and the seconds it takes to.</summary>
    private const float LieSeconds = 12, SinkSeconds = 2;
    private const float Gravity = 14, FlashSeconds = .35f;

    private static readonly StandardMaterial3D Fire = Glowing("ffb347", 5), Ember = Glowing("ff6a1f", 3),
        Smoke = Flat(new Color(.16f, .15f, .14f, .7f)), Earth = Mat("5a4330", .95f), Rubble = Stone("8f8478"), Dust = Flat(new Color(.46f, .42f, .37f, .45f)),
        Blood = Flat(new Color(.5f, .04f, .04f), true), Pool = Flat(new Color(.36f, .05f, .05f, .75f), true),
        Fur = Mat("6f6a66", .95f), DarkFur = Mat("4a4643", .95f), Flesh = Mat("8e2a26", .8f);

    private sealed class Part {
        public required Node3D Node;
        public Vector3 Velocity, Spin;
        public float Floor, Age;
        public bool Landed;
    }

    /// <summary>
    /// A stone rolling from fallen pass rock or from a rock a blast broke: where it is, how fast it moves over the
    /// ground and up, and for one on the pass how far along the trail it may roll.
    /// </summary>
    private sealed class Stone {
        public required Node3D Node;
        public required MeshInstance3D Mesh;
        public Basis Shape;
        public Vector3 Scale;
        public Vector2 At, Velocity;
        /// <summary>The height of the cave floor it rolls on, or null for one on the ground above.</summary>
        public float? Floor;
        public bool OnTrail;
        public float Radius, Lift, Rise, Lowest, Highest, Age, Life;
    }

    /// <summary>
    /// Stones that roll from each fallen section and from each broken rock, how many may roll at once, how far past
    /// the trail's ends they may roll, and the seconds one takes to fade away.
    /// </summary>
    private const int StonesASection = 12, StonesARock = 5, MostStones = 72;
    private const float StonesPast = 5, StoneFade = 1.4f;

    private readonly List<Stone> stones = new();
    private readonly WorldView view;
    private readonly Node3D root = new() { Name = "Blasts" };
    private readonly OmniLight3D flash = new() { LightColor = new Color("ffc27a"), OmniRange = 16, ShadowEnabled = false, Visible = false };
    private readonly List<Part> parts = new();
    private readonly Random rolls = new(733);
    private int shown;
    private bool below;
    private float flashAge = FlashSeconds;

    public BlastView(WorldView view, Node3D scene) {
        this.view = view;
        scene.AddChild(root);
        root.AddChild(flash);
        foreach (var material in (ReadOnlySpan<StandardMaterial3D>)[Fire, Ember, Smoke, Earth, Rubble, Blood, Dust]) WarmFades(material);
        WarmFades(NatureShape.PlainRock);
    }

    private static StandardMaterial3D Glowing(string hex, float energy) => new() {
        AlbedoColor = new Color(hex),
        EmissionEnabled = true,
        Emission = new Color(hex),
        EmissionEnergyMultiplier = energy,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    /// <summary>Builds a blast's materials in the first frames, behind the ground, so the first explosion stalls nothing.</summary>
    public static void Warm(Node3D stage) {
        foreach (var material in (ReadOnlySpan<StandardMaterial3D>)[Fire, Ember, Smoke, Earth, Rubble, Blood, Pool, Fur, DarkFur, Flesh, Dust])
            Sphere(stage, .05f, Vector3.Zero, material, null, 4);
        // A rolling stone fades through see-through copies of the loose stones' rock, which draw differently from the rock itself.
        SetFade(Add(stage, NatureShape.Pebble(0), NatureShape.PlainRock, Vector3.Zero), NatureShape.PlainRock, .5f);
    }

    /// <summary>Forgets the blasts a world just loaded or joined lists, so only ones that go off from now on are shown.</summary>
    public void Reset(World world) {
        Clear();
        shown = 0;
        foreach (var blast in world.Explosives.Recent) shown = Math.Max(shown, blast.Id);
    }

    private void Clear() {
        foreach (var part in parts) part.Node.QueueFree();
        parts.Clear();
        foreach (var stone in stones) stone.Node.QueueFree();
        stones.Clear();
    }

    /// <summary>Shows the blasts that have gone off since the last frame on the player's level, and moves the parts in the air.</summary>
    public void Update(World world, float dt) {
        // What lies about from a blast stays on its level: none of it shows once the player goes below or comes up.
        if (world.Caves.Underground != below) { below = !below; Clear(); }
        var recent = world.Explosives.Recent;
        // By index: a foreach over the list's interface would box its enumerator every frame.
        for (int i = 0; i < recent.Count; i++) {
            var blast = recent[i];
            if (blast.Id <= shown) continue;
            shown = blast.Id;
            bool sameLevel = blast.CaveFloor.HasValue == world.Caves.Underground;
            if (sameLevel && world.Time - blast.Time <= Fresh) Show(blast, world);
        }
        if (flashAge < FlashSeconds) {
            flashAge += dt;
            flash.LightEnergy = 9 * (1 - flashAge / FlashSeconds);
            flash.Visible = flashAge < FlashSeconds;
        }
        for (int i = stones.Count - 1; i >= 0; i--) if (!Move(stones[i], dt)) { stones[i].Node.QueueFree(); stones.RemoveAt(i); }
        for (int i = parts.Count - 1; i >= 0; i--) if (!Move(parts[i], dt)) { parts[i].Node.QueueFree(); parts.RemoveAt(i); }
    }

    private void Show(Blast blast, World world) {
        float floor = blast.CaveFloor ?? WorldView.StandsAt(blast.Pos).Y;
        var at = WorldView.To3(blast.Pos, floor + .4f);
        flash.Position = at + Vector3.Up * 1.2f;
        flashAge = 0;
        view.Burst(at, Fire, 34, 11, .55f, 3, 1.1f, 2.2f);
        view.Burst(at, Ember, 24, 14, .9f, 9, .16f, floor: floor);
        view.Burst(at, Earth, 30, 10, 1.3f, Gravity, .16f, floor: floor);
        view.Burst(at + Vector3.Up * .8f, Smoke, 26, 3.5f, 3, -1.1f, 1.2f, 1.6f);
        if (blast.PassSections != 0) {
            view.Burst(at + Vector3.Up, Rubble, 44, 11, 1.6f, Gravity, .3f, floor: floor);
            view.Burst(at + Vector3.Up * 1.5f, Smoke, 14, 5, 3.2f, -.8f, 1.1f, 1.8f);
            for (int section = 0; section < MountainPass.Sections; section++)
                if ((blast.PassSections >> section & 1) != 0) Tumble(section, world.Pass);
        }
        foreach (var rock in blast.Rocks) Scatter(rock, blast);
        foreach (var victim in blast.Victims) TearApart(victim, blast, floor);
    }

    /// <summary>Stones of a fallen section roll out along the trail toward open ground, as far as the next standing rock.</summary>
    private void Tumble(int section, MountainPass pass) {
        var (valley, badlands) = MountainPass.Span(section);
        // The trail runs from the valley toward lower Y. A stone may roll either way until it meets standing rock.
        float highest = valley, lowest = badlands;
        for (int next = section - 1; next >= -1 && (next < 0 || pass.Cleared(next)); next--) highest += next < 0 ? StonesPast : MountainPass.SectionLength;
        for (int next = section + 1; next <= MountainPass.Sections && (next == MountainPass.Sections || pass.Cleared(next)); next++)
            lowest -= next == MountainPass.Sections ? StonesPast : MountainPass.SectionLength;
        view.CollapsePassRock(section);
        // Dust hangs over the length of the rock while it sinks, and thins as it rises.
        for (int cloud = 0; cloud < 4; cloud++) {
            float y = Mathf.Lerp(valley, badlands, (cloud + .5f) / 4);
            var over = new Vector2(PassTerrain.Centre(y), y);
            view.Burst(WorldView.To3(over, PassTerrain.Height(over) + 1.4f), Dust, 7, 2.4f, 2.8f, -.45f, 1.3f, 1.4f);
        }
        for (int i = 0; i < StonesASection; i++) {
            float radius = .16f + Roll() * Roll() * .4f;
            float y = Mathf.Lerp(badlands, valley, Roll());
            bool toValley = lowest >= badlands || highest > valley && Roll() < .5f;
            var stone = StartStone(radius, new Vector2(PassTerrain.Centre(y) + (Roll() - .5f) * 2 * (PassTerrain.HalfWidth - radius), y),
                new Vector2((Roll() - .5f) * 1.6f, (toValley ? 1 : -1) * (2.2f + Roll() * 4.5f)), .3f + Roll() * 2.6f, 4 + Roll() * 3);
            stone.OnTrail = true;
            stone.Lowest = lowest + radius;
            stone.Highest = highest - radius;
        }
    }

    /// <summary>Rubble of a rock or a deposit the blast broke rolls a little way off, away from the blast.</summary>
    private void Scatter(BlastRock rock, Blast blast) {
        var away = (rock.Pos - blast.Pos).Normalized();
        if (!away.IsFinite() || away == Vector2.Zero) away = Vector2.Right;
        for (int i = 0; i < StonesARock && stones.Count < MostStones; i++) {
            float radius = .1f + Roll() * Roll() * .22f;
            var heading = away.Rotated((Roll() - .5f) * 2.4f);
            StartStone(radius, rock.Pos + heading * Roll() * .4f, heading * (1 + Roll() * 2.6f), .2f + Roll() * .9f, 3 + Roll() * 2).Floor = rock.CaveFloor;
        }
    }

    /// <summary>Starts a stone of one of the loose stones' own shapes rolling, turned about its middle so it rolls.</summary>
    private Stone StartStone(float radius, Vector2 at, Vector2 velocity, float lift, float life) {
        var shape = NatureShape.Pebble(rolls.Next(NatureShape.Variants));
        var bounds = shape.GetAabb();
        var node = Pivot(root, Vector3.Zero);
        var stone = new Stone {
            Node = node,
            Mesh = Add(node, shape, NatureShape.PlainRock, -bounds.GetCenter()),
            Shape = new Basis(new Vector3(Roll() - .5f, Roll() - .5f, Roll() - .5f).Normalized(), Roll() * Mathf.Tau),
            Scale = Vector3.One * (2 * radius / bounds.GetLongestAxisSize()),
            Radius = radius,
            At = at,
            Velocity = velocity,
            Lift = lift,
            Rise = Roll() * 3,
            Life = life,
        };
        stones.Add(stone);
        Place(stone);
        return stone;
    }

    /// <summary>Rolls a stone on until it lies still, then fades it away. False once it is gone.</summary>
    private static bool Move(Stone stone, float dt) {
        stone.Age += dt;
        if (stone.Age >= stone.Life) return false;
        stone.Rise -= Gravity * dt;
        stone.Lift += stone.Rise * dt;
        if (stone.Lift < 0) { stone.Lift = 0; stone.Rise = stone.Rise < -2 ? -stone.Rise * .3f : 0; }
        stone.Velocity *= MathF.Exp(-(stone.Lift > 0 ? .25f : 1.1f) * dt);
        var next = stone.At + stone.Velocity * dt;
        if (stone.OnTrail) {
            // It stops at standing rock and keeps to the trail's width.
            float along = Math.Clamp(next.Y, stone.Lowest, stone.Highest), reach = PassTerrain.HalfWidth - stone.Radius;
            if (along != next.Y) stone.Velocity = stone.Velocity with { Y = 0 };
            next = new Vector2(PassTerrain.Centre(along) + Math.Clamp(next.X - PassTerrain.Centre(along), -reach, reach), along);
        }
        // A stone turns as far as it travels over the ground.
        var moved = WorldView.To3(next - stone.At);
        if (moved.LengthSquared() > 1e-10f)
            stone.Shape = new Basis(Vector3.Up.Cross(moved).Normalized(), moved.Length() / stone.Radius) * stone.Shape;
        stone.At = next;
        Place(stone);
        return true;
    }

    private static void Place(Stone stone) {
        float ground = stone.Floor ?? WorldView.StandsAt(stone.At).Y;
        stone.Node.Position = WorldView.To3(stone.At, ground + stone.Lift + stone.Radius * .7f);
        stone.Node.Basis = stone.Shape.Orthonormalized() * Basis.FromScale(stone.Scale);
        float fading = 1 - Math.Clamp((stone.Life - stone.Age) / StoneFade, 0, 1);
        if (fading > 0) SetFade(stone.Mesh, NatureShape.PlainRock, fading);
    }

    /// <summary>Throws a body's parts out from the blast, with a spray of blood where it stood.</summary>
    private void TearApart(BlastVictim victim, Blast blast, float floor) {
        var stood = WorldView.To3(victim.Pos, blast.CaveFloor ?? WorldView.StandsAt(victim.Pos).Y);
        var away = WorldView.To3(victim.Pos - blast.Pos).Normalized();
        if (!away.IsFinite() || away == Vector3.Zero) away = Vector3.Right;
        view.Burst(stood + Vector3.Up * .9f, Blood, 34, 6, .9f, Gravity, .07f, floor: stood.Y);
        var body = new Node3D();
        root.AddChild(body);
        body.Transform = new Transform3D(Basis.LookingAt(-away, Vector3.Up), stood);
        Node3D[] pieces;
        if (victim.Kind == BlastVictimKind.Wolf) pieces = WolfPieces(body);
        else {
            var rig = new ActorRig(victim.Kind == BlastVictimKind.Worker ? ActorSkin.Worker : ActorSkin.Player,
                victim.Kind == BlastVictimKind.Player ? view.ShirtOfPlayer(victim.Player) : null);
            body.AddChild(rig.Root);
            pieces = rig.Sever();
        }
        foreach (var piece in pieces) {
            var pose = piece.GlobalTransform;
            piece.GetParent().RemoveChild(piece);
            root.AddChild(piece);
            piece.GlobalTransform = pose;
            // The raw ends of a torn limb show red.
            Sphere(piece, .05f, Vector3.Zero, Flesh, null, 5);
            var outward = (away + new Vector3(Roll() - .5f, 0, Roll() - .5f) * 1.5f).Normalized();
            parts.Add(new Part {
                Node = piece,
                Velocity = outward * (2.5f + Roll() * 4.5f) + Vector3.Up * (4 + Roll() * 5),
                Spin = new Vector3(Roll() - .5f, Roll() - .5f, Roll() - .5f) * 22,
                Floor = floor,
            });
        }
        body.QueueFree();
    }

    /// <summary>A wolf in pieces: its head, trunk halves, legs and tail as rough lumps of fur.</summary>
    private static Node3D[] WolfPieces(Node3D body) {
        var pieces = new List<Node3D>();
        Node3D Piece(Vector3 at) { var piece = Pivot(body, at); pieces.Add(piece); return piece; }
        var head = Piece(new Vector3(0, .62f, .55f));
        Box(head, new Vector3(.2f, .2f, .26f), Vector3.Zero, Fur);
        Box(head, new Vector3(.11f, .1f, .2f), new Vector3(0, -.04f, .2f), DarkFur);
        Box(Piece(new Vector3(0, .58f, .2f)), new Vector3(.3f, .32f, .46f), Vector3.Zero, Fur);
        Box(Piece(new Vector3(0, .56f, -.28f)), new Vector3(.26f, .28f, .44f), Vector3.Zero, Fur);
        foreach (float side in (ReadOnlySpan<float>)[-.11f, .11f])
            foreach (float along in (ReadOnlySpan<float>)[.32f, -.4f])
                Box(Piece(new Vector3(side, .26f, along)), new Vector3(.08f, .5f, .09f), Vector3.Zero, DarkFur);
        Box(Piece(new Vector3(0, .6f, -.62f)), new Vector3(.07f, .07f, .36f), Vector3.Zero, DarkFur);
        return pieces.ToArray();
    }

    /// <summary>Flies a part, lands it in a pool of blood and lets it lie. False once it has sunk away.</summary>
    private bool Move(Part part, float dt) {
        part.Age += dt;
        if (part.Landed) {
            float sinking = part.Age - LieSeconds;
            if (sinking > 0) part.Node.Position += Vector3.Down * (dt * .25f);
            return sinking < SinkSeconds;
        }
        part.Velocity += Vector3.Down * (Gravity * dt);
        part.Node.Position += part.Velocity * dt;
        part.Node.Basis = (new Basis(part.Spin.Normalized(), part.Spin.Length() * dt) * part.Node.Basis).Orthonormalized();
        float ground = part.Floor + .07f;
        if (part.Node.Position.Y > ground || part.Velocity.Y > 0) return true;
        part.Node.Position = part.Node.Position with { Y = ground };
        if (part.Velocity.Length() > 3) {
            // A bounce: most of the speed is lost, and blood is left where it struck.
            part.Velocity = new Vector3(part.Velocity.X * .45f, -part.Velocity.Y * .3f, part.Velocity.Z * .45f);
            part.Spin *= .5f;
            view.Burst(part.Node.Position, Blood, 4, 1.6f, .4f, Gravity, .05f, floor: part.Floor);
            return true;
        }
        part.Landed = true;
        part.Age = 0;
        var pool = Cylinder(root, .2f + Roll() * .22f, .2f, .004f, part.Node.Position with { Y = part.Floor + .012f }, Pool, null, 10);
        // The pool goes when its part does.
        pool.Reparent(part.Node, true);
        return true;
    }

    private float Roll() => (float)rolls.NextDouble();
}
