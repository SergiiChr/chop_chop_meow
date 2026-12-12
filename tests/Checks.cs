using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using ChopChopMeow;
using Godot;

/// <summary>Shared assertion and time limit for simulation, model, UI and network checks.</summary>
internal static class Checks {
    /// <summary>How long one check may run, and one tagged slow; past it the process stops, since the check has locked up.</summary>
    public const double TestLimit = 20, SlowTestLimit = 180;

    private static readonly Lock running = new();
    // The running checks, innermost last: a check run inside another gets its own limit, and its time does not count
    // against the outer one, so a runner of many parts never outgrows its limit as parts are added.
    private static readonly Stack<(string Name, double Limit, Stopwatch Clock)> checks = new();
    private static string waiting = "";
    // Checks the running test from another thread, so it catches a check stuck in a loop on the main thread too.
    private static readonly System.Threading.Timer watchdog = new(_ => StopIfOverdue(), null, 500, 500);

    /// <summary>Throws with <paramref name="message"/>, prefixed by the calling check file's name, when <paramref name="condition"/> is false.</summary>
    public static void Require([DoesNotReturnIf(false)] bool condition, string message, [CallerFilePath] string file = "") {
        if (!condition) throw new InvalidOperationException($"{Path.GetFileNameWithoutExtension(file)} failed: {message}");
    }

    /// <summary>Runs one check within <see cref="TestLimit"/>, or <see cref="SlowTestLimit"/> when tagged slow, and logs how long it took.</summary>
    public static void Test(Action check, bool slow = false, [CallerArgumentExpression(nameof(check))] string name = "") {
        Start(name, slow);
        try { check(); } finally { Finish(); }
    }
    public static void Test(Action<GameData> check, GameData data, bool slow = false, [CallerArgumentExpression(nameof(check))] string name = "") =>
        Test(() => check(data), slow, name);
    public static async Task Test(Func<Task> check, bool slow = false, [CallerArgumentExpression(nameof(check))] string name = "") {
        Start(name, slow);
        try { await check(); } finally { Finish(); }
    }
    public static async Task<T> Test<T>(Func<Task<T>> check, bool slow = false, [CallerArgumentExpression(nameof(check))] string name = "") {
        Start(name, slow);
        try { return await check(); } finally { Finish(); }
    }

    /// <summary>What the running check waits for, named when it runs out of time; empty when it waits for nothing.</summary>
    public static void WaitingFor(string what) { lock (running) waiting = what; }

    private static void Start(string name, bool slow) {
        lock (running) {
            if (checks.TryPeek(out var outer)) outer.Clock.Stop();
            checks.Push((name, slow ? SlowTestLimit : TestLimit, Stopwatch.StartNew()));
            waiting = "";
        }
    }
    private static void Finish() {
        (string Name, double Limit, Stopwatch Clock) check;
        lock (running) {
            check = checks.Pop();
            if (checks.TryPeek(out var outer)) outer.Clock.Start();
            waiting = "";
        }
        GD.Print($"test {check.Clock.Elapsed.TotalSeconds:0.00}s: {check.Name}");
    }
    private static void StopIfOverdue() {
        lock (running) {
            if (!checks.TryPeek(out var check) || check.Clock.Elapsed.TotalSeconds <= check.Limit) return;
            // Godot buffers its own output, so the message goes straight to the process's output before it stops.
            Console.WriteLine($"ERROR: {check.Name} ran past its {check.Limit}s limit{(waiting == "" ? "" : $" waiting for {waiting}")}");
            Console.Out.Flush();
            Process.GetCurrentProcess().Kill();
        }
    }
}
