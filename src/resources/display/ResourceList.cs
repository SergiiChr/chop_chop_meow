using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The choices of a work order, beside the worker's page with its bottom level with the Gather… button: Pick manually,
/// then one choice for each gather job, whether or not the worker knows a spot for it.
/// </summary>
public partial class ResourceList : PanelContainer {
    /// <summary>The name of the worker page's button that opens this list, which the list lines up with.</summary>
    internal const string GatherButton = "gather_order";
    private const float Gap = 10;
    private readonly PlayerControl player;
    private readonly SidePanel panel;

    public ResourceList(UiKit kit, PlayerControl player, SidePanel panel) {
        this.player = player; this.panel = panel;
        Name = "resource_list"; Visible = false;
        AddThemeStyleboxOverride("panel", Style.Plate);
        var choices = new GridContainer { Columns = 2 };
        choices.AddThemeConstantOverride("h_separation", 5);
        choices.AddThemeConstantOverride("v_separation", 5);
        AddChild(choices);
        choices.AddChild(Choice(kit, "Pick manually", null, "gather_manual", PickManually));
        var kinds = GatherRules.WorkOrderKinds.ToArray();
        Array.Sort(kinds, (a, b) => StringComparer.Ordinal.Compare(ResourceName(kit.World, a), ResourceName(kit.World, b)));
        foreach (var kind in kinds)
            choices.AddChild(Choice(kit, ResourceName(kit.World, kind), Icons.Of(ResourceItem(kind)), $"gather_{kind.Id()}", () => player.AssignGather(kind)));
    }

    private static Button Choice(UiKit kit, string text, Texture2D? icon, string name, Action action) {
        var button = kit.Button(text, action);
        button.Name = name;
        button.CustomMinimumSize = new Vector2(120, 34);
        button.Alignment = HorizontalAlignment.Left;
        button.Icon = icon;
        button.ExpandIcon = true;
        button.AddThemeConstantOverride("icon_max_width", 22);
        button.AddThemeFontSizeOverride("font_size", 14);
        Style.Skin(button, Style.PlateNormal, Style.PlateHover, Style.PlateSelected);
        Style.InkText(button);
        return button;
    }

    private static string ResourceName(World world, ThingKind kind) => kind == ThingKind.Bush ? "Bushes" : world.Data.Name(ResourceItem(kind));
    private static string ResourceItem(ThingKind kind) => kind == ThingKind.Water ? Water.Liquid : World.ResourceItem(kind);

    /// <summary>Closes the list and the page so the next click, or in first person the centre dot, picks the resource.</summary>
    private void PickManually() {
        if (player.Mode is ClickMode.Assign assign) player.Mode = assign with { ResourceListOpen = false };
        panel.Close();
    }

    /// <summary>Shows the list while a work order waits on it, beside the Gather… button; the order ends if the page goes.</summary>
    public void Refresh() {
        bool open = player.Mode is ClickMode.Assign { ResourceListOpen: true } assign && panel.Selection.Worker == assign.Worker;
        var gather = open && panel.Visible ? panel.FindChild(GatherButton, true, false) as Control : null;
        Visible = gather?.IsVisibleInTree() == true;
        if (player.Mode is ClickMode.Assign { ResourceListOpen: true } && !Visible) player.Mode = new ClickMode.Normal();
        if (!Visible) return;
        var size = GetCombinedMinimumSize();
        GlobalPosition = new Vector2(Math.Max(0, panel.WorkerPageLeft - Gap - size.X), Math.Max(Gap, gather!.GetGlobalRect().End.Y - size.Y));
    }
}
