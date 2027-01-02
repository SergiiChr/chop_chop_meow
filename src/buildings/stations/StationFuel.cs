using System;

namespace ChopChopMeow;

/// <summary>A crafting station burns one unit at a time, even between batches or while waiting for heat.</summary>
internal static class StationFuel {
    internal static int Seconds(string? item) => item switch {
        "wood" => 5,
        "charcoal" => 10,
        "coal" => 15,
        _ => 0
    };

    internal static int Units(RecipeDef recipe, string fuel) => (int)MathF.Ceiling(recipe.Seconds / Seconds(fuel));

    internal static bool Usable(Thing station, RecipeDef recipe) => station.BurningFuel is string fuel && recipe.Fuels.Contains(fuel);

    /// <summary>Returns only the part of this tick covered by fire the recipe can use.</summary>
    internal static float Tick(World world, Thing station, RecipeDef? recipe, float dt) {
        float working = 0;
        bool lit = station.Burn > 0;
        while (true) {
            if (station.Burn <= 0) {
                station.BurningFuel = null;
                if (station.Burner!.First() is not string fuel) break;
                // A worker can supply the running recipe while a player has a different card selected.
                if (recipe?.Fuels.Contains(fuel) != true && !world.FuelFits(station, fuel)) break;
                if (station.Burner.Remove(fuel, 1) == 0) break;
                station.BurningFuel = fuel;
                station.Burn = Seconds(fuel);
                if (!lit) world.Play("start_fire", station.Pos);
                lit = true;
            }
            float used = Math.Min(station.Burn, dt);
            if (recipe != null && Usable(station, recipe)) working += used;
            station.Burn -= used;
            dt -= used;
            if (station.Burn > 0) break;
        }
        return working;
    }
}
