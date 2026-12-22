using Godot;

namespace ChopChopMeow;

/// <summary>The work, deliveries and crew for one mountain stair segment.</summary>
public partial class MountainStairsPanel(PageTools tools, Thing site) : ThingPage(tools, site) {
    private static readonly (string Title, string Icon)[] Stages = [
        ("Trim the rock", "steel_pick"), ("Deliver materials", "stone"), ("Fit the steps", "steel_hammer")
    ];

    protected override bool StoresFromHotbar => false;

    protected override void Body() {
        RedrawOnChange(() => thing.MountainStairStage);
        int stage = thing.MountainStairStage switch {
            MountainStairStage.Marked => 0,
            MountainStairStage.Carved => 1,
            MountainStairStage.Supplied => 2,
            _ => 3
        };
        bool built = stage == Stages.Length;
        panel.AddToHeader(Style.Pill(built ? "built" : $"{stage + 1} / {Stages.Length}",
            built ? Style.TagPill : Style.Tag(Style.Mustard), built ? Style.Rim : Style.Line, 13));
        var nodes = new PanelContainer[Stages.Length];
        for (int i = 0; i < nodes.Length; i++) {
            nodes[i] = new PanelContainer {
                Name = $"stage_{i + 1}",
                CustomMinimumSize = new Vector2(48, 48),
                MouseFilter = MouseFilterEnum.Pass,
                TooltipText = $"Stage {i + 1} · {Stages[i].Title}"
            };
            var icon = Style.Icon(Icons.Of(Stages[i].Icon), 30);
            if (i > stage) icon.Modulate = Style.Unready;
            nodes[i].AddChild(icon);
        }
        var track = new StageTrack(nodes);
        AddChild(track);
        track.At(stage);

        if (built) {
            AddLabel("Mark the next segment at the upper tread.");
            return;
        }
        AddLabel($"Stage {stage + 1} · {Stages[stage].Title}", 16);
        if (stage == 1) Supplies();
        else {
            bool trimming = stage == 0;
            AddLabel(trimming ? "You or a builder can trim the rock with a pickaxe." : "You or a builder can fit the steps with a hammer.", 14, Style.Beige);
            var hint = new HBoxContainer();
            hint.AddChild(Style.Text("Hold", 14, Style.Beige));
            hint.AddChild(Style.Glyph("line_mouse", 24, Style.Rim));
            hint.AddChild(Style.Text("on the survey marker", 14, Style.Beige));
            AddChild(hint);
            ConstructionProgress(trimming ? MountainStairs.CarvingWork : MountainStairs.FittingWork);
        }
        JobButtons();
    }

    private void Supplies() {
        AddLabel("Deliver from your backpack or assign a hauler.", 14, Style.Beige);
        var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        row.AddThemeConstantOverride("separation", 24);
        foreach (var (item, amount) in world.Data.MountainStairMaterials) {
            var cell = stationSlots.Slot(thing.Inventory, item, input: true, size: 52,
                takes: held => held.Stack is { Box: 0 } stack && stack.Item == item,
                put: (good, units) => world.MountainStairs.Supply(thing, good, units),
                status: count => $"{count} of {amount} supplied");
            cell.Name = $"supply_{item}";
            row.AddChild(StationSlots.Labelled(cell, $"/ {amount}"));
        }
        BagGrid(id => world.MountainStairs.Supply(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
            "Shift: deliver a stack · Ctrl: all the stairs need", wanted: id => world.MountainStairs.Need(thing, id) > 0);
    }
}
