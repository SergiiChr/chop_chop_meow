using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the machine's condition and lets the player hold production while it cools.</summary>
internal sealed partial class MachineryConditionPanel : VBoxContainer {
    internal MachineryConditionPanel(World world, Thing machine, UiKit kit, LiveUpdates live) {
        var row = new HBoxContainer();
        var temperature = Style.Wrapped("", 14, Style.Beige);
        temperature.Name = "machine_temperature";
        temperature.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        const int maximum = MachineryCondition.MaximumTemperature;
        live.Bind(temperature, text => text.Append("Temperature ").Append((int)machine.Temperature).Append(" °C · Max ").Append(maximum).Append(" °C"));
        row.AddChild(temperature);
        var stop = kit.Button("Stop", () => MachineryCondition.SetStopped(world, machine, !machine.StoppedForCooling));
        stop.Name = "machine_stop";
        live.Watch(() => (machine.StoppedForCooling, Reachable: world.Reaches(machine), Broken: MachineryCondition.Broken(machine)), state => {
            stop.Text = state.StoppedForCooling ? "Resume" : "Stop";
            stop.Disabled = !state.Reachable || state.Broken;
        });
        row.AddChild(stop);
        AddChild(row);

        var warning = Style.Wrapped("Getting too hot. Stop to let it cool.", 14, Style.Warn);
        warning.Name = "machine_temperature_warning";
        live.Watch(() => (Hot: machine.Temperature >= MachineryCondition.WarningTemperature, machine.StoppedForCooling, Broken: MachineryCondition.Broken(machine)), state => {
            warning.Visible = state.Hot;
            warning.Text = state.StoppedForCooling || state.Broken ? "Cooling down." : "Getting too hot. Stop to let it cool.";
            temperature.AddThemeColorOverride("font_color", state.Hot ? Style.Warn : Style.Beige);
        });
        AddChild(warning);

        var wetness = Style.Text("", 14, Style.Beige);
        wetness.Name = machine.Kind == ThingKind.Sawmill ? "sawmill_wetness" : "steam_press_wetness";
        live.Bind(wetness, text => text.Append("Wetness ").Append((int)Math.Floor(machine.Wetness * 100)).Append('%'));
        AddChild(wetness);
        var bar = new ProgressBar { MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(60, 12), MouseFilter = MouseFilterEnum.Ignore };
        live.Watch(() => machine.Wetness, value => bar.Value = value);
        AddChild(bar);
    }
}
