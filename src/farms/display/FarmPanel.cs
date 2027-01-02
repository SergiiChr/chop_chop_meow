using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A farm plot's growing and harvest controls, or its cleanup controls while damaged.
/// </summary>
public partial class FarmPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    private CropDef Crop => world.Farms.Crop(thing);
    private bool Damaged => Farms.Damaged(thing.FarmStage);
    protected override bool ShowsPlumbing => !Damaged;

    protected override void Body() {
        if (!Damaged) {
            AddChild(CropPicker());
            AddChild(GrowthStages());
        }
        AddStatus();
        if (Damaged) AddCleanup();
        else {
            var row = Well(new HBoxContainer());
            row.AddThemeConstantOverride("separation", 16);
            row.AddChild(Inputs());
            row.AddChild(Outputs());
        }
        ValveRow();
        if (!Damaged) StoreBagGrid(id => world.Holds(thing, id));
        JobButtons();
        RedrawOnChange(() => (Damaged, thing.FarmCrop));
    }

    private HBoxContainer CropPicker() {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        foreach (var (kind, crop) in world.Data.Farm.Crops) {
            var button = kit.Button(world.Data.Name(crop.Item), () => world.Farms.SetCrop(thing, kind));
            button.Name = $"crop_{crop.Item}";
            button.Icon = Icons.Of(crop.Item);
            button.AddThemeConstantOverride("icon_max_width", 26);
            button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(button);
            if (thing.FarmCrop == kind) {
                Style.SkinPill(button, Style.Rise);
                button.AddThemeColorOverride("font_disabled_color", Style.Rim);
                button.AddThemeColorOverride("icon_disabled_color", Colors.White);
                button.Disabled = true;
                button.TooltipText = "Selected crop";
            } else live.Watch(() => world.Farms.CropBlock(thing), block => {
                button.Disabled = block != null;
                button.TooltipText = block ?? "";
            });
        }
        return row;
    }

    private StageTrack GrowthStages() {
        string?[] looks = { null, Crop.Seeds, "grass", Crop.Item };
        string[] names = { "Fallow", "Sown", "Growing", "Ripe" };
        var nodes = new PanelContainer[4];
        for (int i = 0; i < 4; i++) {
            nodes[i] = new PanelContainer { CustomMinimumSize = new Vector2(44, 44), TooltipText = names[i], MouseFilter = Control.MouseFilterEnum.Pass };
            nodes[i].AddChild(looks[i] is string look ? Style.Icon(Icons.Of(look), 30) : new ColorRect { Color = new Color("8a6a48"), CustomMinimumSize = new Vector2(24, 10), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        }
        var track = new StageTrack(nodes) { Name = "farm_stages" };
        live.Watch(() => thing.FarmStage == FarmStage.Ripe ? 3 : Math.Min(2, world.Farms.CropLook(thing)), track.At);
        return track;
    }

    private void AddStatus() {
        var status = Style.Text("", 14, Style.Rim, wrap: true); status.Name = "farm_status"; AddChild(status);
        live.Watch(() => (thing.FarmStage, HoursUntilRipe(), world.Farms.Dry(thing), CleanupBlocked(), world.Season), now => {
            var (stage, hours, dry, blocked, season) = now;
            status.AddThemeColorOverride("font_color", Farms.Damaged(stage) ? Style.Warn : Style.Rim);
            status.Text = stage switch {
                FarmStage.Growing when dry => $"Needs water · {Until(hours)} of growth left",
                FarmStage.Growing => $"Growing, {Until(hours)} until ripe",
                FarmStage.Ripe => "Ripe · hold right mouse on the plot to harvest",
                FarmStage.Dead => DamageStatus("Dead crops", blocked),
                FarmStage.Spoiled => DamageStatus("Spoiled crops", blocked),
                FarmStage.Uprooted => DamageStatus("Uprooted crops", blocked),
                _ when season == Season.Winter => Farms.WinterSowing,
                _ => "Sows once seeds and fertilizer are in"
            };
        });
    }

    private void AddCleanup() {
        var column = Well(new VBoxContainer());
        column.AddThemeConstantOverride("separation", 12);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        column.AddChild(row);
        var progress = ProcessRow.ProgressColumn(live, "Cleanup", () => thing.Progress / world.Farms.HarvestSeconds, barName: "cleanup_progress");
        progress.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(progress);
        var waste = WasteSlot();
        waste.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        row.AddChild(StationSlots.Labelled(waste, world.Data.Name(Farms.OrganicWaste)));

        var stock = new HBoxContainer();
        stock.AddThemeConstantOverride("separation", 10);
        column.AddChild(stock);
        live.Watch(CleanupBlocked, blocked => stock.Visible = blocked);
        foreach (string item in Crop.Yield.Keys) {
            var slot = OutputSlot(item, StationSlots.SlotHint);
            stock.AddChild(slot);
            live.Watch(() => thing.Output![item] > 0, filled => slot.Visible = filled);
        }
    }

    private VBoxContainer Inputs() {
        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 8);
        foreach (var (item, perSowing) in Crop.Sow) {
            bool fertilizer = item == "fertilizer";
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            row.AddChild(InputSlot(item, fertilizer ? Style.SlotFuel : null));
            var amount = Style.Text($"×{perSowing}", 13, Style.Tan);
            amount.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            if (fertilizer) live.Watch(() => thing.Inventory[item], stock => amount.Text = $"×{perSowing} · {Count(stock / perSowing, "crop")}");
            row.AddChild(amount);
            column.AddChild(row);
        }
        column.AddChild(WaterRow());
        return column;
    }

    private VBoxContainer Outputs() {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        var outputs = new HBoxContainer();
        outputs.AddThemeConstantOverride("separation", 10);
        foreach (var (item, count) in Crop.Yield) {
            string hint = item == Crop.Seeds ? $"{StationSlots.SlotHint} · put seeds back in the input slot" : StationSlots.SlotHint;
            outputs.AddChild(StationSlots.Labelled(OutputSlot(item, hint), $"×{count}"));
        }
        column.AddChild(outputs);

        var details = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        details.AddThemeConstantOverride("separation", 10);
        var waste = WasteSlot();
        live.Watch(() => thing.Output![Farms.OrganicWaste] > 0, showing => waste.Visible = showing);
        details.AddChild(waste);
        var progress = new VBoxContainer { SizeFlagsVertical = SizeFlags.Expand | SizeFlags.ShrinkCenter };
        progress.AddThemeConstantOverride("separation", 8);
        var clock = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        clock.AddChild(Style.Glyph("line_clock", 16, Style.Ink));
        clock.AddChild(Style.Text($"{world.Data.Farm.GrowDays:0} d", 14, Style.Ink));
        progress.AddChild(clock);
        var bar = new ProgressBar { Name = "progress", MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(60, 14) };
        live.Watch(() => thing.FarmStage switch {
            FarmStage.Growing => (int)(world.Farms.Growth(thing) / world.Farms.GrowSeconds * 200),
            FarmStage.Ripe => 200,
            _ => 0
        }, at => bar.Value = at / 200f);
        progress.AddChild(bar);
        details.AddChild(progress);
        column.AddChild(details);
        return column;
    }

    private int HoursUntilRipe() => thing.FarmStage == FarmStage.Growing
        ? (int)((world.Farms.GrowSeconds - world.Farms.Growth(thing)) / world.Data.DaySeconds * 24) : -1;

    private bool CleanupBlocked() => Damaged && thing.Progress >= world.Farms.HarvestSeconds && !Farms.WasteFits(thing);
    private static string DamageStatus(string remains, bool blocked) => blocked ? $"{remains} · make room in the output" : $"{remains} · cleanup required";

    private HBoxContainer WaterRow() {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        string controls = $"{StationSlots.SlotHint} · put a filled vessel here to water up to {Farms.HealthyFull} L";
        var slot = stationSlots.Slot(thing.Inventory, Water.Liquid, true,
            takes: held => held.Stack is { Box: 0 } stack && Barrels.CanPourWater(world.Data, stack.Item, world.S.Backpack.Object(stack.Item)),
            controls: controls);
        row.AddChild(slot);
        var level = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var water = Style.Text("", 13, Style.Ink);
        level.AddChild(water);
        var bar = new ProgressBar { Name = "farm_water", MaxValue = Farms.WaterCapacity, ShowPercentage = false, CustomMinimumSize = new Vector2(88, 12) };
        bar.AddThemeStyleboxOverride("fill", Style.Flat(new Color("78b9d6"), 7, 0));
        var band = new ColorRect { Color = new Color(Style.Ready, .65f), MouseFilter = MouseFilterEnum.Ignore };
        bar.AddChild(band);
        band.AnchorLeft = (float)Farms.HealthyMinimum / Farms.WaterCapacity;
        band.AnchorRight = (float)Farms.HealthyFull / Farms.WaterCapacity;
        band.AnchorBottom = 1;
        band.AnchorTop = 1;
        band.OffsetTop = -4;
        live.Watch(() => ((int)(world.Farms.WaterLevel(thing) * 20), world.Farms.Soaked(thing)), now => {
            bar.Value = now.Item1 / 20d;
            water.Text = now.Item2 ? $"Soaked · {bar.Value:0.#} L" : $"{bar.Value:0.#} L left";
            water.AddThemeColorOverride("font_color", now.Item2 ? Style.Brick : Style.Ink);
        });
        level.AddChild(bar);
        level.AddChild(Style.Text($"Healthy {Farms.HealthyMinimum}–{Farms.HealthyFull} L", 12, Style.Tan));
        row.AddChild(level);
        live.Watch(() => thing.FarmStage != FarmStage.Ripe, showing => slot.Visible = showing);
        return row;
    }

    private void ValveRow() {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        row.AddThemeConstantOverride("separation", 8);
        AddChild(row);
        var valve = kit.Button("", () => world.Farms.SetValve(thing, !thing.FarmValveClosed));
        valve.Name = "farm_valve";
        valve.Flat = true;
        valve.CustomMinimumSize = new Vector2(52, 40);
        row.AddChild(valve);
        var handle = new FarmValveHandle(thing.FarmValveClosed) { MouseFilter = MouseFilterEnum.Ignore };
        valve.AddChild(handle);
        handle.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var status = Style.Text("", 14, Style.Rim);
        status.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(status);
        live.Watch(() => thing.PlumbingInstalled, fitted => row.Visible = fitted);
        live.Watch(() => thing.FarmValveClosed, closed => {
            handle.Turn(closed);
            status.Text = closed ? "Irrigation valve closed" : "Irrigation valve open";
            valve.TooltipText = closed ? "Open the irrigation valve" : "Close the irrigation valve";
        });
    }

    /// <summary>Whole days left while a day or more remains, then hours.</summary>
    private static string Until(int hours) => hours >= 24 ? Count(hours / 24, "day") : Count(Math.Max(1, hours), "hour");
    private static string Count(int n, string unit) => n == 1 ? $"1 {unit}" : $"{n} {unit}s";

    /// <summary>A slot for what the plot sows from; seed comes back in from the plot's own harvest as well as from the backpack.</summary>
    private ItemSlot InputSlot(string item, StyleBoxFlat? look = null) {
        string controls = $"{StationSlots.SlotHint} · put seeds here from the harvest or backpack to sow";
        return stationSlots.Slot(thing.Inventory, item, true, look: look,
            takes: held => held.Stack is HeldStack stack && stack.Item == item && (stack.Box == 0 || thing.Output != null && stack.Box == world.Locate(thing.Output)),
            controls: controls);
    }

    private ItemSlot WasteSlot() => OutputSlot(Farms.OrganicWaste, $"{StationSlots.SlotHint} · use Organic waste to make compost");
    private ItemSlot OutputSlot(string item, string controls) => stationSlots.Slot(thing.Output ?? thing.Inventory, item, false, controls: controls);
}
