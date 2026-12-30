namespace ChopChopMeow;

/// <summary>The food and station recipes made from Raw fish caught by rod or net.</summary>
internal static class FishPreparation {
    internal const string CookedFish = "cooked_fish", CannedFish = "canned_fish";
    internal const string CookedColor = "ac7650", CannedColor = "608ba3";

    internal static void Register(GameData data, FishPreparationBalance balance) {
        data.Items.Add(CookedFish, new() { Name = "Cooked fish", Color = CookedColor, Food = true, Hunger = balance.CookedHunger });
        data.Items.Add(CannedFish, new() { Name = "Canned fish", Color = CannedColor, Food = true, Canned = true, Hunger = balance.CannedHunger });

        var stew = data.Recipes["meat_stew"];
        data.Recipes.Add(CookedFish, new() {
            Name = data.Name(CookedFish),
            Group = RecipeGroup.Food,
            Station = ThingKind.Cooktable,
            Inputs = new() { [FishingRod.RawFish] = balance.RawPerBatch },
            Output = CookedFish,
            Amount = balance.CookedPerCookingBatch,
            Seconds = stew.Seconds,
            Fuels = new(stew.Fuels),
        });
        var cannedStew = data.Recipes["canned_meat_stew"];
        data.Recipes.Add(CannedFish, new() {
            Name = data.Name(CannedFish),
            Group = RecipeGroup.Food,
            Station = ThingKind.Cannery,
            Inputs = new() { [CookedFish] = balance.CookedPerCanningBatch, ["tin_can"] = balance.TinCansPerBatch },
            Output = CannedFish,
            Amount = balance.CannedPerBatch,
            Seconds = cannedStew.Seconds,
            Fuels = new(cannedStew.Fuels),
        });
        data.Buildings[ThingKind.Cooktable].Description = "A steel grill over a firebox, with a mortar slot. Crushing berries and grinding wheat need the mortar and someone working it, and so does kneading dough, with no fire. Fish, jam and stew cook on their own over wood, coal or charcoal.";
        data.Buildings[ThingKind.Cannery].Description = "Seals cooked fish, meat stew or jam into tin cans over a wood, coal or charcoal fire.";
    }
}
