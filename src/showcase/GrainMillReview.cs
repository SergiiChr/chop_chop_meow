using Godot;

namespace ChopChopMeow;

/// <summary>A Grain mill and the stock needed to test a load that stops once for Coal and once for water.</summary>
internal static class GrainMillReview {
    internal static void Stage(World world, WorldView view, SidePanel panel, Control ui) {
        var at = Terrain.Spawn + new Vector2(1, -3);
        world.S.Things.RemoveAll(t => t.Pos.DistanceSquaredTo(at) < 36);
        world.S.Time = world.Data.DaySeconds * .22f;
        world.Player = at + new Vector2(1.8f, 1.1f);
        world.Schematics.RevealSteamTechnology();
        world.Got(Schematics.SteamTechnologyBook);
        world.S.Backpack.Add(Schematics.SteamTechnologyBook, 1);
        world.Schematics.Read(Schematics.SteamTechnologyBook);
        foreach (var (item, amount) in world.Data.Buildings[ThingKind.GrainMill].Cost) world.S.Backpack.Add(item, amount);
        var mill = world.Construction.Build(ThingKind.GrainMill, at)
            ?? throw new System.InvalidOperationException("The review clearing should fit the Grain mill.");
        world.S.Backpack.Add(GrainMill.Wheat, 16);
        world.S.Backpack.Add(SteamEngineSlot.Coal, 1);
        world.S.Backpack.Add(SteamEngines.Item, 1);
        for (int i = 0; i < 2; i++)
            world.S.Backpack.Add(Vessels.Holding(Bucket.Item, world.S.NextId++, Bucket.Capacity, Water.Liquid, 4));
        world.Add(ThingKind.Chest, at + new Vector2(2.7f, -.7f)).Inventory.Add(SteamEngineSlot.Coal, 3);
        world.Look();
        if (Launch.Has("--grain-mill-powered")) {
            world.GrainMills.SetEngine(mill, fit: true);
            world.LoadInput(mill, GrainMill.Wheat, 16);
            world.LoadInput(mill, SteamEngineSlot.Coal, 1);
            world.LoadInput(mill, Water.Liquid, 4);
            world.Player += Vector2.Down * 2;
        }
        view.CameraOn = at;
        view.Zoom = Launch.Number("--zoom", 3.2f);
        panel.Select(mill);
        if (Launch.Has("--hide-ui")) ui.Hide();
    }
}
