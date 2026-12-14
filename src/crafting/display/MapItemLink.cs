using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// An item link that keeps its name and icon hidden until the settlement discovers it, and greys them until someone
/// makes it.
/// </summary>
internal partial class MapItemLink(World world, string item, string hint = "", string? role = null) : ItemSlot {
    public const string QuestionMark = "?";
    private static readonly Color NotMadeTint = new(.78f, .78f, .78f, .75f);
    // Every look a chip's icon takes, so a chip not made yet stays grey while hovered or pressed.
    private static readonly StringName[] IconColors = [
        IconNormal, "icon_hover_color", "icon_pressed_color", "icon_hover_pressed_color", "icon_focus_color",
    ];
    public MapState State { get; private set; } = world.MapDiscovery.Of(item);
    public bool Shown => State != MapState.Undiscovered;
    /// <summary>The tint for the link's picture, which greys it until someone makes the item.</summary>
    public Color Tint => State == MapState.NotMade ? NotMadeTint : Colors.White;
    public Action<string, Texture2D?>? PresentIdentity { get; set; }
    /// <summary>Raised once, when the name and icon first show.</summary>
    public event Action? Discovered;
    /// <summary>Raised whenever the state changes.</summary>
    public event Action? Changed;

    public override void _Ready() => ShowIdentity();

    public override void _Process(double delta) {
        var state = world.MapDiscovery.Of(item);
        if (state == State) return;
        bool discovered = !Shown;
        State = state;
        ShowIdentity();
        if (discovered) Discovered?.Invoke();
        Changed?.Invoke();
    }

    private void ShowIdentity() {
        SetProcess(State != MapState.Made);
        string name = Shown ? world.Data.NameOnMap(item) : QuestionMark;
        string iconItem = !world.Data.Castings.ContainsKey(item) && world.Data.Sources.TryGetValue(item, out var source) && source.MapName != null ? source.From[0] : item;
        var icon = Shown ? Icons.Of(iconItem) : null;
        if (Shown) {
            string controls = hint.Length == 0 ? RecipeMap.ItemTreeHint : $"{hint}\n{RecipeMap.ItemTreeHint}";
            ItemTooltip.SetPreview(this, world.Data, item, status: role ?? "", controls: controls, title: name);
        } else TooltipTemplate.Set(this, QuestionMark, status: role ?? "", controls: hint);
        if (PresentIdentity is { } present) {
            present(name, icon);
        } else {
            Text = Shown ? "" : QuestionMark;
            Icon = icon;
            foreach (var look in IconColors) AddThemeColorOverride(look, Tint);
        }
    }
}
