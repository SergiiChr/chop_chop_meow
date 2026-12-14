using System;
using System.Linq;
using Godot;
using static Checks;

namespace ChopChopMeow;

/// <summary>A pile heaps up the good it holds from its inventory, without changing stock or sharing what it shows with another pile.</summary>
public static class PileModelChecks {
    public static void CheckPileRestsOnFourSeparatePallets() {
        var pile = (PileProp)WorldModels.Build(new Thing { Kind = ThingKind.Pile });
        try {
            var corners = ModelSteps.AllMeshes(pile.Root).Single().Mesh.GetFaces();
            var quarters = new int[4];
            foreach (var triangle in corners.Chunk(3)) {
                int x = Math.Sign(triangle[0].X), z = Math.Sign(triangle[0].Z);
                Require(x != 0 && z != 0 && triangle.All(p => Math.Sign(p.X) == x && Math.Sign(p.Z) == z),
                    "each pallet should stay in its own quarter, with a gap at the centre");
                quarters[(x > 0 ? 1 : 0) + (z > 0 ? 2 : 0)]++;
            }
            Require(quarters.All(count => count > 0 && count == quarters[0]),
                "each of the four quarters of the pile should have a pallet");
        } finally { pile.Root.Free(); }
    }

    public static void CheckOnlyCompostPilesShowARaisedPlankBorder(GameData data) {
        var thing = new Thing { Kind = ThingKind.Pile, Inventory = new Inventory { Slots = 14 } };
        var pile = (PileProp)WorldModels.Build(thing);
        try {
            var model = ModelSteps.AllMeshes(pile.Root).Single();
            var palletBase = model.Mesh;
            thing.Compost = true;
            WorldModels.SyncPile(pile, thing, data);
            Require(model.Mesh.GetAabb().End.Y > palletBase.GetAabb().End.Y + .1f && pile.Stock.Count == 0,
                "even an empty compost pile should show a border above its pallets");
            thing.Inventory.Add("leaves", 14 * 64);
            WorldModels.SyncPile(pile, thing, data);
            Require(pile.Stock.Count == 1 && ModelSteps.Triangles(pile.Root) <= 2500,
                "a full bordered compost pile should show one mound within the building triangle limit");
            thing.Inventory.Clear();
            thing.Compost = false;
            WorldModels.SyncPile(pile, thing, data);
            Require(model.Mesh == palletBase, "switching compost off should bring back the unchanged pallet base");
        } finally { pile.Root.Free(); }
    }

    public static void CheckRememberedCompostModeChangeHidesTheOldHeap(GameData data) {
        var thing = new Thing { Kind = ThingKind.Pile, Inventory = new Inventory { Slots = 14 } };
        var pile = (PileProp)WorldModels.Build(thing);
        try {
            thing.Inventory.Add("wood", 64);
            WorldModels.SyncPile(pile, thing, data);
            Require(pile.Stock.Count > 0, "the visible storage pile should show its split Wood");

            pile.ShowCompostBorder(true);
            Require(pile.Stock.Count == 0, "a remembered switch to compost should not show the old Wood inside its border");
        } finally { pile.Root.Free(); }
    }

    public static void Run(GameData data) {
        PileShape.Warm(data);
        var thing = new Thing { Kind = ThingKind.Pile, Inventory = new Inventory { Slots = 14 } };
        var first = (PileProp)WorldModels.Build(thing); var second = (PileProp)WorldModels.Build(thing);
        try {
            thing.Inventory.Add("wood", 14 * 64);
            WorldModels.SyncPile(first, thing, data);
            WorldModels.SyncPile(second, thing, data);
            // At fourteen triangles per piece, split Wood reaches the heap's 120-piece ceiling before its triangle limit.
            Require(first.Stock.Count == 120 && ModelSteps.Triangles(first.Root) <= 2500,
                $"a full pile of Wood should show 120 split pieces within the triangle limit: {first.Stock.Count}");
            var splitWood = first.Stock.Piece!;
            Require(second.Stock.Piece!.GetInstanceId() == splitWood.GetInstanceId(), "piles must share cached heap geometry");

            Require(ModelSteps.Piled(first, thing, "wood", data).GetInstanceId() == splitWood.GetInstanceId() && first.Stock.Count == 9,
                $"a pile with one of its fourteen stacks filled must show a fourteenth of its heap, rounded up: {first.Stock.Count}");
            Require(second.Stock.Count == 120, "a refresh must leave another pile's remembered appearance alone");
            Require(ModelSteps.Piled(first, thing, "stone", data).GetInstanceId() != splitWood.GetInstanceId(), "replacing wood with stone must change the model");

            var coal = ModelSteps.Piled(first, thing, "coal", data);
            var charcoal = ModelSteps.Piled(first, thing, "charcoal", data);
            // A briquette is six sides, six hole walls and two ringed ends of six, two triangles apiece, less the side it lies on and the hole's roof.
            Require(charcoal.GetInstanceId() != coal.GetInstanceId() && charcoal.GetFaces().Length / 3 == 44, $"charcoal must heap as holed briquettes rather than as coal's lumps: {charcoal.GetFaces().Length / 3}");

            var fallback = ModelSteps.Piled(first, thing, "unmodelled_item", data);
            Require(ModelSteps.Piled(first, thing, "another_unmodelled_item", data).GetInstanceId() == fallback.GetInstanceId(), "unmodelled items must use the shared fallback");
            Require(first.Stock.Material is StandardMaterial3D material && material.AlbedoColor.IsEqualApprox(new Color("b0a58a")), "unknown items must have a visible fallback color");

            thing.Inventory.Clear();
            WorldModels.SyncPile(first, thing, data);
            Require(first.Stock.Count == 0, "emptying a pile must hide all contents");

            // Stations showing piled goods use the same heap, so a good looks the same on them as in a storage pile.
            var furnace = (FurnaceProp)WorldModels.Build(new Thing { Kind = ThingKind.Furnace, Burner = new Inventory() });
            var packer = (PackerProp)WorldModels.Build(new Thing { Kind = ThingKind.Packer });
            try {
                var fire = new Thing { Kind = ThingKind.Furnace, Burner = new Inventory() }; fire.Burner.Add("wood", 3);
                WorldModels.SyncFuel(furnace, fire, data);
                Require(furnace.Stock.Count == 3 && furnace.Stock.Piece == splitWood, "a furnace should show the same split Wood as a storage pile, one piece for each");
                packer.Stock.Fill("wood", .5f, data);
                Require(packer.Stock.Count > 0 && packer.Stock.Piece == splitWood, "a packing station should heap its goods as a storage pile does");
            } finally { furnace.Root.Free(); packer.Root.Free(); }
        } finally { first.Root.Free(); second.Root.Free(); }
    }

    /// <summary>
    /// Every item's icon and the workers' hard hat are rendered from models, and every item heaps as its model rather
    /// than as plain blocks, light enough for a full pile and a full packing station.
    /// A liquid, which only stations hold, has a drawn icon and never heaps.
    /// </summary>
    public static void Goods(GameData data) {
        var goods = data.Items.Keys.Where(item => data.VesselFor(item) == null).ToList();
        foreach (string item in goods.Append("hardhat"))
            Require(Icons.Of(item)?.ResourcePath.EndsWith(".png", StringComparison.Ordinal) == true,
                $"{item} must have an icon rendered from its model");
        foreach (var vessel in data.Vessels)
            Require(ResourceLoader.Exists($"res://assets/ui/{vessel.Liquid}.svg"), $"{vessel.Liquid} must have a drawn icon");
        PileShape.Warm(data);
        var thing = new Thing { Kind = ThingKind.Pile, Inventory = new Inventory { Slots = 14 } };
        var pile = (PileProp)WorldModels.Build(thing);
        var packer = (PackerProp)WorldModels.Build(new Thing { Kind = ThingKind.Packer });
        try {
            var block = ModelSteps.Piled(pile, thing, "unmodelled_item", data);
            // A pile and a packing station are buildings, each held to 2,500 triangles with a full heap showing.
            foreach (string good in goods) {
                Require(ModelSteps.Piled(pile, thing, good, data).GetInstanceId() != block.GetInstanceId(), $"{good} must heap as its own model rather than as plain blocks");
                pile.Stock.Fill(good, 1, data); packer.Stock.Fill(good, 1, data);
                Require(ModelSteps.Triangles(pile.Root) <= 2500, $"a pile full of {good} must stay a light building: {ModelSteps.Triangles(pile.Root)} triangles");
                Require(ModelSteps.Triangles(packer.Root) <= 2500, $"a packing station full of {good} must stay a light building: {ModelSteps.Triangles(packer.Root)} triangles");
            }
        } finally { pile.Root.Free(); packer.Root.Free(); }
    }

    /// <summary>What a heap is made of and how it is laid: six-packs of cans and bars, a loaf in its own shape, upper pieces over the gaps, and compost as one mound.</summary>
    public static void Heaps(GameData data) {
        PileShape.Warm(data);
        var thing = new Thing { Kind = ThingKind.Pile, Inventory = new Inventory { Slots = 14 } };
        var pile = (PileProp)WorldModels.Build(thing);
        try {
            // Six open cans stand in two rows of three, each eight-sided: a wall of sixteen triangles and a hollow of eight.
            Require(ModelSteps.Piled(pile, thing, "tin_can", data).GetFaces().Length / 3 == 144, "tin cans must heap as six-packs");
            // An ingot is 28 triangles; of six, the flat undersides and the three tops the upper layer covers are left out, two triangles each.
            Require(ModelSteps.Piled(pile, thing, "iron_bar", data).GetFaces().Length / 3 == 150, "bars must heap as six-packs, three across three");

            var one = PileShape.Stock("bread", data.Items["bread"].Color);
            Vector3 loaf = one.Mesh.GetAabb().Size, piled = ModelSteps.Piled(pile, thing, "bread", data).GetAabb().Size;
            one.Free();
            Require(MathF.Abs(piled.X / piled.Z - loaf.X / loaf.Z) < .01f && MathF.Abs(piled.X / piled.Y - loaf.X / loaf.Y) < .01f, "a heaped loaf must keep its shape");

            // The first crate above the ground stands over the gap between four already laid, half a crate from each.
            Vector3 crate = ModelSteps.Piled(pile, thing, "crate", data, 14 * 64).GetAabb().Size;
            int raised = Enumerable.Range(0, pile.Stock.Count).First(i => pile.Stock.Place(i).Origin.Y > .01f);
            var above = pile.Stock.Place(raised).Origin;
            int under = Enumerable.Range(0, raised).Select(i => pile.Stock.Place(i).Origin - above)
                .Count(off => off.Y < 0 && MathF.Abs(MathF.Abs(off.X) - crate.X * .52f) < .01f && MathF.Abs(MathF.Abs(off.Z) - crate.Z * .52f) < .01f);
            Require(under == 4, $"a crate on the second level must stand over four already laid: {under}");

            thing.Compost = true;
            var mound = ModelSteps.Piled(pile, thing, "leaves", data, 100);
            float small = pile.Stock.Place(0).Basis.Scale.X;
            thing.Inventory.Add("fertilizer", 300);
            WorldModels.SyncPile(pile, thing, data);
            Require(pile.Stock.Count == 1 && pile.Stock.Piece == mound && pile.Stock.Place(0).Basis.Scale.X > small, "a compost pile must show one mound that swells with all it holds");
        } finally { pile.Root.Free(); }
    }
}
