using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A row that keeps an item's tooltip when the pointer leaves its item icon for the rest of the row.</summary>
internal sealed partial class ItemTooltipRow : HBoxContainer {
    internal Func<Control>? Popup { get; set; }

    public override GodotObject? _MakeCustomTooltip(string forText) => Popup?.Invoke();
}
