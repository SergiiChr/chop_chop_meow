using Godot;

namespace ChopChopMeow;

/// <summary>Stages a Steam press beside a manual Anvil, with supplies to operate both in the export.</summary>
internal static class SteamPressReview {
    internal static void Show(World world, WorldView view, SidePanel panel, Control ui, string scene) {
        var at = new Vector2(26, 26);
        world.S.Things.RemoveAll(t => t.TakesGround && t.Pos.DistanceSquaredTo(at) < 100);
        world.S.Workers.Clear();
        world.S.Time = world.Data.DaySeconds * .18f;
        float rotation = Launch.Number("--steam-press-turn", 0) * Mathf.Pi / 2;
        world.Player = at + new Vector2(0, 2.5f).Rotated(rotation);

        world.S.Milestones.Add(Schematics.SteamTechnologyRead);
        world.S.Milestones.Add(SteamEngines.Item);
        foreach (var (item, count) in world.Data.Buildings[ThingKind.SteamPress].Cost) world.S.Backpack.Add(item, count);
        var press = world.Construction.Build(ThingKind.SteamPress, at, rotation)
            ?? throw new System.InvalidOperationException("The Steam press review needs clear ground beside the Anvil.");
        var anvil = world.Add(ThingKind.Anvil, at + new Vector2(-2.35f, 0).Rotated(rotation));
        world.S.Backpack.Add("steel_hammer", 1);
        world.SlotTool(anvil, "steel_hammer");
        world.S.Backpack.Add(SteamEngines.Item, 1);
        world.S.Backpack.Add("steel_bar", 18);
        var bottle = world.FullVessel(world.Data.VesselFor(Water.Liquid)!);
        if (scene is "supplies" or "legacy-supplies") {
            world.S.Backpack.Add(SteamEngineSlot.Coal, 24);
            for (int i = 0; i < 3; i++) world.S.Backpack.Add(Vessels.Holding(Bucket.Item, world.S.NextId++, Bucket.Capacity, Water.Liquid, Bucket.Capacity));
            if (scene == "legacy-supplies") press.SteamPress!.Supplies.Add(SteamEngineSlot.Coal, 17);
        } else {
            world.S.Backpack.Add(SteamEngineSlot.Coal, 8);
            world.S.Backpack.Add(bottle);
        }
        if (scene is "run" or "worker" or "dry") {
            world.SteamPresses.SetEngine(press, install: true);
            world.Transfer(world.Backpack, press.SteamPress!.Supplies, SteamEngineSlot.Coal, 8);
            if (scene != "dry") world.Transfer(world.Backpack, press.SteamPress.Supplies, bottle.Key, 1);
            world.QueueBatch(press, "steel_parts", 18);
            if (scene == "worker") {
                var worker = new Worker { Id = world.S.NextId++, Pos = SteamPresses.Stand(press), Name = "Marta" };
                world.S.Workers.Add(worker);
                world.SetDuty(worker, press, JobKind.Produce, true);
            } else world.Player = SteamPresses.Stand(press);
        }

        view.Zoom = Launch.Number("--zoom", 2.4f);
        view.CameraPitch = Launch.Number("--steam-press-pitch", 35);
        if (scene == "anvil") {
            world.Player = anvil.Pos + Vector2.Down;
            world.QueueBatch(anvil, "steel_pipe", 3);
        }
        if (scene == "plans") panel.Open(Page.Build);
        else if (scene == "map") panel.Map.OpenAt(ThingKind.SteamPress.Id());
        else if (Launch.Has("--panel")) {
            panel.Select(scene == "anvil" ? anvil : press);
            if (scene == "worker" && Launch.Has("--workers"))
                panel.FindChild("workers", true, false)?.EmitSignal(BaseButton.SignalName.Pressed);
        } else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        world.Tick(0);
    }
}
