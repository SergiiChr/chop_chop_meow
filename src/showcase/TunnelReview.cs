using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Looks at a stage of the tunnel from either mouth or from a point along its bed.</summary>
internal sealed class TunnelReview(World world, WorldView view, SidePanel panel, Control ui) {
    internal void Show(string label) {
        if (!Enum.TryParse<TunnelStage>(label, true, out var stage)) throw new ArgumentException("Unknown tunnel stage.", nameof(label));
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", .31f);
        world.Player = BadlandsTerrain.Point(0, 2);
        world.Look();
        world.Player = TunnelProject.Marker;
        if (stage != TunnelStage.Unmarked) {
            var site = world.Construction.Build(ThingKind.Tunnel, TunnelProject.Marker) ?? throw new InvalidOperationException("The tunnel cannot be marked for review.");
            site.TunnelStage = stage;
            site.Progress = Launch.Number("--tunnel-work", 0) * world.Tunnel.StageSeconds;
            site.TunnelBlasts = stage >= TunnelStage.ClearRubble ? world.Tunnel.SpotCount : 0;
            if (stage is TunnelStage.RigExplosives or TunnelStage.Blasting) {
                bool all = stage == TunnelStage.Blasting || Launch.Has("--tunnel-rigged");
                for (int i = 0; i < world.Tunnel.SpotCount; i++) {
                    var spot = world.Add(ThingKind.TunnelSpot, world.Tunnel.Spot(i));
                    spot.Remaining = all || i % 2 == 0 ? 1 : 0;
                }
                if (all) {
                    var fuse = world.Add(ThingKind.TunnelFuse, world.Tunnel.FuseEnd);
                    if (stage == TunnelStage.Blasting) fuse.Fuse = Explosives.FuseSeconds;
                }
            }
            if (Launch.Has("--tunnel-crew")) Crew(site, stage);
            if (Launch.Has("--panel")) panel.Select(site);
        }
        float distance = Launch.Number("--tunnel-distance", -5);
        world.Player = TunnelTerrain.At(distance, Launch.Number("--tunnel-side", 0));
        if (stage == TunnelStage.UtilityTunnel && Launch.Has("--tunnel-automaton")) {
            var actor = world.Add(ThingKind.Automaton, TunnelTerrain.At(distance - 1.35f), rotation: AutomatonUtilityTunnel.Heading);
            actor.Automaton!.Supplies.Add(SteamEngineSlot.Coal, 2);
            actor.Automaton.Supplies.Add(Water.Liquid, 2);
            if (Launch.Has("--panel")) panel.Select(actor);
        }
        if (Launch.Has("--tunnel-torch")) {
            world.S.Backpack.Add("torch", 1);
            world.UseTorch(Vector2.Zero);
            world.Tick(World.KindleSeconds);
        } else if (Launch.Has("--tunnel-lantern")) {
            var lantern = world.Lanterns.NewEmpty();
            world.Lanterns.FillForReview(lantern, Lanterns.Capacity);
            world.S.Backpack.Add(lantern);
            world.Lanterns.ToggleInHand(Lanterns.Id(lantern.Key));
        }
        world.Look();
        view.Zoom = Launch.Number("--zoom", 1.8f);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (Launch.Value("--camera-pitch") is string pitch) view.CameraPitch = float.Parse(pitch);
        if (Launch.Has("--tunnel-first-person")) {
            view.FirstPersonPreview = true;
            view.Face(Launch.Has("--tunnel-look-wall") ? (TunnelTerrain.Inward + TunnelTerrain.Side * .7f).Normalized()
                : Launch.Has("--tunnel-look-valley") ? -TunnelTerrain.Inward : TunnelTerrain.Inward);
        }
        if (!Launch.Has("--panel")) panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }
    private void Crew(Thing site, TunnelStage stage) {
        int count = stage is TunnelStage.ClearRubble or TunnelStage.BuildLining ? 5 : stage == TunnelStage.UtilityTunnel && Launch.Has("--tunnel-pair") ? 2 : 1;
        if (stage == TunnelStage.ClearRubble) {
            // Start just before a load comes loose, with storage behind the crew.
            site.Progress = Math.Max(world.Data.HourSeconds,
                MathF.Round(site.Progress / world.Data.HourSeconds) * world.Data.HourSeconds) - 1.35f;
            var store = TunnelTerrain.At(world.Tunnel.ClearedLength - 6, -.9f);
            world.SetFilter(world.Add(ThingKind.Chest, store), "stone", false, true);
            view.CameraOn = TunnelTerrain.At(world.Tunnel.ClearedLength - 2.8f);
        }
        for (int i = 0; i < count; i++) {
            var at = world.Tunnel.WorkSpot(stage, site.Progress / world.Tunnel.StageSeconds, i);
            if (stage is TunnelStage.UtilityTunnel or TunnelStage.BuildLining) at -= TunnelTerrain.Inward * (.48f + .30f * i);
            var worker = new Worker {
                Id = world.S.NextId++,
                Name = $"Tunnel worker {i + 1}",
                Pos = at,
                Tool = stage switch { TunnelStage.BuildLining => "steel_hammer", TunnelStage.ClearRubble => "steel_shovel", _ => "steel_pick" }
            };
            world.S.Workers.Add(worker);
            world.SetDuty(worker, site, JobKind.TunnelWork, true);
        }
        world.Tick(.05f);
    }

}
