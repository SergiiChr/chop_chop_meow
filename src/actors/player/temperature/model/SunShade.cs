using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace ChopChopMeow;

/// <summary>Finds direct sun from the body toward the same moving light the window draws.</summary>
internal sealed class SunShade(World world) {
    private readonly TerrainShade terrain = new(world);
    private readonly ConditionalWeakTable<Thing, ShadeMesh> stairs = new();
    private static readonly Lazy<ShadeMesh> Cliffs = new(ReadCliffs);
    private static readonly Lazy<ShadeMesh[]> Dens = new(ReadDens);
    private const float ChestHeight = .95f, ProneHeight = .32f, SeatedChestHeight = BoatShape.SeatTop + .55f;
    private static readonly Dictionary<(int Look, bool Mangrove, bool Bare), (ShadeMesh Crown, ShadeMesh? Roots)> Trees = new();
    private static readonly Dictionary<(ThingKind Kind, int Stage, bool Fitting), ShadeMesh> Buildings = new();

    /// <summary>Prepares the landscape and the settlement's existing casters before the server starts its clock.</summary>
    internal void Prepare() {
        _ = Cliffs.Value;
        _ = Dens.Value;
        foreach (var tree in world.ThingsOf(ThingKind.Tree)) {
            if (tree.CaveFloor != null) continue;
            bool mangrove = WorldModels.IsMangrove(tree);
            TreeMesh(tree, mangrove, bare: false);
            if (!mangrove && WorldModels.TreeLook(tree.Id).Species != Tree3DShape.Spruce) TreeMesh(tree, mangrove, bare: true);
        }
        foreach (var thing in world.Things)
            if (thing.CaveFloor == null && CastsBuildingShade(thing.Kind) && ShadeStructureReady(thing))
                BuildingMesh(thing);
    }

    internal SunExposure At(PlayerState player, SkyLight light) {
        var at = world.BodyPart(player, World.BodyParts / 2);
        if (player.Sheltered != 0 || player.CaveFloor != null) return SunExposure.Sheltered;
        float bodyHeight = player.RescueCarrier == 0 && player.Prone ? ProneHeight : ChestHeight;
        if (player.BoatId != 0) {
            bodyHeight = Mathf.Lerp(bodyHeight, Beach.LevelAtTide(world.Beach.Tide) + SeatedChestHeight - world.WalkingHeight(at),
                player.BoatStep == BoatStep.None ? 1 : Boats.AcrossGunwale(Boats.SeatShare(player, world.Time)));
        }
        return At(at, light, bodyHeight);
    }

    internal SunExposure AtGround(Vector2 at, SkyLight light) => At(at, light, ProneHeight);

    private SunExposure At(Vector2 at, SkyLight light, float bodyHeight) {
        if (world.Tunnel.HasRoofAt(at) || world.Mines.PassageAt(at) is MinePassage mine && mine.Depth(at) >= 0) return SunExposure.Sheltered;
        if (light.Moon || light.Height <= 0) return SunExposure.Night;
        float height = world.WalkingHeight(at) + bodyHeight;
        ShadeRay ray = new(new Vector3(at.X, height, at.Y), light.Direction);
        bool badlands = BadlandsTerrain.Contains(at);
        return terrain.Blocks(ray, badlands) || !badlands && RockBlocks(ray)
            || TreesBlock(ray, at) || BuildingsBlock(ray) ? SunExposure.Shade : SunExposure.DirectSun;
    }

    private bool RockBlocks(ShadeRay ray) {
        if (Cliffs.Value.Blocks(ray)) return true;
        var dens = Dens.Value;
        for (int i = 0; i < dens.Length; i++) if (!world.WolfPatrols.Destroyed(i) && dens[i].Blocks(ray)) return true;
        return false;
    }

    private static ShadeMesh ReadCliffs() {
        var ground = new Node3D();
        try {
            foreach (var cliff in Cliff.All) CliffShape.Build(ground, cliff);
            return new ShadeMesh(ground);
        } finally { ground.Free(); }
    }

    private static ShadeMesh[] ReadDens() {
        var ground = new Node3D();
        try {
            return Array.ConvertAll(WolfPatrols.Dens, den => new ShadeMesh(DenShape.Build(ground, den)));
        } finally { ground.Free(); }
    }

    private bool TreesBlock(ShadeRay ray, Vector2 at) {
        foreach (var tree in world.ThingsOf(ThingKind.Tree)) {
            if (tree.CaveFloor != null || tree.TreeStage == 1) continue;
            float scale = TreePlanting.BaseScale(tree.Id) * TreePlanting.GrowthScale(tree.TreeStage);
            // The widest coastal crown and the tallest spruce both fit inside this reach at the lowest sun.
            if (tree.Pos.DistanceSquaredTo(at) > 32 * 32 * scale * scale) continue;
            bool mangrove = WorldModels.IsMangrove(tree);
            bool bare = world.Season == Season.Winter && !mangrove && WorldModels.TreeLook(tree.Id).Species != Tree3DShape.Spruce;
            var mesh = TreeMesh(tree, mangrove, bare);

            float yaw = Mathf.DegToRad(WorldModels.Turn(tree.Id)) - tree.Rotation;
            var seat = mangrove ? WorldModels.Trunk(tree.Id).Seat : Vector3.Zero;
            var ground = GroundOf(tree);
            var root = new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(tree.Pos.X, ground, tree.Pos.Y));
            if (seat != Vector3.Zero) root.Origin += seat.Rotated(Vector3.Up, -tree.Rotation);

            var crown = root * TreeProp.TreePose(Basis.Identity, scale, mangrove);
            if (mesh.Crown.Blocks(ray.In(crown.AffineInverse()))) return true;
            if (mesh.Roots != null && mesh.Roots.Blocks(ray.In(root.ScaledLocal(MangroveShape.RootsScale(scale)).AffineInverse()))) return true;
        }
        return false;
    }

    private static (ShadeMesh Crown, ShadeMesh? Roots) TreeMesh(Thing tree, bool mangrove, bool bare) {
        int look = tree.Id % WorldModels.TreeLooks;
        var key = (look, mangrove, bare);
        if (!Trees.TryGetValue(key, out var mesh)) Trees.Add(key, mesh = ReadTree(look, mangrove, bare));
        return mesh;
    }

    private static (ShadeMesh Crown, ShadeMesh? Roots) ReadTree(int look, bool mangrove, bool bare) {
        var model = WorldModels.Tree(new Thing { Id = look, Kind = ThingKind.Tree }, mangrove);
        try {
            model.Sway.Transform = Transform3D.Identity;
            if (bare && model.Canopy != null) model.Canopy.Visible = false;
            if (bare && model.LeafShadow != null) model.LeafShadow.Visible = false;
            var roots = model.MangroveRoots;
            if (roots != null) roots.Transform = Transform3D.Identity;
            return (new ShadeMesh(model.Sway), roots == null ? null : new ShadeMesh(roots));
        } finally { model.Root.Free(); }
    }

    private bool BuildingsBlock(ShadeRay ray) {
        foreach (var kind in World.Structures) {
            if (!CastsBuildingShade(kind)) continue;
            foreach (var thing in world.ThingsOf(kind)) {
                if (thing.CaveFloor != null || !ShadeStructureReady(thing)) continue;
                var position = new Vector3(thing.Pos.X, GroundOf(thing), thing.Pos.Y);
                float yaw = kind == ThingKind.Mine ? MineModel.Yaw(Cliff.Nearest(thing.Pos).Face).Y : -thing.Rotation;
                var inModel = new Transform3D(new Basis(Vector3.Up, yaw), position).AffineInverse();
                if (BuildingMesh(thing).Blocks(ray.In(inModel))) return true;
            }
        }
        return false;
    }

    private bool CastsBuildingShade(ThingKind kind) => world.Data.Buildings.ContainsKey(kind) && !Construction.IsZone(kind)
        && kind is not (ThingKind.SteelPiping or ThingKind.InsulatedPipe or ThingKind.GravelPath or ThingKind.Tunnel or ThingKind.Boat);

    private static bool ShadeStructureReady(Thing thing) => thing.Kind switch {
        ThingKind.Mine => thing.MineStage == MineStage.Open,
        ThingKind.MountainStairs => thing.MountainStairStage == MountainStairStage.Built,
        _ => true
    };

    private ShadeMesh BuildingMesh(Thing thing) {
        var kind = thing.Kind;
        if (kind == ThingKind.MountainStairs) {
            if (stairs.TryGetValue(thing, out var steps)) return steps;
            steps = ReadBuilding(thing, 0, false);
            stairs.Add(thing, steps);
            return steps;
        }
        int stage = 0;
        if (kind == ThingKind.Pier) {
            stage = thing.PierStage == PierStage.Open ? 3 : thing.PierStage != PierStage.Supplied ? 0
                : thing.Progress >= .84f * world.Piers.StageSeconds ? 3 : thing.Progress >= .54f * world.Piers.StageSeconds ? 2 : 1;
        }
        bool fitting = kind == ThingKind.Hut ? Barrel.In(thing.Inventory) != null : thing.ShowsPlumbing;
        var key = (kind, stage, fitting);
        if (!Buildings.TryGetValue(key, out var mesh)) Buildings.Add(key, mesh = ReadBuilding(thing, stage, fitting));
        return mesh;
    }

    private ShadeMesh ReadBuilding(Thing thing, int stage, bool fitting) {
        var prop = WorldModels.Build(thing);
        try {
            prop.Root.Transform = Transform3D.Identity;
            if (prop is HutProp hut) hut.RoofBarrel.Visible = fitting;
            if (prop is MineProp mine) {
                mine.Body.Transform = Transform3D.Identity;
                mine.Outline.Visible = mine.Supplies.Visible = mine.Passage.Visible = mine.Fire.Visible = false;
            }
            if (prop is PierProp pier) {
                var build = stage == 3 ? PierStage.Open : stage == 0 ? PierStage.Marked : PierStage.Supplied;
                float progress = stage == 2 ? .54f : stage == 1 ? .16f : 0;
                pier.Sync(new Thing { PierStage = build }, world.Data, false, progress, 0, 0);
            }
            return new ShadeMesh(prop.Root);
        } finally { prop.Root.Free(); }
    }

    /// <summary>The height where the world model stands, including on the lake bed and in the Badlands.</summary>
    private float GroundOf(Thing thing) => thing.Kind switch {
        ThingKind.Pump or ThingKind.Pier => 0,
        ThingKind.MountainStairs => thing.MountainStairBaseHeight,
        _ => world.MountainStairs.FloorAt(thing.Pos, out _) ??
            (BadlandsTerrain.Contains(thing.Pos) ? BadlandsTerrain.Height(thing.Pos) : -Terrain.BedDepth(thing.Pos))
    };
}
