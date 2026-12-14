using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Keeps the rows of a worker list in availability order, using crew order for ties.</summary>
internal sealed class WorkerListOrder(World world, Control parent, int firstRow = 0) {
    private enum Bucket { Unassigned, Blocked, Other }

    private readonly List<(Worker Worker, Control Row, (Bucket Bucket, int Jobs) Key)> crew = new();
    private bool changed;

    /// <summary>Registers a row in crew order. The list starts after any fixed rows.</summary>
    public void Add(Worker worker, Control row) {
        crew.Add((worker, row, default));
        parent.AddChild(row);
        changed = true;
    }

    public void Clear() => crew.Clear();

    /// <summary>Whether the crew has changed since the rows were registered.</summary>
    public bool CrewChanged() {
        var current = world.Workers;
        if (current.Count != crew.Count) return true;
        for (int i = 0; i < crew.Count; i++) if (current[i] != crew[i].Worker) return true;
        return false;
    }

    private (Bucket, int) Key(Worker worker) {
        int jobs = worker.Jobs.Count;
        if (jobs == 0) return (Bucket.Unassigned, 0);
        if (worker.JobsBlocked && world.OnDuty(worker) && worker.Passage == Passage.None && worker.Errand == PriceErrand.None)
            return (Bucket.Blocked, 0);
        return (Bucket.Other, jobs);
    }

    public void Refresh() {
        // Keep the pressed row in place until its button receives the release.
        if (Input.IsMouseButtonPressed(MouseButton.Left)) return;
        for (int i = 0; i < crew.Count; i++) {
            var (worker, row, was) = crew[i];
            var key = Key(worker);
            if (key == was) continue;
            crew[i] = (worker, row, key);
            changed = true;
        }
        if (!changed) return;
        changed = false;
        int at = firstRow;
        foreach (var entry in crew.OrderBy(entry => entry.Key)) {
            if (entry.Row.GetIndex() != at) parent.MoveChild(entry.Row, at);
            at++;
        }
    }
}
