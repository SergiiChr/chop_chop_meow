namespace ChopChopMeow;

/// <summary>Boarding, rowing controls and landing at a pier or a beach.</summary>
public partial class BoatPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        RedrawOnChange(() => (world.Me.BoatId, world.Me.BoatSeat));
        if (world.Me.BoatId != thing.Id) {
            AddButton("Board boat", () => panel.Player.BoardBoat(thing));
            return;
        }
        AddLabel(world.Me.BoatSeat == 0 ? "W/S to row forward or backward · A/D to turn" : "Passenger");
        AddButton("Get off", () => world.Boats.Leave());
    }
}
