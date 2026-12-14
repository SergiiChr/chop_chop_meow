using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene MedicalLeaveNetScene => new("medical-leave", null, HostSharesMedicalLeave, GuestSeesMedicalLeaveInCrew);

    private async Task HostSharesMedicalLeave(PlayerState _) {
        var worker = AddWorker(Hosted, Terrain.Spawn);
        worker.Passage = Passage.Town;
        worker.HealthLost = 30;
        worker.MedicalLeaveReturnDay = Hosted.Day + 4;
        Signal("medical-leave-worker", worker.Id.ToString(CultureInfo.InvariantCulture));
        Signal("medical-leave-return", worker.MedicalLeaveReturnDay.ToString(CultureInfo.InvariantCulture));
        await Signaled("medical-leave-seen");
        // Finish a fixture's leave without advancing several days of the shared network session.
        worker.MedicalLeaveReturnDay = 0;
        worker.HealthLost = 0;
        await Signaled("medical-leave-cleared");
        Hosted.Fire(worker);
    }

    private async Task GuestSeesMedicalLeaveInCrew() {
        int workerId = int.Parse(await Signaled("medical-leave-worker"), CultureInfo.InvariantCulture);
        int returnDay = int.Parse(await Signaled("medical-leave-return"), CultureInfo.InvariantCulture);
        await Until(() => world.Workers.Any(w => w.Id == workerId && w.MedicalLeaveReturnDay == returnDay && w.Passage == Passage.Town),
            "the guest receiving the worker and their medical leave from the host", 5);
        await CloseWithEsc();
        string expected = $"Medical leave · back Day {returnDay}";
        await KeyStroke(Key.H);
        Require(ShownPage() == "Your crew", $"The crew shortcut must open Your crew, but the page shown is '{ShownPage()}'.");
        await Until(() => OnPage($"medical_leave_{workerId}") is Label label && label.IsVisibleInTree() && label.Text == expected,
            "the guest's crew card showing the host's expected return day");
        await Click($"crew_{workerId}");
        await Until(() => OnPage("medical_leave") is Label label && label.IsVisibleInTree() && label.Text == expected,
            "the guest's worker page showing the same medical leave");
        Signal("medical-leave-seen");
        await Until(() => OnPage($"medical_leave_{workerId}") is Label card && !card.IsVisibleInTree() &&
            OnPage("medical_leave") is Label page && !page.IsVisibleInTree(), "both open crew views clearing the completed leave");
        Signal("medical-leave-cleared");
        await CloseWithEsc();
    }
}
