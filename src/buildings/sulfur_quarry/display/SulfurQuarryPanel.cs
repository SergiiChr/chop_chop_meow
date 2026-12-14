using Godot;

namespace ChopChopMeow;

/// <summary>Crew and Sulfur ready to pick up at the quarry.</summary>
public partial class SulfurQuarryPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        var hats = new WorkerHats(SulfurQuarry.Workers, "miner");
        AddChild(hats);
        live.Add(() => hats.Refresh(world, thing, SulfurQuarry.AtWork));
        var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        var output = thing.Output!;
        row.AddChild(stationSlots.Slot(output, SulfurDeposit.Item, false, 64, status: held => $"{held}/{output.StackSize} capacity", controls: StationSlots.SlotHint));
        JobButtons();
    }
}
