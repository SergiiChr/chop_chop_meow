using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>
    /// The driver behind `--drive` plays its command file as real input and reports each line once: a key it sends opens the backpack, and a command it does not know fails by name.
    /// It reports itself ready again once a batch is done, also when the batch ends on a wait.
    /// </summary>
    private async Task CheckDriverPlaysItsCommandFileAsRealInputAndReportsWhenDone() {
        await CloseWithEsc();
        string folder = System.IO.Directory.CreateTempSubdirectory("chop-chop-meow-drive-").FullName, log = System.IO.Path.Combine(folder, "log.txt"),
            commands = System.IO.Path.Combine(folder, "cmd.txt"), status = System.IO.Path.Combine(folder, "status.txt");
        // The driver starts from the `--drive` launch flag, which a check run does without: no input starts it.
        var driver = new ReviewDrive { Folder = folder }; AddChild(driver);
        System.IO.File.WriteAllText(commands, "key Tab\nwiggle\n");
        await Until(() => System.IO.File.Exists(log) && System.IO.File.ReadAllText(log).Contains("wiggle") && bag.Visible,
            "the driver running its command file and its Tab input opening the backpack", 5);
        Require(bag.Visible, "A key the driver sends must open the backpack as a pressed key does.");
        Require(System.IO.File.ReadAllLines(log) is ["ok key Tab", var failed] && failed.StartsWith("failed wiggle"), "The driver must report each command once, as ok or as failed.");
        System.IO.File.WriteAllText(commands, "wait 0.5\n");
        await Until(() => !System.IO.File.Exists(commands), "the driver taking a batch that ends on a wait", 5);
        var taken = System.Diagnostics.Stopwatch.StartNew();
        await Until(() => System.IO.File.ReadAllText(status) == "ready", "the driver reporting itself ready once the wait at the end of its batch ran out", 3);
        Require(taken.Elapsed.TotalSeconds > .3, $"The driver must report itself ready only once the wait at the end of its batch ran out, not after {taken.Elapsed.TotalSeconds:0.00} s of its 0.5.");
        driver.QueueFree(); System.IO.Directory.Delete(folder, true);
        await CloseWithEsc();
    }
}
