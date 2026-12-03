namespace ChopChopMeow;

/// <summary>The charge a player fits into a marked recess in the utility tunnel wall.</summary>
public partial class TunnelSpotPanel(PageTools tools, Thing spot) : ThingPage(tools, spot) {
    protected override void Body() {
        var supply = kit.Button("Supply one explosive charge", () => world.Tunnel.SupplySpot(thing));
        supply.Name = "tunnel_supply_spot";
        AddChild(supply);
        live.Watch(() => (thing.Remaining, world.Backpack[Explosives.Item], world.Near(thing, 1.8f)), now => {
            supply.Disabled = now.Remaining != 0 || now.Item2 < 1 || !now.Item3;
            supply.Text = now.Remaining != 0 ? "Charge supplied" : now.Item3 ? "Supply one explosive charge" : "Walk closer to supply the charge";
        });
    }
}
