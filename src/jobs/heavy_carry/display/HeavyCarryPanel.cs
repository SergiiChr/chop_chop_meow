using Godot;

namespace ChopChopMeow;

/// <summary>Orders a carry from the load itself, or sets it down where the carriers have reached.</summary>
public sealed partial class HeavyCarryPanel(PageTools tools, Thing load) : ThingPage(tools, load) {
    protected override bool StoresFromHotbar => false;

    protected override void Body() {
        RedrawOnChange(() => (thing.HeavyOrderBy, thing.HeavyCarried, thing.Remaining));
        if (thing.HeavyOrderBy != 0) {
            AddLabel(thing.HeavyCarried ? "Being carried" : world.AutomatonHeavyCarry.CarrierOf(thing) != null
                ? "Automaton going to the load" : "Carriers walking to the load");
            if (thing.HeavyOrderBy == world.Me.Id) AddButton(thing.HeavyCarried ? "Set down" : "Cancel carry", () => world.HeavyCarry.Stop(thing.Id));
            return;
        }
        AddLabel("Two people or one Automaton can carry this.");
        if (thing.Kind == ThingKind.Log) {
            AddLabel($"Splits into {thing.Remaining} Wood.");
            AddChild(TooltipTemplate.ShortcutRow(new("Hold", "Split with an axe", MouseButton.Right), fontSize: 14));
        }
        var join = kit.Button("Carry with a worker", () => panel.Player.ChooseHeavyCarry(thing, withPlayer: true));
        join.Name = "heavy_carry_with_worker"; AddChild(join);
        var send = kit.Button("Send two workers", () => panel.Player.ChooseHeavyCarry(thing, withPlayer: false));
        send.Name = "heavy_carry_two_workers"; AddChild(send);
    }
}
