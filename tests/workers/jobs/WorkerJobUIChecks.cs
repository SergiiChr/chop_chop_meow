using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {

    private async Task CheckWorkerPageShowsWhatEachPlaceIsSetToMake() {
        var (bench, worker) = await OpenBenchWorkerPage();
        Texture2D? Made() => OnPage($"made_{bench.Id}") is { Visible: true } cup ? cup.GetChild<TextureRect>(0).Texture : null;
        await Until(() => Made() == Icons.Of("planks"), "the bench's jobs showing planks", 2);
        Hosted.SetRecipe(bench, "crate");
        await Until(() => Made() == Icons.Of("crate"), "the bench's jobs following it to crates", 2);
        await CloseWorkerPage(bench, worker);
    }

    private async Task CheckDraggingAJobBelowAnotherMakesItComeAfter() {
        var (bench, worker) = await OpenBenchWorkerPage();
        float Row(string job) => Named($"drop_{job}_{bench.Id}")!.GlobalPosition.Y;
        Require(Row("produce") < Row("haul"), "A worker put on a bench must list Produce before Haul.");
        var held = await HoldOver(await At(OnPage("grip_0")!), await AtFoot(Named($"drop_haul_{bench.Id}")!));
        Require(OnPage("drop_mark") is { Visible: true } mark && mark.GlobalPosition.Y > Row("haul") && OnPage("lifted") != null,
            "A job dragged by its grip must follow the mouse and mark where it would land.");
        await LetGo(held);
        await Until(() => OnPage("lifted") == null && Named($"drop_haul_{bench.Id}") != null && Row("haul") < Row("produce"), "the produce job landing below the haul job", 2);
        await CloseWorkerPage(bench, worker);
    }

    private async Task CheckWorkerPageFollowsItsJobs() {
        await CloseWithEsc();
        var forge = Hosted.Add(ThingKind.Reinforced, world.Player + new Vector2(-2, 0));
        var worker = AddWorker(Hosted, world.Player + Vector2.One); Hosted.Assign(worker, forge);
        await KeyStroke(Key.H); await Click(Named($"crew_{worker.Id}")!);
        string drop = $"drop_{((Duty)worker.Jobs[0]).Job.Id()}_{forge.Id}";
        await Click(Named(drop)!);
        await Until(() => Named(drop) == null, "the worker's page dropping the job taken away", 2);
        Hosted.Assign(worker, forge);
        await Until(() => Named(drop) != null, "the worker's page showing a job given elsewhere", 2);
        await Click(FindButton(panel, "Clear jobs")!);
        await Until(() => Named(drop) == null, "the worker's page clearing its jobs", 2);
        await Click(FindButton(panel, "Dismiss")!);
        await Until(() => Named($"crew_{worker.Id}") == null, "the crew page dropping the dismissed worker", 2);
        await CloseWithEsc();
        RemoveThings(Hosted, t => t == forge || t.Kind == ThingKind.Grave);
        Settle();
    }
}
