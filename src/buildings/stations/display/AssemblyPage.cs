using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>The product card, supplies, total progress and numbered step shared by assembly buildings.</summary>
public abstract partial class AssemblyPage(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    /// <summary>Stage -1 shows the idle recipe. Each stage contributes its share of the total time, including launch or checkout.</summary>
    protected void Assembly(string id, string title, string outputHint, IReadOnlyDictionary<string, int> materials,
            (string Name, float Seconds)[] stages, Func<(int Stage, float Fraction)> progress, Func<bool> marked, Action? build,
            Action<string, int>? supply = null, string? blocked = null) {
        Recipe(id, title, materials, marked, build);
        var inputs = materials.Select(pair => (Control)SupplySlot(pair.Key, pair.Value, 36, $"×{pair.Value}", supply));
        float total = stages.Sum(s => s.Seconds);
        // The server can advance a stage while a held mouse button delays the page redraw.
        float Done() {
            var (index, fraction) = progress();
            if (index < 0 || index >= stages.Length) return 0;
            float elapsed = stages[index].Seconds * fraction;
            for (int i = 0; i < index; i++) elapsed += stages[i].Seconds;
            return elapsed / total;
        }
        var output = new PanelContainer { Name = $"output_{id}", TooltipText = outputHint, MouseFilter = MouseFilterEnum.Stop };
        output.AddThemeStyleboxOverride("panel", Style.SlotWanted);
        output.AddChild(Style.Icon(Icons.Of(id), 36));
        AddChild(new ProcessRow(live, inputs, PageText.Workdays(total / world.Data.WorkdaySeconds), Done, null,
            StationSlots.Labelled(output, "×1"), []));
        int stage = progress().Stage;
        if (stage < 0) return;
        if (blocked != null) AddLabel(blocked, 14);
        else AddLabel($"{stage + 1} / {stages.Length} · {stages[stage].Name}", 14, Style.Beige);
    }

    protected Button AssemblyButton(string id, string title, Action use, Func<string?>? block = null) {
        var button = kit.BigButton(title, Style.Sage, use);
        button.Name = id;
        AddChild(button);
        if (block != null) live.Watch(block, reason => { button.Disabled = reason != null; button.TooltipText = reason ?? ""; });
        return button;
    }

    private void Recipe(string id, string title, IReadOnlyDictionary<string, int> materials, Func<bool> marked, Action? build) {
        var (card, _) = ItemSlot.Create($"craft_{id}");
        card.CustomMinimumSize = new Vector2(0, 64);
        card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (build != null) {
            card.Controls = new SlotInput(cursor) { Use = () => kit.Run(build) };
            TooltipTemplate.Set(card, title, shortcuts: [new("Double", "Build")]);
        } else card.MouseDefaultCursorShape = CursorShape.Arrow;
        var face = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        face.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 8);
        face.AddThemeConstantOverride("separation", 8);
        card.AddChild(face);
        var icon = Style.Icon(Icons.Of(id), 42);
        icon.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        face.AddChild(icon);
        var text = new VBoxContainer {
            Name = "recipe_text",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        text.AddThemeConstantOverride("separation", 1);
        face.AddChild(text);
        text.AddChild(Style.Text(title, 13, Style.Ink));
        var inputs = new HBoxContainer { Name = "inputs", MouseFilter = MouseFilterEnum.Ignore };
        inputs.AddThemeConstantOverride("separation", 3);
        text.AddChild(inputs);
        foreach (var (item, amount) in materials) {
            inputs.AddChild(Style.Icon(Icons.Of(item), 18));
            inputs.AddChild(Style.Text(amount.ToString(), 13, Style.Ink));
        }
        var hat = Style.Corner(Style.Icon(Icons.Of("hardhat"), 34), .5f, 0, 18);
        hat.Name = "kept";
        card.AddChild(hat);
        live.Watch(marked, kept => {
            hat.Visible = kept;
            var plate = kept ? Style.PlateKept : Style.PlateSelected;
            Style.Skin(card, plate, plate);
        });
        AddChild(card);
    }

    protected VBoxContainer SupplySlot(string item, int amount, float size, string perBatch, Action<string, int>? supply) {
        string controls = $"Put it here from your backpack · {StationSlots.SlotHint}";
        var cell = stationSlots.Slot(thing.Inventory, item, input: true, size,
            takes: held => held.Stack is { Box: 0 } stack && stack.Item == item,
            put: supply,
            status: held => $"{held} of {amount} supplied", controls: controls);
        cell.Name = $"supply_{item}";
        return StationSlots.Labelled(cell, perBatch);
    }
}
