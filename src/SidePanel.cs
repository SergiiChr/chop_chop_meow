using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>What outlasts a page: the choices that stay as they were the next time it opens.</summary>
public sealed class PageMemory {
    /// <summary>Whether a packing station shows its good picker.</summary>
    public bool PackPicking;
    /// <summary>The recipe groups the player has closed, on every recipe board.</summary>
    public readonly HashSet<RecipeGroup> ClosedGroups = new();
    /// <summary>Whether the trading post shows hiring rather than shipping.</summary>
    public bool Hiring;
    /// <summary>The Town prices sections the player has closed.</summary>
    public readonly HashSet<string> ClosedPriceSections = new();
    public string? SchematicToShow;
    /// <summary>The number of the packed crate opened from the backpack, or 0 for an empty crate.</summary>
    public int CarriedCrate;
    /// <summary>The backpack cell of the open steel barrel.</summary>
    public int CarriedBarrelSlot = -1;
    /// <summary>The number of the lantern opened from the backpack.</summary>
    public int CarriedLantern;
    /// <summary>The key of the open Fishing rod.</summary>
    public string CarriedFishingRod = "";
}

/// <summary>What every page is built with.</summary>
public sealed record PageTools(SidePanel Panel, UiKit Kit, ItemMoves Moves, PageMemory Memory, HeldCursor Cursor);

/// <summary>The pages of the side panel.</summary>
public enum Page { None, Build, Backpack, Crew, Craft, Inspect, Crate, Barrel, Diary, Lantern, FishingRod }

/// <summary>What the side panel inspects: a thing, a worker, a pipe or nothing.</summary>
public readonly record struct Selection {
    public int Thing { get; private init; }
    public int Worker { get; private init; }
    public Vector2I? Pipe { get; private init; }
    public static Selection OfPipe(Vector2I tile) => new() { Pipe = tile };
    public static Selection Of(Thing t) => new() { Thing = t.Id };
    public static Selection Of(Worker w) => new() { Worker = w.Id };
}

/// <summary>
/// The panel on the right, with room beside it for the worker page, price sheet or filter window.
/// A page is built afresh when it opens and keeps its own state and updates; opening the page already showing draws it again.
/// </summary>
public partial class SidePanel : MovableWindow {
    /// <summary>Left edge of the panel and the clock above it, measured from the right of the screen.</summary>
    public const int Left = -476;
    /// <summary>Top of the panel, below the clock.</summary>
    private const int Top = 182;
    /// <summary>Each page's title and how it is made, in the order of <see cref="ChopChopMeow.Page"/>.</summary>
    private static readonly (string Title, Func<PageTools, Selection, PagePanel> Make)[] Pages = {
        ("Inspect", InspectPage.For),
        ("Building plans", (tools, _) => new PlansPanel(tools)),
        ("Backpack", (tools, _) => new BackpackPage(tools)),
        ("Your crew", (tools, _) => new CrewPanel(tools)),
        ("Crafting", (tools, _) => new CraftPanel(tools)),
        ("Inspect", InspectPage.For),
        ("Wood crate", (tools, _) => new CarriedCratePanel(tools, tools.Memory.CarriedCrate)),
        ("Steel barrel", (tools, _) => new CarriedBarrelPanel(tools, tools.Memory.CarriedBarrelSlot)),
        ("Diary", (tools, _) => new DiaryPanel(tools)),
        ("Lantern", (tools, _) => new LanternPanel(tools, tools.Memory.CarriedLantern)),
        ("Fishing rod", (tools, _) => new FishingRodPanel(tools, tools.Memory.CarriedFishingRod)),
    };
    private readonly World world;
    private readonly UiKit kit;
    private readonly WorldView view;
    private readonly Control ui;
    private readonly PageTools tools;
    private readonly HeldCursor cursor;
    private readonly PageHeader heading;
    private readonly CrewWorkerWindow crewWorker;
    private readonly ScrollContainer scroll;
    /// <summary>The board left of the panel that holds the price sign or the filter window.</summary>
    private readonly PanelContainer board;
    /// <summary>The board's column.</summary>
    private readonly VBoxContainer sheet;
    private readonly VBoxContainer content;
    /// <summary>What the scroll area holds, whose size the panel takes.</summary>
    private readonly MarginContainer inset;
    /// <summary>The price rows' scroll area, sized like the panel's to the room there is.</summary>
    private ScrollContainer? sheetScroll;
    private Control? sheetRows;
    private (int Offset, float Height) sheetPlace;
    // The board's height apart from its scroll area, or null to measure it as it is.
    private float? sheetRest;
    // Whether the board's list hides the backpack drawer and reaches down where it was.
    private bool sheetHidesDrawer;
    /// <summary>Whether the player showed the backpack with Tab over a list that hides it, so the list makes room above it instead.</summary>
    private bool listGaveWay;
    /// <summary>The open page's own long list and what it holds, which <see cref="Fit"/> sizes to the room the rest of the page leaves.</summary>
    private ScrollContainer? pageScroll;
    private Control? pageRows;
    /// <summary>The least a page's own list keeps, about two rows of recipe cards.</summary>
    private const float MinPageRows = 150;
    // Where the open page's own list is scrolled to and how tall it is: kept while the page draws again, forgotten when another page opens.
    private int pageOffset;
    private float pageHeight;
    private Selection shownInspect;
    private int awaited;
    /// <summary>The open page, or null while the panel is closed.</summary>
    private PagePanel? page;

    public BackpackDrawer Bag { get; }
    /// <summary>The Tools window beside the panel, level with the top of the page under its title, which a page fills through <see cref="ShowTools"/>; it follows the panel.</summary>
    public ToolsWindow ToolsWindow { get; }
    /// <summary>The Worker assignment window over the panel, which a page fills through <see cref="ShowWorkers"/>.</summary>
    public WorkerWindow Workers { get; }
    /// <summary>The details that open beside the panel when the player clicks a recipe card.</summary>
    public RecipeDetails Details { get; }
    private bool toolsShown;
    /// <summary>Room right of and below a page for the pills that sit on its slots' corners.</summary>
    public const int PillRoom = 8;
    /// <summary>The gap between the panel and the Tools window.</summary>
    private const float ToolsGap = 12;
    /// <summary>The player's control of the world, which also needs this panel, so the game sets it once both exist.</summary>
    public PlayerControl Player { get; set; } = null!;
    /// <summary>The recipe map, which also needs this panel, so the game sets it once both exist.</summary>
    public RecipeMap Map { get; set; } = null!;
    /// <summary>The diary day opened large, which the game sets once it exists.</summary>
    public ReadingSheet ReadingSheet { get; set; } = null!;
    /// <summary>The open page, or nothing while the panel is closed.</summary>
    public Page Page { get; private set; }
    private Selection selection;
    public Selection Selection => crewWorker.Page?.Subject is Worker worker ? Selection.Of(worker) : selection;
    /// <summary>The picture of a cabin door's keyhole and key, which the cabin's page shows.</summary>
    public DoorKeyView DoorKey { get; } = new();
    public ItemTooltipIcon HeadingIcon => heading.Icon;
    public Label HeadingTitle => heading.Title;
    internal PageHeader Header => heading;
    internal float WorkerPageLeft => crewWorker.Visible ? crewWorker.GlobalPosition.X : GlobalPosition.X;
    public float ScreenWidth => ui.Size.X;
    /// <summary>Left edge of the panel beside any board, measured from the right of the screen, where the player moved it.</summary>
    private float LeftEdge => Left + Moved.X;

    public SidePanel(UiKit kit, WorldView view, ItemMoves moves, Control ui, HeldCursor cursor) {
        this.kit = kit; this.view = view; this.ui = ui; world = kit.World; this.cursor = cursor;
        tools = new PageTools(this, kit, moves, new PageMemory(), cursor);
        // The panel hugs what it shows, up to the room above the hotbar, and scrolls beyond that.
        AnchorLeft = 1; AnchorRight = 1; OffsetLeft = Left; OffsetRight = -20; OffsetTop = Top; OffsetBottom = Top; Visible = false;
        // A page wider than the panel, such as the Diary's four pages a row, widens it to the left, so its right edge stays on the screen.
        GrowHorizontal = GrowDirection.Begin;
        Bag = new BackpackDrawer(kit, this);
        AddChild(DoorKey);
        ToolsWindow = new ToolsWindow();
        Workers = new WorkerWindow(kit, this);
        Details = new RecipeDetails(kit, this);
        var frame = new HBoxContainer(); frame.AddThemeConstantOverride("separation", 20); AddChild(frame);
        // Boxes on the panel pass a press on their own surface on, so it moves the panel.
        board = new PanelContainer { Visible = false, SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Pass }; frame.AddChild(board);
        sheet = new VBoxContainer { Name = "side_board", Visible = false }; sheet.AddThemeConstantOverride("separation", 12); board.AddChild(sheet);
        var outer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; outer.AddThemeConstantOverride("separation", 16); frame.AddChild(outer);
        heading = new PageHeader(kit, Close, "close"); outer.AddChild(heading);
        scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; outer.AddChild(scroll);
        inset = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; inset.AddThemeConstantOverride("margin_right", PillRoom); inset.AddThemeConstantOverride("margin_bottom", PillRoom); scroll.AddChild(inset);
        content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; inset.AddChild(content);
        // The worker window follows the panel without adding its own size to the crew overview.
        var beside = new Control { MouseFilter = MouseFilterEnum.Ignore }; AddChild(beside);
        crewWorker = new CrewWorkerWindow(kit, () => CloseCrewWorker()); beside.AddChild(crewWorker);
        world.Replaced += () => { selection = default; awaited = 0; Close(); };
    }

    /// <summary>Shows a page: the one already showing draws again and keeps its state, any other starts afresh.</summary>
    public void Open(Page name) {
        bool same = name == Page && (name != Page.Inspect || selection == shownInspect);
        shownInspect = selection;
        Visible = true; view.PanelOpen = true;
        if (same && page is { Current: true }) { page.Redraw(); return; }
        // A different page or building opens both windows where they open first, and its Tools window rolled up.
        if (!same) { crewWorker.Clear(); ResetPlace(); Bag.ResetPlace(); ToolsWindow.RollUp(); listGaveWay = false; }
        Page = name; pageOffset = 0; pageHeight = 0;
        foreach (var child in content.GetChildren()) { content.RemoveChild(child); child.QueueFree(); }
        ClearFrame();
        page = Pages[(int)name].Make(tools, selection);
        // A new page that opens the backpack does so before it builds, so it builds the drawer showing.
        if (!same && page.OpensBackpack) Bag.Opened = true;
        content.AddChild(page);
        if (!toolsShown) ToolsWindow.Visible = false;
        page.Refresh(); Bag.Refresh();
    }

    /// <summary>Clears the header and other controls a page fills outside its body when it redraws.</summary>
    internal void ClearFrame(PagePanel shown) {
        if (shown != crewWorker.Page) { ClearFrame(redrawing: true); return; }
        crewWorker.Header.Clear("");
        Bag.Clear();
    }

    private void ClearFrame(bool redrawing = false) {
        sheetPlace = redrawing && sheetScroll != null ? (sheetScroll.ScrollVertical, sheetScroll.CustomMinimumSize.Y) : default;
        heading.Clear(Pages[(int)Page].Title);
        foreach (var child in sheet.GetChildren()) { sheet.RemoveChild(child); child.QueueFree(); }
        board.Visible = false; sheet.Visible = false; sheetScroll = null; pageScroll = null;
        // The Tools window stays up while a page that fills it draws again; Fit hides it once no page does.
        ToolsWindow.Clear();
        toolsShown = false;
        Workers.Clear(redrawing);
        if (!redrawing) Details.Close();
        if (!redrawing || Page != Page.Crew) scroll.ScrollVertical = 0;
        if (crewWorker.Page == null) Bag.Clear();
    }

    /// <summary>Puts a control in the header, before the close button.</summary>
    public void AddToHeader(Control control) => heading.AddAction(control);

    /// <summary>Whether this page is the one showing.</summary>
    public bool Shows(PagePanel shown) => page == shown || crewWorker.Page == shown;

    /// <summary>Leaves only the backpack drawer on screen, so the camera keeps the player centred.</summary>
    public void DrawerOnly() { Visible = false; ToolsWindow.Visible = false; Workers.Visible = false; Details.Close(); view.PanelOpen = false; }

    /// <summary>
    /// Shows or hides the backpack under the open page and keeps the page, as the player sees it: a list that hid it makes room for it.
    /// With no page open it opens or closes the backpack's own page.
    /// </summary>
    public void ToggleBackpack() {
        if (!Visible) { Toggle(Page.Backpack); return; }
        if (Bag.Visible) { Bag.Opened = false; return; }
        listGaveWay = true; Bag.Crowded = false; Bag.Opened = true;
    }

    /// <summary>Opens a page, or closes it if it is the one showing.</summary>
    public void Toggle(Page name) { if (Page == name) Close(); else Open(name); }

    public void Close() {
        cursor.Release(); Visible = false; Bag.Opened = false; ToolsWindow.Visible = false; Workers.Visible = false; Details.Close();
        if (crewWorker.Page != null) { crewWorker.Clear(); Bag.Clear(); }
        view.PanelOpen = false; Page = Page.None; page = null;
    }

    /// <summary>Whether the open page shows something that has gone, and so closes or gives way on the next refresh.</summary>
    public bool SubjectGone => page is { Current: false };

    /// <summary>
    /// Runs the open page's updates.
    /// A page whose thing has gone, such as an emptied recovery box or a building someone else took down, closes or gives way to the page it names.
    /// </summary>
    public void Refresh() {
        if (SubjectGone) {
            if (page!.GivesWayTo == Page.None) { selection = default; Close(); } else Open(page.GivesWayTo);
            return;
        }
        page?.Refresh();
        if (crewWorker.Page is { } workerPage) {
            if (workerPage.Current) workerPage.Refresh(); else CloseCrewWorker();
        }
    }

    /// <summary>Opens the closest Trading post on the given book's listing.</summary>
    internal void ShowSchematics(string book) {
        if (kit.World.Nearest(ThingKind.Signpost, kit.World.Player) is not Thing post) {
            kit.Notify($"Build a Trading post to order the {world.Data.Name(book)}.");
            return;
        }
        tools.Memory.SchematicToShow = book;
        tools.Memory.Hiring = false;
        tools.Memory.ClosedPriceSections.Remove("Schematics");
        Select(post);
    }

    /// <summary>Selects a building or resource and shows it.</summary>
    public void Select(Thing t) {
        if (t.Kind == ThingKind.Reinforced && !(Page == Page.Inspect && Selection.Thing == t.Id)) kit.Sounds.Play("open_steel_smelter", t.Pos);
        selection = Selection.Of(t);
        // A work order carries on: it waits for a click on a resource, whatever the panel shows meanwhile.
        if (Player.Mode.Placing != null && Player.Mode is not ClickMode.Dig) Player.Mode = new ClickMode.Normal();
        Open(Page.Inspect);
    }

    /// <summary>The hotbar, which also needs this panel, so the game sets it once both exist.</summary>
    public Hotbar Hotbar { get; set; } = null!;

    /// <summary>Opens a crate from the backpack as storage: a packed one by its number, or with 0 an empty one.</summary>
    public void OpenCrate(int crate) {
        if (tools.Memory.CarriedCrate != crate) Page = Page.None;
        tools.Memory.CarriedCrate = crate;
        Open(Page.Crate);
    }

    /// <summary>Opens the lantern or Fishing rod in the backpack without taking it in hand.</summary>
    public bool OpenCarriedItem(string item) {
        if (world.Backpack[item] == 0) return false;
        if (FishingRod.Is(item)) {
            if (tools.Memory.CarriedFishingRod != item) Page = Page.None;
            tools.Memory.CarriedFishingRod = item;
            Open(Page.FishingRod);
            return true;
        }
        int id = Lanterns.Id(item);
        if (id == 0) return false;
        if (tools.Memory.CarriedLantern != id) Page = Page.None;
        tools.Memory.CarriedLantern = id;
        Open(Page.Lantern);
        return true;
    }

    /// <summary>Opens the barrel in the given backpack cell.</summary>
    public void OpenBarrel(int slot) {
        if (tools.Memory.CarriedBarrelSlot != slot) Page = Page.None;
        tools.Memory.CarriedBarrelSlot = slot;
        Open(Page.Barrel);
    }

    /// <summary>Opens the page where a recipe is made, a station's or with none the crafting menu, with the recipe's group open.</summary>
    public void ShowRecipe(Thing? station, string recipe) {
        tools.Memory.ClosedGroups.Remove(world.Data.Recipes[recipe].Group);
        if (station != null) Select(station); else Open(Page.Craft);
    }

    /// <summary>Opens the inspection page for the underground pipe at this tile.</summary>
    public void SelectPipe(Vector2I tile) { selection = Selection.OfPipe(tile); Open(Page.Inspect); }

    /// <summary>Leaves a pipe's page when its layer is hidden.</summary>
    public void ClosePipe() {
        if (selection.Pipe == null) return;
        selection = default;
        if (Page == Page.Inspect) Close();
    }

    /// <summary>Selects a worker and shows them.</summary>
    public void Select(Worker w) { selection = Selection.Of(w); Open(Page.Inspect); }

    /// <summary>Whether this worker's page is open beside the crew overview.</summary>
    internal bool ShowsCrewWorker(Worker worker) => crewWorker.Page?.Subject == worker;

    /// <summary>Opens the worker page beside the crew overview, keeping the crew cards in place.</summary>
    public void SelectFromCrew(Worker worker) {
        if (ShowsCrewWorker(worker)) return;
        selection = default;
        Bag.Clear();
        crewWorker.Open(new WorkerPanel(tools, worker, crewWorker.Header));
    }

    /// <summary>Closes the worker page and gives the backpack drawer back to the crew overview.</summary>
    public bool CloseCrewWorker() {
        if (crewWorker.Page == null) return false;
        cursor.Release(); crewWorker.Clear(); Bag.Clear(); page?.FillBackpack();
        return true;
    }

    /// <summary>Opens a thing or worker the server made for this player, as soon as an update brings it.</summary>
    public void SelectWhenHere(int id) => awaited = id;

    /// <summary>Called every frame: opens what <see cref="SelectWhenHere"/> is waiting for once it is here.</summary>
    public void ShowAwaited() {
        if (awaited == 0) return;
        if (world.Find(awaited) is Thing t) { awaited = 0; Select(t); return; }
        foreach (var w in world.Workers) if (w.Id == awaited) { awaited = 0; Select(w); return; }
    }

    /// <summary>Marks a thing as selected without opening its page, as a right click on it does; a selected worker stays selected.</summary>
    public void Mark(Thing t) { if (Selection.Worker == 0) selection = Selection.Of(t); }

    /// <summary>Clears the selection if it is this thing, which has gone; true when it was.</summary>
    public bool Deselect(int id) {
        if (selection.Thing != id) return false;
        selection = default; return true;
    }

    /// <summary>The board beside the panel, for the price sign or the filter window; it hangs left of the panel.</summary>
    public VBoxContainer SideBoard(StyleBox look, float width) {
        board.AddThemeStyleboxOverride("panel", look);
        board.Visible = true; sheet.Visible = true; sheet.CustomMinimumSize = new Vector2(width, 0);
        return sheet;
    }

    /// <summary>Places the panel once the page and side board are built, so its frame fits their full size.</summary>
    public void PlaceForPage() {
        float boardSpace = board.Visible ? sheet.CustomMinimumSize.X + 56 : 0;
        // The board opens to the left of a panel moved near the left edge of the screen, so the panel makes room for it.
        if (board.Visible && ui.Size.X + LeftEdge - boardSpace is < 0 and float past) Shift(new Vector2(-past, 0));
        OffsetLeft = LeftEdge - boardSpace;
    }

    /// <summary>Hands over the board's long list, so <see cref="Fit"/> sizes its scroll area to the room left; without <paramref name="rest"/> the rest of the board is measured.</summary>
    /// <param name="hidesDrawer">Hides the backpack drawer while the list shows, so the board reaches down to the hotbar, for a list picked from by click.</param>
    /// <param name="revealRow">The row to bring into view once the sheet has its size. With no row, the sheet keeps its scroll offset.</param>
    public void ShowSheetRows(ScrollContainer scrollArea, Control rows, float? rest = null, bool hidesDrawer = false, Control? revealRow = null) {
        sheetScroll = scrollArea; sheetRows = rows; sheetRest = rest; sheetHidesDrawer = hidesDrawer;
        scrollArea.CustomMinimumSize = new Vector2(0, sheetPlace.Height);
        if (revealRow != null) RevealSheetRow(scrollArea, revealRow);
        else RestoreScroll(scrollArea, sheetPlace.Offset);
    }

    /// <summary>Shows the Tools window and gives the column a page fills it with.</summary>
    public VBoxContainer ShowTools(float width) {
        toolsShown = true; ToolsWindow.Content.CustomMinimumSize = new Vector2(width, 0);
        return ToolsWindow.Content;
    }

    /// <summary>Gives the page the Worker assignment window to fill and sets what its close button does.</summary>
    public WorkerWindow ShowWorkers(Action close) {
        Workers.Close = close;
        return Workers;
    }

    /// <summary>
    /// Hands over the page's own long list, such as a recipe board's, so <see cref="Fit"/> lets it scroll in the room the rest of the page leaves rather than push that out of view.
    /// A list handed over when the page draws again takes the height of the one before it at once, and its place once its rows have their size; it is hidden until then.
    /// </summary>
    public void ShowPageRows(ScrollContainer scrollArea, Control rows) {
        pageScroll = scrollArea; pageRows = rows;
        scrollArea.CustomMinimumSize = new Vector2(0, pageHeight);
        RestoreScroll(scrollArea, pageOffset);
        scrollArea.GetVScrollBar().ValueChanged += at => pageOffset = (int)at;
    }

    internal async void RestoreScroll(ScrollContainer scrollArea, int offset) {
        if (offset == 0) return;
        // Until its rows and the room around them have their size the list cannot scroll that far, so it stays out of sight
        // for those few frames rather than show from the top.
        scrollArea.Modulate = Colors.Transparent;
        var bar = scrollArea.GetVScrollBar();
        for (int frame = 0; frame < RestoreFrames; frame++) {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(scrollArea)) return;
            if (bar.MaxValue - bar.Page >= offset) break;
        }
        scrollArea.ScrollVertical = offset; scrollArea.Modulate = Colors.White;
    }

    /// <summary>Waits for the sheet and the row to fit after both the panel and the scroll container lay them out.</summary>
    private async void RevealSheetRow(ScrollContainer sheet, Control row) {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        for (int frame = 0; frame < RestoreFrames; frame++) {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (!IsInstanceValid(sheet) || !IsInstanceValid(row) || !row.IsVisibleInTree()) return;
            var shown = sheet.GetGlobalRect();
            var target = row.GetGlobalRect();
            if (target.Size.Y > 0 && target.Position.Y >= shown.Position.Y && target.End.Y <= shown.End.Y) return;
            sheet.EnsureControlVisible(row);
        }
    }

    /// <summary>The most frames a list waits for its size before scrolling to a row or a kept offset.</summary>
    private const int RestoreFrames = 10;

    /// <summary>Sizes the panel's scroll area to what it shows, up to the room between the clock and the hotbar.</summary>
    public void Fit() {
        if (!Visible) return;
        ToolsWindow.Visible = toolsShown;
        Workers.Fit();
        Details.Fit();
        if (toolsShown) {
            ToolsWindow.Fit();
            // Left of the panel, or right of it where the panel stands too near the screen's left edge for it unrolled, so it keeps its side while it unrolls.
            bool fitsLeft = Position.X - ToolsWindow.UnrolledWidth - ToolsGap >= 0;
            // Its top is level with the page's under the title, but no lower than keeps it clear of the hotbar.
            float top = Math.Max(0, Math.Min(Position.Y + scroll.GlobalPosition.Y - GlobalPosition.Y, ui.Size.Y - BackpackDrawer.Bottom - ToolsWindow.Size.Y));
            var at = new Vector2(fitsLeft ? Position.X - ToolsWindow.Size.X - ToolsGap : Position.X + Size.X + ToolsGap, top);
            if (ToolsWindow.Position != at) ToolsWindow.Position = at;
        }
        if (crewWorker.Visible) {
            float pastLeft = crewWorker.GetCombinedMinimumSize().X + CrewWorkerWindow.Gap - Position.X;
            if (pastLeft > 0) Shift(new Vector2(pastLeft, 0));
        }
        float room = Math.Max(160, ui.Size.Y - Position.Y - 120);
        if (crewWorker.Visible) crewWorker.Fit(GlobalPosition, room);
        if (pageScroll != null) {
            float rest = inset.GetCombinedMinimumSize().Y - pageScroll.CustomMinimumSize.Y, all = pageRows!.GetCombinedMinimumSize().Y;
            pageHeight = Math.Max(Math.Min(MinPageRows, all), Math.Min(all, room - rest));
            if (Math.Abs(pageScroll.CustomMinimumSize.Y - pageHeight) > .5f) pageScroll.CustomMinimumSize = new Vector2(0, pageHeight);
        }
        float want = Math.Min(inset.GetCombinedMinimumSize().Y, room);
        bool listHidesDrawer = sheet.Visible && sheetScroll != null && sheetHidesDrawer;
        if (!listHidesDrawer) listGaveWay = false;
        Bag.Crowded = listHidesDrawer && !listGaveWay;
        if (sheet.Visible && sheetScroll != null) {
            // The board reaches further left than the panel, over the backpack drawer, so it stops above the drawer.
            float clear = Bag.Visible && Bag.Position.Y > Position.Y ? Bag.Position.Y - Position.Y - 40 : room;
            float rest = sheetRest ?? sheet.GetCombinedMinimumSize().Y - sheetScroll.CustomMinimumSize.Y + 60;
            float rows = Math.Max(60, Math.Min(sheetRows!.GetCombinedMinimumSize().Y, Math.Min(room, clear) - rest));
            if (Math.Abs(sheetScroll.CustomMinimumSize.Y - rows) > .5f) sheetScroll.CustomMinimumSize = new Vector2(0, rows);
        }
        // The panel's bottom offset stays at its top, so it hugs this minimum size as it grows and shrinks.
        if (Math.Abs(scroll.CustomMinimumSize.Y - want) >= .5f) scroll.CustomMinimumSize = new Vector2(0, want);
    }
}
