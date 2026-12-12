using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of cutting stone bricks at the bench.</summary>
    private async Task RunBrickworkUIChecks() {
        // Wolves come out at dusk, which the checks before reach, and a bite stops the player's cutting.
        RunUntilMorning(Hosted);
        await TestClean(CheckBrickworkShowsTwoUsableOutputsAndCutsTheStone);
    }

    private async Task CheckBrickworkShowsTwoUsableOutputsAndCutsTheStone() {
        var bench = Hosted.Add(ThingKind.Bench, Hosted.Player + new Vector2(-1, 0));
        bench.Tools!.Add("steel_chisel", 1);
        Give(Hosted, "stone");
        Hosted.QueueBatch(bench, "stone_brick");
        int before = sounds.Played;
        await Until(() => view.PlayerAnimation == ActorAction.CutStoneBricks && sounds.Heard("mine_ore", before)
            && view.PropOf(bench.Id) is BenchProp { StoneBrickBlank.Visible: true }, "the steel chisel cutting the stone", 5);
        var benchProp = (BenchProp)view.PropOf(bench.Id)!;
        var blank = benchProp.StoneBrickBlank.Mesh;
        Require(blank != StoneBrickShape.Mesh && blank!.GetAabb().Size.X > 1.2f,
            "The first cut should land on a rough blank wider than the finished brick.");
        var rig = view.PlayerRig;
        var tip = rig.Root.Transform * rig.Holds(ActorRig.SteelChiselTip);
        Require(view.PlayerMark is Vector3 mark && tip.DistanceTo(mark) < .06f,
            $"The steel chisel tip at {tip} should meet the stone at {view.PlayerMark} as the cut sounds.");

        await Until(() => benchProp.StoneBrickBlank.Mesh != blank && benchProp.StoneBrickBlank.Mesh != StoneBrickShape.Mesh,
            "a newly dressed face appearing while the same stone is worked", 4);
        await Until(() => benchProp.StoneBrickBlank.Mesh == StoneBrickShape.Mesh && benchProp.StoneBrickBlank.Visible,
            "the bench stone resolving to the same shape as a finished brick", 4);
        Require(view.PlayerMark is Vector3 finished && SurfaceGap(benchProp.StoneBrickBlank, finished) < .002f,
            "The chisel mark should move onto the finished brick, not stay at the higher rough surface.");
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
