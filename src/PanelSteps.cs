using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;

namespace ChopChopMeow;

/// <summary>Finds controls on screen and opens pages for the UI and network checks.</summary>
public partial class Game {
    /// <summary>Measures repeated refreshes of already open pages while the world they show stands still.</summary>
    private async Task MeasurePanelRefreshAllocations((string Name, Action Open)[] pages) {
        // Opening the pause menu would intercept these pages, so hold the world and open each page directly.
        bool held = true; kit.HoldWhile(() => held);
        await Until(() => hosted!.Net.Held, "the server holding the world for the allocation check", 3);
        foreach (var (name, open) in pages) {
            open(); await Frames();
            // .NET first runs new code unoptimized, which boxes numbers written into text, and recompiles it optimized once it has been
            // called often, as it does a few seconds after a panel opens. So the page is refreshed in rounds until one allocates nothing;
            // garbage the code itself makes never gets there.
            long bytes = 0; int rounds = 0;
            while (rounds++ < 10) {
                long before = GC.GetAllocatedBytesForCurrentThread();
                // Direct on purpose: this measures the refresh itself, which waiting for the game's own refresh cannot time.
                for (int i = 0; i < 50; i++) RefreshLive();
                bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                if (bytes == 0) break;
                await Seconds(.2);
            }
            string report = $"panel: {name}: {bytes} B over 50 refreshes after {rounds} rounds (budget 0 B)";
            GD.Print(report);
            Require(bytes == 0, $"Allocation budget exceeded: {report}");
        }
        await CloseWithEsc();
        held = false;
    }

    private Button? FindButton(Node parent, string text) {
        foreach (var child in parent.GetChildren()) {
            if (child is Button b && b.Text == text) return b;
            var found = FindButton(child, text); if (found != null) return found;
        }
        return null;
    }

    private Button? Named(string name) => OnPage(name) as Button;

    /// <summary>A named control of the open page, its Tools or Worker assignment window, or a recipe's details.</summary>
    private Control? OnPage(string name) => (panel.FindChild(name, true, false) ?? panel.ToolsWindow.FindChild(name, true, false)
        ?? panel.Workers.FindChild(name, true, false) ?? panel.Details.FindChild(name, true, false)) as Control;

    /// <summary>Picks what the place of the open Worker assignment window produces, by its name in the Currently producing dropdown.</summary>
    private async Task ChooseProducing(string name) {
        var picker = (OptionButton)OnPage("producing")!;
        int index = Enumerable.Range(0, picker.ItemCount).First(i => !picker.IsItemSeparator(i) && picker.GetItemText(i) == name);
        await Click(picker);
        // Focused at once rather than walked to with Down, which would also walk the player and take a key press per row.
        picker.GetPopup().SetFocusedItem(index);
        await KeyStroke(Key.Enter);
    }

    /// <summary>Opens the open page's Worker assignment window with its hard hat, unless it is open.</summary>
    private async Task OpenWorkers() {
        if (panel.Workers.Visible) return;
        await Click("workers");
        await Until(() => panel.Workers.Visible, "the Worker assignment window", 2);
    }

    /// <summary>Whether a resource's item and its count, if any, are visible in a stock slot.</summary>
    private bool ShowsResourceStock(string item, string? amount) => OnPage($"resource_{item}") is ItemSlot slot
        && slot.IsVisibleInTree() && slot.Icon == Icons.Of(item)
        && slot.GetChildren().OfType<Badge>().Any(badge =>
            amount == null ? !badge.IsVisibleInTree() : badge.IsVisibleInTree() && badge.Text == amount);

    private bool HasLabel(Node parent, string text) {
        foreach (var child in parent.GetChildren()) {
            if (child is Label label && label.Text.Contains(text, StringComparison.OrdinalIgnoreCase)) return true;
            if (HasLabel(child, text)) return true;
        }
        return false;
    }

    /// <summary>The panel's grids in order, then the backpack drawer's; none while a page that just opened has not built that grid yet.</summary>
    private IEnumerable<ItemSlot> Cells(int grid) => panel.FindChildren("*", "GridContainer", true, false).Concat(bag.FindChildren("*", "GridContainer", true, false))
        .ElementAtOrDefault(grid)?.GetChildren().OfType<ItemSlot>() ?? [];

    private ItemSlot Cell(int grid, Func<ItemSlot, bool> match) => Cells(grid).First(match);

    /// <summary>Places a building of a kind beside the player, shows its page and opens its filter window.</summary>
    private async Task<Thing> OpenFilters(ThingKind kind) {
        await CloseWithEsc();
        var thing = Hosted.Add(kind, world.Player + new Vector2(4, 0));
        await Until(() => world.Find(thing.Id) != null, $"the window receiving the {kind}", 3);
        panel.Select(Shown(thing));
        await Until(() => Named("filters") != null, $"the {kind}'s filter button", 3);
        await Click("filters");
        return thing;
    }

    /// <summary>
    /// The entries a list of the open filter window shows, in its order, read off the names of its cells, which start with <paramref name="cell"/>.
    /// The rows are <c>filter_in</c> and <c>filter_out</c>, with cells <c>filter_in_</c> and <c>filter_out_</c>; the item list is <c>item_list</c>, with cells <c>pick_</c>.
    /// </summary>
    private IEnumerable<string> FilterEntries(string list, string cell) => OnPage(list)!.FindChildren($"{cell}*", "", true, false).Select(node => node.Name.ToString()[cell.Length..]);

    /// <summary>
    /// The text of a named label in a recipe card's hover popup, or "" when the popup has none.
    /// The popup is built as Godot builds it for a hover, which shows it only after a real delay in a window of its own.
    /// </summary>
    private string PopupLabel(string recipe, string name) {
        var popup = ((ItemSlot)Named($"craft_{recipe}")!).Popup!(); AddChild(popup);
        string text = popup.FindChild(name, true, false) is Label label ? label.Text : "";
        popup.QueueFree();
        return text;
    }

    /// <summary>Whether a popup renders the action with the matching mouse button and modifier.</summary>
    private static bool HasMouseShortcut(Control popup, string action, string modifier = "", bool right = false) {
        var rows = popup.FindChild("tooltip_shortcuts", true, false);
        if (rows == null) return false;
        string[] labels = modifier == "" ? [action] : [modifier, action];
        return rows.GetChildren().Any(row => row.GetNodeOrNull<TextureRect>("mouse_button") is { Texture: not null } icon
            && icon.FlipH == !right && row.GetChildren().OfType<Label>().Select(label => label.Text).SequenceEqual(labels));
    }

    /// <summary>The open station page's work: its input slots, progress bar and output slots.</summary>
    private ProcessRow WorkRow() => panel.FindChildren("*", "", true, false).OfType<ProcessRow>().Single();

    /// <summary>A cell of the backpack drawer, whatever grids the open page has.</summary>
    private ItemSlot BagCell(Func<ItemSlot, bool> match) => bag.FindChildren("*", "GridContainer", true, false)[0].GetChildren().OfType<ItemSlot>().First(match);

    /// <summary>Shows the backpack under the open page with Tab, as a player does before moving items from it.</summary>
    private async Task ShowBackpack() {
        if (bag.Visible) return;
        var shown = panel.Page;
        await KeyStroke(Key.Tab);
        Require(bag.Visible && (shown == Page.None || panel.Page == shown), $"Tab must show the backpack under the {ShownPage()} page and keep that page open.");
    }

    /// <summary>Unrolls the open page's Tools window with a click on its roll, so its slots take clicks.</summary>
    private async Task UnrollTools() {
        var window = panel.ToolsWindow;
        if (!window.Unrolled) await Click(ToolsRoll);
        await Until(() => window.Size.X >= window.UnrolledWidth && window.GetGlobalRect().Encloses(window.Content.GetGlobalRect()), "a click on the Tools roll unrolling its window all the way", 2);
    }

    /// <summary>Rolls the open page's Tools window back up with a click on its roll.</summary>
    private async Task RollUpTools() {
        var window = panel.ToolsWindow;
        if (window.Unrolled) await Click(ToolsRoll);
        await Until(() => window.Size.X <= ToolsRolledWidth, "a click on the Tools roll rolling its window back up", 2);
    }

    /// <summary>The roll of the open page's Tools window, which a click unrolls or rolls back up.</summary>
    private Control ToolsRoll => (Control)panel.ToolsWindow.FindChild("tools_roll", true, false)!;

    /// <summary>The widest the Tools window is while rolled up.</summary>
    private const float ToolsRolledWidth = 60;

    /// <summary>Waits until a grid shows a matching cell, for what changes on the game's own refresh, and returns the cell.</summary>
    private async Task<ItemSlot> Showing(int grid, Func<ItemSlot, bool> match) {
        await Until(() => Cells(grid).Any(match), "a matching cell showing", 2);
        return Cell(grid, match);
    }

    /// <summary>The count pill on the stack carried on the cursor, or empty while it shows none.</summary>
    private string CarriedCount() => cursor.Visible && cursor.FindChild("held_count", true, false) is Badge { Visible: true } pill ? pill.Text : "";

    /// <summary>Whether the control of this name under <paramref name="parent"/> is on screen.</summary>
    private static bool ShowsChild(Node parent, string name) => parent.FindChild(name, true, false) is Control { Visible: true };

    /// <summary>The side panel's title, or nothing while it is closed.</summary>
    private string ShownPage() => panel.Visible ? panel.HeadingTitle.Text : "";

    /// <summary>Whether the side panel shows this thing and the world marks it as selected.</summary>
    private bool Shows(Thing thing) => ShownPage() == world.Data.Name(thing.Kind) && view.Selection.Thing == thing.Id;

    private IEnumerable<Button> Slots() => panel.FindChildren("slot_*", "Button", true, false).Concat(bag.FindChildren("slot_*", "Button", true, false)).OfType<Button>();

    /// <summary>A bench with a worker on Produce and Haul there, whose page is open; the worker owes wages, so they stand still for the check.</summary>
    private async Task<(Thing Bench, Worker Worker)> OpenBenchWorkerPage() {
        await CloseWithEsc();
        var bench = Hosted.Add(ThingKind.Bench, world.Player + new Vector2(-2, 0));
        Hosted.SetRecipe(bench, "wood_parts");
        var worker = SetupSteps.AddWorker(Hosted, world.Player + Vector2.One); Hosted.Assign(worker, bench);
        worker.WageDebt = 5;
        await KeyStroke(Key.H); await Click($"crew_{worker.Id}");
        await Until(() => OnPage("job_1") != null, "the worker's page listing both jobs", 2);
        return (bench, worker);
    }

    /// <summary>Closes the page <see cref="OpenBenchWorkerPage"/> opened and takes its bench and worker out of the world.</summary>
    private async Task CloseWorkerPage(Thing bench, Worker worker) {
        await CloseWithEsc();
        Hosted.Fire(worker); SetupSteps.RemoveThings(Hosted, t => t == bench || t.Kind == ThingKind.Grave);
        Settle();
    }
}
