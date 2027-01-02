using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

public enum ActorSkin { Player, Worker, Courier, Boss, Geologist }

/// <summary>
/// A jointed low-poly person about 1.65 units tall, posed every frame from <see cref="ActorAnimation.PoseAt"/>.
/// The rig faces +Z; the hips are lifted so the lower foot always stays on the ground.
/// </summary>
public sealed class ActorRig {
    public readonly Node3D Root = new();
    internal ActorSkin? Skin { get; }
    internal GeologistFieldwork? Fieldwork { get; }
    /// <summary>How far out from the spine and up from the hips a shoulder sits, and the lengths from shoulder to elbow and elbow to fist, in metres.</summary>
    public const float ShoulderOut = .17f, ShoulderUp = .45f, UpperArm = .28f, Forearm = .27f;
    /// <summary>How far ahead of the forearm's line a held thing sits in the fist, in metres.</summary>
    public const float Palm = .01f;
    /// <summary>How far up the forearm from the fist the wrist is, where a hand with fingers bends, in metres.</summary>
    public const float WristAboveFist = .05f;
    private readonly BodyBuild build;
    private readonly JoinedHuman? joined;
    private readonly Outfit outfit;
    private readonly Node3D hips, torso, chest, head, shoulderL, shoulderR, elbowL, elbowR, legL, legR, kneeL, kneeR, crate, rock;
    /// <summary>The right fist's grip, which turns a held tool about its own length (<see cref="Pose.Grip"/>).</summary>
    private readonly Node3D wrist;
    private readonly Node3D? barrel, bucket, bucketBail, bucketWater, bucketJam, bottle, stream, jamStream;
    private string? bottleItem;
    private const float BottleScale = .43f;
    internal static readonly Vector3 BottleGrip = new Vector3(-.18f, .30f, 0) * BottleScale;
    internal static readonly Vector3 BottleMouth = new Vector3(0, .76f, 0) * BottleScale;
    private float grip;
    /// <summary>What each tool puts in the hands, by its name: one piece, or two for a tool that fills both.</summary>
    private readonly List<(string Name, Node3D Node)> tools = new();
    private readonly Node3D torch;
    private readonly Dictionary<ActorAction, Node3D>? weaponModels;
    private Node3D? weaponShown;
    private bool torchAdjusted;
    private readonly Dictionary<CampfireInstrument, Node3D>? campfireInstruments;
    private Node3D? campfireInstrumentShown;
    private Node3D shovel = null!, rake = null!, handheldSaw = null!;
    private static readonly Quaternion SawAtSide = new(Vector3.Right, Mathf.DegToRad(74));
    private readonly List<(Skeleton3D Skeleton, Node3D Joint)> limbs = new();
    // The leg skins, whose third bone turns the foot at the ankle.
    private readonly Skeleton3D footL, footR;
    /// <summary>The torch flame and its light, animated by the view while the torch burns.</summary>
    public readonly Node3D Flame;
    public readonly OmniLight3D TorchLight;
    internal readonly TunnelHeadlamp? Headlamp;
    internal const float TorchLightRange = 5, TorchLightAttenuation = 1.4f;
    internal static float TorchLightEnergy(float night) => .3f + night * 1.3f;
    internal LanternWear? Lanterns { get; }
    internal FishingRodView? Fishing { get; }
    internal FishNetHandlingView? NetHandling { get; private set; }
    internal void PrepareFishNetHandling() => NetHandling ??= new FishNetHandlingView(Root);
    /// <summary>The torso and head, for a film to dress and turn beyond what a <see cref="Pose"/> holds.</summary>
    public Node3D Torso => torso;
    /// <summary>
    /// What carries the head and arms: the trunk above the waist, which <see cref="BendChest"/> turns on the belly.
    /// At rest it lies as the torso does.
    /// </summary>
    public Node3D Chest => chest;
    /// <summary>Where the chest turns on the belly, from the hips.</summary>
    private readonly Vector3 waist;
    public Node3D Head => head;
    internal static readonly Vector3 EyePoint = new(0, .145f, .108f);
    /// <summary>The midpoint of the two eyes after the head and body have been posed.</summary>
    internal Vector3 EyePosition => head.GlobalTransform * EyePoint;

    /// <summary>
    /// The body's parts for tearing it apart, each ready to be moved on its own: the head, the trunk, and each arm and
    /// leg above and below its middle joint.
    /// A lower part comes before the part it hangs from, so taking them out in order leaves each whole.
    /// </summary>
    internal Node3D[] Sever() => [head, elbowL, elbowR, shoulderL, shoulderR, kneeL, kneeR, legL, legR, hips];
    /// <summary>The whole arm or leg a wound took off, its lower part hanging from it, to hide it on the body or lay it apart.</summary>
    internal Node3D Limb(Wound wound) => wound switch {
        Wound.LeftArm => shoulderL,
        Wound.RightArm => shoulderR,
        Wound.LeftLeg => legL,
        Wound.RightLeg => legR,
        _ => throw new ArgumentOutOfRangeException(nameof(wound), wound, "Only a limb comes off.")
    };
    /// <summary>The ordinary eyes and brows, which close-ups can replace without changing the rig.</summary>
    internal Node3D FaceMarks { get; }
    private bool eyesClosed;
    /// <summary>The player's backpack and its straps, which a film hides before the journey starts; null on other skins.</summary>
    public Node3D? Pack { get; private set; }
    /// <summary>The pack itself, without the straps on the torso.</summary>
    internal Node3D? WornPackBody { get; private set; }

    /// <summary>The colours each kind of person in the game is drawn in.</summary>
    public static Outfit OutfitOf(ActorSkin skin) => skin switch {
        ActorSkin.Worker => new("c48d66", "2e2420", "e9dfc6", "3c5e94", "3c5e94", "5c3a22", Sleeves.Long),
        ActorSkin.Geologist => new("c48d66", "594338", "c44e30", "797453", "797453", "4d3023", Sleeves.Long),
        ActorSkin.Courier => new("b98060", "3a2c22", "6d7378", "3b3f45", "3b3f45", "2d2a28", Sleeves.Long),
        ActorSkin.Boss => new("dba083", "8c8a86", "ece8dc", "2c2f36", "2c2f36", "1d1c1c", Sleeves.Long),
        _ => new("d9a27c", "5a3b25", "2f7f86", "34465e", "34465e", "6b4428", Sleeves.Short),
    };

    /// <summary>A skin's outfit, in <paramref name="shirtColor"/> when one is given.</summary>
    private static Outfit Dressed(ActorSkin skin, string? shirtColor) => shirtColor is null ? OutfitOf(skin) : OutfitOf(skin) with { Top = shirtColor };

    /// <param name="shirtColor">Tells players apart; each skin has its own otherwise.</param>
    public ActorRig(ActorSkin skin, string? shirtColor = null) : this(skin, shirtColor, false) { }

    internal ActorRig(ActorSkin skin, string? shirtColor, bool lostHands)
        : this(Dressed(skin, shirtColor), lostHands ? HumanShape.WithoutHands : HumanShape.Standard) {
        Skin = skin;
        if (skin == ActorSkin.Player) {
            Fishing = new FishingRodView(Root);
            PrepareFishNetHandling();
        }
        if (skin is ActorSkin.Player or ActorSkin.Worker) {
            barrel = VesselShape.AddBarrel(torso, new Vector3(0, -.02f, .36f)).Vessel;
            barrel.Name = "CarriedBarrel";
            barrel.RotationDegrees = new Vector3(-8, 0, 0);
            barrel.Hide();
        }
        if (skin is ActorSkin.Player or ActorSkin.Worker) {
            bottle = BottleShape.Create(Water.Empty, capped: skin == ActorSkin.Player, adjustable: true);
            bottle.Name = "CarriedBottle";
            for (int index = 0; index < bottle.GetChildCount(); index++) {
                var part = bottle.GetChild<Node3D>(index);
                part.Position *= BottleScale;
                part.Scale *= BottleScale;
            }
            Root.AddChild(bottle);
            bottle.Hide();
        }
        // A player pours out a bucket with the worker's motion.
        if (skin is ActorSkin.Player or ActorSkin.Worker) {
            bucket = VesselShape.AddBucket(Root, Vector3.Zero);
            bucketBail = bucket.GetChild<Node3D>(1);
            bucketWater = Cylinder(bucket, .135f, .135f, .012f, new Vector3(0, .21f, 0), Mat("5a9eb8", .34f), sides: 14);
            bucketJam = Cylinder(bucket, .135f, .135f, .012f, new Vector3(0, .21f, 0), Mat(BerryJam.Color, .34f), sides: 14);
            stream = Cylinder(Root, .016f, .021f, 1, Vector3.Zero, Mat("67b8d1", .24f), sides: 6);
            jamStream = Cylinder(Root, .016f, .021f, 1, Vector3.Zero, Mat(BerryJam.Color, .24f), sides: 6);
            jamStream.Name = "JamStream";
            jamStream.Hide();
            bucket.Hide();
            stream.Name = "WaterStream";
            stream.Hide();
        }
        var worn = outfit;
        switch (skin) {
            case ActorSkin.Player:
                Pack = BuildPlayerDetails(worn.Skin, worn.Hair);
                Lanterns = new LanternWear(Root, hips, torso);
                weaponModels = BuildWeaponModels();
                break;
            case ActorSkin.Worker:
                BuildWorkerDetails(worn.Skin, worn.Hair, worn.Hips);
                HardHat(head);
                Headlamp = new TunnelHeadlamp(head);
                campfireInstruments = new(3);
                foreach (var instrument in CampfireInstrumentShape.All) {
                    var prop = CampfireInstrumentShape.Create(instrument, worn.Skin);
                    prop.Hide();
                    Root.AddChild(prop);
                    campfireInstruments.Add(instrument, prop);
                }
                break;
            case ActorSkin.Geologist:
                BuildFace(worn.Skin, worn.Hair);
                GeologistShape.Wear(head, torso, worn.Hair);
                Fieldwork = new GeologistFieldwork(torso);
                break;
            case ActorSkin.Courier:
                BuildFace(worn.Skin, worn.Hair);
                Add(torso, CourierShape.Vest, CourierShape.VestMaterial, Vector3.Zero);
                Add(head, CourierShape.Cap, CourierShape.CapMaterial, Vector3.Zero);
                break;
            case ActorSkin.Boss:
                BuildBossDetails(worn.Skin, worn.Hair, worn.Top);
                break;
        }
    }

    /// <summary>
    /// A person of <paramref name="build"/> in <paramref name="outfit"/>'s colours, with no face, hair or kit.
    /// A build with a joined trunk is drawn as one surface (<see cref="JoinedHuman"/>), the game's as separate parts.
    /// The intro film's catgirls are dressed by <c>Catgirl</c>.
    /// </summary>
    internal ActorRig(Outfit outfit, BodyBuild build) {
        this.build = build; this.outfit = outfit;
        bool joinBody = build.Trunk is not null;
        waist = Vector3.Up * build.Waist;
        hips = Pivot(Root, new Vector3(0, ActorAnimation.Thigh + build.Shin + ActorAnimation.Sole, 0));
        (legL, kneeL, footL) = Leg(true, outfit, joinBody);
        (legR, kneeR, footR) = Leg(false, outfit, joinBody);
        torso = Pivot(hips, Vector3.Zero);
        chest = Pivot(torso, Vector3.Zero);
        if (!joinBody) {
            HumanShape.Torso(torso, chest, outfit, build);
            Cylinder(chest, .055f * build.Neck, .05f * build.Neck, .08f, new Vector3(0, .54f, 0), Mat(outfit.Skin));
        }
        head = Pivot(chest, build.HeadOffset);
        head.Scale = build.HeadScale;
        FaceMarks = Pivot(head, Vector3.Zero);
        if (build.Head is { } face) ActorShape.Add(head, face, material: Mat(outfit.Skin));
        else Sphere(head, .12f, new Vector3(0, .13f, 0), Mat(outfit.Skin), new Vector3(.95f, 1.05f, 1), 16);
        Sphere(head, build.Nose, new Vector3(0, .12f, .115f), Mat(outfit.Skin), new Vector3(.7f, 1, 1), 8);
        shoulderL = Pivot(chest, build.Shoulder(true));
        shoulderR = Pivot(chest, build.Shoulder(false));
        elbowL = Arm(shoulderL, outfit, joinBody);
        elbowR = Arm(shoulderR, outfit, joinBody);
        if (build.Trunk is { } trunk) joined = new JoinedHuman(torso, build, trunk, outfit);
        crate = Pivot(torso, new Vector3(0, .37f, .33f));
        // Reuse the compact shipping crate, fitted to the existing centered carry volume.
        Add(crate, CrateShape.Cargo, CrateShape.Timber, new Vector3(0, -.14f, 0), scale: new Vector3(.7f, .62f, .73f));
        // A low boulder to sit on, under the hips.
        rock = Pivot(Root, Vector3.Zero);
        Sphere(rock, .24f, new Vector3(0, .1f, -.04f), Stone("8d918c", .85f), new Vector3(1.15f, .85f, 1));
        Sphere(rock, .13f, new Vector3(.15f, .05f, .1f), Stone("7a7e79", .85f), new Vector3(1, .7f, 1));
        wrist = new Node3D(); Hold(wrist);
        BuildTools();
        (torch, Flame, TorchLight) = BuildTorch();
        BuildMortar();
    }

    /// <summary>
    /// The mortar's bowl standing on the left fist and its pestle in the right.
    /// Each is turned against its forearm in the grinding pose, so there the bowl sits level and the pestle leans from the bowl's floor up to the fist.
    /// </summary>
    private void BuildMortar() {
        Node3D bowl = new() { Visible = false }, pestle = new() { Visible = false };
        Hold(bowl, right: false); Hold(pestle);
        tools.Add(("mortar", bowl)); tools.Add(("mortar", pestle));
        // The rig stands in the grinding pose to read how its forearms are turned there, until it is first shown.
        Show(ActorAnimation.GrindRest, null, false);
        bowl.Basis = (torso.Basis * chest.Basis * shoulderL.Basis * elbowL.Basis).Inverse();
        pestle.Basis = (torso.Basis * chest.Basis * shoulderR.Basis * elbowR.Basis).Inverse() * new Basis(Vector3.Back, Mathf.DegToRad(ActorAnimation.PestleLean));
        Add(bowl, CookShape.Bowl, CookShape.Ceramic, new Vector3(0, ActorAnimation.BowlOverFist, 0));
        Add(pestle, CookShape.Pestle, CookShape.Ceramic, new Vector3(0, -ActorAnimation.PestleGrip, 0));
    }

    /// <summary>Keep face cues and a simple canvas pack; silhouette and smooth transitions carry the design.</summary>
    private Node3D BuildPlayerDetails(string skinTone, string hair) {
        Sphere(head, .126f, new Vector3(0, .19f, -.025f), Mat(hair), new Vector3(1, .68f, 1.02f), 16);
        BuildFace(skinTone, hair);
        var worn = Pivot(torso, Vector3.Zero);
        foreach (float side in new[] { -1f, 1f }) {
            // Each continuous loop is buried in the pack at both ends and wraps the shoulder and ribs.
            ActorShape.Strap(worn, new[] {
                new Vector3(side * .09f, .46f, -.16f), new Vector3(side * .1f, .497f, -.065f),
                new Vector3(side * .105f, .517f, -.015f), new Vector3(side * .105f, .49f, .055f),
                new Vector3(side * .092f, .39f, .098f), new Vector3(side * .09f, .26f, .091f),
                new Vector3(side * .14f, .205f, .04f), new Vector3(side * .15f, .21f, -.04f),
                new Vector3(side * .115f, .22f, -.15f) });
        }
        var pack = WornPackBody = Pivot(worn, new Vector3(0, .32f, -.17f));
        ActorShape.Backpack(pack);
        return worn;
    }

    /// <summary>An office boss: a grey fringe around a bald crown, a moustache, a paunch under the shirt and a tie.</summary>
    private void BuildBossDetails(string skinTone, string hair, string shirt) {
        BuildFace(skinTone, hair);
        Sphere(head, .122f, new Vector3(0, .15f, -.04f), Mat(hair), new Vector3(1.02f, .62f, .88f), 16);
        foreach (float side in new[] { -1f, 1f }) {
            var moustache = Sphere(head, .022f, new Vector3(side * .017f, .089f, .11f), Mat("716b66"), new Vector3(1, .35f, .39f), 12);
            moustache.RotationDegrees = new Vector3(0, side * 8, -side * 11);
        }
        Sphere(torso, .15f, new Vector3(0, .23f, .045f), Cloth(shirt), new Vector3(1.05f, 1, .85f), 12);
        Tie(torso, "8e2a2a").Position += new Vector3(0, 0, .045f);
    }

    /// <summary>A knotted tie down the front of a shirt; returned so it can be loosened or taken off.</summary>
    public static Node3D Tie(Node3D torso, string color) {
        var tie = Pivot(torso, Vector3.Zero);
        Box(tie, new Vector3(.045f, .035f, .02f), new Vector3(0, .5f, .078f), Cloth(color));
        Box(tie, new Vector3(.05f, .25f, .012f), new Vector3(0, .365f, .1f), Cloth(color), new Vector3(-5, 0, 0));
        return tie;
    }

    private void BuildFace(string skinTone, string hair) {
        foreach (float side in new[] { -1f, 1f }) {
            Sphere(head, .025f, new Vector3(side * .11f, .125f, 0), Mat(skinTone), new Vector3(.7f, 1, .8f), 8);
            Box(FaceMarks, new Vector3(.022f, .024f, .012f), new Vector3(side * .046f, EyePoint.Y, EyePoint.Z), Mat("302b28"));
            Box(FaceMarks, new Vector3(.036f, .009f, .014f), new Vector3(side * .047f, .171f, .102f), Mat(hair));
        }
    }

    private void BuildWorkerDetails(string skinTone, string hair, string overalls) {
        BuildFace(skinTone, hair);
        ActorShape.Bib(torso, overalls);
        foreach (float side in new[] { -1f, 1f })
            ActorShape.Strap(torso, new[] {
                new Vector3(side * .08f, .13f, -.09f), new Vector3(side * .09f, .44f, -.09f),
                new Vector3(side * .09f, .515f, -.02f), new Vector3(side * .08f, .48f, .075f),
                new Vector3(side * .08f, .35f, .1f) }, overalls);
    }

    /// <summary>
    /// A torch held forward in the left fist.
    /// The flame leans back by the forearm's angle in the holding pose, so it burns upright while the arm is raised.
    /// </summary>
    private (Node3D Torch, Node3D Flame, OmniLight3D Light) BuildTorch() {
        var (holder, flame, light) = Torch();
        Hold(holder, right: false);
        holder.Visible = false;
        return (holder, flame, light);
    }

    /// <summary>A torch gripped at the origin, shaft along +Z, with its unlit flame light; the icon renderer shows it on its own.</summary>
    public static (Node3D Torch, Node3D Flame, OmniLight3D Light) Torch() {
        var holder = new Node3D();
        Cylinder(holder, .024f, .03f, .52f, new Vector3(0, 0, .12f), Wood("6e4a2e", .8f), new Vector3(90, 0, 0), 6);
        Cylinder(holder, .045f, .04f, .1f, new Vector3(0, 0, .37f), Wood("3a2a20", .9f), new Vector3(90, 0, 0), 7);
        var flame = Pivot(holder, new Vector3(0, 0, .42f), new Vector3(90, 0, 0));
        // The flame wraps its own light, so it casts no shadow; everything else around the torch does.
        Post(flame, .07f, 0, .24f, Vector3.Zero, Flat(new Color("ff8a2a", .9f)), 7).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        Post(flame, .045f, 0, .17f, new Vector3(.015f, 0, .01f), Flat(new Color("ffd36a", .95f)), 7).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        var light = new OmniLight3D { Position = new Vector3(0, .2f, 0), OmniRange = TorchLightRange, LightColor = new Color("ff9a45"), LightEnergy = 0, ShadowEnabled = true, OmniAttenuation = TorchLightAttenuation };
        flame.AddChild(light);
        return (holder, flame, light);
    }

    private (Node3D Hip, Node3D Knee, Skeleton3D Skin) Leg(bool left, Outfit outfit, bool joinBody) {
        var hip = Pivot(hips, build.Hip(left));
        var knee = Pivot(hip, new Vector3(0, -ActorAnimation.Thigh, 0));
        float ankle = ActorAnimation.Thigh + build.Shin;
        var skin = joinBody
            ? ActorShape.LimbJoints(hip, ActorAnimation.Thigh, ankle)
            : HumanShape.Leg(hip, ActorAnimation.Thigh, ankle, outfit, build, left);
        if (!joinBody) limbs.Add((skin, knee));
        return (hip, knee, skin);
    }

    /// <summary>Every role shares the continuous arm and its skin weights; the palette selects sleeve length.</summary>
    private Node3D Arm(Node3D shoulder, Outfit outfit, bool joinBody) {
        var elbow = Pivot(shoulder, Vector3.Down * build.UpperArm);
        if (!joinBody)
            limbs.Add((HumanShape.Arm(shoulder, build.UpperArm, shoulder.Position.X > 0, outfit.Top, outfit.Skin, outfit.Sleeves, build), elbow));
        return elbow;
    }

    /// <summary>Builds the tools that hang from the right fist and those that lie along both fists.</summary>
    private void BuildTools() {
        foreach (var name in new[] { "steel_axe", "steel_pick", "steel_shovel", "rake", "wood_hammer", "steel_hammer", "steel_chisel", "bug_net", HandheldSaw.Item, "protest_sign" }) {
            var tool = name == "protest_sign" ? ProtestSign() : Tool(name);
            // The shovel and rake lie through both hands and turn independently of the wrist.
            switch (name) {
                case "steel_shovel": Hold(tool); shovel = tool; break;
                case "rake": Hold(tool); rake = tool; break;
                case HandheldSaw.Item: Hold(tool); handheldSaw = tool; break;
                default: wrist.AddChild(tool); break;
            }
            tool.Visible = false;
            tools.Add((name, tool));
        }
    }

    /// <summary>Where a point on a forearm is from the rig's root, under the pose just shown.</summary>
    private Vector3 FromForearm(bool left, Vector3 point) =>
        hips.Transform * (torso.Transform * (chest.Transform * ((left ? shoulderL : shoulderR).Transform * ((left ? elbowL : elbowR).Transform * point))));

    /// <summary>Points the held shaft from the left fist while keeping the flame upright.</summary>
    internal void AimHeldTorch(Vector3 direction) {
        var up = Root.Basis.Orthonormalized().Inverse() * Vector3.Up;
        var aim = Basis.LookingAt(direction, up, useModelFront: true);
        PlaceTorch(new Transform3D(aim, Fist(true)));
        Flame.Basis = aim.Inverse() * new Basis(new Quaternion(Vector3.Up, up));
    }

    /// <summary>The same shadow-casting torch, flicker and swing flare in the open valley and under rock.</summary>
    internal void LightTorch(bool lit, float elapsed, float flare, float darkness) {
        Flame.Visible = lit;
        if (!lit) { TorchLight.LightEnergy = 0; return; }
        // A slow flicker keeps the torch's shadows from jittering.
        float slow = elapsed / 3, flicker = MathF.Sin(slow * 13) * .5f + MathF.Sin(slow * 29 + 1) * .5f;
        float rise = MathF.Sin(slow * 11);
        flare /= .5f;
        Flame.Scale = new Vector3(1 + flicker * .1f, .85f + rise * rise * .3f, 1 - flicker * .1f) * (1 + flare * .25f);
        // A swing fans the flame: the lit circle grows by a fifth and settles back.
        TorchLight.OmniRange = TorchLightRange * (1 + .2f * flare);
        TorchLight.LightEnergy = (1 + flicker * .25f + flare * .3f) * TorchLightEnergy(darkness);
    }

    /// <summary>Draws the torch at a place from the rig's root for this frame, as beside the bed while both hands take weight.</summary>
    internal void PlaceTorch(Transform3D fromRoot) {
        var arm = hips.Transform * torso.Transform * chest.Transform * shoulderL.Transform * elbowL.Transform;
        torch.Transform = arm.AffineInverse() * fromRoot;
        torch.Visible = torchAdjusted = true;
    }

    /// <summary>Where a fist is from the rig's root, under the pose just shown.</summary>
    public Vector3 Fist(bool left) => FromForearm(left, new Vector3(0, -build.Forearm, Palm));

    /// <summary>Moves a fist with the Fishing rod or its reel while the rest of the pose supports the player.</summary>
    internal void ReachFishingGrip(Vector3 worldGrip, bool left = false) {
        var body = hips.Transform * torso.Transform * chest.Transform;
        var at = body.AffineInverse() * Root.ToLocal(worldGrip);
        var (raise, outward, bend, roll) = ArmReach.ArmTo(at, left, new Vector3(left ? .8f : -.8f, -1, -.25f),
            Palm, build.Shoulder(left), build.UpperArm, build.Forearm);
        var elbow = left ? elbowL : elbowR;
        (left ? shoulderL : shoulderR).RotationDegrees = new Vector3(-raise, 0, left ? outward : -outward);
        elbow.RotationDegrees = new Vector3(-bend, 0, 0);
        RollArm(left, roll);
        foreach (var (skeleton, joint) in limbs) if (joint == elbow) skeleton.SetBonePoseRotation(1, joint.Quaternion);
    }

    private Vector3 WristCutPoint => Vector3.Down * (HumanShape.WristCut - build.UpperArm);
    /// <summary>Where an arm ends once the hand is gone, measured from the rig's root.</summary>
    internal Vector3 WristCut(bool left) => FromForearm(left, WristCutPoint);

    /// <summary>Shows the exposed ends of the wrists on a body built without hands.</summary>
    internal void ShowWristCuts(Material flesh) {
        foreach (var elbow in (ReadOnlySpan<Node3D>)[elbowL, elbowR])
            Cylinder(elbow, .034f, .034f, .005f, WristCutPoint + Vector3.Down * .001f, flesh, sides: 8);
    }

    /// <summary>Where the padded end of a support hand touches, measured from the rig's root.</summary>
    internal const float HandPadReach = .04f;
    internal Vector3 HandPad(bool left) => FromForearm(left, new Vector3(0, -build.Forearm - HandPadReach, Palm));

    /// <summary>Places the ankle and shoe from the rig's root, keeping the knee forward as a foot steps over a lip.</summary>
    internal float PlaceBoot(bool left, Vector3 ankle, Basis boot, bool stepOver = false,
        Vector3? bendToward = null, LegLip? lip = null, KneeTurn? kneeTurn = null) {
        var hip = left ? legL : legR;
        var knee = left ? kneeL : kneeR;
        var skin = left ? footL : footR;
        var delta = ankle - hips.Transform * hip.Position;
        var line = delta.Normalized();
        const float thigh = ActorAnimation.Thigh;
        float shin = build.Shin, reach = Math.Clamp(delta.Length(), Math.Abs(thigh - shin) + .001f, thigh + shin - .0001f);
        // The knee lies on the circle where the two leg segments meet.
        float along = (thigh * thigh - shin * shin + reach * reach) / (2 * reach);
        // In a high step the heel can rise above the hip. Keep the ordinary knee hinge even there.
        var hingeAxis = kneeTurn.HasValue && lip is LegLip handStep ? Vector3.Up.Cross(handStep.Uphill) : Vector3.Right;
        var forward = bendToward is Vector3 bend ? bend.Slide(line) : stepOver ? line.Cross(hingeAxis) : Vector3.Back.Slide(line);
        if (forward.LengthSquared() < .0001f) forward = Vector3.Up.Slide(line);
        forward = forward.Normalized();
        var middle = line * along;
        float radius = MathF.Sqrt(Math.Max(0, thigh * thigh - along * along));
        var toKnee = middle + forward * radius;
        float turn = 0;
        if (lip is LegLip edge)
            (toKnee, turn) = ClearKnee(edge, hips.Transform * hip.Position, line, reach, middle, forward, radius, kneeTurn, left);
        var upper = -toKnee.Normalized();
        var lower = (toKnee - line * reach).Normalized();
        var hinge = upper.Cross(lower).Normalized();
        var thighBasis = new Basis(hinge, upper, hinge.Cross(upper));
        var shinBasis = new Basis(hinge, lower, hinge.Cross(lower));
        hip.Basis = hips.Basis.Transposed() * thighBasis;
        knee.Basis = thighBasis.Transposed() * shinBasis;
        skin.SetBonePoseRotation(1, knee.Quaternion);
        skin.SetBonePoseRotation(2, (shinBasis.Transposed() * boot).GetRotationQuaternion());
        return turn;
    }

    /// <summary>The edge's uphill direction and face and floor positions, in the rig's frame.</summary>
    internal readonly record struct LegLip(Vector3 Uphill, float Face, float Top, float Bottom, bool ProtectKnee = false);

    internal readonly record struct KneeTurn(float Last, float Return);

    private static (Vector3 Knee, float Turn) ClearKnee(LegLip lip, Vector3 hip, Vector3 line, float reach, Vector3 middle,
        Vector3 forward, float radius, KneeTurn? turn, bool left) {
        var ankle = hip + line * reach;
        var across = line.Cross(forward);
        float aim = turn is KneeTurn held ? Mathf.MoveToward(held.Last, 0, held.Return) : 0;
        float kneeFloor = lip.Bottom + .055f;
        if (lip.ProtectKnee) {
            // Lift the knee by the smallest turn that clears the floor, without moving the planted boot.
            var heightByTurn = new Vector2(forward.Y, across.Y) * radius;
            float lift = kneeFloor - hip.Y - middle.Y;
            if (lift > heightByTurn.X && heightByTurn.LengthSquared() > .00000001f) {
                float highest = heightByTurn.Angle();
                float clearArc = Mathf.Acos(Mathf.Min(1, lift / heightByTurn.Length()));
                aim = highest - Mathf.Sign(highest) * clearArc;
            }
        }
        var preferred = At(aim);
        if (Clears(preferred)) return (preferred, aim);
        if (turn is KneeTurn previous && Clears(At(previous.Last))) return NearestClear(aim, previous.Last);

        // Keep the foot in its plant. During a hand step, start from the last bend and search toward the outside first.
        float side = !turn.HasValue || across.X * (left ? BodySide.Left : BodySide.Right) >= 0 ? 1 : -1;
        for (int step = 1; step <= 12; step++) {
            float angle = step * (Mathf.Pi / 12) * side;
            float one = aim + angle, other = aim - angle;
            if (Clears(At(one))) return NearestClear(aim, one);
            if (Clears(At(other))) return NearestClear(aim, other);
        }
        return (preferred, aim);

        Vector3 At(float angle) => middle + (forward * Mathf.Cos(angle) + across * Mathf.Sin(angle)) * radius;

        (Vector3, float) NearestClear(float blocked, float clear) {
            if (turn.HasValue)
                for (int refine = 0; refine < 6; refine++) {
                    float between = (blocked + clear) * .5f;
                    if (Clears(At(between))) clear = between;
                    else blocked = between;
                }
            return (At(clear), Mathf.Wrap(clear, -Mathf.Pi, Mathf.Pi));
        }

        bool Clears(Vector3 knee) => (!lip.ProtectKnee || hip.Y + knee.Y >= kneeFloor - .0001f)
            && Clear(hip, hip + knee, .025f) && Clear(hip + knee, ankle, .015f);

        bool Clear(Vector3 a, Vector3 b, float margin) {
            float x = a.Dot(lip.Uphill) - lip.Face + margin, y = b.Dot(lip.Uphill) - lip.Face + margin;
            if (x < 0 && y < 0) return true;
            float height = x < 0 ? b.Y : y < 0 ? a.Y : Mathf.Min(a.Y, b.Y);
            if (x * y < 0) height = Mathf.Min(height, Mathf.Lerp(a.Y, b.Y, x / (x - y)));
            return height >= lip.Top + margin;
        }
    }

    /// <summary>Where the knee joint sits in the rig's root frame.</summary>
    internal Vector3 KneeJoint(bool left) =>
        hips.Transform * ((left ? legL : legR).Transform * (left ? kneeL : kneeR).Position);

    /// <summary>The drawn boot at its ankle in the rig's root frame.</summary>
    internal Transform3D BootTransform(bool left) {
        var hip = left ? legL : legR;
        var knee = left ? kneeL : kneeR;
        var skin = left ? footL : footR;
        return hips.Transform * hip.Transform * knee.Transform * skin.GetBonePose(2);
    }

    /// <summary>The joints of a posed leg in the rig's root frame, from hip to ankle.</summary>
    internal (Vector3 Hip, Vector3 Knee, Vector3 Ankle) LegJoints(bool left) {
        var hip = hips.Transform * (left ? legL : legR).Transform;
        return (hip.Origin, hip * (left ? kneeL : kneeR).Position, BootTransform(left).Origin);
    }

    /// <summary>The two ends of a drawn boot sole in the rig's root frame.</summary>
    internal (Vector3 Toe, Vector3 Heel) BootSole(bool left) {
        var foot = BootTransform(left);
        return (foot * new Vector3(0, -ActorAnimation.AboveSole, ActorAnimation.Toe),
            foot * new Vector3(0, -ActorAnimation.AboveSole, -ActorAnimation.Heel));
    }

    /// <summary>Where an elbow is from the rig's root, under the pose just shown.</summary>
    public Vector3 Elbow(bool left) => FromForearm(left, Vector3.Zero);

    /// <summary>Tilts the head toward the shoulder after posing the rest of the body.</summary>
    internal void TipHead(float roll) => head.RotationDegrees += Vector3.Back * roll;

    /// <summary>Where the middle of the axe's head is from the rig's root, under the pose just shown.</summary>
    public Vector3 AxeHead => Holds(AxeHeadPoint);

    /// <summary>Where a point of what the right fist holds, given in the grip's own frame, is from the rig's root, under the pose just shown.</summary>
    public Vector3 Holds(Vector3 point) => FromForearm(false, wrist.Transform * point);

    /// <summary>
    /// The working ends of the tools the right fist swings, in the grip's own frame (<see cref="ArmReach.InRightHand"/>): the
    /// middle of an axe's head, the point of a pickaxe and the face of a hammer.
    /// </summary>
    public static readonly Vector3 AxeHeadPoint = new(0, HeadAt, AxeHeadOut), PickPoint = new(0, HeadAt, -.3f), HammerFace = new(0, HammerHead, -.09f);

    /// <summary>Where the tip of the shovel's blade is from the rig's root, under the pose just shown.</summary>
    public Vector3 ShovelTip => FromForearm(false, shovel.Transform * new Vector3(0, -ActorAnimation.ShovelLength, 0));

    /// <summary>The hollow of the blade where its load rests.</summary>
    internal Vector3 ShovelLoad => FromForearm(false, shovel.Transform * new Vector3(0, -.82f, -.06f));

    internal void HideCrate() => crate.Hide();

    /// <summary>
    /// Lays the shovel's shaft from the right fist through the left, as both hands hold it, and turns the blade's face up and away from the digger.
    /// </summary>
    private void LayShovel() {
        var along = (Fist(true) - Fist(false)).Normalized();
        // The face looks ahead with the shaft upright and at the sky with it level.
        var face = along.Cross(Vector3.Right).Normalized();
        var held = new Basis(along.Cross(face), -along, -face);
        shovel.Basis = InRightFist(held);
    }

    private Basis InRightFist(Basis held) => (torso.Basis * chest.Basis * shoulderR.Basis * elbowR.Basis).Inverse() * held;

    /// <summary>The rake's row of teeth at its lowest edge, from the rig's root.</summary>
    internal Vector3 RakeTines => FromForearm(false, rake.Transform * RakeStroke.Tines);

    /// <summary>
    /// Turns an upper arm about its own length so the elbow can bend sideways.
    /// </summary>
    public void RollArm(bool left, float degrees) => (left ? shoulderL : shoulderR).RotateObjectLocal(Vector3.Up, Mathf.DegToRad(degrees));

    /// <summary>
    /// Turns the chest at the waist, in degrees: a lean forward, a twist left and a tip toward the right shoulder.
    /// On the game's build, whose trunk is one piece, the whole trunk turns about the waist.
    /// It stays until set again.
    /// </summary>
    public void BendChest(float lean, float twist, float tip) {
        var turn = Basis.FromEuler(new Vector3(Mathf.DegToRad(lean), Mathf.DegToRad(twist), Mathf.DegToRad(tip)));
        chest.Transform = new Transform3D(turn, waist - turn * waist);
    }

    /// <summary>
    /// Turns the hips and all they carry, in degrees: a tuck forward, a turn left and a tilt that lifts the left hip.
    /// It stays until set again.
    /// </summary>
    public void TurnHips(float tuck, float turn, float tilt) => hips.RotationDegrees = new Vector3(tuck, turn, tilt);

    /// <summary>Tips a foot sideways at the ankle, its outer edge up, on top of the pose just shown.</summary>
    public void RollFoot(bool left, float degrees) {
        var foot = left ? footL : footR;
        foot.SetBonePoseRotation(2, foot.GetBonePoseRotation(2) * new Quaternion(Vector3.Back, Mathf.DegToRad(left ? degrees : -degrees)));
    }

    /// <summary>Applies the rig's chest, limb and wrist transforms to the connected film mesh.</summary>
    internal void PoseJoinedBody(Transform3D wristLeft, Transform3D wristRight) {
        if (joined is null) return;
        joined.Chest(chest.Transform);
        joined.Arm(true, chest.Transform, shoulderL.Transform, elbowL.Transform, wristLeft);
        joined.Arm(false, chest.Transform, shoulderR.Transform, elbowR.Transform, wristRight);
        Leg(true, legL, kneeL, footL);
        Leg(false, legR, kneeR, footR);

        void Leg(bool left, Node3D hip, Node3D knee, Skeleton3D foot) {
            var upper = torso.Transform.AffineInverse() * hip.Transform;
            var lower = upper * knee.Transform;
            joined.Leg(left, upper, lower, lower * foot.GetBonePose(2));
        }
    }

    /// <summary>Puts something gripped at its origin into the right fist, or the left one.</summary>
    public void Hold(Node3D item, bool right = true) {
        item.Position = new Vector3(0, -build.Forearm, Palm);
        (right ? elbowR : elbowL).AddChild(item);
    }

    /// <summary>Fits the same hard hat to the worker's head and to the icon renderer's mount.</summary>
    public static void HardHat(Node3D head) => HardHatShape.Wear(head);

    /// <summary>How long an axe's or a pickaxe's handle is, how far along it from the grip its head sits, and how far toward its edge the middle of an axe's head is.</summary>
    private const float ToolLength = .72f, HeadAt = .06f - ToolLength, AxeHeadOut = -.1f;
    /// <summary>How far down a hammer's handle from the grip the middle of its head is.</summary>
    private const float HammerHead = .06f - .38f;

    /// <summary>A held tool gripped at the origin, handle down along -Y and blade toward -Z; the icon renderer shows it on its own.</summary>
    public static Node3D Tool(string name) {
        if (name == HandheldSaw.Item) return HandheldSawShape.Build();
        if (name == "steel_shovel") return Shovel();
        if (name == "rake") {
            var rake = new Node3D();
            Add(rake, RackShape.Rake, RackShape.Tool, Vector3.Zero, scale: Vector3.One * RakeStroke.Scale);
            return rake;
        }
        if (name is "steel_hammer" or "wood_hammer") return Hammer(name == "steel_hammer");
        if (name is "stone_chisel" or "steel_chisel") return Chisel(name == "steel_chisel");
        if (name == "bug_net") return BugNet();
        if (name == Shotguns.Item) return ShotgunShape.AsTool();
        bool steelTool = name.StartsWith("steel");
        string handle = steelTool ? "e87d1e" : "8a5a32", head = steelTool ? "c9d3d8" : "5b5f62";
        float metal = steelTool ? .85f : .45f;
        var tool = new Node3D();
        Cylinder(tool, .022f, .022f, ToolLength, new Vector3(0, .08f - ToolLength / 2, 0), Wood(handle, .7f));
        if (steelTool) Cylinder(tool, .027f, .027f, .16f, new Vector3(0, -.02f, 0), Mat("222222"));
        var steel = Metal(head, .35f, metal);
        if (name.EndsWith("axe")) {
            Box(tool, new Vector3(.045f, .1f, .15f), new Vector3(0, HeadAt, -.05f), steel);
            Box(tool, new Vector3(.03f, .17f, .05f), new Vector3(0, HeadAt, -.14f), Metal(steelTool ? "e9eef0" : "8d9294", .3f, metal));
        } else {
            Cylinder(tool, .035f, 0, .3f, new Vector3(0, HeadAt, -.15f), steel, new Vector3(-90, 0, 0), 6);
            Cylinder(tool, .035f, 0, .22f, new Vector3(0, HeadAt, .11f), steel, new Vector3(90, 0, 0), 6);
        }
        return tool;
    }

    /// <summary>How long a bug net's handle is, the hoop's radius, and how far the bag hangs behind the hoop.</summary>
    private const float NetHandle = .95f, NetHoop = .17f, NetBag = .5f;
    /// <summary>How far down from the handle's free end the fist holds a bug net, so the hoop clears the ground at a hanging arm's end.</summary>
    private const float NetGrip = .42f;
    /// <summary>How much of the handle, from its free end, the rubber grip covers, and how much of the rest is the thicker of the shaft's two tubes.</summary>
    private const float NetRubber = .46f, NetTube = .27f;
    /// <summary>The radius of the bag's narrow end, and how long the rounding that closes it is.</summary>
    private const float NetTip = .064f, NetEnd = .05f;
    private static readonly TorusMesh NetRim = new() { InnerRadius = NetHoop - .007f, OuterRadius = NetHoop + .007f, Rings = 16, RingSegments = 4 };
    // The bag is open at the hoop and closed at its narrow end.
    private static readonly CylinderMesh NetCone = new() { TopRadius = NetHoop, BottomRadius = NetTip, Height = NetBag - NetEnd, RadialSegments = 12, Rings = 1, CapTop = false, CapBottom = false };
    private static readonly CylinderMesh NetClose = new() { TopRadius = NetTip, BottomRadius = NetTip * .45f, Height = NetEnd, RadialSegments = 12, Rings = 1, CapTop = false };
    // Fine white netting: seen through, and from both sides, since the hoop shows the inside of the bag.
    private static readonly StandardMaterial3D NetCloth = Netting();
    private static StandardMaterial3D Netting() {
        var netting = (StandardMaterial3D)Cloth("f4f6f6").Duplicate();
        netting.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        netting.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        netting.AlbedoColor = new Color(netting.AlbedoColor, .6f);
        return netting;
    }
    /// <summary>The middle of a bug net's hoop, measured from the grip.</summary>
    public static readonly Vector3 NetMouth = new(0, NetGrip - NetHandle - NetHoop, 0);

    /// <summary>
    /// A bug net gripped at the origin, on the rubber grip of its handle: a steel shaft of two tubes runs down along -Y
    /// to a brass collar and a wire hoop that opens toward -Z, and a long bag of white netting narrows behind it to a
    /// rounded end.
    /// </summary>
    private static Node3D BugNet() {
        var tool = new Node3D();
        var rubber = Mat("1d1d1f", .9f);
        var steel = Metal("c9d3d8", .35f, .85f);
        float end = NetGrip - NetHandle, thin = NetHandle - NetRubber - NetTube;
        // The grip thickens toward a flared cap at the free end.
        Cylinder(tool, .016f, .02f, NetRubber, new Vector3(0, NetGrip - NetRubber / 2, 0), rubber, sides: 8);
        Cylinder(tool, .02f, .025f, .03f, new Vector3(0, NetGrip - .015f, 0), rubber, sides: 8);
        Cylinder(tool, .012f, .012f, NetTube, new Vector3(0, NetGrip - NetRubber - NetTube / 2, 0), steel, sides: 6);
        Cylinder(tool, .009f, .009f, thin, new Vector3(0, end + thin / 2, 0), steel, sides: 6);
        Cylinder(tool, .015f, .015f, .05f, new Vector3(0, end + .02f, 0), Metal("b08c51", .5f, .5f), sides: 6);
        // The rim is turned to stand in the plane the handle lies in.
        Add(tool, NetRim, Metal("e3e8ea", .4f, .6f), NetMouth, new Vector3(90, 0, 0));
        // Turned so the cone's wide top is at the hoop and its narrow end behind it.
        Add(tool, NetCone, NetCloth, NetMouth + new Vector3(0, 0, (NetBag - NetEnd) / 2), new Vector3(-90, 0, 0));
        Add(tool, NetClose, NetCloth, NetMouth + new Vector3(0, 0, NetBag - NetEnd / 2), new Vector3(-90, 0, 0));
        return tool;
    }

    /// <summary>
    /// A steel spade gripped at the origin by the bar across the top of its handle, shaft down along -Y to a pointed blade whose face looks toward -Z.
    /// </summary>
    private static Node3D Shovel() {
        var tool = new Node3D();
        const float length = ActorAnimation.ShovelLength, blade = .27f, shaft = length - blade;
        var wood = Wood("e87d1e", .7f);
        var steel = Metal("c9d3d8", .35f, .85f);
        // A bar to hold, on a fork that meets the shaft.
        Cylinder(tool, .017f, .017f, .11f, Vector3.Zero, wood, new Vector3(0, 0, 90), 6);
        foreach (float side in new[] { -1f, 1f }) Cylinder(tool, .012f, .012f, .085f, new Vector3(side * .03f, -.035f, 0), wood, new Vector3(0, 0, side * 35), 5);
        Cylinder(tool, .02f, .02f, shaft - .06f, new Vector3(0, -.06f - (shaft - .06f) / 2, 0), wood, sides: 6);
        Cylinder(tool, .027f, .027f, .1f, new Vector3(0, -.22f, 0), Mat("222222"), sides: 6);
        // The socket runs down the back of the blade, which narrows to a point.
        Cylinder(tool, .016f, .024f, .14f, new Vector3(0, -shaft - .03f, .008f), steel, sides: 6);
        Box(tool, new Vector3(.2f, .012f, .012f), new Vector3(0, -shaft + .006f, 0), steel);
        Box(tool, new Vector3(.19f, .17f, .008f), new Vector3(0, -shaft - .085f, 0), steel);
        Cylinder(tool, 0, .095f, blade - .17f, new Vector3(0, -shaft - .17f - (blade - .17f) / 2, 0), Metal("e9eef0", .3f, .85f), null, 4).Scale = new Vector3(1, 1, .06f);
        return tool;
    }

    /// <summary>
    /// A claw hammer with a rubber grip, or a wooden mallet with a banded barrel head, gripped at the origin with the striking face toward -Z.
    /// </summary>
    private static Node3D Hammer(bool steel) {
        var tool = new Node3D();
        const float length = .38f, end = HammerHead;
        Cylinder(tool, .02f, .024f, length, new Vector3(0, .08f - length / 2, 0), steel ? Mat("e87d1e", .7f) : Wood("8a5a32", .7f));
        if (steel) {
            var metal = Metal("c9d3d8", .35f, .85f);
            Cylinder(tool, .027f, .027f, .12f, new Vector3(0, -.01f, 0), Mat("222222"));
            Cylinder(tool, .028f, .028f, .1f, new Vector3(0, end, -.03f), metal, new Vector3(90, 0, 0), 8);
            Cylinder(tool, .034f, .034f, .02f, new Vector3(0, end, -.085f), metal, new Vector3(90, 0, 0), 8);
            // The claw tapers away from the face and curves down toward the handle.
            Cylinder(tool, .024f, .006f, .1f, new Vector3(0, end - .015f, .06f), metal, new Vector3(110, 0, 0), 6).Scale = new Vector3(.6f, 1, 1);
        } else {
            Cylinder(tool, .052f, .052f, .15f, new Vector3(0, end, 0), Wood("b98552", .8f), new Vector3(90, 0, 0), 10);
            foreach (float z in new[] { -.06f, .06f }) Cylinder(tool, .055f, .055f, .016f, new Vector3(0, end, z), Wood("7a5233", .8f), new Vector3(90, 0, 0), 10);
        }
        return tool;
    }

    /// <summary>
    /// A steel chisel with a capped handle and flat blade, or a knapped stone blade bound into a wooden handle with cord.
    /// It is gripped at the origin with the blade along -Y, wide along Z and thin along X, so it lies flat when turned onto its side.
    /// </summary>
    private static Node3D Chisel(bool steel) {
        var tool = new Node3D();
        if (steel) {
            var metal = Metal("c9d3d8", .3f, .85f);
            Cylinder(tool, .02f, .025f, .14f, Vector3.Zero, Mat("e87d1e", .7f), sides: 8);
            Cylinder(tool, .026f, .026f, .02f, new Vector3(0, .075f, 0), Mat("222222"), sides: 8);
            Cylinder(tool, .021f, .021f, .02f, new Vector3(0, -.08f, 0), metal, sides: 8);
            Box(tool, new Vector3(.016f, .1f, .016f), new Vector3(0, -.14f, 0), metal);
            Box(tool, new Vector3(.012f, .06f, .05f), new Vector3(0, -.21f, 0), metal);
            Box(tool, new Vector3(.005f, .016f, .05f), new Vector3(0, -.248f, 0), Metal("e9eef0", .25f, .85f));
        } else {
            var stone = Stone("9aa29f", .9f);
            Cylinder(tool, .02f, .024f, .18f, new Vector3(0, -.01f, 0), Wood("8a5a32", .8f), sides: 8);
            // The blade's butt sits in the split handle end under the cord wrap.
            Cylinder(tool, .014f, .032f, .12f, new Vector3(0, -.15f, 0), stone, sides: 5).Scale = new Vector3(.45f, 1, 1);
            Cylinder(tool, .028f, .028f, .05f, new Vector3(0, -.1f, 0), Mat("c9b48a", .95f), sides: 8);
        }
        return tool;
    }

    public static readonly Vector3 SteelChiselTip = new(0, -.256f, 0);

    /// <summary>
    /// A cardboard sign on a pole gripped at the origin, pole along +Z like the torch, so a level forearm holds it upright.
    /// The board faces local -Y, which is forward in that pose, and reads the same from behind.
    /// </summary>
    private static Node3D ProtestSign() {
        var sign = new Node3D();
        Cylinder(sign, .02f, .02f, 1.3f, new Vector3(0, .033f, .45f), Wood("8a5a32", .8f), new Vector3(90, 0, 0), 6);
        Box(sign, new Vector3(.72f, .025f, .4f), new Vector3(0, 0, 1.08f), Mat("d9c49a", .95f));
        foreach (float side in new[] { -1f, 1f })
            sign.AddChild(new Label3D {
                Text = "No pay -\nno work",
                // Text faces the label's +Z, so each side turns it out of the board with its top along the pole.
                Transform = new Transform3D(new Basis(new Vector3(-side, 0, 0), new Vector3(0, 0, 1), new Vector3(0, side, 0)), new Vector3(0, side * .014f, 1.08f)),
                FontSize = 40,
                PixelSize = .003f,
                Modulate = new Color("2b211b"),
                OutlineSize = 0,
                DoubleSided = false,
                Shaded = true
            });
        return sign;
    }

    private Dictionary<ActorAction, Node3D> BuildWeaponModels() {
        var models = new Dictionary<ActorAction, Node3D>();
        var holder = new Node3D { Name = "WeaponModels" };
        Root.AddChild(holder);
        foreach (var move in WeaponSwing.All) {
            var model = move.IsBucket ? VesselShape.AddBucket(holder, Vector3.Zero) : Tool(move.Item);
            if (!move.IsBucket) holder.AddChild(model);
            model.Hide();
            model.Name = move.Action.ToString();
            models.Add(move.Action, model);
        }
        return models;
    }

    /// <summary>Shows the swing's working end in the same place the contact check uses.</summary>
    internal void ShowWeapon(WeaponSwing move, float time, Basis? tilt = null, WeaponSwing.Frame? windup = null, float windupWeight = 0) {
        if (weaponModels == null) return;
        ToolShown = move.Item;
        var model = weaponShown = weaponModels[move.Action];
        var frame = move.At(time);
        if (tilt is Basis bend) frame = frame with { Turn = bend * frame.Turn };
        if (windup is WeaponSwing.Frame prior) frame = frame with {
            Turn = frame.Turn.Slerp(prior.Turn, windupWeight),
            Lag = Mathf.Lerp(frame.Lag, prior.Lag, windupWeight)
        };
        model.Transform = move.Held(frame, Fist(false), out var bail);
        if (move.IsBucket) model.GetChild<Node3D>(1).Transform =
            new Transform3D(bail, VesselShape.BucketHinge - bail * VesselShape.BucketHinge);
        model.Show();
    }

    /// <summary>The hand keeps the blade at the swing's angle while the elbow is still lifting into place.</summary>
    internal void AimRightGrip(Basis aim) {
        wrist.Basis = InRightFist(aim);
        grip = float.NaN;
    }

    /// <summary>The tool the rig shows in hand, or null for none.</summary>
    public string? ToolShown { get; private set; }
    internal bool TorchShown => torch.Visible;
    internal Node3D? BottleShown => bottle is { Visible: true } ? bottle : null;

    private Node3D? parkedTool;
    private Transform3D heldTransform;

    /// <summary>Moves the equipped tool to the pack while the hands reach for a station, then back to the hand.</summary>
    internal void WorkAtGrips(Pose pose, float stow, Vector3 left, Vector3 right, float reach) {
        var tool = weaponShown;
        if (tool == null && ToolShown != null)
            foreach (var entry in tools)
                if (entry.Node.Visible) { tool = entry.Node; break; }
        var into = Root.GlobalTransform.AffineInverse();
        var from = tool == null ? Transform3D.Identity : into * tool.GlobalTransform;
        bool lit = TorchShown;
        var flame = lit ? into * torch.GlobalTransform : Transform3D.Identity;
        Show(pose, null, false);
        if (reach > 0) ReachGrips(left, right, reach);
        if (tool != null) {
            parkedTool = tool;
            heldTransform = tool.Transform;
            var hook = hips.Transform * torso.Transform * new Transform3D(Basis.Identity, new Vector3(-.146f, .41f, -.19f));
            tool.GlobalTransform = Root.GlobalTransform * from.InterpolateWith(hook, stow);
            tool.Show();
        }
        if (lit) PlaceTorch(flame.InterpolateWith(new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), new Vector3(.38f, .74f, -.08f)), stow));
    }

    /// <summary>The last body pose drawn, including work, carried items and flinches.</summary>
    internal Pose ShownPose { get; private set; }

    public void Show(Pose pose, string? tool, bool carrying, bool onRock = false, bool lit = false, bool closeEyes = false) {
        if (parkedTool != null) {
            parkedTool.Transform = heldTransform;
            parkedTool.Hide();
            parkedTool = null;
        }
        ShownPose = pose;
        ShowTorso(pose);
        if (eyesClosed != closeEyes) {
            eyesClosed = closeEyes;
            float open = eyesClosed ? .2f : 1;
            FaceMarks.Scale = new Vector3(1, open, 1);
            FaceMarks.Position = Vector3.Up * (EyePoint.Y * (1 - open));
        }
        shoulderL.RotationDegrees = new Vector3(-pose.RaiseL, 0, pose.OutL);
        shoulderR.RotationDegrees = new Vector3(-pose.RaiseR, 0, -pose.OutR);
        elbowL.RotationDegrees = new Vector3(-pose.ElbowL, 0, 0);
        elbowR.RotationDegrees = new Vector3(-pose.ElbowR, 0, 0);
        if (pose.ArmRollL != 0) RollArm(true, pose.ArmRollL);
        if (pose.ArmRollR != 0) RollArm(false, pose.ArmRollR);
        legL.Basis = HipTurn(pose.SplayL, pose.SwingL, pose.TurnL, pose.RollL);
        legR.Basis = HipTurn(-pose.SplayR, pose.SwingR, -pose.TurnR, -pose.RollR);
        kneeL.RotationDegrees = new Vector3(pose.KneeL, 0, 0);
        kneeR.RotationDegrees = new Vector3(pose.KneeR, 0, 0);
        foreach (var (skeleton, joint) in limbs)
            skeleton.SetBonePoseRotation(1, joint.Quaternion);
        footL.SetBonePoseRotation(2, new Quaternion(Vector3.Right, Mathf.DegToRad(pose.FootL)));
        footR.SetBonePoseRotation(2, new Quaternion(Vector3.Right, Mathf.DegToRad(pose.FootR)));
        hips.Position = new Vector3(0, pose.HipHeightFor(build.Shin), pose.HipShift);
        rock.Visible = onRock;
        if (pose.Grip != grip) { grip = pose.Grip; wrist.RotationDegrees = new Vector3(0, grip, 0); }
        weaponShown?.Hide();
        weaponShown = null;
        foreach (var (name, node) in tools) node.Visible = name == tool;
        ToolShown = tool;
        if (shovel.Visible) LayShovel();
        if (rake.Visible) rake.Basis = InRightFist(RakeStroke.Shaft((Fist(true) - Fist(false)).Normalized()));
        if (handheldSaw.Visible) handheldSaw.Quaternion = SawAtSide;
        crate.Visible = carrying;
        if (torchAdjusted || barrel?.Visible == true)
            torch.Transform = new Transform3D(Basis.Identity, new Vector3(0, -build.Forearm, Palm));
        if (torchAdjusted) Flame.RotationDegrees = new Vector3(90, 0, 0);
        torchAdjusted = false;
        barrel?.Hide();
        bucket?.Hide();
        bottle?.Hide();
        stream?.Hide();
        jamStream?.Hide();
        torch.Visible = lit;
    }

    private (Vector3 Left, Vector3 Right)? lastPumpGrip;

    private void ShowTorso(Pose pose) {
        torso.RotationDegrees = new Vector3(pose.Lean, pose.Twist, pose.Sway);
        // The head stays nearer upright than the body under it.
        head.RotationDegrees = new Vector3(pose.Head - pose.Lean * .4f, -pose.Twist * .5f, -pose.Sway * .6f);
    }

    /// <summary>The torso recoils only as far as its shoulders can move without pulling the fists off fixed grips.</summary>
    internal Pose RecoilAtGrips(Pose pose, CombatReactions.Reaction reaction, float yaw, Vector3 right, Vector3? left = null) {
        if (reaction.Strength <= 0) return pose;
        var recoiled = reaction.Apply(pose, yaw, freeHands: false);
        float palmReach = build.UpperArm + MathF.Sqrt(build.Forearm * build.Forearm + Palm * Palm) - .001f;
        float reachSquared = palmReach * palmReach;
        var hipsAt = new Vector3(0, pose.HipHeightFor(build.Shin), pose.HipShift);
        var (restR, restL) = Reach(pose);
        float limitR = Math.Max(restR, reachSquared), limitL = Math.Max(restL, reachSquared);
        if (Fits(recoiled)) return recoiled;
        float near = 0, far = 1;
        // Keep the head's full flinch even if straight arms leave the torso no room.
        for (int i = 0; i < 6; i++) {
            float middle = (near + far) * .5f;
            if (Fits(At(middle))) near = middle;
            else far = middle;
        }
        return At(near);

        Pose At(float share) => pose with {
            Lean = Mathf.Lerp(pose.Lean, recoiled.Lean, share),
            Twist = Mathf.Lerp(pose.Twist, recoiled.Twist, share),
            Sway = Mathf.Lerp(pose.Sway, recoiled.Sway, share),
            Head = recoiled.Head
        };
        (float Right, float Left) Reach(Pose frame) {
            var fromTrunk = ArmReach.TrunkBasis(frame).Inverse();
            return ((fromTrunk * (right - hipsAt)).DistanceSquaredTo(build.Shoulder(false)),
                left is Vector3 grip ? (fromTrunk * (grip - hipsAt)).DistanceSquaredTo(build.Shoulder(true)) : 0);
        }
        bool Fits(Pose frame) {
            var (r, l) = Reach(frame);
            return r <= limitR && l <= limitL;
        }
    }

    /// <summary>Fits both fists to the live pump grip while keeping the operator's weight shift.</summary>
    internal void HoldPumpHandle(Vector3 leftGrip, Vector3 rightGrip, float weight, CombatReactions.Reaction reaction = default) {
        var fromWorld = Root.Transform.AffineInverse();
        var left = fromWorld * leftGrip;
        var right = fromWorld * rightGrip;
        if (reaction.Strength > 0) {
            ShownPose = RecoilAtGrips(ShownPose, reaction, Root.Rotation.Y, right, left);
            ShowTorso(ShownPose);
        }
        ReachGrips(left, right, weight);
        lastPumpGrip = (Fist(true), Fist(false));
    }

    /// <summary>Lowers the hands from where they last held the pump into the next action's arm pose.</summary>
    internal void ReleasePumpHandle(float weight) {
        if (lastPumpGrip is { } grip) ReachGrips(grip.Left, grip.Right, weight);
    }

    /// <summary>Adds a held instrument and the music's motion over the seated pose, without moving its hips or feet.</summary>
    internal void AnimateCampfireMusic(CampfireInstrument instrument, float playing, float nodding, float beat) {
        if (campfireInstruments == null) return;
        var prop = instrument == CampfireInstrument.None ? null : campfireInstruments[instrument];
        if (prop != campfireInstrumentShown) {
            campfireInstrumentShown?.Hide();
            campfireInstrumentShown = prop;
            prop?.Show();
        }
        if (prop == null && nodding == 0) return;

        float glance = instrument switch {
            CampfireInstrument.Harmonica => -3 * playing,
            CampfireInstrument.Guitar => 4 + 5 * playing,
            CampfireInstrument.Drum => 3 + 7 * playing,
            _ => 0
        };
        head.RotationDegrees += Vector3.Right * (glance + CampfirePerformance.Nod(beat) * nodding);
        if (prop == null) return;
        var body = hips.Transform * torso.Transform * chest.Transform;
        var hold = instrument switch {
            CampfireInstrument.Guitar => CampfirePerformance.Guitar(hips.Position, rock.Visible, playing, beat),
            CampfireInstrument.Drum => CampfirePerformance.Drum(hips.Position, rock.Visible, playing, beat),
            _ => CampfirePerformance.Harmonica(hips.Position, body * head.Transform, playing, beat)
        };
        prop.Transform = hold.Prop;
        var fromRoot = body.AffineInverse();
        Reach(true, fromRoot * hold.Left);
        Reach(false, fromRoot * hold.Right, hold.RightPad ? HandPadReach : 0);
        foreach (var (skeleton, joint) in limbs)
            skeleton.SetBonePoseRotation(1, joint.Quaternion);

        void Reach(bool left, Vector3 at, float pastFist = 0) {
            // The guitar's neck is reached from below. The strumming elbow comes round the front of the soundboard.
            var elbowToward = instrument != CampfireInstrument.Guitar ? new Vector3(left ? .8f : -.8f, -1, -.3f)
                : left ? new Vector3(1, -.65f, -.1f) : new Vector3(-1, .75f, 1.8f);
            var (raise, outward, bend, roll) = ArmReach.ArmTo(at, left, elbowToward, Palm,
                build.Shoulder(left), build.UpperArm, build.Forearm + pastFist);
            (left ? shoulderL : shoulderR).RotationDegrees = new Vector3(-raise, 0, left ? outward : -outward);
            (left ? elbowL : elbowR).RotationDegrees = new Vector3(-bend, 0, 0);
            RollArm(left, roll);
        }
    }

    internal void HoldHeavyLoad(Pose pose, Vector3 left, Vector3 right, float lift) {
        Show(pose, null, false);
        ReachGrips(Root.ToLocal(left), Root.ToLocal(right), Mathf.SmoothStep(0, .35f, lift));
    }

    /// <summary>As the operator turns away, the hands leave the grips in front of the chest.</summary>
    internal void HoldAtStation(Vector3 left, Vector3 right, float weight) {
        ReachGrips(InFront(left), InFront(right), weight);

        Vector3 InFront(Vector3 point) {
            var at = Root.ToLocal(point);
            return at with { Z = Math.Max(.065f, at.Z) };
        }
    }

    internal void SawAt(Vector3 cut, Vector2 along, float phase, float blend) {
        if (!handheldSaw.Visible) return;
        var (left, right, blade) = SawStroke.Grips(Root.Transform, cut, along, phase);
        ReachGrips(left, right, blend);
        var cutting = InRightFist(blade).GetRotationQuaternion().Normalized();
        handheldSaw.Quaternion = SawAtSide.Slerp(cutting, blend);
    }

    /// <summary>Fits both fists to grips measured from the root of the posed rig.</summary>
    internal void ReachGrips(Vector3 leftGrip, Vector3 rightGrip, float weight = 1) {
        var fromBody = (hips.Transform * torso.Transform * chest.Transform).AffineInverse();
        Reach(true, leftGrip, shoulderL, elbowL);
        Reach(false, rightGrip, shoulderR, elbowR);
        foreach (var (skeleton, joint) in limbs)
            skeleton.SetBonePoseRotation(1, joint.Quaternion);

        void Reach(bool left, Vector3 at, Node3D shoulder, Node3D elbow) {
            if (at.Z < .05f) return;
            var local = fromBody * Fist(left).Lerp(at, weight);
            var buildShoulder = build.Shoulder(left);
            var elbowToward = new Vector3(left ? .3f : -.3f, -1, -.25f);
            var (raise, outward, bend, roll) =
                ArmReach.ArmTo(local, left, elbowToward, Palm, buildShoulder, build.UpperArm, build.Forearm);
            shoulder.RotationDegrees = new Vector3(-raise, 0, left ? outward : -outward);
            elbow.RotationDegrees = new Vector3(-bend, 0, 0);
            RollArm(left, roll);
        }
    }

    /// <summary>Reaches around the two sides of the barrel, resting its back against the trunk.</summary>
    public void HugBarrel(Pose pose, bool lit = false) {
        if (barrel == null) return;
        pose = pose with { Lean = -5, Twist = 0, Head = 2 };
        // Hold the front half of the lower band with both exposed palms.
        var left = barrel.Transform * new Vector3(.147f, .24f, .125f);
        var right = barrel.Transform * new Vector3(-.147f, .24f, .125f);
        (pose, float leftRoll) = ArmReach.WithHandAt(pose, true, left, new Vector3(1, -1, -.25f));
        (pose, float rightRoll) = ArmReach.WithHandAt(pose, false, right, new Vector3(-1, -1, -.25f));
        Show(pose, null, false, lit: lit);
        RollArm(true, leftRoll);
        RollArm(false, rightRoll);
        if (lit) {
            var arm = (torso.Basis * chest.Basis * shoulderL.Basis * elbowL.Basis).Inverse();
            // Keep the torch upright just outside the left palm, clear of the barrel wall.
            torch.Transform = new Transform3D(arm * new Basis(Vector3.Right, -Mathf.Pi / 2),
                new Vector3(0, -build.Forearm, Palm) + arm * Vector3.Right * .04f);
        }
        barrel.Show();
    }

    /// <summary>Places the vessel in the right fist and reaches for a rung or its opposite side with the left.</summary>
    /// <param name="item">How the vessel looks, as <see cref="Vessels.LookOf"/> gives it.</param>
    /// <param name="filled">Whether it holds some liquid, which shows in a bucket held upright.</param>
    /// <param name="jam">Whether that liquid is jam, which shows pink rather than blue.</param>
    internal Vector3 HoldWater(Pose pose, string item, Transform3D held, Vector3 right, Vector3? left = null,
        Basis? bail = null, bool lit = false, bool filled = false, bool jam = false) {
        bool isBucket = Bucket.Is(item);
        var vessel = isBucket ? bucket : bottle;
        var identity = Transform3D.Identity;
        (pose, float r) = ArmReach.Reaching(pose, right, identity, elbowToward: new Vector3(-1, -1, -.3f));
        float l = pose.ArmRollL;
        if (left is Vector3 support) (pose, l) = ArmReach.Reaching(pose, support, identity, left: true, elbowToward: new Vector3(1, -1, -.3f));
        Show(pose with { ArmRollR = r, ArmRollL = l }, null, false, lit: lit);
        if (vessel == null) return Vector3.Zero;
        // When the arm is nearly straight, keep the vessel attached to the hand at its actual reach.
        var correction = Fist(false) - right;
        held.Origin += correction;
        vessel.Transform = held;
        vessel.Show();
        if (isBucket && bucketWater != null && bucketBail != null) {
            var turn = bail ?? Basis.Identity;
            bucketBail.Transform = new Transform3D(turn, VesselShape.BucketHinge - turn * VesselShape.BucketHinge);
            bucketWater.Visible = filled && !jam && held.Basis.Y.Y > .85f;
            bucketJam!.Visible = filled && jam && held.Basis.Y.Y > .85f;
        } else if (item != bottleItem) {
            BottleShape.SetGauge(vessel, item);
            bottleItem = item;
        }
        return correction;
    }

    /// <summary>Draws the short falling stream between the vessel's lip and the receiving opening, pink for jam and blue for water.</summary>
    internal void WaterStream(Vector3 from, Vector3 into, float width = 1, bool jam = false) {
        if ((jam ? jamStream : stream) is not Node3D shown) return;
        var direction = from - into;
        shown.Transform = new Transform3D(
            new Basis(new Quaternion(Vector3.Up, direction.Normalized())) * Basis.FromScale(new Vector3(width, direction.Length(), width)),
            (from + into) / 2);
        shown.Show();
    }

    /// <summary>Tips the leg sideways, turns the thigh outward, swings it forward, then rolls it about its own length; the left side turns toward +X.</summary>
    private static Basis HipTurn(float splay, float swing, float turn, float roll) =>
        new Basis(Vector3.Back, Mathf.DegToRad(splay)) * new Basis(Vector3.Up, Mathf.DegToRad(turn)) * new Basis(Vector3.Right, Mathf.DegToRad(-swing)) * new Basis(Vector3.Up, Mathf.DegToRad(roll));
}
