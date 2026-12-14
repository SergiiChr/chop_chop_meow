using Godot;

namespace ChopChopMeow;

/// <summary>Shows what to do at the foot of this segment.</summary>
public partial class MountainStairsPanel(PageTools tools, Thing site) : ThingPage(tools, site) {
    protected override bool StoresFromHotbar => false;

    protected override void Body() {
        RedrawOnChange(() => thing.MountainStairStage);
        switch (thing.MountainStairStage) {
            case MountainStairStage.Marked:
                AddLabel("Carve the rock with a pickaxe.");
                var shortcut = new HBoxContainer();
                var mouse = Style.Glyph("line_mouse", 24, Style.Rim);
                shortcut.AddChild(mouse);
                shortcut.AddChild(Style.Text("Hold to carve at the survey marker", 15, Style.Ink));
                AddChild(shortcut);
                var progress = new ProgressBar { MaxValue = MountainStairs.CarvingWork, ShowPercentage = false };
                AddChild(progress);
                live.Watch(() => thing.Progress, value => progress.Value = value);
                break;
            case MountainStairStage.Carved:
                var build = kit.Button("Build steps", () => world.MountainStairs.BuildSteps(thing));
                build.Name = "build_mountain_steps";
                live.Watch(() => world.MountainStairs.AtWork(thing), atWork => build.Disabled = !atWork);
                AddChild(build);
                break;
            case MountainStairStage.Built:
                AddLabel("Walk up to the landing to mark the next segment.");
                break;
        }
    }
}
