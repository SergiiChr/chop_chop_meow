using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>Opens the job's worker list and waits for the worker's checkbox to be laid out.</summary>
    private async Task OpenWorkerAssignment(Thing bench, JobKind job, Worker worker) {
        await CloseWithEsc();
        await ClickOn(bench);
        await OpenWorkers();
        await Click($"job_{job.Id()}");
        await Until(() => Named($"duty_{worker.Id}") is CheckBox { Size.Y: > 0 }, "the Worker assignment window laying out the crew", 2);
        await Frames();
    }

    /// <summary>Whether the workers' checkboxes are shown from top to bottom in this order.</summary>
    private bool WorkerRowsInOrder(params Worker[] crew) => WorkersInOrder("duty", crew);

    /// <summary>Whether the crew cards or assignment checkboxes appear in the given order on screen.</summary>
    private bool WorkersInOrder(string prefix, params Worker[] crew) {
        float y = float.NegativeInfinity;
        foreach (var worker in crew) {
            if (Named($"{prefix}_{worker.Id}") is not BaseButton row || row.GlobalPosition.Y <= y) return false;
            y = row.GlobalPosition.Y;
        }
        return true;
    }

    /// <summary>The names of the workers showing in the open assignment list, ordered by where their checkboxes sit on screen.</summary>
    private IEnumerable<string> VisibleWorkerRows() => panel.Workers.FindChildren("duty_*", "CheckBox", true, false)
        .OfType<CheckBox>().Where(tick => tick.IsVisibleInTree()).OrderBy(tick => tick.GlobalPosition.Y).Select(tick => tick.Text);

    /// <summary>Clicks the clear icon at the right end of the worker name search.</summary>
    private async Task ClearWorkerSearch() {
        var (control, _) = await At("worker_search");
        var search = (LineEdit)control;
        float inset = search.GetThemeStylebox("normal").GetMargin(Side.Right);
        float halfIcon = search.GetThemeIcon("clear").GetWidth() / 2f;
        await Click(search.GetGlobalTransformWithCanvas() * new Vector2(search.Size.X - inset - halfIcon, search.Size.Y / 2));
        await Until(() => OnPage("worker_search") is LineEdit { Text: "" }, "the clear icon emptying the worker name search", 2);
    }

    /// <summary>Closes the window and removes the bench and workers placed for it.</summary>
    private async Task CloseWorkerAssignment(Thing bench, Worker[] crew) {
        await CloseWithEsc();
        foreach (var worker in crew) Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == bench);
        Settle();
    }
}
