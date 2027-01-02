using System.Linq;
using ChopChopMeow;
using static Checks;
using static FarmSteps;
using static SetupSteps;
using static WorldSteps;

internal static class CottonChecks {
    public static void Run(GameData data) {
        Test(CheckTownDeliversCottonSeeds, data);
        Test(CheckOldWheatPlotKeepsItsCropAndSupplies, data);
        Test(CheckCottonHasItsOwnRipeField, data);
        Test(CheckWorkersHarvestAndResowCotton, data);
        Test(CheckCottonYieldsFreshSeedsAfterWateringAndLoading, data);
    }

    private static void CheckOldWheatPlotKeepsItsCropAndSupplies(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        farm.Inventory.Add("wheat_seeds", 1);
        string save = world.Serialize();
        Require(!save.Contains("\"FarmCrop\""), "wheat should use the same plot fields as an upgraded version 67 save");
        RemoveThings(world, t => t == farm);
        world.Deserialize(save);
        farm = world.Find(farm.Id)!;
        world.Farms.SetCrop(farm, FarmCrop.Cotton);
        Require(farm.FarmCrop == FarmCrop.Wheat && farm.Inventory["wheat_seeds"] == 1,
            "a version 67 plot should keep wheat selected until its stored seeds are removed");
        Require(world.Transfer(farm.Inventory, world.Backpack, "wheat_seeds", 1) == 1, "the old stock should stay accessible");
        world.Farms.SetCrop(farm, FarmCrop.Cotton);
        Require(farm.FarmCrop == FarmCrop.Cotton, "an empty plot from a previous save should accept cotton");
    }

    private static void CheckCottonYieldsFreshSeedsAfterWateringAndLoading(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        world.Farms.SetCrop(farm, FarmCrop.Cotton);
        Give(world, "cotton_seeds");
        Require(!world.Holds(farm, "wheat_seeds") && world.Transfer(world.Backpack, farm.Inventory, "cotton_seeds", 1) == 1
            && world.Transfer(world.Backpack, farm.Inventory, "fertilizer", 1) == 1, "a cotton plot should accept its own seeds and fertilizer");
        SafeTick(world, 5);
        Require(farm.FarmStage == FarmStage.Growing && world.Farms.Growth(farm) == 0, "dry cotton should wait for water");
        world.Farms.SetCrop(farm, FarmCrop.Wheat);
        string save = world.Serialize();
        RemoveThings(world, t => t == farm);
        world.Deserialize(save);
        farm = world.Find(farm.Id)!;
        Require(farm.FarmCrop == FarmCrop.Cotton && farm.Inventory.Count == 0, "switching crops during growth or loading should not replace planted cotton");
        for (int day = 0; day < 3; day++) {
            string bucket = GiveVessel(world, Bucket.Item, Water.Liquid, 10);
            Require(world.Transfer(world.Backpack, farm.Inventory, bucket, 1) == 1, "each day should take a full bucket");
            Work(world, data.DaySeconds);
        }
        Require(farm.FarmStage == FarmStage.Ripe, "three watered days should ripen cotton");
        world.Gather(farm, world.Farms.HarvestSeconds);
        Require(farm.FarmStage == FarmStage.Fallow && farm.Output!["cotton"] == 4 && farm.Output["cotton_seeds"] == 2 && farm.Output["grass"] == 1,
            "a harvest should yield four Cotton, two Cotton seeds and one Grass");
        world.Farms.SetCrop(farm, FarmCrop.Wheat);
        Require(farm.FarmCrop == FarmCrop.Cotton, "a switch must not hide uncollected cotton or seeds");
        Require(world.Transfer(farm.Output!, farm.Inventory, "cotton_seeds", 1) == 1, "harvested Cotton seeds should go back into the plot");
    }

    private static void CheckCottonHasItsOwnRipeField(GameData data) {
        var (world, _, farm) = FarmBesideCompost(data);
        world.Farms.SetCrop(farm, FarmCrop.Cotton);
        farm.FarmStage = FarmStage.Ripe;
        var prop = (FarmProp)WorldModels.Build(farm);
        try {
            prop.ShowCrop(world.Farms.CropLook(farm));
            prop.Plumbing!.Show(true);
            prop.Plumbing.Water(true, .5f);
            Require(prop.Crop.Mesh != FarmShape.Field(Farms.RipeLook, farm.Id % 3) && prop.Crop.MaterialOverride == CottonShape.Foliage,
                "ripe cotton should show its own leaves and open bolls");
            int triangles = ModelSteps.Triangles(prop.Root);
            Require(triangles <= 2500, $"a fitted cotton plot with its sprinklers running should fit in 2,500 triangles, got {triangles}");
            prop.ShowCrop(Farms.RipeLook);
            Require(prop.Crop.MaterialOverride == FarmShape.Foliage, "wheat planted after cotton must get its own leaves back");
            using var boll = ItemShape.Build("cotton");
            Require(boll.GetFaces().Length / 3 <= 1000, "the harvested cotton boll should fit the item model ceiling");
        } finally { prop.Root.Free(); }
    }

    private static void CheckWorkersHarvestAndResowCotton(GameData data) {
        var (world, compost, farm) = FarmBesideCompost(data);
        world.Farms.SetCrop(farm, FarmCrop.Cotton);
        farm.FarmStage = FarmStage.Ripe;
        farm.Progress = world.Farms.HarvestSeconds - 1;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, compost.Pos + new Godot.Vector2(3, 4)));
        chest.Inventory.Add("wheat_seeds", 4);
        chest.Inventory.Add("fertilizer", 1);
        var worker = AddWorker(world, chest.Pos);
        world.Assign(worker, farm);
        SafeTick(world, 90, until: () => chest.Inventory["cotton"] == 4 && farm.FarmStage == FarmStage.Growing);
        Require(chest.Inventory["cotton"] == 4 && chest.Inventory["wheat_seeds"] == 4 && farm.FarmStage == FarmStage.Growing
            && farm.FarmCrop == FarmCrop.Cotton, "a worker should store cotton and sow its seeds again, leaving wheat seeds in storage");
    }

    private static void CheckTownDeliversCottonSeeds(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        SetCoins(world, 100);
        Require(world.Buy(post, "cotton_seeds", 1), "Town should take an order for Cotton seeds");
        world.Deserialize(world.Serialize());
        UntilCartsReturn(world);
        var crate = world.Find(post.Id)!.Output!.Items.Keys.Single(World.IsCrate);
        Require(world.Packed(crate)!["cotton_seeds"] == 4, "the cart should deliver four Cotton seeds in a crate");
    }
}
