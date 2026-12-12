using Godot;

namespace ChopChopMeow;

/// <summary>The one-charge input slot in a marked recess in the utility tunnel wall.</summary>
public partial class TunnelSpotPanel(PageTools tools, Thing spot) : ThingPage(tools, spot) {
    public override bool OpensBackpack => true;

    protected override void Body() {
        AddLabel("Supply explosives.");
        var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        var (cell, count) = ItemSlot.Create("input_explosive_charge");
        cell.Icon = Icons.Of(Explosives.Item);
        cell.Controls = new SlotInput(cursor) {
            Takes = held => held.Stack is { Box: 0, Item: Explosives.Item } && CanSupply(),
            Put = (_, _) => kit.Run(() => world.FromHeldStack(() => world.Tunnel.SupplySpot(thing)))
        };
        row.AddChild(cell);
        live.Watch(() => (thing.Remaining, Near: world.Near(thing, 1.8f)), now => {
            bool full = now.Remaining == 1;
            count.Text = full ? "1/1" : "0/1";
            cell.AddThemeColorOverride(ItemSlot.IconNormal, full ? Colors.White : Style.Ghost);
            if (full) ItemTooltip.Set(cell, world, Explosives.Item, status: "Lodged in the wall.");
            else ItemTooltip.SetPreview(cell, world.Data, Explosives.Item, status: "Empty",
                controls: now.Near ? "Put one explosive charge here from your backpack." : "Walk up to the explosive spot.");
        });
        BagGrid(item => { if (item == Explosives.Item) world.Tunnel.SupplySpot(thing); },
            "Shift or Ctrl: supply one charge", wanted: item => item == Explosives.Item && CanSupply());
    }

    private bool CanSupply() => thing.Remaining == 0 && world.Tunnel.Stage == TunnelStage.RigExplosives && world.Near(thing, 1.8f);
}
