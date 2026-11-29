using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task CheckBrickworkShowsTwoUsableOutputsAndCutsTheStone() {
        var bench = Hosted.Add(ThingKind.Bench, Hosted.Player + new Vector2(-1, 0));
        bench.Tools!.Add("steel_chisel", 1);
        Give(Hosted, "stone");
        Hosted.QueueBatch(bench, "stone_brick");
        int before = sounds.Played;
        await Until(() => view.PlayerAnimation == ActorAction.CutStoneBricks && sounds.Heard("mine_ore", before)
            && view.PropOf(bench.Id) is BenchProp { StoneBrickBlank.Visible: true }, "the steel chisel cutting the stone", 5);
        var rig = view.PlayerRig;
        var tip = rig.Root.Transform * rig.Holds(ActorRig.SteelChiselTip);
        Require(view.PlayerMark is Vector3 mark && tip.DistanceTo(mark) < .06f,
            $"The steel chisel tip at {tip} should meet the stone at {view.PlayerMark} as the cut sounds.");

        await Until(() => bench.Inventory["stone_brick"] == 2 && bench.Inventory["gravel"] == 1, "both products arriving", 5);
        await ClickOn(bench); await ShowBackpack();
        Require(Named("output_stone_brick") != null && Named("output_gravel") != null,
            "The bench should show labeled slots for both stone bricks and gravel.");
        await PickUp(Named("output_gravel")!);
        await Click(BagCell(c => string.IsNullOrEmpty(c.TooltipText)));
        await Until(() => world.Backpack["gravel"] == 1 && cursor.Empty, "gravel moved to the backpack", 2);
        await PickUp(BagCell(c => c.TooltipText.StartsWith("Gravel", System.StringComparison.Ordinal)));
        await Click(Named("output_gravel")!);
        await Until(() => bench.Inventory["gravel"] == 1 && cursor.Empty, "gravel put back in its output slot", 2);
        RemoveThings(Hosted, t => t == bench);
        await CloseWithEsc();
    }
}
