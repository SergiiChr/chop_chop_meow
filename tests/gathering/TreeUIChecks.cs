using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static ModelSteps;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>
    /// A new game reuses the ids of the last one, so the models the view keeps for them must be built anew:
    /// an old one would carry the last game's state, such as a felled tree faded out.
    /// </summary>
    private async Task CheckRestartBuildsFreshModelsForReusedIds() {
        var tree = world.Things.Where(t => t.Kind == ThingKind.Tree).MinBy(t => t.Pos.DistanceTo(world.Player))!;
        var old = await Until(() => view.PropOf(tree.Id) as TreeProp, prop => prop != null, "the loaded tree's model", 3);
        Require(old != null, "Every tree must have its model once the world has loaded.");
        CheckTreeCanopyCastsShadowsOnlyThroughItsProxies(old!);
        CheckFadingCanopyKeepsItsCutoutShadows(old!);
        CheckEveryTreeTrunkReachesTheGround();
        CheckStumpIsAsThickAsItsTreesTrunk();
        old!.Fade = .68f; old.Lying = 9;
        await Click(FindButton(startMenu.Screen, "New game")!);
        await StartedGame();
        await Until(() => view.PropOf(tree.Id) is TreeProp prop && prop != old, "the new game's replacement tree model", 3);
        var fresh = view.PropOf(tree.Id) as TreeProp;
        Require(world.Find(tree.Id)?.Kind == ThingKind.Tree, "A new game must keep a tree where the last game's tree stood.");
        Require(fresh != null, "A new game must build a model for that tree.");
        Require(fresh != old, "A new game must build a fresh tree model rather than keep the last game's.");
        Require(fresh.Fade == 0, "A new game's tree model must not stay faded.");
        Require(fresh.Falling == null && fresh.Lying < 0, "A new game's tree model must not stay fallen.");
        await CloseWithEsc();
    }

    /// <summary>Every tree species and variant has a trunk that stands on the ground, also where its lowest branches hang below the start of its baked trunk.</summary>
    private void CheckEveryTreeTrunkReachesTheGround() {
        for (int id = 0; id < WorldModels.TreeLooks; id++) {
            var prop = (TreeProp)WorldModels.Build(new Thing { Id = id, Kind = ThingKind.Tree });
            float bottom = TrunkBottom(prop);
            prop.Root.Free();
            Require(bottom < .03f, $"Tree look {id} must have a trunk down to the ground, not one that starts {bottom:0.00} m above it.");
        }
    }

    /// <summary>A stump is shaped by the tree that left it: a birch's is thinner than an oak's, and one with no tree on record is no thicker than a trunk either.</summary>
    private void CheckStumpIsAsThickAsItsTreesTrunk() {
        // A tree's species goes by its id: 3 is an oak and 2 a birch.
        var (oak, birch, bare) = (StumpWidth(3), StumpWidth(2), StumpWidth(0));
        Require(oak > birch, $"An oak's stump must be thicker than a birch's: {oak:0.00} against {birch:0.00}.");
        Require(bare < 1, $"A stump with no tree on record must be as thin as a trunk, not the stump model's own size: {bare:0.00}.");
    }

    /// <summary>Canopy fades use separate shadow-only meshes so the original cutout shadows survive alpha blending.</summary>
    private void CheckTreeCanopyCastsShadowsOnlyThroughItsProxies(TreeProp prop) {
        Require(prop.SwayParts.Length > 0, "A tree canopy must expose its visible meshes for fading.");
        Require(AllMeshes(prop.Sway).Count(mesh => CanopyCore(mesh) && mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly) == 1,
            "A tree canopy must have one shadow-only solid core.");
        var shadows = CanopyShadows(prop);
        Require(shadows.Length == prop.SwayParts.Length, "Each visible tree canopy mesh must have exactly one shadow-only proxy.");
        foreach (var (mesh, material) in prop.SwayParts) {
            Require(mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off,
                "Visible tree canopy meshes must leave shadow casting to their proxies.");
            Require(ReferenceEquals(mesh.MaterialOverride, material),
                "A visible tree canopy mesh must start with its original material.");
            var proxy = ShadowProxy(shadows, mesh, material);
            Require(proxy != null, "Each tree canopy shadow proxy must share its mesh, material and transform with the visible mesh.");
            Require(Mathf.IsEqualApprox(FoliageOpacity(proxy!.MaterialOverride!), 1), "A tree shadow proxy must keep fully opaque foliage alpha.");
        }
        Require(prop.SwayParts.All(part => part.Mesh.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly),
            "Shadow-only proxies must be excluded from the tree canopy fade parts.");
    }

    private void CheckFadingCanopyKeepsItsCutoutShadows(TreeProp prop) {
        var shadows = CanopyShadows(prop);
        var originals = prop.SwayParts.Select(part => part.Material).ToArray();
        var proxies = prop.SwayParts.Select(part => ShadowProxy(shadows, part.Mesh, part.Material)!).ToArray();
        var proxyMaterials = proxies.Select(proxy => proxy.MaterialOverride!).ToArray();
        var proxyAlphas = proxyMaterials.Select(FoliageOpacity).ToArray();
        var proxyBlended = proxyMaterials.Select(FoliageBlended).ToArray();
        ModelKit.SetFade(prop.SwayParts, .68f);
        for (int i = 0; i < prop.SwayParts.Length; i++) {
            var mesh = prop.SwayParts[i].Mesh;
            var faded = mesh.MaterialOverride as Material;
            Require(faded != null, "A faded tree canopy mesh must still have a material.");
            Require(FoliageBlended(faded), "Fading a tree canopy must blend the visible mesh material.");
            Require(FoliageOpacity(faded) < FoliageOpacity(originals[i]), "Fading a tree canopy must make the visible mesh material more transparent.");
            Require(mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off, "Fading a tree canopy must leave the visible mesh without shadow casting, to its proxy.");
            var proxy = proxies[i];
            Require(ReferenceEquals(proxy.MaterialOverride, originals[i]),
                "A tree shadow proxy must keep its original material while the visible mesh fades.");
            Require(Mathf.IsEqualApprox(FoliageOpacity(proxyMaterials[i]), proxyAlphas[i]),
                "A tree shadow proxy must keep its original opacity while the visible mesh fades.");
            Require(FoliageBlended(proxyMaterials[i]) == proxyBlended[i],
                "A tree shadow proxy must keep its original blending while the visible mesh fades.");
        }
        ModelKit.SetFade(prop.SwayParts, 0);
        for (int i = 0; i < prop.SwayParts.Length; i++) {
            var mesh = prop.SwayParts[i].Mesh;
            Require(ReferenceEquals(mesh.MaterialOverride, originals[i]) && mesh.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off,
                "Restoring a tree canopy must restore the original visible material while proxies keep casting shadows.");
        }
    }

    /// <summary>What changed while the player was away shows as it now is when they come back, without playing the change in front of them.</summary>
    private async Task CheckChangesOutOfSightDoNotReplayWhenSeenAgain() {
        await CloseWithEsc();
        var (start, home) = (Hosted.Player, Terrain.Spawn);
        await WarpAndWait(home);
        var tree = Hosted.Add(ThingKind.Tree, home + new Vector2(3, 3), 42);
        var chest = Hosted.Add(ThingKind.Chest, home + new Vector2(-3, 3)); chest.Inventory.Add("wood", 3);
        var rock = Hosted.Add(ThingKind.Stone, home + new Vector2(0, 6), World.StonePile);
        await Until(() => world.Remembered(tree.Id)?.Remaining == 42 && view.PropOf(tree.Id) is { Shown: true },
            "the window seeing the tree standing near the clearing", 3);
        await StandAtIronCliff();
        Require(!world.Sees(tree.Pos) && world.Remembered(tree.Id)?.Remaining == 42, "The player must remember the tree standing once they have walked away.");
        await Until(() => view.PropOf(tree.Id) is { Look.Live: false }, "the view drawing the tree as last seen once the player is at the cliff", 3);
        var stump = Fell(Hosted, tree); chest.Inventory.Add("wood", 5);
        var chip = Hosted.Add(ThingKind.LooseStone, rock.Pos + new Vector2(1.2f, 0), 1);
        await Until(() => Hosted.TreeFalls.Falling.Count == 0, "the tree coming down while nobody is there", 8);
        // The changes must reach the window while the player is still away.
        Settle();
        await WarpAndWait(home);
        await Until(() => view.PropOf(stump.Id) is { Shown: true } && view.PropOf(chip.Id) is { Shown: true },
            "the stump and fallen chip coming into view on return", 3);
        Require(view.PropOf(stump.Id) is DugProp { Shown: true } && view.PropOf(tree.Id) is not { Shown: true } && view.Departing == 0, "A tree felled out of sight must be a stump when seen again, not topple then.");
        Require(view.PropOf(chest.Id) is BoxProp { Puff: 0, Open: 0 }, "A chest filled out of sight must keep its lid shut when seen again.");
        Require(view.PropOf(chip.Id) is LooseProp { Flight: >= WorldModels.ChipFlight }, "A chip knocked off a rock out of sight must lie where it fell when seen, not fly from the rock then.");
        RemoveThings(Hosted, t => t == stump || t == chest || t == rock || t == chip); await WarpAndWait(start);
    }

    /// <summary>A tree felled in sight is heard breaking as it starts to go and crashing as its wood reaches the ground, and a tall one comes down slower.</summary>
    private async Task CheckFelledTreeBreaksThenCrashesAsItLands() {
        await CloseWithEsc();
        var (start, home) = (Hosted.Player, Terrain.Spawn);
        await WarpAndWait(home);
        var quick = await FellInSight(home + new Vector2(3, 3), tall: false);
        var slow = await FellInSight(home + new Vector2(3, 3), tall: true);
        foreach (var fall in new[] { quick, slow }) {
            Require(fall.LeanAtBreak < 10, "A tree must be heard breaking as it starts to go over.");
            Require(fall.LeanAtCrash == fall.Lands, $"A felled tree must crash as its wood reaches the ground at {fall.Lands:0}°, not at {fall.LeanAtCrash:0}°.");
        }
        Require(slow.Seconds > quick.Seconds, $"A tall tree must take longer to come down than a short one: {slow.Seconds:0.00} s against {quick.Seconds:0.00}.");
        await WarpAndWait(start);
    }
}
