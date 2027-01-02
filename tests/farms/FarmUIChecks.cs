using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunFarmUIChecks() {
        var restoreWeather = UseDryWeather(Hosted);
        try { await TestClean(CheckFarmPageSaysWhenTheWheatRipensAndOnlyThenHarvest); } finally { restoreWeather(); }
        await TestClean(CheckChoosingCottonChangesThePlotSlots);
        await TestClean(CheckFarmPageShowsDamageFromTheServer);
        await TestClean(CheckDamagedFarmShowsStockThatBlocksCleanup);
        await TestClean(CheckFarmPageShowsSoakedSoilAndTurnsTheValve);
    }

    private async Task CheckChoosingCottonChangesThePlotSlots() {
        var farm = Hosted.Add(ThingKind.Farm, world.Player + new Vector2(-3, 3));
        await Until(() => view.PropOf(farm.Id) is { Shown: true }, "the fallow plot appearing", 2);
        await Click(view.Screen(farm.Pos + new Vector2(2.5f, 2.5f), .03f));
        await Click("crop_cotton");
        await Until(() => OnPage("input_cotton_seeds")?.IsVisibleInTree() == true && OnPage("output_cotton")?.IsVisibleInTree() == true
            && OnPage("output_cotton_seeds")?.IsVisibleInTree() == true && OnPage("input_wheat_seeds") == null, "cotton replacing wheat on the plot", 3);
        await Click("crop_wheat");
        await Until(() => OnPage("input_wheat_seeds")?.IsVisibleInTree() == true, "choosing wheat again", 3);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == farm);
    }

    private async Task CheckFarmPageShowsDamageFromTheServer() {
        var farm = Hosted.Add(ThingKind.Farm, world.Player + new Vector2(-3, 3));
        farm.FarmStage = FarmStage.Ripe;
        var corner = farm.Pos + new Vector2(2.5f, 2.5f);
        await Until(() => view.PropOf(farm.Id) is { Shown: true }, "the ripe plot appearing", 2);
        await Click(view.Screen(corner, .03f));
        await Until(() => HasLabel(panel, "Ripe · hold right mouse on the plot to harvest"), "the farm panel showing ripe wheat", 2);
        Require(Hosted.Farms.Damage(farm, FarmStage.Spoiled), "the server should mark the ripe crop as spoiled");
        await Until(() => HasLabel(panel, "Spoiled crops · cleanup required") && OnPage("output_organic_waste")?.IsVisibleInTree() == true
            && OnPage("cleanup_progress")?.IsVisibleInTree() == true,
            "the open farm panel showing spoilage and Organic waste", 2);
        Require(!HasLabel(panel, "hold right mouse"), "a spoiled crop should no longer offer a harvest");
        Require(OnPage("input_wheat_seeds")?.IsVisibleInTree() != true && OnPage("input_fertilizer")?.IsVisibleInTree() != true
            && OnPage("farm_water")?.IsVisibleInTree() != true && OnPage("output_wheat")?.IsVisibleInTree() != true,
            "a damaged plot should hide the sowing inputs, watering controls and ordinary harvest slots");
        Require(OnPage("farm_stages")?.IsVisibleInTree() != true && OnPage("progress")?.IsVisibleInTree() != true
            && OnPage("cleanup_progress")?.IsVisibleInTree() == true && OnPage("workers")?.IsVisibleInTree() == true,
            "a damaged plot should show cleanup progress and the worker button in place of the growth stages and progress");

        farm.Progress = 0;
        farm.FarmStage = FarmStage.Growing;
        farm.Output!.Add(Farms.OrganicWaste, 4);
        await Until(() => OnPage("farm_stages")?.IsVisibleInTree() == true && OnPage("farm_water")?.IsVisibleInTree() == true
            && OnPage("progress")?.IsVisibleInTree() == true && OnPage("output_organic_waste")?.IsVisibleInTree() == true
            && OnPage("cleanup_progress")?.IsVisibleInTree() != true,
            "the same page restoring growth controls while keeping the Organic waste available", 2);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == farm);
    }

    private async Task CheckDamagedFarmShowsStockThatBlocksCleanup() {
        var farm = Hosted.Add(ThingKind.Farm, world.Player + new Vector2(-3, 3));
        FarmSteps.DamageRipeWheat(Hosted, farm);
        farm.Progress = Hosted.Farms.HarvestSeconds;
        farm.Output!.Add("wheat", 4);
        farm.Output.Add("grass", 1);
        farm.Output.Add(Farms.OrganicWaste, 64);
        await Until(() => view.PropOf(farm.Id) is { Shown: true }, "the damaged plot appearing", 2);
        await Click(view.Screen(farm.Pos + new Vector2(2.5f, 2.5f), .03f));
        await Until(() => HasLabel(panel, "make room in the output") && OnPage("output_wheat")?.IsVisibleInTree() == true
            && OnPage("output_grass")?.IsVisibleInTree() == true, "the output slots that can make room for cleanup", 2);
        Require(OnPage("output_wheat_seeds")?.IsVisibleInTree() != true, "empty harvest slots should stay out of the cleanup view");
        await Click("output_grass");
        await Until(() => world.Held is { Item: "grass", Count: 1 }, "the player taking the grass blocking cleanup", 2);
        await KeyStroke(Key.Escape);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == farm);
    }

    /// <summary>A growing plot's page says how long until the wheat is ripe without a word of harvesting, which it offers once ripe.</summary>
    private async Task CheckFarmPageSaysWhenTheWheatRipensAndOnlyThenHarvest() {
        var farm = Hosted.Add(ThingKind.Farm, world.Player + new Vector2(-3, 3));
        farm.FarmStage = FarmStage.Growing; farm.Progress = Hosted.Farms.GrowSeconds - 2.5f * world.Data.DaySeconds;
        string bucket = GiveVessel(Hosted, Bucket.Item, Water.Liquid, 5);
        var nearCorner = farm.Pos + new Vector2(2.5f, 2.5f);
        await Until(() => view.PropOf(farm.Id) is { Shown: true }, "the growing plot appearing", 2);
        await Click(view.Screen(nearCorner, .03f));
        await Until(() => HasLabel(panel, "Needs water"), "a dry plot asking for water", 2);
        var water = (ItemSlot)OnPage($"input_{Water.Liquid}")!;
        var level = (ProgressBar)OnPage("farm_water")!;
        await Until(() => level.Size.X > 0 && water.GetGlobalRect().Position.Y > OnPage("input_fertilizer")!.GetGlobalRect().Position.Y,
            "the farm page laying out its water controls below its other supplies", 2);
        var seed = OnPage("input_wheat_seeds")!.GetGlobalRect();
        var fertilizer = OnPage("input_fertilizer")!.GetGlobalRect();
        var waterSlot = water.GetGlobalRect();
        Require(seed.Position.X == fertilizer.Position.X && fertilizer.Position.X == waterSlot.Position.X
            && seed.End.Y <= fertilizer.Position.Y && fertilizer.End.Y <= waterSlot.Position.Y,
            "seeds, fertilizer and water should line up in a vertical column");
        var wheat = OnPage("output_wheat")!.GetGlobalRect();
        var returnedSeed = OnPage("output_wheat_seeds")!.GetGlobalRect();
        var grass = OnPage("output_grass")!.GetGlobalRect();
        Require(wheat.Position.Y == returnedSeed.Position.Y && returnedSeed.Position.Y == grass.Position.Y
            && wheat.End.X <= returnedSeed.Position.X && returnedSeed.End.X <= grass.Position.X,
            "wheat, seeds and grass should line up in a horizontal row");
        Require(wheat.Size.X == wheat.Size.Y && wheat.Size == returnedSeed.Size && returnedSeed.Size == grass.Size,
            "every harvest output should have the same square slot size");
        Require(water.Icon == Icons.Of(Water.Liquid) && level.Value == 0, "the farm starts with an empty water bar and droplet slot");
        var earth = view.PropOf(farm.Id)!.Root.FindChild("TilledSoil", true, false) as MeshInstance3D;
        Require(earth != null && earth.MaterialOverride.NextPass == null, "The dry tilled rows should show their original earth.");
        await ShowBackpack();
        await Carry(BagCellOf(bucket), water);
        await Until(() => level.Value > 4.9 && world.Backpack[Bucket.Item] > 0, "pouring the bucket into the plot fills its water bar", 2);
        await Until(() => earth!.MaterialOverride.NextPass is ShaderMaterial wet
            && Mathf.IsEqualApprox(wet.GetShaderParameter("water_fraction").AsSingle(), .5f),
            "five liters spreading wet soil patches across half the plot", 2);
        Drop(Hosted, Bucket.Item, 1);
        await Until(() => HasLabel(panel, "Growing, 2 days until ripe"), "a growing plot's page saying it ripens in 2 days", 2);
        Require(!HasLabel(panel, "harvest"), "A growing plot's page must not mention harvesting.");
        farm.FarmStage = FarmStage.Ripe; farm.Progress = 0;
        await Until(() => HasLabel(panel, "Ripe") && HasLabel(panel, "harvest"), "a ripe plot's page offering the harvest", 2);
        var farCrop = view.Screen(farm.Pos - new Vector2(2.3f, 2.3f), .8f);
        Require(view.Pick(farCrop)?.Id == farm.Id, "clicks on the far corner's ripe wheat should reach the plot");
        Require(OnPage($"input_{Water.Liquid}")?.IsVisibleInTree() != true && OnPage("farm_water")?.IsVisibleInTree() == true,
            "a ripe crop should still show how wet the soil is, with no slot to pour into");
        farm.FarmStage = FarmStage.Fallow;
        await Until(() => HasLabel(panel, "Sows once") && OnPage($"input_{Water.Liquid}")?.IsVisibleInTree() == true
            && OnPage("farm_water")?.IsVisibleInTree() == true, "the water controls returning for the next crop", 2);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == farm);
    }

    private async Task CheckFarmPageShowsSoakedSoilAndTurnsTheValve() {
        var farm = Hosted.Add(ThingKind.Farm, world.Player + new Vector2(-3, 3));
        Give(Hosted, "steel_pipe", 10);
        Require(Hosted.Transfer(Hosted.Backpack, farm.PlumbingSlot!, "steel_pipe", 10) == 10, "the fixture should install the sprinklers");
        farm.Inventory.Add(Water.Liquid, 14);
        await Until(() => view.PropOf(farm.Id) is { Shown: true } prop && prop.Body.FindChild("FarmPuddles", true, false) is MeshInstance3D { Visible: true },
            "standing water showing on the soaked plot", 2);
        await Click(view.Screen(farm.Pos + new Vector2(2.5f, 2.5f), .03f));
        await Until(() => HasLabel(panel, "Soaked") && HasLabel(panel, "Healthy 5–10 L") && HasLabel(panel, "Irrigation valve open"),
            "the water reserve showing the healthy range and Soaked state", 2);
        await Click("farm_valve");
        await Until(() => farm.FarmValveClosed && HasLabel(panel, "Irrigation valve closed"), "closing the valve on the server", 2);
        await Click("farm_valve");
        await Until(() => !farm.FarmValveClosed && HasLabel(panel, "Irrigation valve open"), "reopening the valve on the server", 2);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == farm);
    }
}
