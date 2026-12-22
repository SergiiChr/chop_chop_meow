using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Static ground dressing, short-lived particle effects and the developer animation review.</summary>
public partial class WorldView {
    private MeshInstance3D sandIsland = null!;
    private readonly Dictionary<Cliff, MeshInstance3D> minePlugs = new();
    private FishSchoolView lakeFish = null!;
    private readonly Random effectRandom = new(1337);
    private float Jitter() => (float)effectRandom.NextDouble();

    private void BuildGround(Node3D parent, Node3D warm) {
        InitializeDressing();
        // The meadow's colours: fine grass grain with occasional bare-earth flecks at the top of the ramp.
        var ramp = new Gradient { Offsets = new[] { 0f, .35f, .6f, .84f, .9f, 1f }, Colors = new[] { new Color("72895a"), new Color("7e9563"), new Color("889e6b"), new Color("91a573"), new Color("9a9467"), new Color("a39a6c") } };
        var noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin, Frequency = .045f, FractalOctaves = 4, FractalGain = .6f, Seed = 4271 };
        var grass = new NoiseTexture2D { Width = 512, Height = 512, Seamless = true, Noise = noise, ColorRamp = ramp };
        terrainView = new TerrainView(parent, camera, sun, grass, disturbanceTexture, sceneryShadeTexture, objectShadeTexture, World.Player);
        // Sea and its feathered bank follow the coastline at the valley's mouth.
        coast = ShorelineAppearance.BuildCoast(parent, warm, gravelPaths.Texture, EnvironmentReview);
        sandIsland = SandIslandView.Build(parent, warm, gravelPaths.Texture);
        coast.TrackIsland(sandIsland);
        lakeFish = LakeDressing.Build(parent, EnvironmentReview);
        foreach (var cliff in Cliff.All) BuildCliff(parent, cliff);
        BuildCaveMouthDark(parent);
        BuildPlacedEnvironment(parent);
    }

    /// <summary>
    /// The dark inside X1, seen from the valley: an unlit black box set into the mountain behind the mouth, open toward
    /// it, so whatever a look through the hole reaches past the cave's own rock is dark, as a cave is.
    /// It lies under the slope, behind the mountain's face, so it shows only through the hole.
    /// </summary>
    private static void BuildCaveMouthDark(Node3D parent) {
        var inward = ValleyCaves.Inward;
        var side = inward.Orthogonal();
        // Each corner is pushed in until it lies behind the mountain's face, which leans back as the terrain's slope does.
        Vector3 At(float depth, float across, float up) {
            var ground = ValleyCaves.Entrance + inward * depth + side * across;
            for (int push = 0; push < 200 && -Terrain.FromMountains(ground) < Math.Max(0, up) / DarkLean + DarkBehind; push++)
                ground += inward * .05f;
            return new Vector3(ground.X, up, ground.Y);
        }
        const float far = 9, half = 2.2f, low = -.6f, high = 2.5f;
        Func<float, float, Vector3>[] sides = [
            (u, v) => At(Mathf.Lerp(0, far, v), Mathf.Lerp(-half, half, u), low),
            (u, v) => At(Mathf.Lerp(0, far, u), Mathf.Lerp(-half, half, v), high),
            (u, v) => At(Mathf.Lerp(0, far, v), -half, Mathf.Lerp(low, high, u)),
            (u, v) => At(Mathf.Lerp(0, far, u), half, Mathf.Lerp(low, high, v)),
            (u, v) => At(far, Mathf.Lerp(-half, half, u), Mathf.Lerp(low, high, v)),
            (u, v) => At(0, Mathf.Lerp(-half, half, u), Mathf.Lerp(low, high, v)),
        ];
        // Every side, each a fine grid so it follows the face; the side toward the mouth is open where the hole is.
        const int cells = 16;
        var s = new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var wall in sides)
            for (int i = 0; i < cells; i++)
                for (int j = 0; j < cells; j++) {
                    float u0 = (float)i / cells, u1 = (float)(i + 1) / cells, v0 = (float)j / cells, v1 = (float)(j + 1) / cells;
                    if (wall == sides[^1] && Math.Abs(Mathf.Lerp(-half, half, (u0 + u1) / 2)) < Opening && Mathf.Lerp(low, high, (v0 + v1) / 2) < OpeningTop) continue;
                    var (a, b, c, d) = (wall(u0, v0), wall(u1, v0), wall(u1, v1), wall(u0, v1));
                    foreach (var corner in (ReadOnlySpan<Vector3>)[a, b, c, a, c, d]) s.AddVertex(corner);
                }
        var dark = new StandardMaterial3D { AlbedoColor = Colors.Black, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var box = new MeshInstance3D { Mesh = s.Commit(), MaterialOverride = dark, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(box);
    }

    /// <summary>Metres the dark behind X1 leans back for each metre up, as the terrain's slope does, and how far it stays behind the face.</summary>
    private const float DarkLean = 1.6f, DarkBehind = .15f;
    /// <summary>Metres to each side of X1's middle, and up, that the dark's side toward the mouth is open, a little more than the hole.</summary>
    private const float Opening = 1.4f, OpeningTop = 2.35f;

    /// <summary>A jagged wall of faceted columns with ore seams on the face and scree at its foot.</summary>
    private void BuildCliff(Node3D parent, Cliff cliff) {
        // Host rock follows the mountain; distinctive ore colors remain in the seams.
        (string[] rock, var seam, int seed) = cliff.Ore switch {
            ThingKind.Iron => (new[] { "686650", "716b56", "5b5e4c" }, Stone("b4622a", .5f), 11),
            ThingKind.Tin => (new[] { "656d5d", "717665", "586252" }, Stone("e9ebe4", .35f), 37),
            _ => (new[] { "535d4b", "606753", "495440" }, Stone("15161a", .5f, .3f), 23),
        };
        // Local +Z is the face, so everything toward the camera and the deposits is built on the positive side.
        var wall = Pivot(parent, new Vector3(cliff.Center.X, 0, cliff.Center.Y)); wall.Rotation = MineModel.Yaw(cliff.Face);
        var outcrop = MineModel.Outcrop(parent, cliff, rock);
        var plug = Add(outcrop, MineShape.Face, MineShape.Rock, new Vector3(0, 0, MineModel.PortalDepth - .035f));
        plug.Scale = new Vector3(MinePassage.MouthHalfWidth / MinePassage.HalfWidth, 1.77f / MinePassage.Ceiling, 1);
        minePlugs.Add(cliff, plug);
        var rng = new Random(seed);
        float R() => (float)rng.NextDouble();
        for (float x = -cliff.HalfLength - .4f; x <= cliff.HalfLength + .4f; x += .8f) {
            // The mine's outcrop replaces the middle of the wall and keeps the tunnel clear.
            if (Math.Abs(x) < 2.6f) continue;
            // The ends taper down so the wall reads as a rock outcrop rather than a cut block.
            float edge = 1 - Math.Clamp((Math.Abs(x) - cliff.HalfLength + 1.5f) / 2.5f, 0, 1) * .6f;
            float height = (2.8f + R() * 1.8f) * edge, z = -.4f + R() * .5f;
            Cylinder(wall, .95f + R() * .2f, .55f + R() * .25f, height, new Vector3(x, height / 2, z), Stone(rock[rng.Next(rock.Length)]), new Vector3((R() - .5f) * 8, R() * 360, (R() - .5f) * 8), 5);
            Sphere(wall, .55f + R() * .3f, new Vector3(x + (R() - .5f) * .4f, height + .05f, z - .1f), Stone(rock[rng.Next(rock.Length)]), new Vector3(1.2f, .6f, 1), 5);
            for (int i = 0; i < 2; i++)
                Box(wall, new Vector3(.35f + R() * .3f, .08f + R() * .06f, .12f), new Vector3(x + (R() - .5f) * .5f, .5f + R() * (height - .9f), z + .95f), seam, new Vector3(0, 0, (R() - .5f) * 40));
            for (int i = 0; i < 2; i++)
                Sphere(wall, .14f + R() * .16f, new Vector3(x + (R() - .5f) * .8f, .06f, 1.1f + R() * .6f), Stone(rock[rng.Next(rock.Length)]), new Vector3(1.2f, .6f, 1), 5);
        }
    }

    private static MultiMeshInstance3D Scatter(Node3D parent, Mesh mesh, List<(Transform3D At, Color Color)> items, ShaderMaterial material) {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = items.Count };
        for (int i = 0; i < items.Count; i++) { multi.SetInstanceTransform(i, items[i].At); multi.SetInstanceColor(i, items[i].Color); }
        var instance = new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        parent.AddChild(instance);
        return instance;
    }

    // ---------- Particles: chips, leaves, sparks, splashes, embers and smoke ----------

    private sealed class Particle {
        public MeshInstance3D Node = null!;
        public StandardMaterial3D Material = null!;
        public bool Live;
        public Vector3 Velocity;
        public float Age, Life, Gravity, Size, Grow, Floor;
    }

    private Node3D effects = null!;
    private readonly List<Particle> particles = new();
    private static readonly StandardMaterial3D ImpactBlood = Flat(new Color(.55f, .055f, .043f), true);
    private static readonly SphereMesh Mote = new() { Radius = .5f, Height = 1, RadialSegments = 6, Rings = 3 };

    private const int MaxParticles = 400;
    private void BuildEffects(Node3D parent) {
        effects = new Node3D { Name = "Effects" }; parent.AddChild(effects);
        // The whole pool and the dust's faded copies are made while loading, so a burst instantiates nothing mid-game.
        WarmFades(plopDust); WarmFades(ImpactBlood);
        for (int i = 0; i < MaxParticles; i++) {
            var particle = new Particle { Node = new MeshInstance3D { Mesh = Mote, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false } };
            effects.AddChild(particle.Node); particles.Add(particle);
        }
    }

    private static void WarmImpactBlood(Node3D stage) {
        var mote = Add(stage, Mote, ImpactBlood, Vector3.Zero);
        mote.Scale = Vector3.One * .05f;
        mote.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        var fading = Add(stage, Mote, ImpactBlood, Vector3.Right * .08f);
        fading.Scale = mote.Scale;
        fading.CastShadow = mote.CastShadow;
        SetFade(fading, ImpactBlood, .5f);
    }

    private Particle? FreeParticle() {
        foreach (var p in particles) if (!p.Live) return p;
        return null;
    }

    /// <summary>Spawns short-lived motes; negative gravity makes smoke and embers rise, and falling ones settle at the height of <paramref name="floor"/>.</summary>
    internal void Burst(Vector3 at, StandardMaterial3D material, int count, float speed, float life, float gravity,
        float size, float grow = 0, float floor = 0, Vector3 push = default) {
        for (int i = 0; i < count; i++) {
            if (FreeParticle() is not Particle particle) return;
            var direction = (new Vector3(Jitter() - .5f, Jitter() * .8f + .4f, Jitter() - .5f) + push).Normalized();
            particle.Node.MaterialOverride = particle.Material = material;
            particle.Node.Position = at;
            particle.Node.Visible = particle.Live = true;
            particle.Velocity = direction * speed * (.6f + Jitter() * .6f);
            particle.Age = 0; particle.Life = life * (.7f + Jitter() * .6f); particle.Gravity = gravity; particle.Size = size; particle.Grow = grow; particle.Floor = floor + .02f;
            particle.Node.Scale = Vector3.One * size;
        }
    }

    private readonly StandardMaterial3D plopDust = Flat(new Color(.8f, .76f, .68f, .7f));

    /// <summary>A ring of dust puffing out along the ground from the base of something just put down, <paramref name="radius"/> from its centre.</summary>
    private void Plop(Vector2 at, float radius) {
        const int count = 18;
        for (int i = 0; i < count; i++) {
            if (FreeParticle() is not Particle particle) return;
            float angle = (i + Jitter() * .6f) / count * Mathf.Tau;
            var outward = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            particle.Node.MaterialOverride = particle.Material = plopDust;
            particle.Node.Position = To3(at, .12f) + outward * radius * .9f;
            particle.Node.Visible = particle.Live = true;
            particle.Velocity = outward * (1 + Jitter() * .6f) + Vector3.Up * (.35f + Jitter() * .35f);
            particle.Age = 0; particle.Life = .7f + Jitter() * .4f; particle.Gravity = -.15f; particle.Size = .3f + Jitter() * .12f; particle.Grow = 1.8f;
            particle.Node.Scale = Vector3.One * particle.Size;
        }
    }

    private void UpdateEffects(float dt) {
        if (dt <= 0) return;
        foreach (var p in particles) {
            if (!p.Live) continue;
            p.Age += dt;
            if (p.Age >= p.Life) { p.Node.Visible = p.Live = false; continue; }
            p.Velocity += Vector3.Down * p.Gravity * dt;
            var position = p.Node.Position + p.Velocity * dt;
            // Chips and droplets settle on the ground instead of sinking through it.
            if (position.Y < p.Floor && p.Gravity > 0) { position.Y = p.Floor; p.Velocity = Vector3.Zero; }
            p.Node.Position = position;
            float t = p.Age / p.Life;
            p.Node.Scale = Vector3.One * p.Size * (1 + p.Grow * t) * (p.Grow > 0 ? 1 : 1 - t * t);
            if (p.Grow > 0) SetFade(p.Node, p.Material, t);
        }
    }

    // ---------- Developer animation review ----------

    private static readonly (string Name, ActorSkin Skin, ActorAction Action)[] ReviewClips =
    {
        ("player jog", ActorSkin.Player, ActorAction.Jog), ("player run", ActorSkin.Player, ActorAction.Run), ("player axe", ActorSkin.Player, ActorAction.Chop), ("player steel axe", ActorSkin.Player, ActorAction.SteelChop), ("player axe swing", ActorSkin.Player, ActorAction.SteelAxeSwing), ("player axe sweep", ActorSkin.Player, ActorAction.SteelAxeSweep), ("player torch swing", ActorSkin.Player, ActorAction.TorchSwing),
        ("player pick", ActorSkin.Player, ActorAction.Mine), ("player steel pick", ActorSkin.Player, ActorAction.SteelMine), ("player gather", ActorSkin.Player, ActorAction.Gather),
        ("player pickaxe strike", ActorSkin.Player, ActorAction.PickStrike),
        ("player shovel strike", ActorSkin.Player, ActorAction.ShovelStrike),
        ("player steel hammer strike", ActorSkin.Player, ActorAction.SteelHammerStrike),
        ("player mallet strike", ActorSkin.Player, ActorAction.MalletStrike),
        ("player stone chisel strike", ActorSkin.Player, ActorAction.StoneChiselStrike),
        ("player steel chisel strike", ActorSkin.Player, ActorAction.SteelChiselStrike),
        ("player rake strike", ActorSkin.Player, ActorAction.RakeStrike),
        ("player net strike", ActorSkin.Player, ActorAction.NetStrike),
        ("player bucket strike", ActorSkin.Player, ActorAction.BucketStrike),
        ("player hammer", ActorSkin.Player, ActorAction.Hammer), ("player pump", ActorSkin.Player, ActorAction.Pump), ("player punch", ActorSkin.Player, ActorAction.Attack),
        ("player idle", ActorSkin.Player, ActorAction.Idle), ("worker walk", ActorSkin.Worker, ActorAction.Walk), ("worker axe", ActorSkin.Worker, ActorAction.Chop),
        ("worker pick", ActorSkin.Worker, ActorAction.Mine), ("worker carry", ActorSkin.Worker, ActorAction.Carry), ("worker gather", ActorSkin.Worker, ActorAction.Gather),
        ("worker hammer", ActorSkin.Worker, ActorAction.Hammer), ("worker pump", ActorSkin.Worker, ActorAction.Pump), ("worker idle", ActorSkin.Worker, ActorAction.Idle),
        ("worker sit", ActorSkin.Worker, ActorAction.Sit), ("worker sit on rock", ActorSkin.Worker, ActorAction.Perch), ("player pick up", ActorSkin.Player, ActorAction.PickUp), ("player craft", ActorSkin.Player, ActorAction.Craft),
        ("player grind", ActorSkin.Player, ActorAction.Grind), ("worker grind", ActorSkin.Worker, ActorAction.Grind),
        ("player rake", ActorSkin.Player, ActorAction.Rake), ("worker rake", ActorSkin.Worker, ActorAction.Rake),
        ("player net", ActorSkin.Player, ActorAction.NetSwing), ("player twist rope", ActorSkin.Player, ActorAction.TwistRope), ("worker twist rope", ActorSkin.Worker, ActorAction.TwistRope),
        ("player shovel", ActorSkin.Player, ActorAction.Dig), ("worker shovel", ActorSkin.Worker, ActorAction.Dig),
        ("player jog turns", ActorSkin.Player, ActorAction.Jog), ("player run turns", ActorSkin.Player, ActorAction.Run),
        ("player cabin", ActorSkin.Player, ActorAction.Walk), ("player jog back", ActorSkin.Player, ActorAction.Jog), ("player run back", ActorSkin.Player, ActorAction.Run),
        ("player run side", ActorSkin.Player, ActorAction.Run), ("player run stop", ActorSkin.Player, ActorAction.Run), ("player jog stop", ActorSkin.Player, ActorAction.Jog), ("player torch move", ActorSkin.Player, ActorAction.TorchSwing),
        ("player barrel", ActorSkin.Player, ActorAction.Walk), ("worker barrel", ActorSkin.Worker, ActorAction.Carry),
        ("player shotgun aim", ActorSkin.Player, ActorAction.Aim), ("player shotgun step", ActorSkin.Player, ActorAction.Aim),
        ("player shotgun tilt", ActorSkin.Player, ActorAction.Aim), ("player shotgun torch", ActorSkin.Player, ActorAction.Aim),
        ("player shotgun shoot", ActorSkin.Player, ActorAction.Aim), ("player shotgun sprint", ActorSkin.Player, ActorAction.Run),
        ("player shotgun strike", ActorSkin.Player, ActorAction.ShotgunStrike),
    };
    /// <summary>Seconds each key is held in a back clip, which presses D and A in turn.</summary>
    private const float ReviewBackSeconds = 1.2f;
    /// <summary>The back clips' movement, braking at each change of key as the player's does.</summary>
    private Momentum reviewMomentum;
    /// <summary>The cabin clip's stages and when each starts, in seconds of its loop: up to the door, in at a walk, out, knock on the door, in at a run.</summary>
    private static readonly (float At, Doorway Stage)[] ReviewDoorway = { (0, Doorway.None), (2, Doorway.Entering), (4, Doorway.Leaving), (6, Doorway.Knocking), (7.5f, Doorway.Tugged) };
    private const float ReviewDoorwayLoop = 10.5f;
    private HutProp? reviewCabin;
    /// <summary>The cabin the cabin clip plays at, at the middle of the ground.</summary>
    private static readonly Thing ReviewHut = new() { Kind = ThingKind.Hut };
    /// <summary>How far from the cabin clip's door the player is still seen, before the walls hide them.</summary>
    private const float ReviewSeen = 1.75f;
    /// <summary>Seconds each key is held in a turns clip, which presses A, W, D and S in turn.</summary>
    private const float ReviewKeySeconds = .35f;
    private static readonly string[] ReviewWolves = { "wolf idle", "wolf trot", "wolf gallop", "wolf leap", "wolf feed", "wolf fall", "wolf hit" };
    private readonly List<ActorRig> reviewRigs = new();
    private readonly List<WolfModel> reviewWolves = new();
    private Node3D? review;
    private static readonly Vector3 ScreenRight = new Vector3(1, 0, -1).Normalized(), ScreenDown = new Vector3(1, 0, 1).Normalized();
    private static Vector3 ReviewCenter => new(0, 1, 0);
    private static Vector3 ReviewSpot(int index) => ScreenRight * ((index % 7 - 3) * 2f) + ScreenDown * ((index / 7 - 2f) * 3.3f);
    /// <summary>The clip <c>--animation-clip</c> names, shown alone and close up, moving across marked ground at its speed in the world; -1 shows every clip.</summary>
    private static readonly string? ReviewRequestedClip = Launch.Value("--animation-clip");
    private static readonly int ReviewClip = Array.FindIndex(ReviewClips, clip => clip.Name == ReviewRequestedClip);
    /// <summary>Wolf close-ups for <c>--animation-clip</c>; the leap, hit, feed, snap and brace play against a player the way SyncWolves sets them up.</summary>
    /// <summary>How fast, in metres a second, a wolf in the review gallops, and how many seconds the turn clip takes to go out and back.</summary>
    private const float ReviewGallop = 6.3f, ReviewTurnLoop = 4;
    private static readonly string[] WolfClips = { "wolf idle", "wolf howl", "wolf walk", "wolf trot", "wolf gallop", "wolf strike", "wolf speeds", "wolf turn", "wolf leap", "wolf hit", "wolf feed", "wolf fall", "wolf snap", "wolf miss", "wolf brace" };
    private static readonly int ReviewWolfClip = Array.IndexOf(WolfClips, ReviewRequestedClip);
    private static readonly string? WaterReview = ReviewRequestedClip switch {
        "worker bucket roof" => Bucket.Item,
        "worker bottle roof" => Water.Looks[^1],
        _ => null
    };
    private string? ReviewCloseUpName => WaterReview != null ? ReviewRequestedClip : ReviewClip >= 0 ? ReviewClips[ReviewClip].Name : ReviewWolfClip >= 0 ? WolfClips[ReviewWolfClip] : null;
    /// <summary>The camera's pitch in degrees for <c>--animation-pitch</c>, low for a side view; the game's otherwise.</summary>
    private static readonly float ReviewPitch = Launch.Number("--animation-pitch", Pitch);
    /// <summary>How many times closer <c>--animation-zoom</c> brings the review's camera, for a look at a face or a paw.</summary>
    private static readonly float ReviewZoom = Launch.Number("--animation-zoom", 1);
    /// <summary>Degrees <c>--animation-turn</c> turns the close-up clip's rig from where it moves, to see it from the front or behind.</summary>
    private static readonly float ReviewTurn = Launch.Number("--animation-turn", 0);
    /// <summary>
    /// How far from the close-up's actor <c>--animation-target</c> stands what a blow works, the tree, rock, anvil, bench or stump it
    /// lands on, in metres from its spot; by default as far as a player stops from it to work it.
    /// </summary>
    private static readonly float ReviewTargetAt = Launch.Number("--animation-target", 1.3f);
    /// <summary>What the close-up's blow works, and its model, built once the clip starts.</summary>
    private (Thing Thing, Prop Prop)? reviewTarget;
    private (Wolf Model, WolfModel Rig)? reviewWeaponTarget;
    private float? reviewWeaponHitAt;
    /// <summary>The close-up clip's actor, moved and posed the way the game moves and poses everyone.</summary>
    private readonly ActorState reviewActor = new();

    /// <summary>Tiles a second an action carries an actor across the ground.</summary>
    private float ReviewSpeed(ActorAction action) => action switch {
        ActorAction.Walk or ActorAction.Carry => World.WorkerSpeed,
        ActorAction.Jog => World.Data.MoveSpeed(sprinting: false),
        ActorAction.Run => World.Data.MoveSpeed(sprinting: true),
        _ => 0
    };

    /// <summary>Hides the world and lays plain ground of this radius for the review to stand on.</summary>
    private Node3D ReviewStage(float radius) {
        scene.Visible = people.Visible = false;
        var stage = new Node3D(); AddChild(stage);
        Cylinder(stage, radius, radius, .02f, new Vector3(0, -.01f, 0), Mat("4b5e45", 1), null, 32);
        return stage;
    }

    /// <summary>Plain ground with marks every half metre along the track, which show whether a planted foot slides.</summary>
    private Node3D ReviewTrack() {
        var stage = ReviewStage(60);
        for (int i = -60; i <= 60; i++) Box(stage, new Vector3(.03f, .005f, i % 2 == 0 ? .5f : .25f), ScreenRight * (i * .5f), Mat(i % 2 == 0 ? "d8cfb4" : "8e9478", 1), new Vector3(0, 45, 0));
        return stage;
    }

    private void UpdateClipReview(float dt) {
        var (_, skin, action) = ReviewClips[ReviewClip];
        if (review == null) {
            review = ReviewTrack();
            var rig = new ActorRig(skin);
            review.AddChild(rig.Root); reviewRigs.Add(rig);
            // A blow plays against what it works, standing where it does when the player stops to work it and turned the way the views turn the actor.
            if (ReviewWorked(action) is ThingKind kind) {
                var target = new Thing { Id = ReviewTargetId, Kind = kind, Remaining = kind == ThingKind.LeafSpot ? World.LeavesPerSpot : 1, Pos = new Vector2(ScreenRight.X, ScreenRight.Z).Rotated(-Mathf.DegToRad(ReviewTurn)) * ReviewTargetAt };
                var prop = WorldModels.Build(target);
                prop.Root.Position = To3(target.Pos);
                // A stump stands where its tree's trunk did, as the world view places it.
                if (prop is DugProp dug) prop.Body.Position = dug.Seat;
                // A tree's leaves would hide the swing: only its trunk and branches show, which the leaves are drawn by their own shader over.
                if (prop is TreeProp tree)
                    foreach (var part in tree.Sway.GetChildren()) if (part is MeshInstance3D mesh && mesh.GetActiveMaterial(0) is ShaderMaterial) mesh.Visible = false;
                review.AddChild(prop.Root);
                reviewTarget = (target, prop);
            }
            if (Launch.Has("--animation-target") && WeaponSwing.Of(action) != null) {
                var toward = new Vector2(ScreenRight.X, ScreenRight.Z).Rotated(-Mathf.DegToRad(ReviewTurn));
                var wolf = new Wolf { Pos = toward * ReviewTargetAt, Heading = (-toward).Angle() };
                var wolfRig = new WolfModel();
                review.AddChild(wolfRig.Root);
                reviewWeaponTarget = (wolf, wolfRig);
            }
        }
        if (ReviewClips[ReviewClip].Name == "player cabin") { ReviewCabin(dt); return; }
        string clip = ReviewClips[ReviewClip].Name;
        if (action is ActorAction.Aim || clip == "player shotgun sprint") { ReviewShotgun(clip, dt); return; }
        if (clip.EndsWith(" back") || clip.EndsWith(" side") || clip.EndsWith(" stop")) {
            // The keys of a turn, each held a while, as the player's own momentum answers them: D then A run the actor one
            // way, brake it, turn it round and run it back; D, W, A then S swing it round each corner of a square; and D
            // held then let go sets off and halts.
            int beat = (int)(Elapsed / ReviewBackSeconds);
            var wanted = clip.EndsWith(" back") ? PlayerControl.KeyDirection(beat % 2 == 0 ? 1 : -1, 0)
                : clip.EndsWith(" stop") ? beat % 2 == 0 ? PlayerControl.KeyDirection(1, 0) : Vector2.Zero
                : (beat % 4) switch { 0 => PlayerControl.KeyDirection(1, 0), 1 => PlayerControl.KeyDirection(0, -1), 2 => PlayerControl.KeyDirection(-1, 0), _ => PlayerControl.KeyDirection(0, 1) };
            var step = reviewMomentum.Advance(wanted, dt) * ReviewSpeed(action) * dt;
            var shown = ActorAnimation.InStep(step == Vector2.Zero ? ActorAction.Idle : action, reviewMomentum.Step, action == ActorAction.Run);
            reviewActor.Update(reviewActor.Position + step, shown, reviewActor.Position + reviewMomentum.Heading, dt);
            Pose(reviewRigs[0], reviewActor, null);
            return;
        }
        if (clip == "player torch move") {
            // Jogging along the track, the player swings a torch every beat: ahead, to one side, behind and to the other.
            var way = new Vector2(ScreenRight.X, ScreenRight.Z);
            int beat = (int)(Elapsed / ReviewBackSeconds);
            bool swinging = Elapsed - beat * ReviewBackSeconds < ActorAnimation.Duration(action);
            var at = reviewActor.Position + way * ReviewSpeed(ActorAction.Jog) * dt;
            reviewActor.Update(at, swinging ? action : ActorAction.Jog, at + way, dt, swingAim: swinging ? way.Rotated(beat % 4 * MathF.PI / 2) : null);
            Pose(reviewRigs[0], reviewActor, null, torch: true);
            reviewRigs[0].Flame.Visible = true;
            return;
        }
        if (ReviewClips[ReviewClip].Name.EndsWith(" turns")) {
            // A, W, D then S, each held a moment, turn the actor about a small square the way the keys turn the player.
            int key = (int)(Elapsed / ReviewKeySeconds) % 4;
            var heading = key switch { 0 => PlayerControl.KeyDirection(-1, 0), 1 => PlayerControl.KeyDirection(0, -1), 2 => PlayerControl.KeyDirection(1, 0), _ => PlayerControl.KeyDirection(0, 1) };
            reviewActor.Update(reviewActor.Position + heading * ReviewSpeed(action) * dt, action, reviewActor.Position + heading, dt);
            Pose(reviewRigs[0], reviewActor, null);
            return;
        }
        if (reviewTarget is var (worked, model)) {
            // The actor stands facing what it works and lands each blow on it, as the game has them.
            reviewActor.Update(Vector2.Zero, action, worked.Pos, dt);
            reviewActor.Mark = action == ActorAction.Rake ? To3(worked.Pos) : strikes.At(worked, reviewActor.Position, action, model);
            Pose(reviewRigs[0], reviewActor, Grade(ActorAnimation.Tool(action), null, null));
            if (action == ActorAction.Rake) Work(reviewActor, worked, reviewRigs[0]);
            return;
        }
        if (reviewWeaponTarget is { } pair && WeaponSwing.Of(action) is WeaponSwing weapon) {
            ReviewWeaponStrike(weapon, pair.Model, pair.Rig, dt);
            return;
        }
        // The actor crosses 40 metres of track, then starts over; the jump back carries its last place with it, so it stays one step.
        var track = new Vector2(ScreenRight.X, ScreenRight.Z);
        float speed = ReviewClips[ReviewClip].Name == "player barrel"
            ? World.Data.WalkSpeed * Barrel.Speed(Barrel.Capacity) : ReviewSpeed(action);
        float along = Mathf.PosMod(Elapsed * speed + 20, 40) - 20;
        if (reviewActor.Position.Dot(track) > along + 1) reviewActor.Position -= track * 40;
        reviewActor.Update(track * along, action, track * (along + 1), dt);
        Pose(reviewRigs[0], reviewActor, ActorAnimation.Tool(action), torch: action == ActorAction.TorchSwing,
            barrel: ReviewClips[ReviewClip].Name.EndsWith(" barrel"));
        reviewRigs[0].Flame.Visible = action == ActorAction.TorchSwing;
        reviewRigs[0].Root.Rotation += new Vector3(0, Mathf.DegToRad(ReviewTurn), 0);
    }

    /// <summary>The shotgun clips' player, who holds a loaded shotgun, and how long their loop is.</summary>
    private PlayerState? reviewShooter;
    private const float ShotgunLoop = 6;
    private float reviewShotAt = -1;

    /// <summary>
    /// The shotgun clips, each a loop of six seconds: the aim swept from side to side, steps taken each way under a
    /// steady aim, the barrels tilted down to the feet and up, both barrels fired and reloaded, the same with a torch
    /// in the left hand, and a sprint with the gun lowered between two stretches of aiming.
    /// </summary>
    private void ReviewShotgun(string clip, float dt) {
        var rig = reviewRigs[0];
        if (reviewShooter == null) {
            reviewShooter = new PlayerState { Id = 9001 };
            var carried = Shotguns.Empty(1);
            carried.Contents!.Add(Shotguns.Shell, Shotguns.Barrels);
            reviewShooter.Backpack.Add(carried);
            reviewShooter.Selected = carried.Key;
        }
        var who = reviewShooter;
        var barrels = who.Backpack.Object(who.Selected)!.Contents!;
        float time = Elapsed % ShotgunLoop;
        var track = new Vector2(ScreenRight.X, ScreenRight.Z);
        var aim = track.Rotated(-Mathf.DegToRad(ReviewTurn));
        var step = Vector2.Zero;
        bool torch = clip == "player shotgun torch";
        who.Sprinting = false;
        who.AimPitch = 0;
        switch (clip) {
            case "player shotgun tilt":
                // Down at the ground two steps ahead, level, up at a treetop, and one shot each way.
                who.AimPitch = Mathf.DegToRad(time < 3 ? -50 * MathF.Sin(time / 3 * MathF.PI) : 40 * MathF.Sin((time - 3) / 3 * MathF.PI));
                foreach (float fires in (ReadOnlySpan<float>)[1.5f, 4.5f])
                    if (time >= fires && reviewShotAt < fires) ReviewShot(who, aim, PelletEnd.Ground);
                break;
            case "player shotgun aim":
                aim = aim.Rotated(Mathf.DegToRad(100) * MathF.Sin(time / ShotgunLoop * Mathf.Tau));
                break;
            case "player shotgun step":
                // D, S, A and W in turn, a second each, with a second standing between rounds.
                step = (int)time switch { 1 => PlayerControl.KeyDirection(1, 0), 2 => PlayerControl.KeyDirection(0, 1), 3 => PlayerControl.KeyDirection(-1, 0), 4 => PlayerControl.KeyDirection(0, -1), _ => Vector2.Zero };
                break;
            case "player shotgun sprint":
                who.Sprinting = time is >= 1.5f and < 3.5f;
                step = time is >= 1 and < 4 ? track : Vector2.Zero;
                break;
            default:
                // Both barrels, then the reload.
                foreach (float fires in (ReadOnlySpan<float>)[.6f, 1.3f])
                    if (time >= fires && reviewShotAt < fires) {
                        barrels.Remove(Shotguns.Shell, 1); barrels.Add(Shotguns.Casing, 1);
                        ReviewShot(who, aim, PelletEnd.Spent);
                    }
                float reloading = time - 2;
                who.ReloadShells = reloading is >= 0 and < 2.15f ? Shotguns.Barrels : 0;
                who.ReloadTime = Math.Max(0, reloading);
                if (reloading >= Shotguns.EjectAt) barrels.Remove(Shotguns.Casing, Shotguns.Barrels);
                for (int shell = 0; shell < Shotguns.Barrels; shell++)
                    if (reloading >= Shotguns.OpenSeconds + shell * Shotguns.ShellSeconds + Shotguns.SeatAt && barrels[Shotguns.Shell] <= shell) barrels.Add(Shotguns.Shell, 1);
                break;
        }
        reviewShotAt = time;
        who.Aim = aim.Angle();
        float speed = World.Data.MoveSpeed(who.Sprinting);
        var at = reviewActor.Position + step * speed * dt;
        // The loop starts where the last one did.
        if (Elapsed % ShotgunLoop < dt) at = Vector2.Zero;
        bool aims = !who.Sprinting;
        var shown = aims ? ActorAction.Aim : ActorAction.Run;
        reviewActor.Update(at, shown, aims ? at + aim : at + step, dt, backing: aims);
        var pose = StandingPose(rig, reviewActor, null, dt);
        var hold = shotguns.HoldOf(who.Id, rig);
        float aimYaw = ActorAnimation.Yaw(aim, reviewActor.Yaw);
        pose = shotguns.Pose(hold, rig, pose, who, reviewActor, rig.Root.Rotation.Y, aimYaw, dt, who.ReloadTime, torch);
        ShowStanding(rig, reviewActor, pose, null, torch, null, dt, false, null);
        rig.Flame.Visible = torch;
        shotguns.Place(hold, rig, who, reviewActor, World, aimYaw, rig.Root.Rotation.Y);
        shotguns.Update(dt);
        UpdateEffects(dt);
    }

    /// <summary>Draws a shot from the review shooter along their aim and tilt, its pellets fanned evenly and flying 12 m.</summary>
    private void ReviewShot(PlayerState who, Vector2 aim, PelletEnd end) {
        var pellets = new Pellet[Shotguns.Pellets];
        for (int i = 0; i < pellets.Length; i++) {
            float off = Mathf.DegToRad(Shotguns.SpreadDegrees) * (i / 4f - 1), pitch = who.AimPitch + off * (i % 3 - 1);
            // One aimed down comes to earth; the rest fly on.
            float lands = pitch < -.02f ? Shotguns.MuzzleHeight / MathF.Tan(-pitch) : float.MaxValue;
            pellets[i] = new(aim.Angle() + off, pitch, Math.Min(12, lands), lands < 12 ? PelletEnd.Ground : end);
        }
        shotguns.Show(new Shot(who.Id, reviewActor.Position, Shotguns.MuzzleHeight, aim, who.AimPitch, null, pellets));
    }

    /// <summary>Shows a weapon landing only when it touches the review wolf through the combat hitbox.</summary>
    private void ReviewWeaponStrike(WeaponSwing weapon, Wolf target, WolfModel model, float dt) {
        var toward = target.Pos.Normalized();
        reviewActor.Update(Vector2.Zero, weapon.Action, target.Pos, dt, swingAim: toward);
        Pose(reviewRigs[0], reviewActor, weapon.Item);
        if (reviewWeaponHitAt == null &&
            weapon.TouchesDuring(Vector2.Zero, toward, target, Math.Max(0, reviewActor.PreviousTime), reviewActor.Time)) {
            reviewWeaponHitAt = reviewActor.Time;
            if (weapon.IsBucket) Sounds?.Play("bucket_hit");
        }
        float since = reviewActor.Time - (reviewWeaponHitAt ?? float.PositiveInfinity);
        bool hit = since >= 0;
        float recoil = hit ? Mathf.SmoothStep(0, .35f, since) * .42f : 0;
        model.Root.Position = To3(target.Pos + toward * recoil);
        model.Root.Rotation = new Vector3(0, ActorAnimation.Yaw(-toward, 0), 0);
        if (hit && since < WolfModel.RecoilSeconds) model.Recoil(since / WolfModel.RecoilSeconds, dt);
        else model.Stand(Elapsed, dt, false);
    }

    /// <summary>The id the close-up's target is built with, which picks its look: a tree of middling height, and a rock and a stump like it.</summary>
    private const int ReviewTargetId = 1035;

    /// <summary>What a close-up shows the actor working on, if the action has a target.</summary>
    private static ThingKind? ReviewWorked(ActorAction action) =>
        action == ActorAction.Rake ? ThingKind.LeafSpot : ActorAnimation.Works(action) is [var kind, ..] ? kind : null;

    /// <summary>
    /// A player walks up to a cabin at the middle of the ground and through each doorway stage as the game shows them:
    /// in at a walk, out, knocking on the shut door, and in at a run after a moment of being tugged back.
    /// </summary>
    private void ReviewCabin(float dt) {
        if (reviewCabin == null) { reviewCabin = (HutProp)WorldModels.Build(ReviewHut); review!.AddChild(reviewCabin.Root); }
        var door = Doorways.DoorPoint(ReviewHut);
        float time = Elapsed % ReviewDoorwayLoop;
        // Starting over puts the player back on the ground in front of the cabin.
        if (time < dt) reviewActor.OnSteps = false;
        int stage = ReviewDoorway.Length - 1;
        while (ReviewDoorway[stage].At > time) stage--;
        float start = ReviewDoorway[stage].At, end = stage + 1 < ReviewDoorway.Length ? ReviewDoorway[stage + 1].At : ReviewDoorwayLoop;
        var now = ReviewDoorway[stage].Stage;
        (Vector2 At, Vector2 Facing, ActorAction Action, bool Backing) shown;
        if (now == Doorway.None) {
            float walked = Math.Clamp((time - start) / 1.6f, 0, 1);
            var from = door - DoorwayPath.IntoCabin * 2;
            var action = walked < 1 ? ActorAction.Jog : ActorAction.Idle;
            shown = (from.Lerp(door, walked), door + DoorwayPath.IntoCabin, action, false);
        } else if (now == Doorway.Tugged) {
            // Half way into a run in, the player is tugged back out a metre, then runs in from there as one who goes for the cabin again.
            float run = time - start, tugged = run - Doorways.RushSeconds / 2;
            var tuggedTo = door + Doorways.OutOfDoor * DoorTug.TugDistance;
            var part = run < Doorways.RushSeconds / 2 ? Doorway.Entering : tugged < DoorTug.TugSeconds ? Doorway.Tugged : Doorway.Entering;
            if (part != reviewActor.Stage) { reviewActor.Stage = part; reviewActor.StageFrom = reviewActor.Position; }
            shown = run < Doorways.RushSeconds / 2 ? DoorwayView.DoorStep(Doorway.Entering, door, door, reviewActor.StageFrom, run, Doorways.RushSeconds, true, 0)
                : tugged < DoorTug.TugSeconds ? DoorwayView.DoorStep(Doorway.Tugged, door, door, reviewActor.StageFrom, tugged, DoorTug.TugSeconds, true, DoorTug.TugDistance)
                : DoorwayView.DoorStep(Doorway.Entering, door, tuggedTo, reviewActor.StageFrom, tugged - DoorTug.TugSeconds, Doorways.RushSeconds, true, 0);
        } else {
            if (now != reviewActor.Stage) { reviewActor.Stage = now; reviewActor.StageFrom = reviewActor.Position; }
            float seconds = now switch { Doorway.Knocking => Doorways.KnockLead + Doorways.KnockSeconds, Doorway.Leaving => Doorways.LeaveSeconds, _ => Doorways.EnterSeconds };
            shown = DoorwayView.DoorStep(now, door, door, reviewActor.StageFrom, time - start, seconds, false, 0);
        }
        bool open = now is Doorway.Entering or Doorway.Leaving or Doorway.Tugged && shown.At.DistanceTo(door) < ReviewSeen;
        DoorwayView.SwingDoor(reviewCabin, open, dt, Doorways.ShutSeconds, false);
        reviewActor.Update(shown.At, shown.Action, shown.Facing, dt, shown.Backing);
        Pose(reviewRigs[0], reviewActor, null, door: new DoorShown(shown.At, shown.Facing, shown.Action, door, shown.Backing, 0, 0, 0), dt: dt);
        reviewRigs[0].Root.Visible = shown.At.DistanceTo(door) < ReviewSeen || now is Doorway.None or Doorway.Knocking;
    }

    private WolfModel? reviewWolf;
    /// <summary>The player a wolf close-up leaps at, punches it or lies under it.</summary>
    private readonly ActorState reviewPerson = new();
    private float reviewGround, reviewLunge;
    /// <summary>The way the game has turned the galloping wolf of <c>wolf turn</c>, and how fast it turns.</summary>
    private float reviewFacing = Mathf.Pi / 2, reviewTurning;

    /// <summary>The speeds clip's pace: stand, walk, trot, gallop, then slow back down to a stand over 11 seconds.</summary>
    private static float ReviewSpeeds(float time) {
        ReadOnlySpan<float> at = stackalloc float[] { 0, 1, 2, 3.5f, 4.5f, 6, 7, 8.5f, 10, 11 }, speed = stackalloc float[] { 0, 0, 1.1f, 1.1f, 3, 3, 6.3f, 6.3f, 0, 0 };
        for (int i = 1; i < at.Length; i++)
            if (time < at[i]) return Mathf.Lerp(speed[i - 1], speed[i], Ease((time - at[i - 1]) / (at[i] - at[i - 1])));
        return 0;
    }

    /// <summary>
    /// A wolf close-up: moving clips run along the marked track at their pace, and the others play against a player standing at the middle and facing the wolf, as SyncWolves times them.
    /// </summary>
    private void UpdateWolfClipReview(float dt) {
        string clip = WolfClips[ReviewWolfClip];
        var track = new Vector2(ScreenRight.X, ScreenRight.Z);
        if (review == null) {
            review = ReviewTrack();
            reviewWolf = new WolfModel(); review.AddChild(reviewWolf.Root);
            if (clip is "wolf leap" or "wolf hit" or "wolf feed" or "wolf snap" or "wolf brace") { var rig = new ActorRig(ActorSkin.Player); review.AddChild(rig.Root); reviewRigs.Add(rig); }
            // The player starts facing the wolf, rather than turning to it on the spot, or on the ground in the feeding clip.
            reviewPerson.Yaw = ActorAnimation.Yaw(track, 0);
        }
        var wolf = reviewWolf!;
        // Moving wolves head along the track; the rest face back toward the player at the middle.
        bool moving = clip is "wolf walk" or "wolf trot" or "wolf gallop" or "wolf strike" or "wolf speeds";
        wolf.Root.Rotation = new Vector3(0, ActorAnimation.Yaw(moving ? track : -track, 0) + Mathf.DegToRad(ReviewTurn), 0);
        var place = Vector3.Zero;
        var person = ActorAction.Idle;
        float downed = 0;
        switch (clip) {
            case "wolf idle": wolf.Stand(Elapsed, dt, Elapsed % 8 > 4); break;
            case "wolf howl": wolf.Howl(Elapsed % (World.Data.LoneHowlSeconds + 1) / World.Data.LoneHowlSeconds, dt); break;
            case "wolf fall": {
                    // Thrown back by the killing blow while in the air, as a carcass is.
                    float dying = Math.Clamp((Elapsed % 2.2f - .4f) / WolfModel.FallSeconds, 0, 1), thrown = Math.Min(1, dying / WolfModel.ThrowShare);
                    wolf.Fall(dying); place = To3(track * (.7f * thrown - .35f));
                    break;
                }
            case "wolf feed": {
                    // Tearing at the side of the fallen player's belly.
                    wolf.Feed(Elapsed, dt, false);
                    var (feeds, facing) = WolfFeeding.Seat(WolfFeeding.Lying(reviewPerson.Position, ActorAnimation.Forward(reviewPerson.Yaw)), WolfFeeding.SideSpot(8, BodySide.Left));
                    (place, wolf.Yaw) = (wolf.StandsAt(feeds), ActorAnimation.Yaw(Vector2.FromAngle(facing), 0));
                    wolf.Root.Rotation = new Vector3(0, wolf.Yaw, 0);
                    person = ActorAction.Devoured; downed = 1;
                    break;
                }
            case "wolf leap": {
                    float wind = Elapsed % 3.2f - .6f, air = wind - WolfSnap.Windup;
                    float progress = Math.Clamp(air / World.LeapSeconds, 0, 1);
                    float length = WolfSnap.Windup + World.LeapSeconds;
                    float gap = Mathf.Lerp(3, WolfSnap.ThroatJawsAhead + .12f, Math.Clamp(wind / length, 0, 1));
                    place = To3(track * gap, Movement.Rise(progress * World.LeapSeconds, World.LeapSeconds));
                    wolf.Toward = track;
                    if (wind < 0) {
                        wolf.Pinned = 0; wolf.Stand(Elapsed, dt, true);
                    } else if (air <= 0) wolf.Move(dt * (3 - WolfSnap.ThroatJawsAhead - .12f) / length, dt, true, false);
                    else if (progress < 1)
                        wolf.Leap(progress, dt, jawsUp: Knockdown.Throat(Vector3.Zero, Vector2.Up, 0).Y);
                    else {
                        wolf.Pinned += dt;
                        PinAt(wolf, Vector2.Zero, FeedingSpots.PawsOnChest(wolf, reviewRigs[0]), Elapsed, dt);
                        place = To3(WolfHunt.OverThroat(Vector2.Zero, track, wolf.Pinned));
                        person = wolf.Pinned < ActorAnimation.FallBackSeconds ? ActorAction.FallBack
                            : ActorAction.Mauled;
                        downed = wolf.Pinned;
                    }
                    break;
                }
            case "wolf hit": {
                    // A punch at a wolf at biting distance: when it lands the wolf hops KnockBackDistance clear.
                    float c = Elapsed % 2.4f, punch = c - .4f, lands = ActorAnimation.Contact(ActorAction.Attack), near = WolfBodies.StandOff, far = near + World.KnockBackDistance, gap;
                    if (punch < lands) { wolf.Stand(Elapsed, dt, true); gap = near; } else if (punch < lands + WolfModel.RecoilSeconds) {
                        float recoil = (punch - lands) / WolfModel.RecoilSeconds, hop = Math.Min(1, recoil / WolfModel.HopShare);
                        gap = near + (far - near) * hop;
                        wolf.Recoil(recoil, dt, threatening: true);
                    } else { wolf.Threaten(punch - lands - WolfModel.RecoilSeconds, dt); gap = far; }
                    place = To3(track * gap);
                    if (punch >= 0 && punch < ActorAnimation.Duration(ActorAction.Attack)) person = ActorAction.Attack;
                    break;
                }
            case "wolf snap": {
                    // A snap at a player standing still: the wolf gathers, leaps, closes its jaws and steps back.
                    float snap = Elapsed % 2.4f - .6f, landed = snap - WolfSnap.Windup - WolfSnap.Flight;
                    float near = WolfSnap.Trigger - .02f, close = WolfSnap.JawsAhead + .12f, gap;
                    if (snap < 0) { wolf.Stand(Elapsed, dt, true); gap = near; } else if (landed < 0) {
                        float drive = Math.Max(0, snap - WolfSnap.Windup) / WolfSnap.Flight;
                        gap = Mathf.Lerp(near, close, drive);
                        wolf.Snap(Math.Min(1, snap / WolfSnap.Windup), drive, 0, dt);
                    } else {
                        gap = Math.Min(near, reviewLunge + WolfBodies.BackOffSpeed * dt);
                        if (gap < near) wolf.Move(reviewLunge - gap, dt, false, true); else wolf.Stand(Elapsed, dt, true);
                    }
                    reviewLunge = gap; place = To3(track * gap);
                    break;
                }
            case "wolf miss": {
                    // A snap at nobody: the wolf gathers, leaps, bounds on past where it bit, staggers and stands.
                    float snap = Elapsed % 3 - .6f, flown = snap - WolfSnap.Windup, missed = flown - WolfSnap.Flight;
                    float near = WolfSnap.Trigger - .02f, close = WolfSnap.JawsAhead + .12f, gap = near;
                    if (snap < 0) wolf.Stand(Elapsed, dt, true);
                    else if (missed < 0) {
                        float drive = Math.Max(0, flown) / WolfSnap.Flight;
                        gap = Mathf.Lerp(near, close, drive);
                        wolf.Snap(Math.Min(1, snap / WolfSnap.Windup), drive, 0, dt);
                    } else {
                        float bound = Math.Min(1, missed / WolfSnap.MissBound);
                        gap = close - WolfSnap.MissBoundLength * bound;
                        wolf.Miss(bound, (missed - WolfSnap.MissBound) / WolfSnap.MissStagger, Elapsed, dt);
                        place.Y = bound < 1 ? Movement.Rise(missed, WolfSnap.MissBound) : 0;
                    }
                    place = To3(track * gap, place.Y);
                    break;
                }
            case "wolf brace": {
                    // A following wolf the player has walked up to: wary for three seconds, then braced where it stands.
                    if (Elapsed % 8 < 3) wolf.Stand(Elapsed, dt, true); else wolf.Brace(Elapsed, dt);
                    place = To3(track * WolfFollow.StandOrRunAt);
                    break;
                }
            case "wolf turn": {
                    // Galloping along the track, then running back the other way: the head turns first, the body follows
                    // leaning in, and it brakes while its body still faces the way it came.
                    float way = Elapsed % ReviewTurnLoop < ReviewTurnLoop / 2 ? 1 : -1;
                    var moved = track * (way * ReviewGallop * dt);
                    reviewGround += way * ReviewGallop * dt;
                    // The game turns the body, the model draws it.
                    reviewFacing = WolfTurns.Toward(reviewFacing, ref reviewTurning, moved.Angle(), WolfTurns.FastTurn, dt);
                    if (wolf.Face(ActorAnimation.Yaw(Vector2.FromAngle(reviewFacing), wolf.Yaw), ActorAnimation.Yaw(moved, wolf.Yaw), moved, dt, true, false)) wolf.Brake(moved.Length(), dt);
                    else wolf.Move(moved.Length(), dt, true, false);
                    wolf.Root.Rotation += new Vector3(0, Mathf.DegToRad(ReviewTurn), 0);
                    place = To3(track * reviewGround);
                    break;
                }
            default: {
                    float speed = clip switch { "wolf walk" => 1.5f, "wolf trot" => 3, "wolf gallop" or "wolf strike" => ReviewGallop, _ => ReviewSpeeds(Elapsed % 11) };
                    // The last stride before a bite: every two seconds the galloping wolf runs low with its jaws open for as long as a snap's.
                    bool striking = clip == "wolf strike" && Elapsed % 2 >= 2 - WolfSnap.Windup;
                    // The wolf crosses 40 tiles of track, then starts over.
                    reviewGround = Mathf.PosMod(reviewGround + speed * dt + 20, 40) - 20;
                    if (speed < .05f) wolf.Stand(Elapsed, dt, false); else wolf.Move(speed * dt, dt, speed > 4.5f, false, striking);
                    place = To3(track * reviewGround);
                    break;
                }
        }
        wolf.Root.Position = place;
        wolf.Plant();
        // The camera keeps the wolf in view, and the player too while one is in the clip.
        reviewActor.Position = reviewRigs.Count > 0 ? track * 1.1f : new Vector2(place.X, place.Z);
        if (reviewRigs.Count == 0) return;
        reviewPerson.Update(Vector2.Zero, person, track, dt);
        Pose(reviewRigs[0], reviewPerson, null);
        if (downed > 0) FallBackView.FallBack(reviewRigs[0], reviewPerson, reviewPerson.Pose, downed, false, clip == "wolf leap" ? wolf : null, StandsAt(reviewPerson.Position));
    }

    private void UpdateWaterReview(string vessel) {
        if (review == null) {
            review = ReviewStage(30);
            var rig = new ActorRig(ActorSkin.Worker);
            review.AddChild(rig.Root); reviewRigs.Add(rig);
            var cabin = (HutProp)WorldModels.Build(ReviewHut);
            review.AddChild(cabin.Root);
            cabin.RoofBarrel.Show();
        }
        const float climb = BarrelHaul.ClimbSeconds, pour = BarrelHaul.PourSeconds, cycle = climb * 2 + pour + .5f;
        float time = Elapsed % cycle;
        var action = time < climb ? WorkerWaterAction.ClimbUp : time < climb + pour ? WorkerWaterAction.Pour : WorkerWaterAction.ClimbDown;
        float progress = action switch {
            WorkerWaterAction.ClimbUp => time / climb,
            WorkerWaterAction.Pour => (time - climb) / pour,
            _ => Math.Min(1, (time - climb - pour) / climb)
        };
        var rigShown = reviewRigs[0];
        bool filled = !(action == WorkerWaterAction.ClimbDown || action == WorkerWaterAction.Pour && progress > .60f);
        if (!filled) vessel = Bucket.Is(vessel) ? Bucket.Item : Water.Empty;
        WorkerWaterView.Show(rigShown, Vector2.Zero, Vector3.Zero, action, roof: true, progress, vessel, filled);
        var at = rigShown.Root.Position;
        reviewActor.Position = new Vector2(at.X, at.Z);
        reviewActor.Lift = at.Y;
    }

    private void UpdateReview(float dt) {
        if (WaterReview is string vessel) { UpdateWaterReview(vessel); return; }
        if (ReviewClip >= 0) { UpdateClipReview(dt); return; }
        if (ReviewWolfClip >= 0) { UpdateWolfClipReview(dt); return; }
        if (review == null) {
            review = ReviewStage(40);
            for (int i = 0; i < ReviewClips.Length; i++) {
                var rig = new ActorRig(ReviewClips[i].Skin);
                review.AddChild(rig.Root); rig.Root.Position = ReviewSpot(i);
                reviewRigs.Add(rig);
            }
            for (int i = 0; i < ReviewWolves.Length; i++) {
                var wolf = new WolfModel();
                review.AddChild(wolf.Root); wolf.Root.Position = ReviewSpot(ReviewClips.Length + i);
                reviewWolves.Add(wolf);
            }
        }
        // Moving wolves stride as they would at their speed in the world: a trot at 3 tiles a second and a gallop at a chase's 6.3.
        reviewWolves[0].Stand(Elapsed, dt, false); reviewWolves[1].Move(3 * dt, dt, false, false); reviewWolves[2].Move(6.3f * dt, dt, true, false);
        float leap = Elapsed % 1.2f / World.LeapSeconds;
        if (leap < .7f) reviewWolves[3].Leap(leap / .7f, dt);
        else reviewWolves[3].Feed(Elapsed, dt, true, (leap - .7f) * World.LeapSeconds / ActorAnimation.FallBackSeconds);
        reviewWolves[4].Feed(Elapsed, dt, false); reviewWolves[5].Fall(Elapsed % 2 / WolfModel.FallSeconds);
        reviewWolves[6].Recoil(Elapsed % 1.2f / WolfModel.RecoilSeconds, dt);
        foreach (var wolf in reviewWolves) wolf.Root.Rotation = new Vector3(0, Elapsed * .7f + Mathf.Pi / 4, 0);
        for (int i = 0; i < ReviewClips.Length; i++) {
            var action = ReviewClips[i].Action;
            reviewRigs[i].Root.Rotation = new Vector3(0, Elapsed * .7f + Mathf.Pi / 4, 0);
            var weapon = WeaponSwing.Of(action);
            float time = weapon == null ? Elapsed : Elapsed % weapon.Duration;
            var pose = ActorAnimation.PoseAt(action, time, action is ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Carry);
            if (ReviewClips[i].Name.EndsWith(" barrel")) reviewRigs[i].HugBarrel(pose);
            else if (weapon != null) {
                reviewRigs[i].Show(pose, null, false);
                reviewRigs[i].ShowWeapon(weapon, time);
            } else reviewRigs[i].Show(pose, ActorAnimation.Tool(action), action == ActorAction.Carry, action == ActorAction.Perch);
        }
    }

    private void PaintReview() {
        if (ReviewCloseUpName is string name) {
            overlay.DrawString(font, new Vector2(28, 40), $"{name} · {Elapsed:0.000} s", HorizontalAlignment.Left, -1, 23, new Color("f2e8cf"));
            return;
        }
        overlay.DrawString(font, new Vector2(28, 40), "ANIMATION REVIEW · keyframed 3D rig, rotating to show every side", HorizontalAlignment.Left, -1, 23, new Color("f2e8cf"));
        for (int i = 0; i < ReviewClips.Length; i++) {
            var at = camera.UnprojectPosition(ReviewSpot(i));
            var size = font.GetStringSize(ReviewClips[i].Name, HorizontalAlignment.Left, -1, 17);
            overlay.DrawString(font, at + new Vector2(-size.X / 2, 30), ReviewClips[i].Name, HorizontalAlignment.Left, -1, 17, new Color("f2e8cf"));
        }
        for (int i = 0; i < ReviewWolves.Length; i++) {
            var at = camera.UnprojectPosition(ReviewSpot(ReviewClips.Length + i));
            var size = font.GetStringSize(ReviewWolves[i], HorizontalAlignment.Left, -1, 17);
            overlay.DrawString(font, at + new Vector2(-size.X / 2, 30), ReviewWolves[i], HorizontalAlignment.Left, -1, 17, new Color("f2e8cf"));
        }
    }
}
