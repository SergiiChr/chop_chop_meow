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
                AddLabel("Assign up to two workers with pickaxes. The tunnel opens as they dig.");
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
                AddLabel("Assign up to five workers with shovels. Each hour of digging produces 64 stone to carry to settlement storage.");
                Dynamic(text => text.Append(thing.TunnelRubble).Append(" stone waiting at the workface"));
                break;
            case TunnelStage.SupplyMaterials:
                Materials();
                break;
            case TunnelStage.BuildLining:
                AddLabel("Assign up to five workers with steel hammers to lay the stone lining.");
                break;
        }
        if (stage is TunnelStage.UtilityTunnel or TunnelStage.ClearRubble or TunnelStage.BuildLining)
            Dynamic(text => text.Append((int)(thing.Progress * 100 / project.StageSeconds)).Append("% of three worker-days"));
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
