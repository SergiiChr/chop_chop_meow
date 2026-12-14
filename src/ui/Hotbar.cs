using System;
using Godot;
using Shortcut = ChopChopMeow.TooltipTemplate.Shortcut;

namespace ChopChopMeow;

/// <summary>
/// The tool belt along the bottom: illustrated menu badges, then nine slots of saved item and plan references.
/// A click selects a slot, which puts its item in the player's hand; plans and crates go straight to placement.
/// </summary>
public partial class Hotbar : PanelContainer {
    private readonly UiKit kit;
    private readonly World world;
    private readonly SidePanel panel;
    private readonly HeldCursor cursor;

    private static readonly Shortcut[] PlanShortcuts = [new("", "Build"), ItemTooltip.RecipeMapShortcut];

    public System.Collections.Generic.List<ItemSlot> Buttons { get; } = new();
    /// <summary>The diary's badge, shown once the player has found part of the diary, with a dot while a day waits to be read.</summary>
    public Button DiaryBadge { get; }
    private readonly Button landOwnership;
    private readonly Panel unread;
    // Set by the first find taken here, so the badge that comes with it waits behind the day it opened and is stamped into the row as that closes.
    private bool stampDiary;
    /// <summary>Seconds the diary's badge takes to be stamped into the row.</summary>
    private const float StampSeconds = .45f;
    public System.Collections.Generic.List<Badge> Counts { get; } = new();

    public Hotbar(UiKit kit, SidePanel panel, HeldCursor cursor, Action openLandOwnership) {
        this.kit = kit; world = kit.World; this.panel = panel; this.cursor = cursor;
        AnchorLeft = .5f; AnchorRight = .5f; AnchorTop = 1; AnchorBottom = 1; OffsetTop = -14; OffsetBottom = -14; GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Begin;
        AddThemeStyleboxOverride("panel", Style.Plate);
        var slots = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; slots.AddThemeConstantOverride("separation", 10); AddChild(slots);
        slots.AddChild(MenuIcon("build", "build", "Build", () => panel.Open(Page.Build), new Color("4c4438"), "B"));
        slots.AddChild(MenuIcon("bag", "backpack", "Backpack", () => panel.Open(Page.Backpack), new Color("414a3b"), "Tab"));
        slots.AddChild(MenuIcon("craft", "crafting", "Crafting", () => panel.Open(Page.Craft), new Color("3d4c51"), "C"));
        slots.AddChild(MenuIcon("map", "recipe_map", "Recipe map", () => panel.Map.Open(), new Color("4d4a3e")));
        slots.AddChild(MenuIcon("crew", "crew", "Crew", () => panel.Open(Page.Crew), new Color("414b4d"), "H"));
        // The diary's badge waits for the player's first find.
        DiaryBadge = MenuIcon("diary", "diary", "Diary", () => panel.Open(Page.Diary), new Color("51454b"));
        DiaryBadge.Visible = false;
        unread = Style.Corner(new Panel { Name = "unread", MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(16, 16) }, 1, 0, 2);
        unread.AddThemeStyleboxOverride("panel", Style.Flat(Style.Brick, 8, 0, Style.Rim, 2));
        DiaryBadge.AddChild(unread);
        slots.AddChild(DiaryBadge);
        landOwnership = MenuIcon("land_ownership", "land_ownership", LandOwnershipMap.Title, openLandOwnership, new Color("545440"));
        slots.AddChild(landOwnership);
        var divider = new ColorRect { Color = new Color(Style.Beige, .6f), CustomMinimumSize = new Vector2(3, 46), SizeFlagsVertical = SizeFlags.ShrinkCenter }; slots.AddChild(divider);
        for (int i = 0; i < 9; i++) slots.AddChild(HotbarButton(i));
    }

    /// <summary>
    /// Stamps the diary's badge into the row once the find just taken shows in the world and the day it opened is closed again, if it is the player's first,
    /// so the stamp shows them where the diary is kept.
    /// </summary>
    public void StampDiaryOnFirstFind() => stampDiary = !DiaryBadge.Visible;

    /// <summary>Brings the diary's badge down into the row like a stamp: large, tilted and faint, then hard and flat in its place with a small bounce.</summary>
    private void Stamp() {
        DiaryBadge.PivotOffset = DiaryBadge.CustomMinimumSize / 2;
        DiaryBadge.Modulate = new Color(1, 1, 1, 0);
        // The row lays its badges out again as this one shows, which sets its size and tilt back, so each step starts from its own value.
        var tween = DiaryBadge.CreateTween().SetParallel();
        tween.TweenProperty(DiaryBadge, "scale", Vector2.One, StampSeconds).From(Vector2.One * 2.4f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(DiaryBadge, "rotation_degrees", 0f, StampSeconds).From(-14f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(DiaryBadge, "modulate:a", 1f, StampSeconds * .4f).From(0f);
    }

    /// <summary>A matte badge with a colored illustration and a key cap when it has a shortcut.</summary>
    private Button MenuIcon(string id, string art, string tooltip, Action action, Color color, string? key = null) {
        var button = kit.Button("", action);
        button.Name = id; button.TooltipText = key == null ? tooltip : $"{tooltip} · {key}";
        button.Icon = Icons.Of($"menu_{art}");
        button.ExpandIcon = true; button.IconAlignment = HorizontalAlignment.Center; button.VerticalIconAlignment = VerticalAlignment.Center;
        button.CustomMinimumSize = new Vector2(56, 56); button.AddThemeConstantOverride("icon_max_width", 46);
        button.AddThemeColorOverride("icon_normal_color", Colors.White);
        button.AddThemeColorOverride("icon_hover_color", Colors.White);
        button.AddThemeColorOverride("icon_pressed_color", Colors.White);
        button.AddThemeColorOverride("icon_hover_pressed_color", Colors.White);
        button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        const int corner = 13;
        const float rimLift = 28f / 255;
        var rim = new Color(color.R + rimLift, color.G + rimLift, color.B + rimLift);
        var normal = Style.Flat(color, corner, 0, rim, 1);
        var hover = Style.Flat(color.Lightened(.1f), corner, 0, rim.Lightened(.14f), 1);
        Style.Skin(button, normal, hover);
        if (key != null) button.AddChild(Style.Corner(Style.Pill(key, Style.KeyPill, Style.Line, 10), 1, 1, 8));
        return button;
    }

    /// <summary>
    /// A hotbar slot: a left click selects it, a right click or double left click uses it, and Ctrl or Shift stores its item in the building open.
    /// An item or building plan put on it from the cursor assigns that reference, and the stack goes back where it was.
    /// </summary>
    private ItemSlot HotbarButton(int slot) {
        var button = new ItemSlot { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
        button.Controls = new SlotInput(cursor) {
            Takes = held => held.Item is string id && (world.Data.HasItem(id) || world.Data.IsBuilding(id)),
            // A held stack binds itself to the slot (World.BindHeld); a plan is only named there.
            Put = (held, _) => {
                if (held.Stack is HeldStack stack) world.FromHeldStack(() => world.SetHotbar(slot, stack.Item));
                else world.SetHotbar(slot, held.Plan!);
                kit.Sounds.Play("putting_items_on_hotbar");
                kit.Refresh();
                held.Release();
            },
            Click = () => Select(slot),
            Use = () => Use(slot),
            Batch = () => Store(slot),
            RightClick = () => {
                string id = world.HotbarItem(slot);
                if (id == World.TorchItem && world.TorchLit) Select(slot);
                else if (!panel.OpenLantern(id)) Use(slot);
            },
        };
        kit.LinkRecipeMap(button, () => world.HotbarItem(slot));
        button.CustomMinimumSize = new Vector2(56, 56);
        Style.Skin(button, Style.SlotNormal, Style.SlotHover, Style.SlotPressed);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        button.Text = "";
        button.ExpandIcon = true;
        button.AddThemeConstantOverride("icon_max_width", 40);
        button.IconAlignment = HorizontalAlignment.Center;
        button.VerticalIconAlignment = VerticalAlignment.Center;
        button.TooltipText = $"Hotbar slot {slot + 1}";
        var number = new Label {
            Text = (slot + 1).ToString(),
            MouseFilter = MouseFilterEnum.Ignore,
            AnchorRight = 1,
            AnchorBottom = 1,
            OffsetLeft = 6,
            OffsetTop = 3,
            OffsetRight = -38,
            OffsetBottom = -38
        };
        number.AddThemeFontOverride("font", Style.Bold); number.AddThemeFontSizeOverride("font_size", 10);
        number.AddThemeColorOverride("font_color", Style.Tan);
        button.AddChild(number);
        // The count sits on a pill at the slot's corner, as on every other slot.
        var count = ItemSlot.CountBadge();
        button.AddChild(count);
        Counts.Add(count);
        Buttons.Add(button);
        return button;
    }

    // What each slot shows, so a slot is redrawn only when its item, count or selection changes: redrawing builds text and styles.
    private readonly (string Id, int Count, bool Active, int Life, int Bugs, int PackedCount, bool Damaged, bool TorchLit, string? Liquid)?[] shownSlots = new (string, int, bool, int, int, int, bool, bool, string?)?[9];
    public void Refresh() {
        var me = world.Me;
        bool badgeShown = Diary.Started(me) && !(stampDiary && panel.ReadingSheet.Visible);
        if (badgeShown != DiaryBadge.Visible) {
            DiaryBadge.Visible = badgeShown;
            if (badgeShown && stampDiary) Stamp();
        }
        if (badgeShown) stampDiary = false;
        landOwnership.Visible = world.LandClaims.MapRevealed;
        bool waiting = Diary.AnyUnread(me);
        if (unread.Visible != waiting) unread.Visible = waiting;
        for (int slot = 0; slot < Buttons.Count; slot++) {
            var button = Buttons[slot];
            string id = world.HotbarItem(slot);
            int count = world.HotbarCount(slot);
            bool active = world.InHand == "" && world.ActiveHotbar == slot;
            int life = id == Firebugs.Item && count > 0 ? world.Firebugs.AverageMinutes(world.S.Backpack, world.HotbarStack(slot)) : -1;
            bool lantern = Lanterns.IsItem(id);
            var unit = world.S.Backpack.Object(id);
            int bugs = count > 0 && lantern ? Lanterns.BugCount(unit) : -1;
            var shown = (id, count, active, life, bugs, Shotguns.Is(id) ? Shotguns.Loaded(unit) : unit?.Contents?.Count ?? 0, Shotguns.Damaged(unit), id == World.TorchItem && world.TorchLit, Vessels.LiquidIn(unit));
            if (shownSlots[slot] == shown) continue;
            shownSlots[slot] = shown;
            button.Controls!.SetItem(world.Data, id);
            bool building = world.Data.TryBuilding(id, out var kind);
            var badge = Counts[slot];
            if (building || count == 0) badge.SetCount("");
            else if (count == 1 && Barrel.Is(id)) badge.SetCount($"{Vessels.LitersIn(unit)}/{Barrel.Capacity} L");
            else if (count == 1 && world.Data.VesselOf(id) is VesselDef vessel)
                badge.SetCount($"{Vessels.LitersIn(unit)}/{vessel.Capacity}");
            else if (count == 1 && Shotguns.Is(id)) badge.SetCount(Shotguns.Badge(unit));
            else badge.SetStack(count, bugs);
            button.Icon = string.IsNullOrEmpty(id) ? null : Icons.Of(Vessels.LookOf(world.Data, id, unit));
            button.Disabled = !building && (string.IsNullOrEmpty(id) || count == 0);
            button.Popup = null;
            button.CurrentTooltip = null;
            if (id.Length == 0) button.TooltipText = $"Hotbar slot {slot + 1} · empty · put an item or plan here";
            else if (building) PlansPanel.SetPlanTooltip(button, world, kind, PlanShortcuts);
            else {
                string status = life < 0 ? "" : PageText.FirebugLife(life);
                ItemTooltip.Set(button, world, id, unit, status,
                    shortcuts: count == 0 ? ItemTooltip.RecipeMapOnly : ItemShortcuts(id, unit));
            }
            // The selected slot gets an orange rim.
            button.AddThemeStyleboxOverride("normal", active ? Style.SlotWanted : Style.SlotNormal);
            button.AddThemeStyleboxOverride("disabled", active ? Style.SlotWanted : Style.SlotNormal);
        }
    }

    /// <summary>Names the selection and direct actions that the slot's three mouse bindings perform.</summary>
    private Shortcut[] ItemShortcuts(string id, Item? unit) {
        string select = id is "crate" or Explosives.Item || Barrel.Is(id) ? "Place"
            : world.Data.ItemDefinition(id) is { Tool: not "" } ? "Equip" : "Select";
        string? doublePress = id == World.TorchItem ? world.TorchLit ? "Stow" : "Light"
            : CarriedUseLabel(id, unit) ?? (UsesConsume(id, unit) ? null : select);
        string? right = Lanterns.IsItem(id) ? LanternPanel.OpenForRefill : id == World.TorchItem && world.TorchLit ? select : doublePress;
        if (right == null || doublePress == null) return [new("", select), ItemTooltip.RecipeMapShortcut];
        return [new("", select), new("", right, MouseButton.Right), new("Double", doublePress), ItemTooltip.RecipeMapShortcut];
    }

    /// <summary>The direct use shared by the backpack and hotbar, or no action if the item cannot be used this way.</summary>
    internal string? CarriedUseLabel(string id, Item? unit) {
        if (UsesConsume(id, unit)) {
            if (Water.IsBottle(id) || Bucket.Is(id))
                return Vessels.LiquidIn(unit) is string liquid ? world.Data.VesselOf(id, liquid) switch {
                    { Hunger: > 0 } => "Eat",
                    { Thirst: > 0 } => "Drink",
                    _ => null
                } : null;
            return world.Data.ItemDefinition(id) switch { { Hunger: > 0 } => "Eat", { Thirst: > 0 } => "Drink", _ => null };
        }
        if (id == World.TorchItem) return "Light or stow";
        if (Lanterns.IsItem(id)) return "Hold the lantern";
        return World.IsCrate(id) || Barrel.Is(id) ? "Open" : null;
    }

    // Raw food and empty bottles go through Consume to explain why nothing was eaten or drunk.
    private bool UsesConsume(string id, Item? unit) => Water.IsBottle(id) || Bucket.Is(id) && Vessels.LitersIn(unit) > 0 || world.Data.IsConsumable(id);

    /// <summary>The item selected: the tool in hand, or else the item on the selected hotbar slot; null for none.</summary>
    public string? ActiveItem() {
        string id = world.InHand != "" ? world.InHand : world.HotbarItem(world.ActiveHotbar);
        return world.Data.HasItem(id) ? id : null;
    }

    /// <summary>The backpack cell the item selected is used from: the stack bound to the selected hotbar slot, or -1 for the tool in hand or a slot bound to none.</summary>
    public int ActiveStack() => world.InHand != "" ? -1 : world.HotbarStack(world.ActiveHotbar);

    /// <summary>Runs an action with the stack bound to a hotbar slot first in line to leave the backpack, so it is that stack the action uses.</summary>
    public void FromStack(int stack, Action action) {
        var bag = world.S.Backpack; int first = bag.PreferredSlot;
        bag.PreferredSlot = stack;
        try { action(); } finally { bag.PreferredSlot = first; }
    }

    /// <summary>
    /// A Ctrl- or Shift-click on a slot: with a building's page open, its item moves there as one in the backpack drawer does.
    /// Shift moves the slot's own stack and Ctrl all of the item, its stack too; otherwise it selects the slot.
    /// </summary>
    private void Store(int slot) {
        string id = world.HotbarItem(slot);
        if (panel.Visible && panel.Bag.Store is Action<string> store && world.HotbarCount(slot) > 0) { kit.Run(() => FromStack(world.HotbarStack(slot), () => store(id))); return; }
        Select(slot);
    }

    /// <summary>Uses the slot's stack or selects the slot when its item has no direct use.</summary>
    private void Use(int slot) {
        string id = world.HotbarItem(slot);
        if (world.HotbarCount(slot) == 0 || !UseItem(id, world.HotbarStack(slot))) Select(slot);
    }

    /// <summary>
    /// Uses a carried item as a double click does, here or in the backpack: eats or drinks it, lights or stows a torch, or opens a container.
    /// The item comes from backpack cell <paramref name="stack"/>, or with -1 from the cell already first in line.
    /// </summary>
    public bool UseItem(string id, int stack = -1) {
        // An empty bucket has nothing to drink, so it is taken in hand.
        if (UsesConsume(id, world.S.Backpack.Object(id))) kit.Run(() => { if (stack >= 0) FromStack(stack, () => world.Consume(id)); else world.Consume(id); });
        else if (id == World.TorchItem) {
            if (world.TorchLit) kit.Run(world.StowTorch);
            else kit.Run(() => world.UseTorch(Vector2.Zero));
        } else if (Lanterns.IsItem(id)) {
            panel.Player.Mode = new ClickMode.Normal();
            world.Lanterns.ToggleInHand(Lanterns.Id(id)); panel.Close(); kit.Refresh();
        } else if (World.IsCrate(id)) panel.OpenCrate(World.PackedId(id));
        else if (Barrel.Is(id)) panel.OpenBarrel(stack >= 0 ? stack : world.S.Backpack.PreferredSlot);
        else return false;
        return true;
    }

    /// <summary>Selects a carried tool: the hotbar slot that holds it, or else the tool in hand with no slot selected.</summary>
    public void SelectTool(string tool) {
        for (int slot = 0; slot < 9; slot++) if (world.HotbarItem(slot) == tool) { Select(slot); return; }
        panel.Player.Mode = new ClickMode.Normal();
        world.SelectInHand(tool);
        if (world.InHand == tool && world.ToolKind(tool) == GroundHoles.Tool) SelectDigging();
        kit.Refresh();
    }

    /// <summary>Selects a hotbar slot, putting building plans and containers into placement or another item into the player's hand.</summary>
    public void Select(int slot) {
        slot = Math.Clamp(slot, 0, 8);
        world.SelectHotbar(slot);
        string id = world.HotbarItem(slot);
        panel.Player.Mode = new ClickMode.Normal();
        if (string.IsNullOrEmpty(id)) kit.Notify($"Hotbar slot {slot + 1} is empty. Assign it from Inventory.");
        else if (world.Data.TryBuilding(id, out var kind)) { panel.Player.Mode = new ClickMode.Build(kind); panel.Close(); } else if (id is "crate" or Explosives.Item) panel.Player.PlaceContainer(id);
        else if (Barrel.Is(id) && world.HotbarStack(slot) is int barrelSlot and >= 0) panel.Player.PlaceContainer(id, barrelSlot);
        else if (world.ToolKind(id) == GroundHoles.Tool && world.HotbarCount(slot) > 0) SelectDigging();
        kit.Refresh();
    }

    private void SelectDigging() {
        panel.Player.SelectDigging();
        panel.Close();
    }

    /// <summary>The selected carried weapon, if there is one.</summary>
    public string? ActiveWeapon() =>
        ActiveItem() is string item && world.Backpack[item] > 0 && world.IsWeapon(item) ? item : null;

    /// <summary>Eats or drinks the item selected on the hotbar, and says whether it was food or drink.</summary>
    public bool TakeSelected() {
        if (ActiveItem() is not string id || !Water.IsBottle(id) && !world.Data.IsConsumable(id)) return false;
        FromStack(ActiveStack(), () => world.Consume(id));
        return true;
    }
}
