using Godot;

namespace ChopChopMeow;

internal sealed partial class SawingStationPanel(PageTools tools, Thing station) : ThingPage(tools, station) {
    protected override bool StoresFromHotbar => false;

    protected override void Body() {
        JobButtons();
        var status = Style.Wrapped("", 15, Style.Beige);
        AddChild(status);
        live.Watch(() => (thing.Sawing.LogWood > 0, thing.Sawing.First != 0, thing.Sawing.Second != 0, thing.Sawing.Cutting),
            state => status.Text = state switch {
                (false, _, _, _) => "Choose a carry on a full-size Log, then choose this station as its destination.",
                (_, _, _, true) => "Sawing Wood planks",
                (_, true, true, _) => "Both ends are taken",
                (_, true, _, _) or (_, _, true, _) => "Waiting for the second operator",
                _ => "Both ends of the joint saw are free"
            });
        Well(ProcessRow.ProgressColumn(live, "Cut", () => thing.Sawing.Seconds / SawingStation.Seconds));
        var join = kit.Button("Take an end of the joint saw", () => panel.Player.JoinSawingStation(thing));
        join.Name = "join_sawing_station";
        var leave = kit.Button("Leave the joint saw", () => world.SawingStation.Leave(thing));
        leave.Name = "leave_sawing_station";
        AddChild(join); AddChild(leave);
        live.Watch(() => (thing.Sawing.LogWood > 0, thing.Sawing.End(world.Me.Id), world.SawingStation.OpenEnd(thing, world.Player) >= 0),
            state => { leave.Visible = state.Item2 >= 0; join.Visible = !leave.Visible; join.Disabled = !state.Item1 || !state.Item3; });
        AddLabel("Assign workers to Saw from the hard hat. Pick up the finished Wood planks on the ground beside the frame.");
    }
}
