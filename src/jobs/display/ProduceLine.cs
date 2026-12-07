using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>One thing a place's workers can produce, as the Currently producing dropdown lists it.</summary>
/// <param name="Id">The recipe, or empty for Nothing.</param>
/// <param name="Group">The heading it is listed under, or empty for none.</param>
public readonly record struct ProduceChoice(string Id, string Name, string? Icon, string Group = "");

/// <summary>
/// The Currently producing line at the top of the Worker assignment window: a dropdown of what the place's workers keep producing, Nothing first, the rest under their groups' headings.
/// It shows what the place holds, so a pick the server refuses goes back.
/// </summary>
/// <param name="current">The choice's id as the place holds it now.</param>
/// <param name="pick">Asks the server for another choice by its id.</param>
public partial class ProduceLine(LiveUpdates live, List<ProduceChoice> choices, Func<string> current, Action<string> pick) : HBoxContainer {
    // The last pick and when the server's answer to it has had time to come; shared, so a page drawn again meanwhile keeps showing the pick.
    private static string picked = "";
    private static ulong trusted;

    public override void _Ready() {
        AddThemeConstantOverride("separation", 10);
        var label = Style.Text("Currently producing:", 15, Style.Rim, Style.Bold); label.SizeFlagsVertical = SizeFlags.ShrinkCenter; AddChild(label);
        var picker = new OptionButton { Name = "producing", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40), FitToLongestItem = false };
        picker.AddThemeConstantOverride("icon_max_width", 24);
        // The arrow stands clear of the rounded right end.
        picker.AddThemeConstantOverride("arrow_margin", 14);
        picker.GetPopup().AddThemeConstantOverride("icon_max_width", 24);
        // The popup's index of each choice: headings take places of their own.
        var index = new Dictionary<string, int>();
        var ids = new Dictionary<int, string>();
        string group = "";
        foreach (var choice in choices) {
            if (choice.Group != group) { group = choice.Group; picker.AddSeparator(group); }
            int at = picker.ItemCount;
            if (choice.Icon == null) picker.AddItem(choice.Name); else picker.AddIconItem(Icons.Of(choice.Icon), choice.Name);
            index[choice.Id] = at; ids[at] = choice.Id;
        }
        // A pick shows at once, and once the answer has had time to come the dropdown shows what the server said, so a refused pick goes back.
        picker.ItemSelected += at => { picked = ids[(int)at]; pick(picked); trusted = Time.GetTicksMsec() + (ulong)(Net.AnswerSeconds * 1000); };
        AddChild(picker);
        live.Add(() => {
            int at = index.GetValueOrDefault(Time.GetTicksMsec() < trusted ? picked : current(), -1);
            if (picker.Selected != at) picker.Selected = at;
        });
    }
}
