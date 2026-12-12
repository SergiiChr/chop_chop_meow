using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    private async Task RunWorkSpotUIChecks() {
        // Wolves come out at dusk, which the checks before reach, and a bite knocks the player off the walks these checks measure.
        RunUntilMorning(Hosted);
        await TestClean(CheckAWorkingSmithLeavesThePlayerInPlace);
        await TestClean(CheckAWorkerTakingTheWorkSpotStopsTheAutomaticWalk);
        await TestClean(CheckAnIdlePlayerNearAWorkedStationWalksToItsSpotAtAWorkersPace);
        await TestClean(CheckMovementKeysWalkOutOfThePullUntilTheyAreLetGo);
        await TestClean(CheckStationsPullOnlyWithTheirPageOpenWorkWaitingAndWithinReachOfTheirSlots);
        await TestClean(CheckAShovelInHandLeavesThePullOn);
    }

    /// <summary>The anvil only pulls the player once the smith leaves their running batch.</summary>
    private async Task CheckAWorkingSmithLeavesThePlayerInPlace() {
        await CloseWithEsc();
        var home = world.Player;
        var anvil = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        SlotPlainestTools(Hosted, anvil);
        Hosted.SetRecipe(anvil, "steel_parts");
        anvil.Inventory.Add("steel_bar", 3);
        var smith = AddWorker(Hosted, anvil.Pos + new Vector2(0, 1.2f));
        Hosted.Assign(smith, anvil);
        await Until(() => world.Find(anvil.Id)?.Processing == true && world.Workers.Find(w => w.Id == smith.Id)?.WorkState == WorkerWorkState.Hammering,
            "the window showing the smith at work on a batch", 3);
        await ClickOn(anvil);
        // Give an unwanted walk time to start.
        await Seconds(.8f);
        Require(world.Player.DistanceTo(home) < .05f, "The anvil must leave the player where they are while the smith is hammering.");

        Hosted.Fire(smith);
        await Until(() => world.Player.DistanceTo(home) > .2f, "the anvil pulling the player after the smith leaves", 2);
        RemoveThings(Hosted, t => t == anvil);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    /// <summary>A smith who arrives during the walk makes the player stop short of the anvil's work spot.</summary>
    private async Task CheckAWorkerTakingTheWorkSpotStopsTheAutomaticWalk() {
        await CloseWithEsc();
        var home = world.Player;
        var anvil = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        SlotPlainestTools(Hosted, anvil);
        Hosted.SetRecipe(anvil, "steel_parts");
        anvil.Inventory.Add("steel_bar", 2);
        Hosted.QueueBatch(anvil, "steel_parts", 2);
        await ClickOn(anvil);
        await Until(() => world.Player.DistanceTo(home) > .2f, "the player starting to walk to the anvil", 2);

        var smith = AddWorker(Hosted, anvil.Pos + Vector2.Down);
        Hosted.Assign(smith, anvil);
        await Until(() => world.Workers.Find(w => w.Id == smith.Id)?.WorkState == WorkerWorkState.Hammering,
            "the smith taking the work spot during the walk", 2);
        var stoppedAt = world.Player;
        // An uninterrupted walk would reach the anvil during this interval.
        await Seconds(1);
        Require(world.Player.DistanceTo(stoppedAt) < .05f && world.Player.DistanceTo(anvil.Pos) > 1.2f,
            "The player must stop short of the anvil once the smith takes its work spot.");

        Hosted.Fire(smith);
        RemoveThings(Hosted, t => t == anvil);
        await CloseWithEsc();
        await WarpAndWait(home);
    }

    /// <summary>
    /// An anvil 3 m away with a batch queued pulls the idle player .95 m from its middle, at 2.25 m a second even with Shift held,
    /// half a second after its page opens.
    /// </summary>
    private async Task CheckAnIdlePlayerNearAWorkedStationWalksToItsSpotAtAWorkersPace() {
        await CloseWithEsc();
        var home = world.Player;
        var anvil = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        Hosted.QueueBatch(anvil, "steel_parts");
        // The page opens on the press, so the wait is timed from the press: slow frames after it must not count against the pull.
        var spot = await SpotOn(anvil);
        ulong pressed = Time.GetTicksMsec();
        await Click(spot);
        await Until(() => world.Player.DistanceTo(home) > .05f, "the pull starting", 2);
        ulong waited = Time.GetTicksMsec() - pressed;
        Require(waited >= 400, $"The pull should wait half a second after the page opens, not {waited} ms.");
        var from = world.Player;
        await Holding(Key.Shift, () => Seconds(.4f));
        float pace = world.Player.DistanceTo(from) / .4f;
        Require(pace is > 1.6f and < 3, $"The pull should walk at a worker's 2.25 m a second, not {pace:0.00}.");
        await Until(() => world.Player.DistanceTo(home + new Vector2(2.05f, 0)) < .05f, "the player reaching the anvil's spot on their side", 3);

        RemoveThings(Hosted, t => t == anvil);
        await CloseWithEsc();
        Warp(Hosted, home);
        await Until(() => world.Player.DistanceTo(home) < .05f, "returning to the clearing", 2);
    }

    /// <summary>A held movement key walks the player away from a pulling anvil as usual, and half a second after letting go the pull starts again.</summary>
    private async Task CheckMovementKeysWalkOutOfThePullUntilTheyAreLetGo() {
        await CloseWithEsc();
        var home = world.Player;
        var anvil = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        Hosted.QueueBatch(anvil, "steel_parts");
        await ClickOn(anvil);
        await Until(() => world.Player.DistanceTo(home) > .2f, "the pull under way", 2);
        float near = world.Player.DistanceTo(anvil.Pos);
        var keys = new WalkKeys();
        keys.Hold(right: -1);
        await Until(() => world.Player.DistanceTo(anvil.Pos) > near + .3f, "A walking the player away from the anvil", 2);
        float away = world.Player.DistanceTo(anvil.Pos);
        keys.Hold();
        ulong released = Time.GetTicksMsec();
        Require(away > near + .3f, $"Holding A should walk the player away from the anvil, from {near:0.00} m to only {away:0.00} m.");
        // While braking the player can keep moving away. Only movement back toward the anvil counts as the pull resuming.
        float farthest = away;
        await Until(() => {
            float distance = world.Player.DistanceTo(anvil.Pos);
            farthest = Mathf.Max(farthest, distance);
            return distance < farthest - .02f;
        }, "the pull resuming", 2);
        ulong waited = Time.GetTicksMsec() - released;
        Require(waited >= 450, $"The pull should resume half a second after letting go of A, not {waited} ms.");
        await Until(() => world.Player.DistanceTo(anvil.Pos) < 1, $"letting go of A starting the pull to the anvil again (from {away:0.00} m)", 4);
        Require(world.Player.DistanceTo(anvil.Pos) > .9f, "The pull should stop at the anvil's spot.");

        RemoveThings(Hosted, t => t == anvil);
        await CloseWithEsc();
        Warp(Hosted, home);
        await Until(() => world.Player.DistanceTo(home) < .05f, "returning to the clearing", 2);
    }

    /// <summary>
    /// Nothing pulls a player out of reach of the slots of an anvil with a batch queued, from an anvil with nothing to make, from one whose page is closed,
    /// from a packing table, or from a stone furnace, which works by itself.
    /// </summary>
    private async Task CheckStationsPullOnlyWithTheirPageOpenWorkWaitingAndWithinReachOfTheirSlots() {
        await CloseWithEsc();
        var home = world.Player;
        var far = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        Hosted.QueueBatch(far, "steel_parts");
        await ClickOn(far);
        // Observe each case through the idle delay so an unwanted pull has time to start.
        // 16 m from the anvil the player is out of reach of its slots.
        var away = home + new Vector2(-13, 0);
        Warp(Hosted, away);
        await Until(() => world.Player.DistanceTo(away) < .01f, "the player standing 16 m from the anvil", 2);
        await Seconds(.8f);
        Require(world.Player.DistanceTo(away) < .01f, "An anvil out of reach of its slots should not pull the player.");
        RemoveThings(Hosted, t => t == far);
        await CloseWithEsc();
        Warp(Hosted, home);
        await Until(() => world.Player.DistanceTo(home) < .01f, "returning to the clearing", 2);

        var idle = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        await ClickOn(idle);
        await Seconds(.5f);
        Require(world.Player.DistanceTo(home) < .01f, "An anvil with no batch made or waiting should not pull the player.");
        Hosted.QueueBatch(idle, "steel_parts");
        await CloseWithEsc();
        await Seconds(.5f);
        Require(world.Player.DistanceTo(home) < .01f, "An anvil whose page is closed should not pull the player.");
        RemoveThings(Hosted, t => t == idle);

        var packer = Hosted.Add(ThingKind.Packer, home + new Vector2(3, 0));
        await ClickOn(packer);
        await Seconds(.8f);
        Require(world.Player.DistanceTo(home) < .01f, "A packing table should not pull the player.");
        RemoveThings(Hosted, t => t == packer);
        await CloseWithEsc();

        var furnace = Hosted.Add(ThingKind.Furnace, home + new Vector2(3, 0));
        Hosted.QueueBatch(furnace, "iron_bar");
        await ClickOn(furnace);
        await Seconds(.5f);
        Require(world.Player.DistanceTo(home) < .01f, "A stone furnace works by itself, so it should not pull the player.");
        RemoveThings(Hosted, t => t == furnace);
        await CloseWithEsc();
    }

    /// <summary>A shovel in hand shows the dig outline, which is no input, so an anvil still pulls the player.</summary>
    private async Task CheckAShovelInHandLeavesThePullOn() {
        await CloseWithEsc();
        var home = world.Player;
        int previousSlot = world.ActiveHotbar;
        string previousTool = world.InHand;
        int shovels = world.Backpack["steel_shovel"];
        if (shovels == 0) Give(Hosted, "steel_shovel");
        await KeyStroke(Key.Tab);
        await DoubleClick(BagCell(c => c.TooltipText.StartsWith("Steel shovel")));
        // Escape would put the dig outline away too.
        await KeyStroke(Key.Tab);
        await Until(() => panel.Player.Mode is ClickMode.Dig, "the shovel in hand showing the dig outline", 2);
        var anvil = Hosted.Add(ThingKind.Anvil, home + new Vector2(3, 0));
        Hosted.QueueBatch(anvil, "steel_parts");
        await ClickOn(anvil);
        await Until(() => world.Player.DistanceTo(home + new Vector2(2.05f, 0)) < .05f, "the anvil pulling the player with the shovel in hand", 4);

        RemoveThings(Hosted, t => t == anvil);
        await CloseWithEsc();
        world.SelectHotbar(previousSlot);
        if (previousTool != "") world.SelectInHand(previousTool);
        if (shovels == 0) Drop(Hosted, "steel_shovel");
        Warp(Hosted, home);
        await Until(() => world.Player.DistanceTo(home) < .05f && panel.Player.Mode is ClickMode.Normal, "returning to the clearing with empty hands", 2);
    }
}
