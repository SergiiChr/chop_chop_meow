using System.IO;
using System.Linq;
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
        string folder = Directory.CreateTempSubdirectory("chop-chop-meow-drive-").FullName, log = Path.Combine(folder, "log.txt"),
            commands = Path.Combine(folder, "cmd.txt"), status = Path.Combine(folder, "status.txt");
        // The driver starts from the `--drive` launch flag, which a check run does without: no input starts it.
        var driver = new ReviewDrive { Folder = folder }; AddChild(driver);
        File.WriteAllText(commands, "key Tab\nwiggle\n");
        var ran = await Until(() => File.Exists(log) ? File.ReadAllLines(log) : [],
            lines => lines.Any(line => line.Contains("wiggle")) && bag.Visible,
            "the driver running its command file and its Tab input opening the backpack", 5, pollingSeconds: FilePollSeconds);
        Require(bag.Visible, "A key the driver sends must open the backpack as a pressed key does.");
        Require(ran is ["ok key Tab", var failed] && failed.StartsWith("failed wiggle"), "The driver must report each command once, as ok or as failed.");
        File.WriteAllText(commands, "wait 0.5\n");
        await Until(() => !File.Exists(commands), "the driver taking a batch that ends on a wait", 5, pollingSeconds: FilePollSeconds);
        var taken = System.Diagnostics.Stopwatch.StartNew();
        await Until(() => File.ReadAllText(status) == "ready", "the driver reporting itself ready once the wait at the end of its batch ran out", 3, pollingSeconds: FilePollSeconds);
        Require(taken.Elapsed.TotalSeconds > .3, $"The driver must report itself ready only once the wait at the end of its batch ran out, not after {taken.Elapsed.TotalSeconds:0.00} s of its 0.5.");
        driver.QueueFree(); Directory.Delete(folder, true);
        await CloseWithEsc();
    }
}
