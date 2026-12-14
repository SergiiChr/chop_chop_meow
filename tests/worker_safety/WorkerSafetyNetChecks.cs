using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorkerSteps;

namespace ChopChopMeow;

public partial class Game {
    private const string SafetyIncidentMessage = "Anvil incident. A piece came loose.";
    private const string SafetyIncidentSound = "rock_blast";
    private NetScene WorkerSafetyNetScene => new("worker-safety", null, HostReportsWorkerSafetyIncident, GuestSeesWorkerSafetyIncident);

    private async Task HostReportsWorkerSafetyIncident(PlayerState guest) {
        await Signaled("safety-guest-ready");
        var station = Hosted.Add(ThingKind.Anvil, guest.Pos + Vector2.Right * 2);
        var worker = AddWorkerOnStrike(Hosted, station.Pos + Vector2.Up);
        Hosted.WorkerSafety.Report(station, station.Pos, worker, "A piece came loose.", "loose_piece", SafetyIncidentSound, [new(worker, 30)]);
        await Until(() => messages.Shown.Contains($"{SafetyIncidentMessage} {worker.Name} was injured (70% health)."),
            "the host window naming the incident");
        await Signaled("safety-guest-saw-incident");
        Hosted.Fire(worker);
        RemoveThings(Hosted, t => t == station);
    }

    private async Task GuestSeesWorkerSafetyIncident() {
        int heardBefore = sounds.Played;
        WorkerSafetyIncident? shown = null;
        void OnShown(WorkerSafetyIncident incident) => shown = incident;
        view.WorkerSafetyIncidentShown += OnShown;
        try {
            Signal("safety-guest-ready");
            await Until(() => shown is { Cue: "loose_piece", Kind: ThingKind.Anvil } &&
                sounds.Heard(SafetyIncidentSound, heardBefore), "the guest receiving the animation cue and hearing its sound");
            int injuredId = shown!.Value.OperatorId;
            await Until(() => world.Workers.Any(w => w.Id == injuredId && w.Health == 70), "the injured worker arriving at 70% health");
            var worker = world.Workers.Single(w => w.Id == injuredId);
            Require(messages.Shown.Contains($"{SafetyIncidentMessage} {worker.Name} was injured (70% health)."),
                "The guest message must identify the station, cause, and injured worker's remaining health.");
            Signal("safety-guest-saw-incident");
        } finally { view.WorkerSafetyIncidentShown -= OnShown; }
    }
}
