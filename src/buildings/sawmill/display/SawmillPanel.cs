using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Fits the Steam engine and shows its supplies, the Log in the mill and the Wood planks ready to take.</summary>
internal sealed partial class SawmillPanel(PageTools tools, Thing mill) : ThingPage(tools, mill) {
    public override bool OpensBackpack => true;

    protected override Control? Producing() => null;

    protected override void Body() {
        var drive = new HBoxContainer();
        var icon = ItemSlot.Create("sawmill_engine").Cell;
        icon.Icon = Icons.Of(SteamEngines.Item);
        drive.AddChild(icon);
        var fit = kit.Button("Fit Steam engine", () => world.Sawmill.FitEngine(thing, !thing.Sawmill!.Engine.Installed));
        fit.Name = "fit_sawmill_engine";
        drive.AddChild(fit);
        AddChild(drive);
        live.Watch(() => (thing.Sawmill!.Engine.Installed, thing.Sawmill.Motion, world.Backpack[SteamEngines.Item] > 0), state => {
            fit.Text = state.Installed ? "Remove Steam engine" : "Fit Steam engine";
            fit.Disabled = state.Motion != SawmillMotion.Idle || !state.Installed && !state.Item3;
            icon.Modulate = state.Installed ? Colors.White : Style.Ghost;
        });

        var status = Style.Wrapped("", 14, Style.Beige);
        status.Name = "sawmill_status";
        live.Watch(() => (Text: Sawmill.Status(thing), Broken: MachineryCondition.Broken(thing)), state => {
            status.Text = state.Text;
            status.Visible = !state.Broken;
        });
        AddChild(status);
        Condition();
        AddChild(new ProcessRow(live, [
                StationSlots.Labelled(Input(Sawmill.Coal), "Coal"),
                StationSlots.Labelled(Input(Water.Liquid), "Water")
            ],
            LiveText.Of(text => text.Append("Cut")),
            () => (float)thing.Sawmill!.Sawed, null,
            StationSlots.Labelled(stationSlots.Slot(thing.Inventory, Sawmill.Planks, false, controls: StationSlots.SlotHint), "Wood planks"), []));
        var loading = Style.Wrapped("Select a Log, choose its carriers, then select the Sawmill to deliver it.", 14, Style.Beige);
        live.Watch(() => thing.Sawmill!.LogWood == 0, empty => loading.Visible = empty);
        AddChild(loading);
        LoadBagGrid(item => world.Takes(thing, item));
        JobButtons();
    }

    private void Condition() {
        var wetness = Style.Text("", 14, Style.Beige);
        wetness.Name = "sawmill_wetness";
        live.Bind(wetness, text => text.Append("Wetness ").Append((int)Math.Floor(thing.Wetness * 100)).Append('%'));
        AddChild(wetness);
        var bar = new ProgressBar { MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(60, 12), MouseFilter = MouseFilterEnum.Ignore };
        live.Watch(() => thing.Wetness, value => bar.Value = value);
        AddChild(bar);
        var blade = Style.Text("", 14, Style.Beige);
        blade.Name = "sawmill_blade_cover";
        live.Watch(() => world.Weather.IsExposed(thing, SawmillSite.Blade), exposed => {
            blade.Text = exposed ? "Saw blade exposed" : "Saw blade covered";
            blade.AddThemeColorOverride("font_color", exposed ? Style.Warn : Style.Beige);
        });
        AddChild(blade);
        var engine = Style.Text("", 14, Style.Beige);
        engine.Name = "sawmill_engine_cover";
        live.Watch(() => (thing.Sawmill!.Engine.Installed, Exposed: world.Weather.IsExposed(thing, SawmillSite.Drive)), state => {
            engine.Visible = state.Installed;
            engine.Text = state.Exposed ? "Steam engine exposed" : "Steam engine covered";
            engine.AddThemeColorOverride("font_color", state.Exposed ? Style.Warn : Style.Beige);
        });
        AddChild(engine);
    }

    private ItemSlot Input(string item) => stationSlots.Slot(thing.Inventory, item, true,
        takes: held => held.Stack is { Box: 0 } stack && (stack.Item == item
            || item == Water.Liquid && world.PoursInto(thing, thing.Inventory, stack.Item, world.S.Backpack.Object(stack.Item))?.Liquid == Water.Liquid),
        put: (id, count) => world.LoadInput(thing, id, count), controls: StationSlots.SlotHint);
}
