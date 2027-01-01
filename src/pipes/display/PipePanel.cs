using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The liquid standing inside one buried pipe and the flow rate its connected sources supply.</summary>
public partial class PipePanel(PageTools tools, Vector2I tile) : PagePanel(tools) {
    private readonly JobChoice job = new();
    public override bool Current => world.SteelPipes.Laid(tile);

    internal static string PipeName(int index) {
        var at = SteelPipes.Tile(index);
        return $"Steel pipe ({at.X}, {at.Y})";
    }

    protected override void Build() {
        headingTitle.Text = "Steel pipe";
        headingIcon.Texture = Icons.Of("steel_pipe");
        headingIcon.Visible = true;
        var water = Style.Heading("", 20);
        water.Name = "pipe_water";
        var flow = Style.Text("", 16, Style.Rim);
        flow.Name = "pipe_flow";
        var condition = Style.Text("", 16, Style.Rim);
        condition.Name = "pipe_condition";
        AddChild(condition);
        AddChild(water);
        AddChild(flow);
        if (world.SteelPipes.Broken(tile) || HasRepairDuty())
            WorkerAssignment(job, window => window.Content.AddChild(new JobRow(world, live, window, null, job, Redraw, tile)));
        RedrawOnChange(() => world.SteelPipes.Broken(tile) || HasRepairDuty());
        live.Watch(() => (broken: world.SteelPipes.Broken(tile), insulated: world.SteelPipes.Insulated(tile)), value => {
            headingTitle.Text = value.insulated ? "Insulated pipe" : "Steel pipe";
            headingIcon.Texture = Icons.Of(value.insulated ? "insulated_pipe" : "steel_pipe");
            condition.Text = value.broken ? "Burst · Repair needed" : value.insulated ? "Insulated" : "Uninsulated";
            condition.AddThemeColorOverride("font_color", value.broken ? new Color("ffb263") : Style.Rim);
        });
        live.Watch(() => {
            var reading = world.PipeReading(tile);
            int ml = reading.Liters <= 0 ? 0 : reading.Liters >= 1 ? 1000 : Math.Clamp(Mathf.RoundToInt(reading.Liters * 1000), 1, 999);
            return (ml, jam: world.PipeLiquid(tile) == BerryJam.Liquid, hundredths: Mathf.RoundToInt(reading.FlowRate * 100));
        }, value => {
            string item = value.jam ? "Berry jam · " : "";
            water.Text = item + (value.ml switch {
                0 => "Empty · 0/1 L",
                1000 => "Full · 1/1 L",
                _ => FormattableString.Invariant($"Partly full · {value.ml / 1000f:0.###}/1 L")
            });
            flow.Text = FormattableString.Invariant($"{value.hundredths / 100f:0.##} L/s");
        });
    }

    private bool HasRepairDuty() {
        foreach (var worker in world.Workers) if (World.HasPipeRepairDuty(worker, tile)) return true;
        return false;
    }
}
