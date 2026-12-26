using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;

/// <summary>What a player does with explosive charges in the checks.</summary>
internal static class ExplosiveSteps {
    private const float Pace = .1f;

    /// <summary>The game tables from when a Black powder batch did not require Sulfur.</summary>
    internal static GameData BeforeBlackPowderNeededSulfur() {
        var earlier = GameData.Create();
        earlier.Recipes[Explosives.Powder].Inputs.Remove(SulfurDeposit.Item);
        return earlier;
    }

    /// <summary>
    /// The player stands a step and a half from a spot on the surface and puts a charge from their backpack down on it.
    /// Underground they put it down from where they already stand.
    /// </summary>
    public static Thing PutDownCharge(World world, Vector2 at) {
        if (!world.Caves.Underground) world.Player = Beside(world, at);
        Give(world, Explosives.Item);
        var charge = world.Explosives.Place(Explosives.Item, at);
        Require(charge != null && world.Backpack[Explosives.Item] == 0,
            $"the player should put a charge down at {at}: {world.Construction.PlacementBlock(ThingKind.ExplosiveCharge, at, Explosives.Item)}");
        return charge!;
    }

    /// <summary>Open ground a step and a half from a spot, where a player stands to reach it.</summary>
    private static Vector2 Beside(World world, Vector2 at) {
        foreach (var way in (System.ReadOnlySpan<Vector2>)[Vector2.Down, Vector2.Right, Vector2.Left, Vector2.Up])
            if (world.CanStand(at + way * 1.5f)) return at + way * 1.5f;
        throw new System.InvalidOperationException($"no open ground beside {at}");
    }

    /// <summary>The player lights a charge's fuse with a burning torch while standing by it.</summary>
    public static void LightFuse(World world, Thing charge) {
        if (!world.TorchLit) LightCaveTorch(world);
        if (!world.Caves.Underground) world.Player = Beside(world, charge.Pos);
        Require(world.Explosives.Light(charge) && Explosives.IsLit(charge), "a player with a burning torch should light the fuse");
    }

    /// <summary>
    /// The player lights a charge, gets clear of it to <paramref name="shelter"/> and waits for it to go off.
    /// The walk to the shelter is skipped: only where the player stands when the fuse runs out counts.
    /// </summary>
    public static void SetOff(World world, Thing charge, Vector2 shelter) {
        LightFuse(world, charge);
        world.Player = shelter;
        Burn(world, Explosives.FuseSeconds + .3f);
        Require(world.Find(charge.Id) == null, "the charge should have gone off when its fuse ran out");
    }

    /// <summary>Time passes in small steps, as a running game passes it.</summary>
    public static void Burn(World world, float seconds) {
        for (float done = 0; done < seconds; done += Pace) world.Tick(Pace);
    }
}
