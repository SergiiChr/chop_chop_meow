using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A vertical hit cylinder in model space; picking and canopy fading use the same volumes.</summary>
public readonly record struct Hit(float Radius, float Bottom, float Top);

/// <summary>A built world object; subtypes hold the moving parts of each kind that <see cref="WorldView"/> animates from simulation state.</summary>
public class Prop {
    public readonly Node3D Root = new();
    public readonly Node3D Body;
    /// <summary>The roots and lower trunk of a standing or felled mangrove.</summary>
    internal MeshInstance3D? MangroveRoots;
    internal InstalledPlumbingShape? Plumbing;
    public Hit[] Hits = Array.Empty<Hit>();
    public ThingKind Kind;
    public float Shake;
    /// <summary>Whether a build-mode ghost is tinted as placeable, or null before its first tint.</summary>
    public bool? Tint;
    public bool Seen;
    /// <summary>What the model was last drawn from: where its thing stood, what of it shows, and whether it was in sight.</summary>
    public (Vector2 Pos, int Remaining, float Progress, MineStage Mine, float MineOpenLength, int MineTimberSupports, int MineSteelSupports, int MineIncidentDays, PierStage Pier, int Crop, bool Compost, bool Night, bool Live) Look;
    /// <summary>Whether the model is drawn, kept here so it is set in Godot only when it changes.</summary>
    public bool Shown = true;
    /// <summary>Seconds since a rock or ore deposit mined of its last piece broke apart, or below zero while it has some left.</summary>
    public float Crumbled = -1;
    public Prop() { Body = Pivot(Root, Vector3.Zero); }
}

public sealed class TreeProp : Prop {
    /// <summary>The wood and crown that shake and fall about the cut.</summary>
    public Node3D Sway = null!;
    /// <summary>Leaf cards and their shadows for a tree that changes with the seasons.</summary>
    internal Node3D? Canopy;
    internal MeshInstance3D? Leaves, LeafShadow;
    internal ShaderMaterial? LeafMaterial;
    public Node3D? Nub;
    public int Stage = -1;
    public float GrowthScale = 1;
    internal float Scale => TreePlanting.BaseScale(Id) * GrowthScale;
    internal float CutHeight => MangroveRoots != null ? MangroveShape.CutHeight * MangroveRoots.Scale.Y : 0;

    /// <summary>Turns the upper trunk and crown about the centre of the cut as it shakes.</summary>
    internal Transform3D Swayed(Basis shake) {
        return TreePose(shake, Scale, MangroveRoots != null);
    }
    internal static Transform3D TreePose(Basis sway, float scale, bool mangrove) {
        var scaled = sway.Scaled(Vector3.One * scale);
        if (!mangrove) return new Transform3D(scaled, Vector3.Zero);
        var cut = Vector3.Up * MangroveShape.CutHeight;
        return new Transform3D(scaled, Vector3.Up * (MangroveShape.CutHeight * MangroveShape.RootsScale(scale).Y) - scaled * cut);
    }
    /// <summary>The crown's meshes and their own materials, for fading it without walking its nodes.</summary>
    public (MeshInstance3D Mesh, Material Material)[] SwayParts = Array.Empty<(MeshInstance3D, Material)>();
    /// <summary>The tree's id, which its look and size and the stump it leaves go by.</summary>
    public int Id;
    /// <summary>The tree going over once it is felled, or null while it stands; its stump is a thing of its own.</summary>
    public TreeFall? Falling;
    internal FallenTrunkProp? FallenTrunk;
    /// <summary>Seconds the felled tree has lain on the ground, or below zero until it lands.</summary>
    public float Lying = -1;
    /// <summary>How tall the tree stands among trees, from 0 to 1 (<see cref="TreePlanting.Tallness"/>).</summary>
    public float Tall;
    /// <summary>How see-through the crown is while it hides something behind it.</summary>
    public float Fade;
}

/// <summary>A loose stone, stick or chip; a chip knocked off rock flies there from where it was hit.</summary>
public sealed class LooseProp : Prop {
    /// <summary>Where a chip flew from, relative to where it lands.</summary>
    public Vector3 From;
    /// <summary>Seconds into the chip's flight, or past <see cref="WorldModels.ChipFlight"/> and <see cref="WorldModels.ChipSettle"/> once it lies still.</summary>
    public float Flight = float.MaxValue;
    /// <summary>How its body is turned lying still, and the middle of its model there, which it spins round flat in the air so no part of it dips.</summary>
    public Basis Rest;
    public Vector3 Middle;
    /// <summary>Whether the stack is following boards coming off the Sawing station.</summary>
    internal bool Sliding;
    internal Aabb? PickBounds;
}

/// <summary>A stump or a bush, which leans further out of the ground the more it is dug at, then comes out and is gone.</summary>
public sealed class DugProp : Prop {
    /// <summary>The turn about the vertical it was built with, in degrees.</summary>
    public float Yaw;
    /// <summary>Seconds since it came out of the ground, or below zero while it is rooted.</summary>
    public float Out = -1;
    /// <summary>Where it stands from its thing's spot: a stump stands where its tree's trunk did, which is off the middle of the tree.</summary>
    public Vector3 Seat;
    /// <summary>The middle of its model, which it tumbles about once it is thrown out of the ground.</summary>
    public Vector3 Middle;
    /// <summary>Where and how it was turned as it came out of the ground, which its throw starts from.</summary>
    public Transform3D Launch;
    public float Drawn = -1;
}

public sealed class BushProp : Prop {
    public MeshInstance3D Fruit = null!;
    /// <summary>The fruit mesh for each berry stage with berries, from <see cref="WorldModels.BerryStage"/>, stage 1 first; a picked-clean bush hides its fruit.</summary>
    public Mesh[] Stages = null!;
}

public sealed class CarcassProp : Prop {
    public WolfModel Wolf = null!;
    public MeshInstance3D Pool = null!;
    /// <summary>Where the wolf stood when it was killed, from the carcass, and how long after the carcass appeared the killing blow landed.</summary>
    public Vector3 From;
    public float HitIn;
    /// <summary>Whether the killing blow has landed, so its thud plays once.</summary>
    public bool Landed;
    /// <summary>The leg a shot from close by took off it, lying apart.</summary>
    internal SeveredLimb? Severed;
    /// <summary>The flattening and the blood of a wolf a tree fell on, or null.</summary>
    internal CrushedBody? Crushed;
}

/// <summary>A chest, crate or dropped backpack, whose lid opens while it is used.</summary>
public sealed class BoxProp : Prop {
    public Node3D Lid = null!;
    /// <summary>The bobbing marker over a dropped backpack.</summary>
    public Node3D? Marker;
    public float Open;
    /// <summary>Seconds the lid stays open after the contents changed.</summary>
    public float Puff;
    /// <summary>How high a crate stands lifted off the ground, and how fast it drops when let go.</summary>
    public float Raised, Dropping;
    /// <summary>The sound of the lid shutting, picked as it starts to close and started so its loudest moment lands as it shuts; null once started.</summary>
    public Sounds.Cue? ShutCue;
    public int LastCount;
}

/// <summary>A station with a fire, whose smoke rises from <see cref="Vent"/>.</summary>
public abstract class HearthProp : Prop {
    public OmniLight3D Light = null!;
    public Vector3 Vent;
    /// <summary>Seconds until the next puff of smoke.</summary>
    public float Smoke;
    /// <summary>Seconds since its fire last had work.</summary>
    private float idle = float.MaxValue;
    /// <summary>
    /// Seconds a fire stays fully lit once its work stops, and then takes to die down.
    /// A batch ends on one tick and the next starts on the following one, and a fire does not go out in between.
    /// </summary>
    private const float BetweenBatches = .1f, DiesDown = .5f;

    /// <summary>
    /// How brightly the fire burns, from 0 out to 1 fully, moving on <paramref name="dt"/> seconds with
    /// <paramref name="working"/> telling whether it has work now: lit at once, and dying down once its work stops.
    /// </summary>
    public float Burning(bool working, float dt) {
        idle = working ? 0 : idle + dt;
        return 1 - Mathf.SmoothStep(BetweenBatches, BetweenBatches + DiesDown, idle);
    }
}

/// <summary>Something to find in or by the caves.</summary>
public sealed class CaveFindProp : Prop {
    /// <summary>The page lying with it, until the player takes it.</summary>
    public Node3D? Page;
}

public sealed class CampfireProp : HearthProp {
    public Node3D Fire = null!;
}

public sealed class FurnaceProp : HearthProp {
    public MeshInstance3D Glow = null!;
    /// <summary>The stocked fuel beside the furnace.</summary>
    public StockPile Stock = null!;
}

/// <summary>A cooking table or canning station.</summary>
public sealed class StoveProp : HearthProp {
    public MeshInstance3D Glow = null!;
    /// <summary>The cooking table's mortar, shown while one is slotted and nobody grinds with it.</summary>
    public Node3D? Mortar;
}

public sealed class ForgeProp : HearthProp {
    public MeshInstance3D Glow = null!;
    public Node3D Needle = null!, Lever = null!;
    internal GlassBlowingView Blowing = null!;
    /// <summary>How far the bellows board was last pressed down, from 0 to 1, and seconds since it was let go.</summary>
    public float Press, Released;
    public Node3D[] Pleats = Array.Empty<Node3D>();
}

public sealed class AnvilProp : Prop {
    /// <summary>Where sparks fly from a hammer blow.</summary>
    public Vector3 Vent;
    /// <summary>The steel hammer lying on the stand while one is slotted.</summary>
    public SlottedTool Hammer = null!;
}

public sealed class BenchProp : Prop {
    public SlottedTool Chisel = null!, Hammer = null!;
    /// <summary>The mortar standing on the bench top while one is slotted.</summary>
    public Node3D Mortar = null!;
    public MeshInstance3D StoneBrickBlank = null!;
    internal int StoneBrickStage;

    /// <summary>Shows the face the current batch has reached, and returns the chisel mark on that face.</summary>
    internal Vector3 StoneBrickCut(float progress) {
        int stage = StoneBrickCutting.At(progress);
        if (stage != StoneBrickStage) {
            StoneBrickStage = stage;
            StoneBrickBlank.Mesh = StoneBrickCutting.MeshAt(stage);
        }
        return StoneBrickBlank.ToGlobal(StoneBrickCutting.CutAt(stage));
    }
}

public sealed class PileProp : Prop {
    public MeshInstance3D Base = null!;
    /// <summary>The heap of the good the pile holds.</summary>
    public StockPile Stock = null!;
    private bool compostBorder;

    public void ShowCompostBorder(bool show) {
        if (compostBorder == show) return;
        compostBorder = show;
        Base.Mesh = show ? PileShape.CompostBase : PileShape.Base;
        // If only the remembered mode changes, the old heap no longer belongs there.
        Stock.Hide();
    }
}

public sealed class FarmProp(int variant) : Prop {
    internal FarmSoil Soil = null!;
    internal MeshInstance3D Rows = null!, Crop = null!, Hoofprints = null!;
    private int cropLook;
    private (Vector2 At, float Facing)? hoofprintPose;

    /// <summary>Shows the crop and soil. A remembered crop has no water reading and keeps the soil's look while its crop stays the same.</summary>
    public void ShowCrop(int look, double? water = null) {
        if (water.HasValue || cropLook != look) Soil.Show(water ?? 0, look > 0);
        if (cropLook == look) return;
        if ((cropLook == Farms.UprootedLook) != (look == Farms.UprootedLook))
            Rows.Mesh = look == Farms.UprootedLook ? FarmShape.ChurnedSoil : FarmShape.Soil;
        cropLook = look;
        Rows.Visible = look > 0;
        Crop.MaterialOverride = FarmShape.FieldMaterial(look);
        Crop.Mesh = look > 1 ? FarmShape.Field(look, variant) : null;
    }

    internal void ShowHoofprints(bool visible, float facing, Vector2 at = default) {
        if (Hoofprints.Visible != visible) {
            Hoofprints.Mesh = visible ? FarmShape.Hoofprints : null;
            Hoofprints.Visible = visible;
        }
        if (!visible || hoofprintPose == (at, facing)) return;
        hoofprintPose = (at, facing);
        Hoofprints.Position = WorldView.To3(at);
        Hoofprints.Rotation = new Vector3(0, -facing, 0);
        // Keep short approaches from drawing tracks past the edge of the plot.
        var forward = Vector2.FromAngle(facing);
        float length = Math.Min(ToEdge(at.X, forward.X), ToEdge(at.Y, forward.Y));
        Hoofprints.Scale = new Vector3(Math.Min(1, length / FarmShape.HoofprintTrailLength), 1, 1);

        static float ToEdge(float coordinate, float direction) => direction == 0 ? float.PositiveInfinity
            : (coordinate + MathF.CopySign(Farms.HalfSize - .25f, direction)) / direction;
    }
}

public sealed class PackerProp : Prop {
    public Node3D[] Crates = Array.Empty<Node3D>();
    public Node3D Packing = null!;
    public StockPile Stock = null!;
}

public sealed class RackProp : Prop {
    /// <summary>One peg per tool slot, each with a hanging tool of every kind it can show; the view shows the one its slot holds.</summary>
    public readonly Dictionary<string, Node3D>[] Pegs = new Dictionary<string, Node3D>[World.ToolSlots];
    /// <summary>
    /// The look each peg's bottle gauge shows, such as <c>water_2</c>, so a gauge is set again only when it changes.
    /// </summary>
    public readonly string?[] BottleLooks = new string?[World.ToolSlots];
}

public sealed class SignpostProp : Prop {
    public Node3D Flag = null!;
    public float Open;
}

/// <summary>Code-built low-poly models for every world object: natural, modern and DIY rather than fantasy.</summary>
public static class WorldModels {
    /// <summary>The render layer of ground marks, which icon renders leave out.</summary>
    public const uint MarkLayer = 1 << 12;

    /// <summary>
    /// Builds one model of every kind in each of its looks, a mine at every ore, a wolf and the worker's hard hat under <paramref name="stage"/> while the world loads, so their meshes, materials, shaders and faded copies are made.
    /// The view draws the stage once, which builds what drawing needs, so a building, crate, carcass, dropped backpack or wolf that first appears mid-game only adds nodes over what is ready.
    /// </summary>
    public static void Warm(Node3D stage) {
        foreach (var kind in Kinds.All) {
            if (kind == ThingKind.Mine) continue;
            // Natural things and farm plots look different by id; buildings, crates and backpacks look the same.
            int looks = ShotgunParts.Is(kind) || kind is ThingKind.Acorn or ThingKind.Firebug or ThingKind.FloatingPage or ThingKind.FallenPage or ThingKind.SteamEngine ? 1
                : kind == ThingKind.Tree ? TreeLooks : kind == ThingKind.FallenTrunk ? 2 : new Thing { Kind = kind }.IsResource || kind == ThingKind.Farm ? NatureShape.Variants : 1;
            for (int id = 0; id < looks; id++) {
                var prop = Build(new Thing { Id = id, Kind = kind, Remaining = kind == ThingKind.FallenTrunk && id == 1 ? World.TreeWood : 0 });
                if (prop is PierProp pier) pier.WarmConstruction();
                if (prop is MountainStairProp) Stage(Build(new Thing { Kind = kind, MountainStairStage = MountainStairStage.Built }).Root);
                if (prop is BenchProp bench) StoneBrickCutting.Warm(bench.Body);
                if (prop is HutProp hut) hut.RoofBarrel.Visible = true;
                if (prop is LanternProp lantern) lantern.Model.Sync(Lanterns.Capacity, 0);
                if (prop is ForgeProp forge) forge.Blowing.Warm();
                if (prop is IndustrialCokeFurnaceProp casting) {
                    casting.PanBars.Show(); casting.PanCoke.Show(); casting.Defective.Show(); casting.Glow.Show();
                    casting.FilledMold.Show(); casting.Pool.Show(); casting.TapFlow.Show(); casting.WasteOnGround.Show();
                    casting.Flow.Steel.Show();
                    Add(casting.Body, SteamMold.Cylinder, IndustrialCokeFurnaceShape.Steel, Vector3.Zero);
                    Add(casting.Body, SteamMold.Flywheel, IndustrialCokeFurnaceShape.Steel, Vector3.Zero);
                    Add(casting.Body, SteamMold.Tray, casting.CastingSteel, Vector3.Zero);
                    foreach (var bar in casting.PotIngots) bar.Show();
                }
                if (prop is BeehiveCokeOvenProp oven) { oven.Glow.Show(); oven.Pan.Root.Show(); }
                if (prop is FarmProp farm) {
                    farm.ShowCrop(id == 0 ? 0 : 1, Farms.WaterCapacity);
                    var fieldLooks = new Node3D();
                    for (int look = 2; look <= Farms.RipeCotton; look++) Add(fieldLooks, FarmShape.Field(look, id), FarmShape.FieldMaterial(look), Vector3.Zero);
                    if (id == 0) {
                        Add(fieldLooks, FarmShape.ChurnedSoil, FarmShape.Earth, Vector3.Zero);
                        Add(fieldLooks, FarmShape.Hoofprints, FarmShape.Foliage, Vector3.Zero);
                    }
                    Stage(fieldLooks);
                }
                if (prop.Plumbing is { } plumbing) { plumbing.Show(true); plumbing.Water(true, 0); }
                if (prop is RackProp rack) {
                    rack.Pegs[0][Bucket.Item].Visible = true;
                    rack.Pegs[1][Water.BottleTool].Visible = true;
                    rack.Pegs[2][HandheldSaw.Item].Visible = true;
                }
                Stage(prop.Root);
            }
        }
        var compost = Pile(); compost.ShowCompostBorder(true); Stage(compost.Root);
        Stage(Build(new Thing { Kind = ThingKind.Tree, TreeStage = 1 }).Root);
        for (int variant = 0; variant < NatureShape.Variants; variant++) {
            int id = variant * World.TreeSpecies;
            Stage(Tree(new Thing { Kind = ThingKind.Tree, Id = id }, mangrove: true).Root);
            Stage(Stump(id, 0, mangrove: true).Root);
        }
        foreach (var ore in Cliff.Ores) {
            var mine = (MineProp)Build(new Thing { Kind = ThingKind.Mine, Pos = Cliff.Of(ore).MineSpot });
            mine.Passage.Warm();
            Stage(mine.Root);
        }
        Stage(new WolfModel().Root);
        Stage(RatBurrowModel.Build());
        Stage(new RatModel().Root);
        Stage(new OwlModel().Root);
        var geologist = new ActorRig(ActorSkin.Geologist);
        geologist.Fieldwork!.Show(geologist, 0, 1, false);
        Stage(geologist.Root);
        Stage(Build(new Thing { Kind = ThingKind.HumanCorpse, HumanCorpse = new(HumanCorpseKind.Player, 0, 0, 0, Wound: Wound.BothHands) }).Root);
        foreach (var remains in Enum.GetValues<CaveRemains>()) Stage(CaveRemainsModel.Build(remains));
        var hardHat = new Node3D(); ActorRig.HardHat(hardHat); Stage(hardHat);
        foreach (var instrument in CampfireInstrumentShape.All)
            Stage(CampfireInstrumentShape.Create(instrument, ActorRig.OutfitOf(ActorSkin.Worker).Skin));
        // The net's bag has a material of its own, seen from both sides, which no world model draws.
        Stage(ActorRig.Tool("bug_net"));
        Stage(LanternWear.Hook());
        var compactLantern = new Node3D();
        new LanternModel(compactLantern, compact: true).Sync(Lanterns.Capacity, 0);
        Stage(compactLantern);
        void Stage(Node3D root) { ModelKit.BuildShaders(root); root.Position = Vector3.Zero; stage.AddChild(root); }
        Stage(new CaveBlockageProp().Root);
        _ = BackpackShape.Details; _ = BackpackShape.Flap;
        for (int variant = 0; variant < LeafShape.Variants; variant++) LeafShape.For(variant);
        scorchTexture ??= ScorchTexture();
    }
    /// <summary>How full a resource is against its size from world generation; the view shrinks deposits toward 55% as they are worked.</summary>
    public static float Fullness(Thing t) => t.Kind switch {
        ThingKind.Stone => t.Remaining / (float)World.StonePile,
        ThingKind.Iron or ThingKind.Coal or ThingKind.Tin => t.Remaining / (float)(t.MineDepositOf != 0 ? MineOre.ExposedDeposit : MineOre.SurfaceDeposit),
        ThingKind.Saltpeter => t.Remaining / (float)Saltpeter.Most,
        ThingKind.WolfCorpse => t.Remaining / (float)World.WolfMeat,
        ThingKind.LeafSpot => t.Remaining / (float)World.LeavesPerSpot,
        ThingKind.Berries => t.Remaining / (float)World.BushBerries,
        _ => 1
    };

    /// <summary>How many stages a berry bush shows berries in; a picked-clean bush shows none.</summary>
    public const int BerryStages = 4;

    /// <summary>Which stage a berry bush shows, from 0 when picked clean to <see cref="BerryStages"/> when full, each stage a quarter of a full bush's berries rounded up.</summary>
    public static int BerryStage(Thing t) => Math.Clamp((int)MathF.Ceiling(Fullness(t) * BerryStages), 0, BerryStages);

    /// <summary>How many looks the trees beyond the tide have: each species in each variant.</summary>
    public const int TreeLooks = World.TreeSpecies * NatureShape.Variants;
    /// <summary>A dry-ground tree's species and its variant of that species, by its id.</summary>
    public static (int Species, int Variant) TreeLook(int id) => (id % World.TreeSpecies, id / World.TreeSpecies % NatureShape.Variants);

    /// <summary>Whether high tide can reach the tree's original foot, which can sit away from the middle of its model.</summary>
    internal static bool IsMangrove(Thing thing) {
        if (thing.CaveFloor != null) return false;
        int id = thing.OfTree != 0 ? thing.OfTree : thing.Id;
        var (foot, radius) = Trunk(id);
        return Beach.CoversTreeBaseAtHighTide(thing.Pos + new Vector2(foot.X, foot.Z), radius);
    }

    /// <summary>The name shown over a world model and on its inspect page.</summary>
    public static string Label(GameData data, Thing thing) => thing.Kind switch {
        ThingKind.Water => "Collect water",
        ThingKind.Tree when IsMangrove(thing) => "Mangrove",
        _ => data.Name(thing.Kind)
    };

    /// <summary>The turn about the vertical, in degrees, a tree or another resource is drawn with, by its id.</summary>
    internal static float Turn(int id) => Thing.Variation(id, 1) * 360;

    private static Hit[] TreeHits(int id, int stage, bool mangrove) {
        if (stage == 1) return [new Hit(TreePlanting.TrunkRadius(id, stage), 0, .19f)];
        var (crown, fork, top) = mangrove ? (2.5f, 1.7f, 4.6f) : TreeLook(id).Species switch {
            1 => (1.25f, 1.2f, 5.6f),
            2 => (1.05f, 2.6f, 5.4f),
            _ => (1.8f, 2.5f, 5.3f),
        };
        float scale = TreePlanting.BaseScale(id) * TreePlanting.GrowthScale(stage);
        float trunk = mangrove ? Math.Max(.2f, MangroveShape.TrunkRadius * scale) : TreePlanting.TrunkRadius(id, stage);
        float lowered = mangrove ? MangroveShape.CutHeight * (MangroveShape.RootsScale(scale).Y - scale) : 0;
        float crownBottom = fork * scale + lowered;
        return [new Hit(trunk, 0, crownBottom), new Hit(crown * scale, crownBottom, top * scale + lowered)];
    }

    private static Hit[] StumpHits(Thing stump, bool mangrove) {
        if (!mangrove) return [new Hit(.4f, 0, .4f)];
        float scale = TreePlanting.BaseScale(stump.OfTree != 0 ? stump.OfTree : stump.Id) * TreePlanting.GrowthScale(stump.TreeStage);
        float cut = MangroveShape.CutHeight * MangroveShape.RootsScale(scale).Y;
        return [new Hit(MangroveShape.Foot.Radius * scale, cut, cut)];
    }

    public static Hit[] Hits(Thing t) => t.Kind switch {
        ThingKind.Log or ThingKind.SteelBeam => [new Hit(HeavyLoad.Of(t.Kind)!.Value.HalfLength, 0, .35f)],
        ThingKind.Tree => TreeHits(t.Id, t.TreeStage, IsMangrove(t)),
        ThingKind.Hole => [new Hit(.46f, 0, .12f)],
        ThingKind.Stone => new[] { new Hit(.75f, 0, .9f) },
        ThingKind.Iron or ThingKind.Coal or ThingKind.Tin => new[] { new Hit(.8f, 0, 1) },
        ThingKind.Saltpeter => [new Hit(.55f, 0, 1.1f)],
        ThingKind.SulfurDeposit => [new Hit(.86f, 0, .57f)],
        ThingKind.SulfurQuarry => [new Hit(SulfurQuarry.Footprint, 0, SulfurQuarryProp.CutHeight)],
        ThingKind.LooseCoal or ThingKind.LooseStone or ThingKind.IronChip or ThingKind.TinChip or ThingKind.LooseSaltpeter => new[] { new Hit(.45f, 0, .35f) },
        ThingKind.ExplosiveCharge => [new Hit(.3f, 0, .3f)],
        ThingKind.MountainStairs => [new Hit(.49f, 0, .92f)],
        ThingKind.Tunnel => [new Hit(.48f, 0, .9f)],
        ThingKind.TunnelSpot => [new Hit(.29f, TunnelTerrain.ChargeHeight - .22f, TunnelTerrain.ChargeHeight + .22f)],
        ThingKind.TunnelFuse => [new Hit(.32f, 0, .31f)],
        ThingKind.Stick => new[] { new Hit(.5f, 0, .3f) },
        ThingKind.Acorn => new[] { new Hit(.28f, 0, .3f) },
        ThingKind.WolfCorpse => new[] { new Hit(.65f, 0, .5f) },
        ThingKind.HumanCorpse => [],
        ThingKind.Berries => new[] { new Hit(.65f, 0, 1) },
        ThingKind.Stump => StumpHits(t, IsMangrove(t)),
        ThingKind.Bush => new[] { new Hit(.6f, 0, .6f) },
        ThingKind.Nettle => [new Hit(.5f, 0, 1.1f)],
        ThingKind.Firebug => [new Hit(.5f, FirebugShape.Height - .5f, FirebugShape.Height + .5f)],
        ThingKind.FloatingPage or ThingKind.FallenPage => [new Hit(.3f, 0, .2f)],
        ThingKind.CrumpledPage or ThingKind.CaveDiary or ThingKind.LostTorch => [new Hit(.42f, 0, .3f)],
        ThingKind.LostPickaxe => [new Hit(.55f, 0, .3f)],
        ThingKind.CaveAshes => [new Hit(.7f, 0, .5f)],
        ThingKind.Water => new[] { new Hit(1.2f, 0, .5f) },
        ThingKind.Furnace => new[] { new Hit(.72f, 0, 1.15f) },
        ThingKind.IndustrialCokeFurnace => [new Hit(1.4f, 0, 1.57f), new Hit(.92f, 1.57f, IndustrialCokeFurnaceShape.Height)],
        ThingKind.BeehiveCokeOven => [new Hit(1.75f, 0, .72f), new Hit(1.33f, .72f, 1.23f), new Hit(.86f, 1.23f, BeehiveCokeOven.HatchHeight)],
        ThingKind.Reinforced => new[] { new Hit(.95f, 0, 1.45f) },
        ThingKind.Hut => new[] { new Hit(1.6f, 0, 3.4f) },
        ThingKind.Barrel => new[] { new Hit(.34f, 0, VesselShape.BarrelHeight) },
        ThingKind.Chest => new[] { new Hit(.5f, 0, .65f) },
        ThingKind.Crate => new[] { new Hit(.4f, 0, .55f) },
        ThingKind.Lantern => [new Hit(.2f, 0, .52f)],
        ThingKind.Bench => new[] { new Hit(.6f, 0, .95f) },
        ThingKind.WeaponStation => [new Hit(.6f, 0, 1.25f)],
        ThingKind.SpentCasing => [new Hit(.3f, 0, .2f)],
        ThingKind.SteamEngine => [new Hit(.68f, 0, 1.34f)],
        ThingKind.LooseSteelPipe => [new Hit(.45f, 0, .2f)],
        ThingKind.LoosePlanks => [new Hit(.68f, 0, .26f)],
        _ when ShotgunParts.Is(t.Kind) => [new Hit(.28f, 0, .23f)],
        ThingKind.Cooktable => new[] { new Hit(.7f, 0, .9f) },
        ThingKind.Cannery => new[] { new Hit(.6f, 0, 1f) },
        ThingKind.SawingStation => [new Hit(.89f, 0, 1.22f)],
        ThingKind.Packer => new[] { new Hit(1, 0, 1.1f) },
        ThingKind.Toolstation => new[] { new Hit(.55f, 0, 1.5f) },
        ThingKind.Pile => new[] { new Hit(1.5f, 0, .5f) },
        ThingKind.Farm => new[] { new Hit(Farms.HalfSize, 0, .5f) },
        ThingKind.Pump => [new Hit(.52f, 0, 1.15f)],
        ThingKind.SteelPiping or ThingKind.InsulatedPipe or ThingKind.GravelPath or ThingKind.Tent or ThingKind.TimberSupport or ThingKind.SteelSupport => Array.Empty<Hit>(),
        ThingKind.LeafSpot => [LeafSpotHit(t.TreeStage)],
        ThingKind.Grave => new[] { new Hit(.65f, 0, 1.5f) },
        ThingKind.Anvil => new[] { new Hit(.45f, 0, .85f) },
        ThingKind.Signpost => new[] { new Hit(1.02f, 0, 1.98f) },
        ThingKind.StrawBed => [new Hit(.90f, 0, StrawBed.Top + .04f)],
        ThingKind.Campfire => new[] { new Hit(.55f, 0, .7f) },
        ThingKind.Pier => [new Hit(1.45f, 0, 2.8f)],
        ThingKind.Boat => [new Hit(.7f, -.19f, .6f)],
        ThingKind.Mine => new[] { new Hit(.9f, 0, 1.8f) },
        _ => new[] { new Hit(.5f, 0, .8f) },
    };

    private static ArrayMesh? acorn, plank;

    /// <param name="falling">Whether the thing is the trunk of a tree that is still coming down.</param>
    public static Prop Build(Thing t, bool falling = false) {
        Prop prop;
        bool mangrove = t.Kind is ThingKind.Tree or ThingKind.Stump && IsMangrove(t);
        switch (t.Kind) {
            case ThingKind.Tree: prop = Tree(t, mangrove); break;
            case ThingKind.FallenTrunk: prop = new FallenTrunkProp(t, falling); break;
            case ThingKind.Log or ThingKind.SteelBeam: prop = new HeavyCarryProp(t.Kind); break;
            case ThingKind.Hole: prop = new Prop(); TreePlantingShape.Hole(prop.Body); break;
            case ThingKind.Stump: prop = Stump(t.OfTree != 0 ? t.OfTree : t.Id, t.TreeStage, mangrove); break;
            case ThingKind.Bush when BadlandsTerrain.Contains(t.Pos): prop = new DugProp(); SteppeBush(prop.Body, t); break;
            case ThingKind.Bush: prop = new DugProp(); Shrub(prop.Body, t.Id); break;
            case ThingKind.Nettle: prop = new Prop(); Add(prop.Body, NettleShape.Plant(t.Id), NettleShape.Leaves, Vector3.Zero); break;
            case ThingKind.Firebug: prop = FirebugShape.Build(); break;
            case ThingKind.FloatingPage or ThingKind.FallenPage: prop = PageShape.Build(); break;
            case ThingKind.CrumpledPage or ThingKind.CaveDiary or ThingKind.CaveAshes or ThingKind.LostPickaxe or ThingKind.LostTorch: prop = CaveFindModels.Prop(t.Kind); break;
            case ThingKind.Stone when CaveBlockage.Is(t): prop = new CaveBlockageProp(); break;
            case ThingKind.Stone: prop = new Prop(); Add(prop.Body, NatureShape.Rocks(t.Id % NatureShape.Variants), NatureShape.PlainRock, Vector3.Zero); break;
            case ThingKind.Iron: prop = new Prop(); Rocks(prop.Body, t.Id, "7d5b45", "a8592b", "b4622a"); break;
            case ThingKind.Coal: prop = new Prop(); Add(prop.Body, NatureShape.Rocks(t.Id % NatureShape.Variants), NatureShape.CoalRock, Vector3.Zero); break;
            case ThingKind.Tin: prop = new Prop(); Rocks(prop.Body, t.Id, "858882", "b9bcb4", "e6e8e2"); break;
            case ThingKind.Saltpeter: prop = new Prop(); Add(prop.Body, SaltpeterShape.Seam(t.Id, SaltpeterShape.Wall(t)), SaltpeterShape.InWall, Vector3.Zero); break;
            case ThingKind.SulfurDeposit: prop = new SulfurDepositProp(t); break;
            case ThingKind.SulfurQuarry: prop = new SulfurQuarryProp(t); break;
            case ThingKind.LooseCoal: prop = new LooseProp(); Add(prop.Body, NatureShape.Lumps(t.Id % NatureShape.Variants, 1), NatureShape.CoalRock, Vector3.Zero); break;
            case ThingKind.LooseSaltpeter: prop = new LooseProp(); Add(prop.Body, SaltpeterShape.Piece, SaltpeterShape.Material, Vector3.Zero, new Vector3(0, t.Id * 47 % 360, 0)); break;
            case ThingKind.ExplosiveCharge: prop = new ChargeProp(); break;
            case ThingKind.MountainStairs: var stairs = new MountainStairProp(t); stairs.Show(t.MountainStairStage); prop = stairs; break;
            case ThingKind.Tunnel or ThingKind.TunnelSpot or ThingKind.TunnelFuse: prop = new TunnelMarkerProp(t.Kind); break;
            case ThingKind.LooseStone: prop = new LooseProp(); Add(prop.Body, NatureShape.Pebble(t.Id % NatureShape.Variants), NatureShape.PlainRock, Vector3.Zero, new Vector3(0, t.Id * 47 % 360, 0)); break;
            case ThingKind.IronChip: prop = new LooseProp(); LooseOre(prop.Body, "loose_iron", t.Id, "a35a2e", "8b4f2b"); break;
            case ThingKind.TinChip: prop = new LooseProp(); LooseOre(prop.Body, t.Kind.Id(), t.Id, "b9bcb4", "8f928b"); break;
            case ThingKind.Acorn:
                prop = new LooseProp();
                Add(prop.Body, acorn ??= ItemShape.Piece("acorn"), ItemShape.Material("acorn", "")!, Vector3.Zero);
                break;
            case ThingKind.Stick: prop = new LooseProp(); Stick(prop.Body, t.Id); break;
            case ThingKind.LoosePlanks: prop = LoosePlanks(); break;
            case ThingKind.LeafSpot: prop = new Prop(); LeafSpot(prop.Body, t.Id); break;
            case ThingKind.WolfCorpse: prop = Carcass(); break;
            case ThingKind.HumanCorpse: prop = new HumanCorpseProp(t); break;
            case ThingKind.Berries: prop = Bush(t.Id); break;
            // The lake is the drinking spot; this thing only provides the hit area.
            case ThingKind.Water: prop = new Prop(); break;
            case ThingKind.Furnace: prop = BlockFurnace(); break;
            case ThingKind.IndustrialCokeFurnace: prop = new IndustrialCokeFurnaceProp(); break;
            case ThingKind.BeehiveCokeOven: prop = new BeehiveCokeOvenProp(); break;
            case ThingKind.Reinforced: prop = DrumForge(); break;
            case ThingKind.Pump: prop = new WaterPumpProp(); break;
            case ThingKind.InsulatedPipe: prop = new Prop(); SteelPipeShape.Build(prop.Body, insulated: true); break;
            case ThingKind.SteelPiping: prop = new Prop(); SteelPipeShape.Build(prop.Body); break;
            case ThingKind.Hut: prop = CabinModel.Build(); break;
            case ThingKind.Barrel: prop = new BarrelProp(); break;
            case ThingKind.Chest: prop = Chest(); break;
            case ThingKind.Grave: prop = DroppedBackpack(); break;
            case ThingKind.Anvil: prop = Anvil(); break;
            case ThingKind.Crate: prop = Crate(); break;
            case ThingKind.Lantern: prop = new LanternProp(); break;
            case ThingKind.Bench: prop = Workbench(); break;
            case ThingKind.SawingStation: prop = new SawingStationProp(); break;
            case ThingKind.WeaponStation: prop = new WeaponStationProp(); break;
            case ThingKind.SpentCasing: { var casings = new CasingsProp(t.Id); casings.Show(Math.Max(1, t.Remaining)); prop = casings; break; }
            case ThingKind.SteamEngine: prop = new Prop(); _ = new SteamEngineShape(prop.Body); break;
            case var kind when ShotgunParts.Is(kind):
                prop = new LooseProp();
                var part = PileShape.HeapOf(World.ResourceItem(kind), "");
                prop.Body.AddChild(new MeshInstance3D { Mesh = part.Mesh, MaterialOverride = part.Material });
                break;
            case ThingKind.Cooktable: prop = CookingTable(); break;
            case ThingKind.Cannery: prop = Cannery(); break;
            case ThingKind.Packer: prop = PackingStation(); break;
            case ThingKind.Toolstation: prop = ToolRack(); break;
            case ThingKind.Pile: prop = Pile(); break;
            case ThingKind.Farm: prop = Farm(t.Id); break;
            case ThingKind.Signpost: prop = Signpost(); break;
            case ThingKind.Campfire: prop = FirePit(); break;
            case ThingKind.Tent: prop = new TentProp(); break;
            case ThingKind.StrawBed: prop = StrawBedModel.Build(); break;
            case ThingKind.Pier: prop = new PierProp(); break;
            case ThingKind.Workshop: prop = new WorkshopProp(); break;
            case ThingKind.Boat: prop = new BoatProp(); break;
            case ThingKind.Mine: prop = MineModel.Build(); break;
            case ThingKind.SteelSupport: prop = new Prop(); _ = new SteelSupportFrame(prop.Body); break;
            case ThingKind.TimberSupport: prop = new Prop(); MinePassageView.BuildTimberFrame(prop.Body); break;
            case ThingKind.GravelPath: prop = new Prop(); Add(prop.Body, GravelPathShape.Tile, Scanned(Scan.Gravel, 1), Vector3.Zero); break;
            default: throw new ArgumentOutOfRangeException(nameof(t), t.Kind, "No model for this kind.");
        }
        prop.Kind = t.Kind;
        if (prop is not (TreeProp or CaveBlockageProp)) prop.Hits = t.Kind == ThingKind.Stump ? StumpHits(t, mangrove) : Hits(t);
        if (t.Rotation != 0) prop.Root.Rotation = new Vector3(0, -t.Rotation, 0);
        var body = prop.Body;
        prop.Plumbing = InstalledPlumbingShape.Build(t.Kind, body);
        prop.Plumbing?.Show(t.ShowsPlumbing);
        int turnId = mangrove && t.Kind == ThingKind.Stump && t.OfTree != 0 ? t.OfTree : t.Id;
        if (t.Kind is not (ThingKind.Water or ThingKind.SulfurDeposit) && prop is not TunnelMarkerProp) body.RotationDegrees = new Vector3(0, CaveBlockage.Is(t) ? Mathf.RadToDeg(Mathf.Atan2(ValleyCaves.FarSideBack.X, ValleyCaves.FarSideBack.Y)) : t.Kind == ThingKind.Tree || t.IsResource && t.Kind is not (ThingKind.FallenTrunk or ThingKind.Log or ThingKind.LoosePlanks or ThingKind.SteamEngine) ? Turn(turnId) : 0, 0);
        if (t.Kind == ThingKind.Mine) body.Rotation = MineModel.Yaw(Cliff.Nearest(t.Pos).Face);
        if (prop is DugProp dug) { dug.Yaw = body.RotationDegrees.Y; dug.Middle = Bounds(body).GetCenter(); }
        if (prop is LooseProp loose) (loose.Rest, loose.Middle) = (body.Basis, body.Basis * Bounds(body).GetCenter() with { Y = 0 });
        return prop;
    }

    internal static LooseProp LoosePlanks() {
        var prop = new LooseProp();
        float length = HeavyLoad.Of(ThingKind.Log)!.Value.Length - .23f;
        var board = plank ??= ItemShape.Piece(HandheldSaw.Planks);
        var wood = ItemShape.Material(HandheldSaw.Planks, "")!;
        for (int i = 0; i < 6; i++)
            Add(prop.Body, board, wood, new Vector3((i % 3 - 1) * .07f, i / 3 * .065f, (i % 3 - 1) * .153f),
                new Vector3(0, 90 + (i % 3 - 1) * 2.5f, 0), new Vector3(1, 1, length));
        prop.PickBounds = Bounds(prop.Body).Grow(.035f);
        return prop;
    }

    /// <summary>The box round the meshes a model's body holds, in the body's own frame.</summary>
    public static Aabb Bounds(Node3D body) {
        Aabb? box = null;
        for (int i = 0; i < body.GetChildCount(); i++)
            if (body.GetChild(i) is MeshInstance3D { Mesh: Mesh mesh } part) box = box?.Merge(part.Transform * mesh.GetAabb()) ?? part.Transform * mesh.GetAabb();
        return box ?? new Aabb();
    }

    /// <summary>
    /// The model an icon shows for an item or building plan, or null when the game has no model of its own for it.
    /// Items borrow the part of a model that shows them in the world; buildings show as placed, with a finished mine, a ripe farm and a pile full of logs.
    /// Berries show as a small heap of the bush's berries; planks, parts, bars and goods the world does not show as the stock a storage pile shows.
    /// The hard hat is the one a worker wears.
    /// </summary>
    public static Node3D? IconModel(string id, bool building, GameData data) {
        Node3D Part(ThingKind kind, Func<Prop, Node3D> part) {
            var prop = Build(new Thing { Kind = kind });
            var node = part(prop);
            node.GetParent().RemoveChild(node);
            node.Visible = true;
            prop.Root.Free();
            return node;
        }
        // A liquid has no model: only a station holds it, and its icon is drawn (assets/ui).
        if (data.VesselFor(id) != null) return null;
        switch (Item.KindOf(id)) {
            case "hardhat": { var hat = new Node3D(); ActorRig.HardHat(hat); return hat; }
            case "steel_axe" or "steel_pick" or "steel_shovel" or "stone_chisel" or "steel_chisel" or "wood_hammer" or "steel_hammer" or "bug_net" or HandheldSaw.Item: return ActorRig.Tool(id);
            case "torch": var (torch, _, _) = ActorRig.Torch(); return torch;
            case Lanterns.Item: return LanternShape.Build(out _, out _);
            case Shotguns.Item: return new ShotgunShape().Root;
            case FishingRod.Item: return FishingRodShape.Build();
            case FishNets.Item: return FishNetShape.Folded();
            case "rake": return Part(ThingKind.Toolstation, p => ((RackProp)p).Pegs[0]["rake"]);
            case "mortar": return Part(ThingKind.Cooktable, p => ((StoveProp)p).Mortar!);
            case "berries": { var heap = new Node3D(); Add(heap, NatureShape.BerryHeap, NatureShape.Glossy, Vector3.Zero); return heap; }
            case Barrel.Item: return Build(new Thing { Kind = ThingKind.Barrel }).Root;
            case Bucket.Item: { var root = new Node3D(); VesselShape.AddBucket(root, Vector3.Zero); return root; }
            case var bottle when BottleShape.IsBottle(bottle): return BottleShape.Create(bottle);
            case "iron_bar" or "steel_bar" or "tin_bar": return IngotShape.Create(id, data.Items[id].Color);
            case "stone": return Build(new Thing { Kind = ThingKind.Stone }).Root;
            case "fallen_trunk": return Build(new Thing { Kind = ThingKind.FallenTrunk, Remaining = World.TreeWood }).Root;
            case "log": return Build(new Thing { Kind = ThingKind.Log }).Root;
            case "leaves": return Build(new Thing { Kind = ThingKind.LeafSpot }).Root;
            case PageShape.Icon: return PageShape.Build().Root;
            case SteamEngines.Cylinder: return SteamEngineShape.BuildCylinder();
            case SteamEngines.Flywheel: return SteamEngineShape.BuildFlywheel();
            case SteamEngines.Item:
                var engine = new SteamEngineShape().Root;
                engine.Rotation = Vector3.Up * Mathf.Pi;
                return engine;
            case Schematics.MetalworkingBook: return MetalworkingBookShape.Icon();
            case "crate": return Build(new Thing { Kind = ThingKind.Crate }).Root;
            case "boat": return Build(new Thing { Kind = ThingKind.Boat }).Root;
            case MineCartShape.Icon: return new MineCartShape().Root;
            // Loose iron left the world, but its lump still makes the iron ore icon.
            case "iron_ore": { var lump = new Node3D(); LooseOre(lump, "loose_iron", 0, "a35a2e", "8b4f2b"); return lump; }
            case IndustrialCokeFurnace.Beam: return Build(new Thing { Kind = ThingKind.SteelBeam }).Root;
            case IndustrialCokeFurnace.Waste: return IndustrialCokeFurnaceProp.WasteIcon();
            case BeehiveCokeOven.Coke: { var coke = new Node3D(); Add(coke, BeehiveCokeOvenShape.CokePieces, BeehiveCokeOvenShape.Coke, Vector3.Zero); return coke; }
            case "charcoal": { var heap = new Node3D(); Add(heap, CharcoalShape.Heap, CharcoalShape.Material, Vector3.Zero); return heap; }
            case "coal" or "tin_ore": return Build(new Thing { Kind = id == "coal" ? ThingKind.LooseCoal : ThingKind.Tin }).Root;
            case "mountain_stairs": return MountainStairProp.Icon();
            case "tunnel": return TunnelMarkerProp.Icon();
            case "mine": {
                    var prop = MineModel.Build();
                    prop.Outline.Visible = prop.Supplies.Visible = prop.SupplyTimber.Visible = prop.Fire.Visible = false;
                    return prop.Root;
                }
        }
        // Everything else an item shows as is the stock a storage pile holds of it.
        if (id is "wood" or "planks" or "wood_parts" || !building && ItemShape.Has(id)) {
            var stock = new Node3D(); stock.AddChild(PileShape.Stock(id, data.Items[id].Color));
            return stock;
        }
        if (!building || Kinds.Parse(id) is not ThingKind kind) return null;
        var built = Build(new Thing { Kind = kind });
        // A pile and a furnace show split Wood, a packing station a heap of bread, and a farm ripe wheat over sown soil.
        switch (built) {
            case FurnaceProp furnace: furnace.Glow.Visible = false; furnace.Stock.Fill("wood", 1, data); break;
            case StoveProp stove: stove.Glow.Visible = false; break;
            case ForgeProp forge: forge.Glow.Visible = false; break;
            case FarmProp farm: farm.ShowCrop(Farms.RipeLook); break;
            case PileProp pile: pile.Stock.Fill("wood", 1, data); break;
            case SulfurQuarryProp quarry: quarry.ShowStock(Worker.BagStack, data); break;
            case PackerProp packer: packer.Stock.Fill("bread", 1, data); break;
        }
        return built.Root;
    }

    /// <summary>The outdoor heap shows stocked fuel, excluding fuel already burning in a batch: a piece for each one, as many as the heap holds.</summary>
    public static void SyncFuel(FurnaceProp prop, Thing t, GameData data) {
        string fuel = World.ShownFuel(t, data);
        prop.Stock.Show(fuel, t.Burner?[fuel] ?? 0, data);
    }

    internal static TreeProp Tree(Thing thing, bool mangrove) {
        int id = thing.Id;
        var prop = new TreeProp();
        var sway = Pivot(prop.Body, Vector3.Zero);
        prop.Sway = sway;
        prop.Id = id; prop.Tall = TreePlanting.Tallness(id);
        var (species, variant) = TreeLook(id);
        if (mangrove) {
            prop.Body.Position = Trunk(id).Seat;
            prop.MangroveRoots = MangroveShape.AddRoots(prop.Body, variant);
        }
        ShowTreeStage(prop, thing.TreeStage);
        sway.Transform = prop.Swayed(Basis.Identity);
        Mesh leaves;
        if (mangrove) leaves = MangroveShape.Add(sway, variant);
        else {
            prop.Canopy = Pivot(sway, Vector3.Zero);
            prop.Leaves = Tree3DShape.Add(sway, species, variant, prop.Canopy);
            leaves = prop.Leaves.Mesh!;
        }
        if (BadlandsGrowth.Dry(thing)) BadlandsPlants.Dry(prop.Canopy ?? sway);
        prop.LeafMaterial = prop.Leaves?.MaterialOverride as ShaderMaterial;
        prop.LeafShadow = PreserveShadows(sway, prop.Leaves);
        Tree3DShape.AddShadowCore(prop.Canopy ?? sway, leaves);
        prop.SwayParts = FadeParts(sway);
        return prop;
    }

    internal static void ShowTreeStage(TreeProp tree, int stage) {
        tree.Stage = stage;
        tree.GrowthScale = TreePlanting.GrowthScale(stage);
        if (stage == 1) tree.Nub ??= TreePlantingShape.Nub(tree.Body);
        if (tree.Nub != null) tree.Nub.Visible = stage == 1;
        tree.Sway.Visible = stage != 1;
        if (tree.MangroveRoots is { } roots) {
            roots.Visible = stage != 1;
            roots.Scale = MangroveShape.RootsScale(tree.Scale);
        }
        tree.Hits = TreeHits(tree.Id, stage, tree.MangroveRoots != null);
    }

    /// <summary>The fall of a drawn tree toward <paramref name="heading"/>, with nothing in its way.</summary>
    public static TreeFall Topple(TreeProp tree, float heading) => Topple(tree.Id, tree.Scale, tree.MangroveRoots != null, heading);

    /// <summary>
    /// The fall of a felled tree toward <paramref name="heading"/>, a way across the world's ground in radians from the x axis toward y, in the frame of its model's turn.
    /// It meets a building at <paramref name="rests"/> and swings aside by <paramref name="swing"/> as it rolls off.
    /// </summary>
    internal static TreeFall Topple(int id, float scale, bool mangrove, float heading, float rests = float.PositiveInfinity, float swing = 0) {
        var (species, variant) = TreeLook(id);
        var toward = new Vector3(MathF.Cos(heading), 0, MathF.Sin(heading)).Rotated(Vector3.Up, -Mathf.DegToRad(Turn(id)));
        if (mangrove) {
            var (upperWood, crown) = MangroveShape.Outline(variant);
            return new TreeFall(upperWood, crown, MangroveShape.Foot, scale, toward, MangroveShape.CutHeight,
                MangroveShape.CutHeight * MangroveShape.RootsScale(scale).Y, rests, swing);
        }
        var (wood, top) = Tree3DShape.Outline(species, variant);
        return new TreeFall(wood, top, Tree3DShape.Foot(species, variant), scale, toward, rests: rests, swing: swing);
    }

    /// <summary>
    /// The stump a felled tree leaves: as thick as that tree's trunk was at the ground, and standing where the trunk stood.
    /// A mangrove keeps the roots and lower trunk that stood below the cut.
    /// A stump with no tree on record is shaped as if a tree with the stump's own id had left it.
    /// </summary>
    private static DugProp Stump(int tree, int stage, bool mangrove) {
        var prop = new DugProp();
        float scale = TreePlanting.BaseScale(tree) * TreePlanting.GrowthScale(stage);
        if (mangrove) {
            prop.Seat = Trunk(tree).Seat;
            prop.Body.Position = prop.Seat;
            prop.MangroveRoots = MangroveShape.AddStump(prop.Body, TreeLook(tree).Variant, scale);
            return prop;
        }
        var stump = Add(prop.Body, NatureShape.Stump, NatureShape.Timber, Vector3.Zero);
        var (seat, radius) = Trunk(tree, stage);
        float width = radius / NatureShape.StumpRadius;
        stump.Scale = new Vector3(width, scale, width);
        prop.Seat = seat;
        return prop;
    }

    internal static (Vector3 Seat, float Radius) MangroveCut(Thing tree) =>
        (Trunk(tree.Id).Seat, MangroveShape.Foot.Radius * TreePlanting.BaseScale(tree.Id) * TreePlanting.GrowthScale(tree.TreeStage));

    /// <summary>Where a tree's trunk stands from the tree's spot, and how thick it is at the ground, in metres.</summary>
    public static (Vector3 Seat, float Radius) Trunk(int tree, int stage = 0) {
        float scale = TreePlanting.BaseScale(tree) * TreePlanting.GrowthScale(stage);
        var (species, variant) = TreeLook(tree);
        var (foot, radius) = Tree3DShape.Foot(species, variant);
        // The tree's model was turned by its id, and its trunk with it.
        return (new Vector3(foot.X, 0, foot.Y).Rotated(Vector3.Up, Mathf.DegToRad(Turn(tree))) * scale, radius * scale);
    }

    /// <summary>A plain bush of three lobes around its middle, each a little different in size and green by its id; it casts a shadow.</summary>
    private static void Shrub(Node3D body, int id) {
        float size = .85f + Thing.Variation(id, 3) * .4f;
        for (int lobe = 0; lobe < 3; lobe++) {
            float angle = lobe * Mathf.Tau / 3, radius = (.35f + (id + lobe * 3) % 7 * .05f) * size;
            Add(body, NatureShape.Scrub, NatureShape.ScrubMaterials[(id + lobe) % NatureShape.ScrubHues], new Vector3(MathF.Cos(angle) * .23f, radius * .35f, MathF.Sin(angle) * .23f),
                new Vector3(0, Mathf.RadToDeg(angle), 0), new Vector3(radius, radius * .75f, radius));
        }
    }

    /// <summary>A Badlands bush: the steppe's leafy bush, green or dry, instead of the valley's scrub.</summary>
    private static void SteppeBush(Node3D body, Thing t) {
        var bush = BadlandsPlants.Foliage(Tree3DShape.Bush, t.Id % NatureShape.Variants, BadlandsGrowth.Dry(t));
        bush.Scale = Vector3.One * (.3f + Thing.Variation(t.Id, 3) * .3f);
        body.AddChild(bush);
    }

    /// <summary>An ore deposit: a boulder group in its rock colour, with veins across the rock faces and ore chunks set into it.</summary>
    private static void Rocks(Node3D body, int id, string stone, string vein, string chunks) {
        int variant = id % NatureShape.Variants;
        Add(body, NatureShape.Ore(variant, false), NatureShape.OreMaterial(stone, .92f, 0), Vector3.Zero);
        Add(body, NatureShape.Ore(variant, true), NatureShape.OreMaterial(vein, .4f, .3f), Vector3.Zero);
        Add(body, NatureShape.OreChips(variant), NatureShape.OreMaterial(chunks, .4f, .3f), Vector3.Zero);
    }

    /// <summary>How long a chip takes to fly from the rock it came off to where it lands, and how long it then skids and turns to a stop.</summary>
    public const float ChipFlight = .55f, ChipSettle = .15f;
    /// <summary>How many turns a chip makes from the rock to where it comes to rest.</summary>
    public const int ChipTurns = 1;

    /// <summary>A fallen stick lying on the ground, turned by its id.</summary>
    private static void Stick(Node3D body, int id) {
        var stick = Pivot(body, new Vector3(0, .05f, 0), new Vector3(0, Thing.Variation(id, 5) * 360, 0));
        Cylinder(stick, .045f, .03f, .8f, Vector3.Zero, Wood("78644a", .95f), new Vector3(0, 0, 90), 5);
        Cylinder(stick, .025f, .015f, .25f, new Vector3(.12f, .06f, .05f), Wood("6e5b43", .95f), new Vector3(30, 0, 60), 4);
    }

    private static void LooseOre(Node3D body, string kind, int id, string light, string dark) =>
        Add(body, NatureShape.Loose(kind, new Color(light), new Color(dark), id % NatureShape.Variants), NatureShape.Rock, Vector3.Zero);

    private static CarcassProp Carcass() {
        var prop = new CarcassProp();
        prop.Pool = Cylinder(prop.Body, .55f, .55f, .004f, new Vector3(.1f, .006f, 0), Flat(new Color(.36f, .05f, .05f, .75f), true), null, 14);
        prop.Wolf = new WolfModel();
        prop.Body.AddChild(prop.Wolf.Root);
        return prop;
    }

    private static BushProp Bush(int id) {
        var prop = new BushProp();
        int variant = id % NatureShape.Variants;
        var leaves = Tree3DShape.Add(prop.Body, Tree3DShape.Bush, variant).Mesh!;
        prop.Stages = new Mesh[BerryStages];
        for (int stage = 1; stage <= BerryStages; stage++) prop.Stages[stage - 1] = NatureShape.CardBerries(leaves, variant, stage * NatureShape.BerryClusters / BerryStages);
        prop.Fruit = Add(prop.Body, prop.Stages[BerryStages - 1], NatureShape.Glossy, Vector3.Zero);
        return prop;
    }

    /// <summary>Cinder-block furnace with a steel top plate, stovepipe and stocked fuel pile.</summary>
    private static FurnaceProp BlockFurnace() {
        var prop = new FurnaceProp();
        var body = prop.Body;
        Add(body, FurnaceShape.Masonry, FurnaceShape.Concrete, Vector3.Zero);
        prop.Glow = Add(body, FurnaceShape.Fire, FurnaceShape.Flame, Vector3.Zero);
        Add(body, FurnaceShape.Plate, FurnaceShape.Steel, Vector3.Zero);
        var flue = Pivot(body, new Vector3(-.3f, 0, -.25f));
        var metal = new Color("8e9396");
        ActorShape.Add(flue, new[] {
            new ActorShape.Ring(2.05f, .001f, .001f, metal), new ActorShape.Ring(1.94f, .14f, .14f, metal),
            new ActorShape.Ring(1.92f, .16f, .16f, metal), new ActorShape.Ring(1.90f, .09f, .09f, metal),
            new ActorShape.Ring(.95f, .09f, .09f, metal), new ActorShape.Ring(.9f, .11f, .11f, metal),
            new ActorShape.Ring(.85f, .12f, .12f, metal) }, material: FurnaceShape.Steel);
        prop.Vent = new Vector3(-.3f, 2.05f, -.25f);
        // Stocked fuel piles beside the firebox: pile stock is centred and .16 tall at this scale.
        prop.Stock = new StockPile(body, new Vector3(.82f, 0, .01f), new Vector2(.46f, .62f), 300, .7f);
        prop.Light = Light(body, new Vector3(0, .35f, .7f), 2);
        Scorch(body, 1.9f);
        return prop;
    }

    /// <summary>A propane-tank forge on an angle-iron stand, fed by a hinged leather bellows with a heat gauge on top.</summary>
    private static ForgeProp DrumForge() {
        var prop = new ForgeProp();
        prop.Blowing = new GlassBlowingView(prop.Root);
        var body = prop.Body;
        var steel = Metal("3b3f42", .5f, .7f);
        foreach (var (x, z) in new[] { (-.35f, -.3f), (.35f, -.3f), (-.35f, .3f), (.35f, .3f) }) Box(body, new Vector3(.05f, .5f, .05f), new Vector3(x, .25f, z), steel);
        Box(body, new Vector3(.8f, .04f, .7f), new Vector3(0, .5f, 0), steel);
        Add(body, ForgeShape.Shell, FurnaceShape.Steel, Vector3.Zero);
        prop.Glow = Add(body, ForgeShape.Fire, FurnaceShape.Flame, Vector3.Zero);
        // Saddles meet the round shell above the stand instead of balancing it on a flat plate.
        foreach (float z in new[] { -.25f, .2f })
            foreach (float x in new[] { -.25f, .25f })
                Box(body, new Vector3(.12f, .15f, .09f), new Vector3(x, .565f, z), steel, new Vector3(0, 0, x < 0 ? -28 : 28));
        var flue = Pivot(body, new Vector3(0, 0, -.2f));
        var metal = new Color("8e9396");
        ActorShape.Add(flue, new[] {
            new ActorShape.Ring(1.95f, .07f, .07f, metal), new ActorShape.Ring(1.91f, .08f, .08f, metal),
            new ActorShape.Ring(1.88f, .07f, .07f, metal), new ActorShape.Ring(1.34f, .07f, .07f, metal),
            new ActorShape.Ring(1.29f, .10f, .10f, metal), new ActorShape.Ring(1.25f, .115f, .115f, metal) }, material: FurnaceShape.Steel);
        prop.Vent = new Vector3(0, 1.95f, -.2f);
        // Heat gauge: the needle sweeps from cold to the 80° steel mark.
        Post(body, .03f, .03f, .18f, new Vector3(.2f, 1.25f, .2f), steel);
        Cylinder(body, .1f, .1f, .03f, new Vector3(.2f, 1.48f, .2f), Mat("f2efe6", .6f), new Vector3(90, 0, 0), 14);
        float mark = Mathf.DegToRad(Gauge(.8f));
        Box(body, new Vector3(.03f, .05f, .01f), new Vector3(.2f - MathF.Sin(mark) * .075f, 1.48f + MathF.Cos(mark) * .075f, .217f), Mat("2f8f4f"), new Vector3(0, 0, Gauge(.8f)));
        var needle = Pivot(body, new Vector3(.2f, 1.48f, .22f));
        Box(needle, new Vector3(.012f, .085f, .01f), new Vector3(0, .04f, 0), Mat("c62828"));
        prop.Needle = needle;
        // A classic hinged bellows behind the forge, built along the rig's +X, which points to the back of the tank.
        // Teardrop boards hinge at the nozzle and are joined by leather pleats.
        var rig = Pivot(body, Vector3.Zero, new Vector3(0, 90, 0));
        Post(rig, .05f, .05f, .5f, new Vector3(.5f, .28f, 0), steel, 8);
        var hinge = new Vector3(.66f, .26f, 0);
        var wood = Wood("8a5f3c");
        var leather = Mat("3b2619", .9f);
        foreach (float x in new[] { .95f, 1.4f }) Box(rig, new Vector3(.08f, .2f, .5f), new Vector3(x, .1f, 0), Wood("6f5a40"));
        Add(rig, ForgeShape.Board, wood, hinge + new Vector3(0, -.03f, 0));
        Cylinder(rig, .07f, .025f, .22f, new Vector3(.55f, .3f, 0), Metal("b8893a", .4f, .8f), new Vector3(0, 0, 90), 10);
        var lever = Pivot(rig, hinge);
        Add(lever, ForgeShape.Board, wood, new Vector3(0, .13f, 0));
        Box(lever, new Vector3(.06f, .62f, .06f), new Vector3(1f, .44f, 0), Wood("8a5a32"));
        Cylinder(lever, .03f, .03f, .34f, ForgeShape.BellowsHandle, Mat("222222"), new Vector3(90, 0, 0), 8);
        prop.Lever = lever;
        // Each pleat hangs from the hinge and follows a share of the lid's swing, so the leather folds as it closes.
        prop.Pleats = new Node3D[3];
        for (int i = 0; i < 3; i++) {
            prop.Pleats[i] = Pivot(rig, hinge);
            float size = i % 2 == 0 ? .97f : .88f;
            Add(prop.Pleats[i], ForgeShape.Board, leather, new Vector3(0, -.03f + (i + 1) * .04f, 0), scale: new Vector3(size, 1, size));
        }
        prop.Light = Light(body, new Vector3(0, .9f, .9f), 2.2f);
        Scorch(body, 1.6f);
        return prop;
    }

    private static BoxProp Chest() {
        var prop = new BoxProp();
        var body = prop.Body;
        Add(body, ChestShape.Body, ChestShape.Wood, Vector3.Zero);
        Add(body, ChestShape.Frame, ChestShape.Metal, Vector3.Zero);
        var hinge = Pivot(body, new Vector3(0, .49f, -.275f));
        Add(hinge, ChestShape.Lid, ChestShape.Wood, Vector3.Zero);
        Add(hinge, ChestShape.LidFrame, ChestShape.Metal, Vector3.Zero);
        prop.Lid = hinge;
        return prop;
    }

    /// <summary>
    /// The player's shared canvas pack laid on its straps, with an animated access flap.
    /// It is drawn larger than the worn pack, and a glowing gem bobs above it, so it stands out from grass and shows at night.
    /// </summary>
    private static BoxProp DroppedBackpack() {
        var prop = new BoxProp();
        var dropped = Pivot(prop.Body, Vector3.Zero, new Vector3(0, -18, 0));
        dropped.Scale = Vector3.One * 1.4f;
        (_, prop.Lid) = LaidBackpack(dropped);
        var marker = Pivot(prop.Root, new Vector3(0, 1.2f, 0));
        var gold = Mat("f2b33d", .4f, 0, 1.4f);
        Cylinder(marker, .13f, 0, .09f, new Vector3(0, .045f, 0), gold, sides: 4);
        Cylinder(marker, 0, .13f, .24f, new Vector3(0, -.12f, 0), gold, sides: 4);
        prop.Marker = marker;
        return prop;
    }

    /// <summary>The pack laid on its straps under <paramref name="parent"/>, half as large again as worn, and its hinged flap.</summary>
    public static (Node3D Body, Node3D Flap) LaidBackpack(Node3D parent) {
        var pack = Pivot(parent, new Vector3(0, .145f, 0), new Vector3(90, 0, 0));
        pack.Scale = Vector3.One * 1.5f;
        ActorShape.Backpack(pack);
        Add(parent, BackpackShape.Details, BackpackShape.Canvas, Vector3.Zero);
        var flap = Pivot(parent, new Vector3(0, .235f, -.15f));
        Add(flap, BackpackShape.Flap, BackpackShape.Canvas, Vector3.Zero);
        return (pack, flap);
    }

    /// <summary>A hollow slatted crate with a separately hinged lid and shared wood geometry.</summary>
    private static BoxProp Crate() {
        var prop = new BoxProp();
        Add(prop.Body, CrateShape.Body, CrateShape.Timber, Vector3.Zero);
        var lid = Pivot(prop.Body, new Vector3(0, .42f, -.23f));
        Add(lid, CrateShape.Lid, CrateShape.Timber, Vector3.Zero);
        prop.Lid = lid;
        return prop;
    }

    /// <summary>A rough-hewn Crafting bench with a vise and slotted tools on its split-timber top.</summary>
    private static BenchProp Workbench() {
        var prop = new BenchProp();
        var body = prop.Body;
        var steel = Metal("4a4d50", .4f, .6f);
        Add(body, BenchShape.WorkbenchTimber, BenchShape.Timber, Vector3.Zero);
        Add(body, BenchShape.Vise, BenchShape.Steel, Vector3.Zero);
        Cylinder(body, .014f, .014f, .19f, new Vector3(.35f, .86f, .37f), steel, new Vector3(90, 0, 0), 10);
        Cylinder(body, .012f, .012f, .15f, new Vector3(.35f, .86f, .46f), steel, sides: 10);
        prop.StoneBrickBlank = StoneBrickCutting.AddBlank(body);
        prop.StoneBrickBlank.Visible = false;
        prop.Chisel = new SlottedTool(body, new Vector3(-.3f, .815f, .05f), 30, ("stone_chisel", .02f), ("steel_chisel", .02f));
        prop.Hammer = new SlottedTool(body, new Vector3(.05f, .815f, -.1f), -20, ("wood_hammer", .052f), ("steel_hammer", .034f));
        prop.Mortar = Pivot(body, new Vector3(-.36f, .815f, -.22f));
        Add(prop.Mortar, CookShape.Mortar, CookShape.Ceramic, Vector3.Zero);
        prop.Mortar.Visible = false;
        return prop;
    }

    /// <summary>
    /// A long painted packing table with the crate being packed open on its top beside a heap of the good being packed,
    /// and up to three empty crates stacked beside it, lids shut.
    /// </summary>
    private static PackerProp PackingStation() {
        var prop = new PackerProp();
        var body = prop.Body;
        Add(body, BenchShape.Packing, BenchShape.Timber, new Vector3(-.25f, 0, 0));
        prop.Packing = Pivot(body, new Vector3(-.6f, .835f, 0));
        Add(prop.Packing, CrateShape.Body, CrateShape.Timber, Vector3.Zero);
        // The goods waiting to be packed heap on the table top at half the size a storage pile shows them.
        prop.Stock = new StockPile(body, new Vector3(.09f, .9f, 0), new Vector2(.46f, .32f), 430, .5f);
        prop.Crates = new Node3D[3];
        for (int i = 0; i < prop.Crates.Length; i++) {
            var crate = prop.Crates[i] = Pivot(body, new Vector3(.85f, i * .44f, .05f));
            Add(crate, CrateShape.Body, CrateShape.Timber, Vector3.Zero);
            Add(Pivot(crate, new Vector3(0, .42f, -.23f)), CrateShape.Lid, CrateShape.Timber, Vector3.Zero);
        }
        return prop;
    }

    /// <summary>A stone firebox under a steel grill with a stew pot, beside a plank counter where the slotted mortar and pestle sits.</summary>
    private static StoveProp CookingTable() {
        var prop = new StoveProp();
        var body = prop.Body;
        Add(body, CookShape.Masonry, CookShape.Stone, Vector3.Zero);
        Add(body, CookShape.Timber, CookShape.Wood, Vector3.Zero);
        Add(body, CookShape.Metal, CookShape.Steel, Vector3.Zero);
        prop.Glow = Add(body, CookShape.Fire, CookShape.Flame, Vector3.Zero);
        prop.Vent = new Vector3(-.56f, 1.4f, -.24f);
        var mortar = Pivot(body, new Vector3(.36f, .645f, .06f));
        Add(mortar, CookShape.Mortar, CookShape.Ceramic, Vector3.Zero);
        prop.Mortar = mortar;
        prop.Light = Light(body, new Vector3(-.33f, .3f, .6f), 2.2f);
        Scorch(body, 1.3f);
        return prop;
    }

    /// <summary>A steel stove with a lidded canning pot, beside a plank table with tin cans and a lever press.</summary>
    private static StoveProp Cannery() {
        var prop = new StoveProp();
        var body = prop.Body;
        Add(body, CanneryShape.Stove, CanneryShape.Iron, Vector3.Zero);
        Add(body, CanneryShape.Timber, CanneryShape.Wood, Vector3.Zero);
        Add(body, CanneryShape.Pot, CanneryShape.Steel, Vector3.Zero);
        Add(body, CanneryShape.Press, CanneryShape.Steel, Vector3.Zero);
        prop.Glow = Add(body, CanneryShape.Fire, CanneryShape.Flame, Vector3.Zero);
        prop.Vent = new Vector3(-.44f, 1.1f, -.18f);
        prop.Light = Light(body, new Vector3(-.27f, .25f, .55f), 2f);
        Scorch(body, 1.3f);
        return prop;
    }

    /// <summary>A plank pegboard on two posts set in a cinder-block footing, with four pegs for whatever tools the station holds.</summary>
    private static RackProp ToolRack() {
        var prop = new RackProp();
        // Turned to face down the valley, toward the camera, so the hanging tools show.
        var body = Pivot(prop.Body, Vector3.Zero, new Vector3(0, 45, 0));
        Add(body, RackShape.Feet, RackShape.Concrete, Vector3.Zero);
        Add(body, RackShape.Frame, RackShape.Timber, Vector3.Zero);
        for (int slot = 0; slot < World.ToolSlots; slot++) {
            var peg = prop.Pegs[slot] = new();
            float x = RackShape.PegX(slot);
            foreach (var (kind, mesh) in RackShape.Tools) {
                var hook = Pivot(body, new Vector3(x, 1.3f, .06f));
                Add(hook, mesh, RackShape.Tool, Vector3.Zero);
                hook.Visible = false;
                peg[kind] = hook;
            }
            var saw = HandheldSawShape.Build();
            saw.Position = new Vector3(x, 1.29f, .075f);
            saw.RotationDegrees = new Vector3(90, 90, 0);
            saw.Scale = Vector3.One * .66f;
            saw.Visible = false;
            body.AddChild(saw);
            peg[HandheldSaw.Item] = saw;
            var bucket = VesselShape.AddBucket(body, RackShape.BucketSeat(slot));
            bucket.Visible = false;
            peg[Bucket.Item] = bucket;
            var bottle = RackShape.AddBottle(body, slot);
            bottle.Visible = false;
            peg[Water.BottleTool] = bottle;
            var net = FishNetShape.Folded(detailed: false);
            body.AddChild(net);
            net.Position = new(x, 1.36f, .12f);
            net.Scale = Vector3.One * .8f;
            net.Visible = false;
            peg[FishNets.Item] = net;
        }
        return prop;
    }

    /// <summary>A 3×3 yard with four pallets and a heap of the good it holds.</summary>
    private static PileProp Pile() {
        var prop = new PileProp();
        var body = prop.Body;
        const float baseOffset = .01f;
        prop.Base = Add(body, PileShape.Base, PileShape.Timber, new Vector3(0, baseOffset, 0));
        prop.Stock = new StockPile(body, new Vector3(0, baseOffset + PileShape.BoardTop, 0),
            new Vector2(2.4f, 2.4f), PileShape.HeapTriangleBudget);
        return prop;
    }

    /// <summary>
    /// Shows the compost border and fills the visible heap from the pile's inventory.
    /// The heap grows as the pile fills.
    /// Compost shows one mound for everything it holds.
    /// </summary>
    public static void SyncPile(PileProp prop, Thing t, GameData data) {
        prop.ShowCompostBorder(t.Compost);
        string item = t.Compost ? ItemShape.Compost : "", kind = ""; int count = 0, room = 0;
        foreach (var (id, held) in t.Inventory.Items) {
            if (t.Compost) { count += held; room = t.Inventory.Slots * t.Inventory.StackSize; continue; }
            // Objects of one kind, such as barrels of water, each in a cell of its own, heap together.
            if (Item.KindOf(id) == kind) { count += held; continue; }
            // A pile holds one good; should it ever hold more, the most plentiful shows.
            if (held > count) { item = id; kind = Item.KindOf(id); count = held; room = t.Inventory.Slots * t.Inventory.StackOf(id); }
        }
        prop.Stock.Fill(item, room > 0 ? count / (float)room : 0, data);
    }

    /// <summary>A farm plot with a 6×6 packed-earth pad and a long log frame, showing tilled rows and crops once sown.</summary>
    private static FarmProp Farm(int id) {
        var prop = new FarmProp(id % 3);
        var body = prop.Body;
        const float scale = Farms.HalfSize * 2 / Construction.ZoneSize;
        var yard = Pivot(body, Vector3.Zero);
        yard.Scale = new Vector3(scale, 1, scale);
        var pad = Add(yard, PileShape.Yard, PileShape.Ground, new Vector3(0, .01f, 0));
        Add(body, PileShape.FarmFrame, PileShape.Timber, new Vector3(0, .01f, 0));
        prop.Rows = Add(body, FarmShape.Soil, FarmShape.Earth, Vector3.Zero);
        prop.Rows.Name = "TilledSoil";
        prop.Rows.Visible = false;
        prop.Crop = new MeshInstance3D { MaterialOverride = FarmShape.Foliage };
        body.AddChild(prop.Crop);
        prop.Hoofprints = new MeshInstance3D {
            MaterialOverride = FarmShape.Foliage,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        body.AddChild(prop.Hoofprints);
        prop.Soil = new FarmSoil(body, pad, prop.Rows);
        return prop;
    }

    /// <summary>A loose scatter of fallen oak leaves in autumn colours, flat on the ground.</summary>
    private static void LeafSpot(Node3D body, int id) {
        Add(body, LeafShape.For(id), NatureShape.Natural, Vector3.Zero);
    }

    internal static Hit LeafSpotHit(int stage) => new(LeafSpots.Radius(stage), 0, .15f);

    /// <summary>
    /// Anvil bolted to a welded square-tube stand; a slotted steel hammer lies on the stand's top plate in front of it.
    /// The hammer starts hidden, so a placement preview, the icon and an anvil not yet seen show none.
    /// </summary>
    private static AnvilProp Anvil() {
        var prop = new AnvilProp();
        var body = prop.Body;
        var tube = Metal("5d6a4f", .6f, .4f);
        foreach (var (x, z) in new[] { (-.2f, -.15f), (.2f, -.15f), (-.2f, .15f), (.2f, .15f) }) Box(body, new Vector3(.06f, .46f, .06f), new Vector3(x * 1.1f, .23f, z * 1.1f), tube);
        Box(body, new Vector3(.52f, .05f, .4f), new Vector3(0, .47f, 0), tube);
        Box(body, new Vector3(.5f, .04f, .05f), new Vector3(0, .12f, .17f), tube);
        Add(body, AnvilShape.Casting, AnvilShape.Iron, Vector3.Zero);
        prop.Vent = new Vector3(0, .86f, 0);
        prop.Hammer = new SlottedTool(body, new Vector3(-.06f, .495f, .165f), 0, ("steel_hammer", .034f));
        prop.Hammer.Show(null);
        return prop;
    }

    /// <summary>A Town market post with a mailbox, framed chalkboard and shipping storage.</summary>
    private static SignpostProp Signpost() {
        var prop = new SignpostProp();
        var body = prop.Body;
        Add(body, SignpostShape.Timber, SignpostShape.Wood, Vector3.Zero);
        Add(body, SignpostShape.Mailbox, SignpostShape.Steel, Vector3.Zero);
        var flag = Pivot(body, new Vector3(-.49f, 1.0f, .1f));
        Add(flag, SignpostShape.Flag, SignpostShape.Steel, Vector3.Zero);
        prop.Flag = flag;
        var crate = Pivot(body, new Vector3(-.63f, .07f, .02f));
        Add(crate, CrateShape.Body, CrateShape.Timber, Vector3.Zero);
        Add(crate, CrateShape.Lid, CrateShape.Timber, new Vector3(0, .42f, -.23f));
        var openCrate = Pivot(body, new Vector3(-.61f, .55f, -.015f), new Vector3(0, -8, 0));
        openCrate.Scale = Vector3.One * .72f;
        Add(openCrate, CrateShape.Body, CrateShape.Timber, Vector3.Zero);
        body.AddChild(new Label3D {
            Text = "PRICES\n$  -  $$\n$$ - $$$\n$  -  $$",
            Position = new Vector3(.43f, .9f, .112f),
            FontSize = 40,
            PixelSize = .0017f,
            Modulate = new Color("e2e5cf"),
            OutlineSize = 0,
            NoDepthTest = false,
            Shaded = true
        });
        return prop;
    }

    /// <summary>Campfire enclosed by hand-packed fieldstones, with split firewood and flickering flames.</summary>
    private static CampfireProp FirePit() {
        var prop = new CampfireProp();
        var body = prop.Body;
        Add(body, FirePitShape.Stones, FirePitShape.Stone, Vector3.Zero);
        Add(body, FirePitShape.Fuel, FirePitShape.Wood, Vector3.Zero);
        var fire = Pivot(body, new Vector3(0, .26f, 0));
        Add(fire, FirePitShape.Flames, FirePitShape.Flame, Vector3.Zero).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        prop.Fire = fire;
        prop.Vent = new Vector3(0, .8f, 0);
        // The firelight ends on the ground where the fire's safety from wolves ends, with a flat falloff so the edge reads; other lights stay small pools.
        prop.Light = Light(body, new Vector3(0, .8f, 0), new Vector2(World.FireReach, .8f).Length());
        prop.Light.OmniAttenuation = .5f;
        prop.Light.ShadowEnabled = true;
        Scorch(body, 2.6f);
        return prop;
    }

    /// <summary>Needle roll in degrees for a heat fraction: cold points left, full heat points right.</summary>
    public static float Gauge(float heat) => 110 - 220 * Math.Clamp(heat, 0, 1);

    internal static OmniLight3D Light(Node3D parent, Vector3 at, float range) {
        var light = new OmniLight3D { Position = at, OmniRange = range, LightColor = new Color("ff9a45"), LightEnergy = 0, ShadowEnabled = false, OmniAttenuation = 1.4f };
        parent.AddChild(light);
        return light;
    }

    private static Texture2D? scorchTexture;
    /// <summary>A soot stain on the ground under a fire, projected as a decal so it follows whatever lies beneath.</summary>
    public static void Scorch(Node3D parent, float size) {
        scorchTexture ??= ScorchTexture();
        parent.AddChild(new Decal { Size = new Vector3(size, .5f, size), TextureAlbedo = scorchTexture, Modulate = new Color(1, 1, 1, .8f), Layers = MarkLayer });
    }

    /// <summary>A ragged dark blot that fades out toward its edge.</summary>
    private static ImageTexture ScorchTexture() {
        const int size = 128;
        var noise = new FastNoiseLite { Seed = 5, Frequency = .045f, FractalOctaves = 3 };
        var image = Image.CreateEmpty(size, size, true, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) {
                float distance = new Vector2(x - size / 2f, y - size / 2f).Length() / (size / 2f);
                float grain = noise.GetNoise2D(x, y);
                float alpha = Mathf.Clamp((1 - distance + grain * .35f) * 1.8f - .2f, 0, 1);
                image.SetPixel(x, y, new Color(.07f, .06f, .05f, alpha * (.75f + grain * .25f)));
            }
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>Courier pulling a two-wheel garden cart; the cart load shows its crates, loose goods or the payment cash box.</summary>
    public sealed class CartModel {
        public readonly Node3D Root = new();
        public readonly ActorRig Courier = new(ActorSkin.Courier);
        public readonly Node3D Goods, Cash;
        /// <summary>One crate model per market slot: four on the bed and two stacked on top.</summary>
        public readonly Node3D[] Crates = new Node3D[World.MarketSlots];
        private readonly Node3D[] wheels = new Node3D[2];
        /// <summary>Where the courier stands at the cart.</summary>
        public static readonly Vector3 Handle = new(0, 0, .55f);
        public float Distance, Yaw;
        public Vector2 Last;
        /// <summary>How the courier moves while they are knocked down, and where they stood as it began.</summary>
        public readonly ActorState Fall = new();
        public Vector3? FellAt;
        /// <summary>How far toward knee-deep the water the courier pulls the cart through is, eased like a walker's.</summary>
        public float Wading;

        public CartModel() {
            Root.AddChild(Courier.Root);
            Courier.Root.Position = Handle;
            var cart = Pivot(Root, new Vector3(0, 0, -.45f));
            Add(cart, CartShape.Frame, CartShape.Steel, Vector3.Zero);
            for (int i = 0; i < 2; i++) {
                wheels[i] = Pivot(cart, new Vector3(i == 0 ? .42f : -.42f, .26f, 0));
                Add(wheels[i], CartShape.Wheel, CartShape.WheelSurface, Vector3.Zero);
            }
            Goods = Pivot(cart, new Vector3(0, .415f, 0));
            foreach (var (position, scale) in new[] {
                (new Vector3(-.08f,0,.18f),new Vector3(.63f,.6f,.7f)),
                (new Vector3(.1f,0,-.19f),new Vector3(.55f,.52f,.65f)),
                (new Vector3(.05f,.27f,.05f),new Vector3(.45f,.46f,.58f)) })
                Add(Goods, CrateShape.Cargo, CrateShape.Timber, position, scale: scale);
            for (int i = 0; i < Crates.Length; i++) {
                var at = i < 4 ? new Vector3(i % 2 == 0 ? -.15f : .15f, 0, i < 2 ? .17f : -.17f) : new Vector3(i == 4 ? -.15f : .15f, .225f, i == 4 ? .08f : -.12f);
                Crates[i] = Pivot(cart, new Vector3(0, .415f, 0) + at);
                Add(Crates[i], CrateShape.Cargo, CrateShape.Timber, Vector3.Zero, scale: new Vector3(.4f, .5f, .727f));
            }
            Cash = Pivot(cart, new Vector3(0, .4f, 0));
            Add(Cash, CartShape.Payment, CartShape.Steel, Vector3.Zero);
            BuildShaders(Root);
        }

        /// <summary>Shows exactly <paramref name="crates"/> crates, or loose goods, or the cash box.</summary>
        public void Load(int crates, bool goods, bool cash) {
            for (int i = 0; i < Crates.Length; i++) Crates[i].Visible = !cash && i < crates;
            Goods.Visible = goods && !cash && crates == 0; Cash.Visible = cash;
        }

        /// <summary>Puts the courier back at the handle after a fall.</summary>
        internal void StandCourier() {
            if (FellAt == null) return;
            FellAt = null;
            Fall.Shove?.End();
            Courier.Root.TopLevel = false;
            Courier.Root.Transform = new Transform3D(Basis.Identity, Handle);
        }

        public void Roll(float distance) {
            foreach (var wheel in wheels) wheel.RotationDegrees = new Vector3(Mathf.RadToDeg(distance / .26f), 0, 0);
        }
    }

}
