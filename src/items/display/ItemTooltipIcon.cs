using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A passive icon that can show the same item tooltip as an interactive slot.</summary>
public sealed partial class ItemTooltipIcon : TextureRect {
    internal Func<Control>? Popup { get; set; }

    public ItemTooltipIcon(Texture2D? texture, float size) {
        Texture = texture;
        CustomMinimumSize = new Vector2(size, size);
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.KeepAspectCentered;
        MouseFilter = MouseFilterEnum.Pass;
    }

    public override GodotObject? _MakeCustomTooltip(string forText) => Popup?.Invoke();
}
