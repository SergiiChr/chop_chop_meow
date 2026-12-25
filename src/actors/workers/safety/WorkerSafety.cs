using System;
using System.Collections.Generic;
using System.Text;
using Godot;

namespace ChopChopMeow;

/// <summary>Collects station warnings and reports server-side incidents with their consequences for the crew.</summary>
internal sealed class WorkerSafety(World world) {
    private readonly Dictionary<ThingKind, WorkerSafetyWarning> warnings = new();

    internal event Action<WorkerSafetyIncident>? Incident;

    /// <summary>Each machine registers its warning during world setup, including in the window's copy of the world.</summary>
    internal void RegisterWarning(ThingKind kind, WorkerSafetyWarning warning) => warnings.Add(kind, warning);

    internal void UnregisterWarning(ThingKind kind) => warnings.Remove(kind);

    internal WorkerSafetyWarning? WarningFor(Thing station) => warnings.TryGetValue(station.Kind, out var warning) ? warning : null;

    /// <summary>
    /// Reports one incident chosen by the machine. The machine checks the operator's tier and supplies the cause,
    /// animation cue, positional sound, and everyone injured, including bystanders.
    /// </summary>
    internal void Report(Thing station, Vector2 at, Worker? workerOperator, string cause, string cue, string sound,
        ReadOnlySpan<WorkerSafetyInjury> injuries = default) {
        if (world.Remote) return;
        var message = new StringBuilder().Append(world.Data.Name(station.Kind)).Append(" incident. ").Append(cause);
        foreach (var injury in injuries) {
            var worker = injury.Worker;
            if (!float.IsFinite(injury.Damage) || injury.Damage <= 0 || !world.Workers.Contains(worker)) continue;
            if (injury.Reaction == WorkerSafetyReaction.Lost) {
                worker.HealthLost = Worker.FullHealth;
                world.Lose(worker);
            } else {
                bool blood = injury.Reaction == WorkerSafetyReaction.Blood;
                world.DamageWorker(worker, injury.Damage, at, blood, blood ? injury.Wound : Wound.None);
            }
            message.Append(' ').Append(worker.Name);
            if (worker.Health <= 0) message.Append(" died.");
            else message.Append(" was injured (").Append(Math.Clamp((int)Math.Round(worker.Health), 1, 99)).Append("% health).");
        }
        Incident?.Invoke(new(station.Kind, station.Id, at, workerOperator?.Id ?? 0, cue,
            world.Sleep.AdvancingTime ? "" : sound, message.ToString()));
    }
}
