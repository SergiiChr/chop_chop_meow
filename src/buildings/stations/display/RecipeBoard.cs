using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Shortcut = ChopChopMeow.TooltipTemplate.Shortcut;

namespace ChopChopMeow;

/// <summary>
/// A list of recipe cards under a heading for each group of what they make, which closes and opens on a click.
/// Each card shows the product and its name, the picture faded while the backpack or the tool falls short; what it takes is in its popup.
/// By hand a click queues a batch. At a station a click shows the recipe's details bigger, and a double-click queues a batch and loads it from the backpack.
/// Shift queues 5 and Ctrl 10, at a station loading them too; a right-click takes as many waiting batches off.
/// At a station the card of the recipe it is on has a thin outline, and the one workers keep producing a thick one with their hard hat on top.
/// </summary>
/// <param name="station">Null when crafting by hand.</param>
/// <param name="openOn">A recipe whose group the board opens, for a page opening rather than drawing again.</param>
/// <param name="occupied">Shows that a station's slots are taken, when it cannot turn to the recipe queued; null by hand.</param>
/// <param name="service">The Weapon station’s service selection, read and changed by its card and the recipe cards.</param>
public partial class RecipeBoard(UiKit kit, LiveUpdates live, PageMemory memory, SidePanel panel, Action redraw, Thing? station, string? openOn, Action? occupied = null, (Func<bool> Selected, Action<bool> Select)? service = null) : VBoxContainer {
    private readonly World world = kit.World;

    /// <summary>How far the hard hat on the recipe workers keep producing stands out over the top of a card.</summary>
    private const int HatRise = 18;

    private const int ShiftBatches = 5, CtrlBatches = 10;

    /// <summary>How many batches a click queues or takes off: 10 with Ctrl, 5 with Shift, else 1.</summary>
    public static int Step => Input.IsKeyPressed(Key.Ctrl) ? CtrlBatches : Input.IsKeyPressed(Key.Shift) ? ShiftBatches : 1;

    internal static readonly Shortcut[] QueueShortcuts = [
        new("", "Undo 1", MouseButton.Right), Shortcut.Note($"Shift = X{ShiftBatches}"), Shortcut.Note($"Ctrl = X{CtrlBatches}"),
        ItemTooltip.RecipeMapShortcut
    ];

    private static readonly Shortcut[] handShortcuts = [new("", "Queue 1"), .. QueueShortcuts];
    private static readonly Shortcut[] stationShortcuts = [new("", "Show details"), new("Double", "Make 1"), .. QueueShortcuts];

    /// <summary>A station's first click opens details; the hand board queues a batch at once.</summary>
    internal static Shortcut[] Shortcuts(bool atStation) => atStation ? stationShortcuts : handShortcuts;

    /// <summary>What a recipe is called on its card: its product's name, or the recipe's own with a byproduct.</summary>
    public static string Title(World world, RecipeDef r) => r.Byproduct == null ? world.Data.Name(r.Output) : r.Name;

    /// <summary>Seconds a batch takes here with the tool at hand.</summary>
    private float Seconds(RecipeDef r) => r.Seconds / world.WorkRate(station?.Kind, world.ToolInUse(station, r));

    /// <summary>The groups' headings and cards in a list that scrolls once it outgrows the room the page leaves it.</summary>
    public override void _Ready() {
        var recipes = world.RecipesAt(station).ToList();
        if (openOn != null) memory.ClosedGroups.Remove(world.Data.Recipes[openOn].Group);
        var list = new ScrollContainer { Name = "recipe_list", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        // Room at the right for the scroll bar and the pills on the cards' corners.
        var room = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; room.AddThemeConstantOverride("margin_right", 12);
        var groups = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; groups.AddThemeConstantOverride("separation", 6);
        AddChild(list); list.AddChild(room); room.AddChild(groups);
        panel.ShowPageRows(list, room);
        if (service is { } choice) groups.AddChild(CardRow(ServiceCard(choice.Selected, choice.Select)));
        foreach (var group in Enum.GetValues<RecipeGroup>()) {
            var ids = recipes.Where(id => world.Data.Recipes[id].Group == group).ToList();
            if (ids.Count == 0) continue;
            bool open = !memory.ClosedGroups.Contains(group);
            groups.AddChild(Heading(group, ids, open));
            if (!open) continue;
            // Two cards a row; an odd last card keeps its half beside an empty one.
            var cards = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; cards.AddThemeConstantOverride("separation", station != null ? 12 : 8);
            groups.AddChild(cards);
            for (int i = 0; i < ids.Count; i += 2) cards.AddChild(CardRow(Card(ids[i]), i + 1 < ids.Count ? Card(ids[i + 1]) : null));
        }
    }

    /// <summary>A group's heading: an arrow, its name and how many recipes it holds; a closed one that hides the recipe workers keep making wears their hard hat.</summary>
    private Button Heading(RecipeGroup group, List<string> ids, bool open) {
        var heading = kit.Button("", () => { if (!memory.ClosedGroups.Remove(group)) memory.ClosedGroups.Add(group); redraw(); });
        heading.Name = $"group_{group}"; heading.TooltipText = open ? "Click to close this group" : "Click to open this group";
        Style.Skin(heading, Style.None, Style.None);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }; row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); row.AddThemeConstantOverride("separation", 8);
        heading.AddChild(row);
        var chevron = Style.Glyph(Style.DisclosureGlyph(open), 14, Style.Beige);
        chevron.SizeFlagsVertical = SizeFlags.ShrinkCenter; chevron.MouseFilter = MouseFilterEnum.Ignore; row.AddChild(chevron);
        row.AddChild(Style.Text(group.ToString(), 15, Style.Beige, Style.Head));
        var count = Style.Pill(ids.Count.ToString(), Style.CountPill, Style.Beige, 11); count.SizeFlagsVertical = SizeFlags.ShrinkCenter; row.AddChild(count);
        if (!open && station != null && ids.Contains(station.Keep)) {
            var hat = Style.Icon(Icons.Of("hardhat"), 22); hat.Name = "kept"; hat.SizeFlagsVertical = SizeFlags.ShrinkCenter; row.AddChild(hat);
        }
        row.AddChild(new ColorRect { Color = new Color(Style.Beige, .3f), CustomMinimumSize = new Vector2(0, 2), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        return heading;
    }

    /// <summary>Lines up one or two cards, keeping an unpaired card the same width.</summary>
    private static HBoxContainer CardRow(ItemSlot left, ItemSlot? right = null) {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 8);
        row.AddChild(left);
        row.AddChild((Control?)right ?? new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        return row;
    }

    /// <summary>The station's service card uses the same face and selection rim as a recipe card.</summary>
    private ItemSlot ServiceCard(Func<bool> selected, Action<bool> select) {
        var (cell, _, _) = CardFace("service_weapon", "Service a weapon", Icons.Of(Shotguns.Item), 1);
        TooltipTemplate.Set(cell, "Service a weapon", shortcuts: [new("", "Show Service input and output")]);
        live.Watch(selected, on => Style.Skin(cell, on ? Style.PlateSelected : Style.PlateNormal, on ? Style.PlateSelected : Style.PlateHover));
        cell.Pressed += () => select(true);
        return cell;
    }

    /// <summary>The face shared by recipe and service cards, with an icon, an optional count and the name.</summary>
    private static (ItemSlot Cell, TextureRect Icon, HBoxContainer Face) CardFace(string id, string title, Texture2D? icon, int amount) {
        const int MinHeight = 64, Inset = 8;
        var (cell, _) = ItemSlot.Create(id);
        cell.CustomMinimumSize = new Vector2(0, MinHeight); cell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var padding = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        padding.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        padding.AddThemeConstantOverride("margin_left", Inset); padding.AddThemeConstantOverride("margin_right", Inset);
        padding.AddThemeConstantOverride("margin_top", Inset); padding.AddThemeConstantOverride("margin_bottom", Inset);
        cell.AddChild(padding);
        // The button does not take its children's size on its own, so leave room for every line they wrap onto.
        padding.MinimumSizeChanged += () => cell.CustomMinimumSize = new Vector2(0, Math.Max(MinHeight, padding.GetCombinedMinimumSize().Y));
        var face = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        face.AddThemeConstantOverride("separation", 8); padding.AddChild(face);
        var product = Style.Icon(icon, 42); product.Name = "product"; product.SizeFlagsVertical = SizeFlags.ShrinkCenter; face.AddChild(product);
        if (amount > 1) product.AddChild(Style.Corner(Style.Pill($"×{amount}", Style.BeigePill, Style.Ink, 11), 1, 1, 5));
        var name = Style.Text(title, 13, Style.Ink, wrap: true);
        name.Name = "recipe_name"; name.SizeFlagsHorizontal = SizeFlags.ExpandFill; name.SizeFlagsVertical = SizeFlags.ShrinkCenter; face.AddChild(name);
        return (cell, product, face);
    }

    /// <summary>A recipe card with what it makes and the queued count in the upper corner.</summary>
    private ItemSlot Card(string id) {
        var r = world.Data.Recipes[id];
        var (cell, product, face) = CardFace($"craft_{id}", Title(world, r), Icons.Of(r.Output), r.Amount);
        kit.LinkRecipeMap(cell, () => r.Output);
        if (r.Byproduct is { } extra) {
            var byproduct = Style.Icon(Icons.Of(extra.Item), 28);
            byproduct.Name = "byproduct";
            byproduct.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            byproduct.AddChild(Style.Corner(Style.Pill($"×{extra.Count}", Style.BeigePill, Style.Ink, 10), 1, 1, 2));
            face.AddChild(byproduct);
        }
        // What a batch takes and the tool it lacks are in the popup; the picture fades while the recipe cannot be made from the backpack now.
        live.Watch(() => world.HasToolFor(station, r) && (station != null ? world.CarriesBatch(r.Inputs) : world.CanCraft(id)),
            ready => product.Modulate = ready ? Colors.White : Style.Faded);
        var queued = ItemSlot.CountBadge(1, 0); queued.Name = "queued"; cell.AddChild(queued);
        live.Watch(() => world.Waiting(station, id), waiting => queued.Text = waiting > 0 ? waiting.ToString() : "");
        if (station != null) {
            // The recipe workers keep producing has a thick outline with a hard hat on top; the recipe the station is on has a thinner outline of its own.
            var hat = Style.Corner(Style.Icon(Icons.Of("hardhat"), 34), .5f, 0, HatRise); hat.Name = "kept"; cell.AddChild(hat);
            live.Watch(() => (Kept: station.Keep == id, On: service?.Selected() != true && world.Selected(station) == id), state => {
                var plate = state.Kept ? Style.PlateKept : state.On ? Style.PlateSelected : Style.PlateNormal;
                Style.Skin(cell, plate, state.Kept || state.On ? plate : Style.PlateHover);
                hat.Visible = state.Kept;
            });
        } else Style.Skin(cell, Style.PlateNormal, Style.PlateHover);
        // A double-click is a press, a release and a second press: its second release presses the card again, which does nothing more.
        // At a station its first press opens its details like any click.
        bool doubled = false;
        cell.Pressed += () => {
            if (doubled) { doubled = false; return; }
            service?.Select(false);
            int step = Step;
            if (station == null) kit.Run(() => world.Craft(id, step));
            else if (step > 1) Queue(step);
            else panel.Details.Open(new RecipePopup(world, station, r, Seconds(r), RecipeDetails.Zoom));
        };
        cell.DoubleClicked = () => {
            doubled = true;
            if (station == null) return;
            Queue(1);
            panel.Player.WalkToWork(station, id);
        };
        // The server answers a refusal, or a batch short of items or fuel, with its reason; the slots shake at once.
        void Queue(int batches) {
            service?.Select(false);
            bool refused = world.SwitchBlock(station!, id) != null || world.BatchShort(station!, id) != null;
            kit.Run(() => world.QueueBatch(station!, id, batches));
            if (refused) occupied?.Invoke();
        }
        cell.RightClicked = () => kit.Run(() => { if (station != null) world.Unqueue(station, id, Step); else world.CancelCraft(id, Step); });
        var shortcuts = Shortcuts(station != null);
        string description = world.Data.DescriptionOf(r.Output);
        cell.Popup = () => new RecipePopup(world, station, r, Seconds(r));
        cell.CurrentTooltip = () => TooltipTemplate.PlainText(r.Name, RecipePopup.Quantity(r), description,
            DetailText(), shortcuts: shortcuts);
        cell.TooltipText = r.Name;
        string DetailText() => LiveText.Of(text => {
            text.Append("Requires: "); PageText.AppendNeeds(world, text, r.Inputs);
            if (r.Byproduct is { } extra) text.Append($"\nMakes: {r.Amount} {world.Data.Name(r.Output)}, {extra.Count} {world.Data.Name(extra.Item)}");
            if (r.Tool != "") {
                var tool = RecipePopup.Tool(world, station, r);
                text.Append($"\nTool: {world.Data.Name(tool.Item)}, {tool.State}");
                if (tool.Hint.Length != 0) text.Append('\n').Append(tool.Hint);
            }
            text.Append($"\nTime: {Seconds(r):0.#} s");
            var uses = world.Data.UsedFor(r.Output).ToList();
            if (uses.Count > 0) text.Append("\nUsed for: ").AppendJoin(", ", uses.Select(world.Data.Name));
        });
        return cell;
    }
}

/// <summary>
/// A recipe's hover popup: its name, its product's description, what it requires with the amount the backpack is short of, where its tool is, how long it takes,
/// what its product is used for and what clicks do.
/// A click on a station's card shows the same popup bigger, by <paramref name="zoom"/>.
/// </summary>
public partial class RecipePopup(World world, Thing? station, RecipeDef r, float seconds, float zoom = 1) : VBoxContainer {
    /// <summary>Most uses the popup pictures before it counts the rest.</summary>
    private const int MaxUses = 5;
    private const int ValueWidth = 250;
    private VBoxContainer details = null!;

    /// <summary>A size in pixels at the popup's zoom.</summary>
    private int Px(float size) => (int)Math.Round(size * zoom);

    public override void _Ready() {
        details = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        details.AddThemeConstantOverride("separation", Px(6));
        details.AddChild(TooltipTemplate.Requirements(world, r.Inputs, zoom: zoom));
        if (r.Byproduct is { } extra) {
            var makes = Line("Makes");
            makes.AddChild(Style.Icon(Icons.Of(r.Output), Px(26)));
            makes.AddChild(Style.Text($"{r.Amount} {world.Data.Name(r.Output)}", Px(14), Style.Rim));
            makes.AddChild(Style.Icon(Icons.Of(extra.Item), Px(26)));
            makes.AddChild(Style.Text($"{extra.Count} {world.Data.Name(extra.Item)}", Px(14), Style.Rim));
        }
        if (r.Tool != "") ToolLine();
        Line("Time").AddChild(Style.Text($"{seconds:0.#} s", Px(14), Style.Rim));
        var uses = world.Data.UsedFor(r.Output).ToList();
        if (uses.Count > 0) {
            var used = Line("Used for"); used.Name = "used_for";
            foreach (string use in uses.Take(MaxUses)) { var icon = Style.Icon(Icons.Of(use), Px(26)); icon.Name = $"use_{use}"; used.AddChild(icon); }
            used.AddChild(Style.Text(uses.Count == 1 ? world.Data.Name(uses[0]) : uses.Count > MaxUses ? $"and {uses.Count - MaxUses} more" : "", Px(14), Style.Rim));
        }
        details.AddChild(new HSeparator());
        TooltipTemplate.Fill(this, r.Name, Quantity(r), world.Data.DescriptionOf(r.Output), details, zoom: zoom,
            descriptionWidth: TooltipTemplate.DetailLabelWidth + TooltipTemplate.DetailGap + ValueWidth, shortcuts: RecipeBoard.Shortcuts(station != null));
    }

    internal static string Quantity(RecipeDef recipe) => recipe.Amount > 1 ? $"Makes {recipe.Amount} per batch" : "";

    /// <summary>A row with its name on the left and what it holds flowing beside it.</summary>
    private HFlowContainer Line(string name) {
        var value = new HFlowContainer { CustomMinimumSize = new Vector2(Px(ValueWidth), 0), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        value.AddThemeConstantOverride("h_separation", Px(6)); value.AddThemeConstantOverride("v_separation", Px(2));
        details.AddChild(TooltipTemplate.DetailRow(name, value, zoom));
        return value;
    }

    private void ToolLine() {
        var tool = Tool(world, station, r);
        var line = Line("Tool"); line.Name = "tool_line";
        line.AddChild(Style.Icon(Icons.Of(tool.Item), Px(26)));
        line.AddChild(Style.Text(world.Data.Name(tool.Item), Px(14), Style.Rim));
        var state = Style.Text(tool.State, Px(14), tool.Color);
        state.Name = "tool_state"; line.AddChild(state);
        if (tool.Hint.Length != 0) {
            var note = Style.Text(tool.Hint, Px(12), Style.Beige); note.Name = "tool_hint";
            note.CustomMinimumSize = new Vector2(Px(ValueWidth), 0); line.AddChild(note);
        }
    }

    /// <summary>Which tool fits the recipe, where it is, and any note about getting or slotting it.</summary>
    internal static (string Item, string State, Color Color, string Hint) Tool(World world, Thing? station, RecipeDef r) {
        string? fixedTool = station == null ? null : world.Data.FixedTool(station.Kind, r.Tool);
        string? slotted = station != null ? world.BenchTool(station, r) : null;
        string? carried = fixedTool == null ? world.BestTool(r) : world.Carried(fixedTool) > 0 ? fixedTool : null;
        string? ready = station != null ? slotted : carried;
        string shown = ready ?? carried ?? world.Data.PlainestTool(r.Tool, r.Tier, station?.Kind);
        string hint = ready != null ? "" : fixedTool != null ? $"Fit one {world.Lower(world.Data.Name(fixedTool))} in the {r.Tool} slot."
            : carried != null ? "Workers can't use it until it is slotted."
            : world.TooHardBlock(station, r) is string tooHard ? tooHard
            : world.Data.RecipeOf(shown) is { Hand: true, Tool: "" } making ? $"Make one by hand: {PageText.Cost(world, making.Inputs)}" : "";
        return ready != null ? (shown, "available", Style.Ready, hint)
            : carried != null ? (shown, "in your backpack", Style.Held, hint)
            : (shown, "not available", Style.Warn, hint);
    }
}

/// <summary>
/// What waits in the hand's queue, one slot per recipe in the order first queued; a right-click takes 1, 5 or 10 batches off.
/// The page draws it again when the queue's recipes change.
/// </summary>
public partial class QueueStrip(UiKit kit, LiveUpdates live) : HBoxContainer {
    public override void _Ready() {
        var world = kit.World;
        var queue = world.Crafting;
        Name = "queue";
        AddThemeConstantOverride("separation", 10);
        if (queue.Count == 0) return;
        AddChild(Style.Text("Next", 14, Style.Beige));
        foreach (var q in queue) {
            var r = kit.World.Data.Recipes[q.Recipe];
            var (cell, count) = ItemSlot.Create($"queued_{q.Recipe}", 44); cell.Icon = Icons.Of(r.Output);
            kit.LinkRecipeMap(cell, () => r.Output);
            cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
            string id = q.Recipe;
            // The server's answer brings a new list, so the count is read from the world each time.
            live.Watch(() => world.Waiting(null, id), n => {
                count.Text = n.ToString();
                (cell.TooltipText, cell.Popup) = TooltipTemplate.Create(r.Name, status: $"{n} waiting", shortcuts: RecipeBoard.QueueShortcuts);
            });
            cell.RightClicked = () => kit.Run(() => world.CancelCraft(id, RecipeBoard.Step));
            AddChild(cell);
        }
    }
}
