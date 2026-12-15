using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the Automaton’s condition, supplies and resting point, and lets a nearby player direct it.</summary>
internal sealed partial class AutomatonPanel(PageTools tools, Thing actor) : ThingPage(tools, actor) {
    protected override bool StoresFromHotbar => false;

    protected override void Body() {
        var condition = Readout("automaton_condition");
        live.Bind(condition, text => {
            int percent = ConditionPercent(world, thing);
            text.Append("Condition ").Append(percent).Append('%');
            if (percent == 0) text.Append(" · Service due");
        });
        var supplies = Readout("automaton_supplies");
        live.Bind(supplies, text => {
            var state = thing.Automaton!;
            text.Append("Coal ").Append(state.Supplies[SteamEngineSlot.Coal]).Append(" · Water ").Append(state.Supplies[Water.Liquid]).Append(" L");
        });
        var status = Readout("automaton_status");
        var maintainer = Readout("automaton_maintainer");
        live.Bind(maintainer, text => {
            text.Append("Maintainer ");
            foreach (var worker in world.Workers) {
                if (!World.HasDuty(worker, thing.Id, JobKind.MaintainAutomaton)) continue;
                text.Append(worker.Name);
                return;
            }
            text.Append("unassigned");
        });
        var move = Action("Move", "move_automaton", () => panel.Player.ChooseAutomatonDestination(thing));
        var carry = Action("Carry a Log or Steel beam", "automaton_heavy_carry", () => panel.Player.ChooseAutomatonCarry(thing));
        var cancel = Action("Cancel carry", "automaton_stop_heavy_carry", () => world.HeavyCarry.Stop(thing.Automaton!.CarryLoad));
        var excavate = Action("Excavate", "automaton_excavate", () => panel.Player.ChooseAutomatonExcavation(thing));
        var stopExcavation = Action("Stop excavating", "automaton_stop_excavation", () => world.AutomatonExcavation.Stop(thing));
        var rest = Action("Set resting point", "set_automaton_resting_point", () => panel.Player.ChooseAutomatonDestination(thing, restingPoint: true));
        var go = Action("Go to resting point", "go_to_automaton_resting_point", () => {
            if (thing.Automaton?.RestingPoint is { } point) world.Automatons.OrderMove(thing, point.Position);
        });
        var service = Action("Service at Workshop", "park_automaton_for_service", () => panel.Player.ChooseAutomatonWorkshop(thing));
        live.Watch(() => {
            var state = thing.Automaton!;
            var load = world.Find(state.CarryLoad);
            return (state.CarryLoad, Holding: load?.HeavyCarried == true, Ordered: load?.HeavyOrderBy == world.Me.Id,
                Moving: state.Move != null, state.Service?.Parking, Excavation: state.Excavation?.Stage, HasRest: state.RestingPoint != null,
                UtilityTunnel: world.Find(state.Excavation?.Site ?? 0)?.Kind == ThingKind.Tunnel,
                AtRest: Automatons.AtRest(thing), Reached: world.Reaches(thing), Worn: state.ActiveSeconds > 0);
        }, state => {
            status.Text = state.Parking == AutomatonParking.Parked ? "Parked for service"
                : state.Parking != null ? "Moving to the Workshop"
                : state.CarryLoad != 0 ? state.Holding ? "Carrying the load" : "Going to the load"
                : state.Excavation == ExcavationStage.Working ? state.UtilityTunnel ? "Excavating the utility tunnel" : "Excavating the mine face"
                : state.Excavation == ExcavationStage.WaitingForOutput ? "Waiting for space in the stone output"
                : state.Excavation != null ? state.UtilityTunnel ? "Going to the utility tunnel face" : "Going to the mine face"
                : state.Moving ? "Moving" : state.AtRest ? "At resting point" : state.HasRest ? "Away from resting point" : "No resting point assigned";
            move.Disabled = !state.Reached || state.Parking != null || state.CarryLoad != 0 || state.Excavation != null;
            carry.Disabled = move.Disabled || state.Moving;
            excavate.Visible = state.Excavation == null;
            excavate.Disabled = move.Disabled || state.Moving;
            stopExcavation.Visible = state.Excavation != null;
            stopExcavation.Disabled = !state.Reached;
            cancel.Visible = state.CarryLoad != 0 && state.Ordered;
            cancel.Text = state.Holding ? "Set down" : "Cancel carry";
            rest.Disabled = !state.Reached;
            go.Disabled = move.Disabled || !state.HasRest || state.AtRest;
            service.Disabled = move.Disabled || !state.Worn;
        });
        JobButtons();
    }

    internal static int ConditionPercent(World world, Thing actor) => (int)Math.Ceiling(100 * world.Automatons.Condition(actor));

    private Label Readout(string name) {
        var label = Style.Text("", 14, Style.Beige);
        label.Name = name;
        AddChild(label);
        return label;
    }

    private Button Action(string title, string name, Action press) {
        var button = kit.Button(title, press);
        button.Name = name;
        AddChild(button);
        return button;
    }
}
