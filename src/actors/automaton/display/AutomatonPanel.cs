namespace ChopChopMeow;

/// <summary>Shows the installed engine and lets a nearby player send the Automaton to a point.</summary>
internal sealed partial class AutomatonPanel(PageTools tools, Thing actor) : ThingPage(tools, actor) {
    protected override bool StoresFromHotbar => false;

    protected override void Body() {
        AddLabel("Steam engine fitted", 14, Style.Beige);
        var status = Style.Text("", 14, Style.Beige);
        AddChild(status);
        var move = kit.Button("Move", () => panel.Player.ChooseAutomatonDestination(thing));
        move.Name = "move_automaton";
        AddChild(move);
        live.Watch(() => (Moving: thing.Automaton?.Move != null, Reached: world.Reaches(thing)), state => {
            status.Text = state.Moving ? "Moving" : "Standing by";
            move.Disabled = !state.Reached;
        });
    }
}
