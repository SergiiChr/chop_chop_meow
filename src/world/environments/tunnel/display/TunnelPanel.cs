using Godot;

namespace ChopChopMeow;

/// <summary>The work, materials and crew at the valley tunnel site.</summary>
public partial class TunnelPanel(PageTools tools, Thing site) : ThingPage(tools, site) {
    protected override void Body() {
        var project = world.Tunnel;
        var stage = thing.TunnelStage;
        RedrawOnChange(() => thing.TunnelStage);
        AddLabel(stage switch {
            TunnelStage.UtilityTunnel => "1 / 5 · Utility tunnel",
            TunnelStage.RigExplosives or TunnelStage.Blasting => "2 / 5 · Rig the explosives",
            TunnelStage.ClearRubble => "3 / 5 · Clear the rubble",
            TunnelStage.SupplyMaterials => "4 / 5 · Supply the lining",
            TunnelStage.BuildLining => "5 / 5 · Build the lining",
            _ => "Stone-lined tunnel complete"
        }, 18);
        switch (stage) {
            case TunnelStage.UtilityTunnel:
                AddLabel("Digging utility tunnel. Requires a pickaxe.");
                AddLabel("With a pickaxe in your backpack, hold the right mouse button on the rock face to dig.");
                break;
            case TunnelStage.RigExplosives:
                Dynamic(text => {
                    int supplied = 0;
                    foreach (var spot in world.ThingsOf(ThingKind.TunnelSpot)) supplied += spot.Remaining;
                    text.Append(supplied).Append(" / ").Append(project.SpotCount).Append(" explosive spots supplied");
                });
                AddLabel("Lodge a charge in each marked spot in the tunnel wall. Light the fuse at the valley entrance when it appears.");
                break;
            case TunnelStage.Blasting:
                Dynamic(text => text.Append(project.BlastedSpots).Append(" / ").Append(project.SpotCount).Append(" charges fired"));
                break;
            case TunnelStage.ClearRubble:
                AddLabel("Workers with shovels toss rubble into small piles behind them. Others carry the stone to settlement storage.");
                AddLabel($"Each hour of shovelling produces {TunnelJobs.RubbleStack} stone.");
                Dynamic(text => text.Append(thing.TunnelRubble).Append(" stone ready to carry"));
                break;
            case TunnelStage.SupplyMaterials:
                Materials();
                break;
            case TunnelStage.BuildLining:
                AddLabel("Building the lining. Requires a steel hammer.");
                break;
        }
        int limit = TunnelJobs.WorkerLimit(stage);
        if (limit > 0) {
            Dynamic(text => text.Append((int)(thing.Progress * 100 / project.StageSeconds)).Append("% of three worker-days"));
            var hats = new WorkerHats(limit, "tunnel_worker"); AddChild(hats);
            live.Add(() => hats.Refresh(world, thing,
                static (worker, site) => World.HasDuty(worker, site.Id, JobKind.TunnelWork)));
        }
        JobButtons();
    }

    private void Materials() {
        var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        foreach (var (item, amount) in TunnelProject.Materials) {
            var cell = stationSlots.Slot(thing.Inventory, item, true, count => $"{world.Data.Name(item)} · {count} / {amount}",
                takes: held => held.Stack is { Box: 0 } stack && (stack.Item == item
                    || item == Water.Liquid && world.PoursInto(thing, thing.Inventory, stack.Item, world.S.Backpack.Object(stack.Item)) != null),
                put: (good, units) => world.Tunnel.Supply(thing, good, units));
            row.AddChild(StationSlots.Labelled(cell, item == Water.Liquid ? "/ 300 L" : $"/ {amount}"));
        }
        AddLabel("Fresh water can be poured from a vessel or supplied by plumbing.");
        BagGridWithPlumbingSlot(id => world.Tunnel.Supply(thing, id, ItemMoves.Amount(world.S.Backpack, id)), BagHint, Wanted);
    }

    private bool Wanted(string item) => world.Tunnel.Need(thing, item) > 0
        || world.PoursInto(thing, thing.Inventory, item, world.S.Backpack.Object(item)) != null;
}
