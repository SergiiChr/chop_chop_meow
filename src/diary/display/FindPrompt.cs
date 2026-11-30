using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A diary find's pop-up offers Take, except for the crumpled page, which the player can leave where it lies.
/// Taking a find turns a page and hands it to <paramref name="taken"/>, which opens its first day.
/// </summary>
public partial class FindPrompt : PanelContainer {
    private readonly World world;
    private readonly Label line;
    private readonly Button take, leave;
    // The find answered here, until the world clears it; a guest's world says so only with a later update.
    private DiaryFind answered;
    private DiaryFind shown;

    public FindPrompt(UiKit kit, Action<DiaryFind> taken) {
        world = kit.World;
        Name = "diary_find"; Visible = false;
        Style.Centered(this, 460, 160);
        var body = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }; body.AddThemeConstantOverride("separation", 16); AddChild(body);
        line = Style.Text("", 19, Style.Rim, wrap: true); line.HorizontalAlignment = HorizontalAlignment.Center; body.AddChild(line);
        var choices = new HBoxContainer();
        choices.AddThemeConstantOverride("separation", 12);
        body.AddChild(choices);
        take = kit.BigButton("Take", Style.Sage, () => {
            var find = shown;
            kit.Sounds.Play("page_turn");
            world.Diary.Take();
            answered = find; Visible = false;
            taken(find);
        });
        take.Name = "diary_take";
        choices.AddChild(take);
        leave = kit.BigButton("No", Style.Enamel, () => {
            world.Diary.Leave();
            answered = shown; Visible = false;
        });
        leave.Name = "diary_leave"; leave.Visible = false;
        choices.AddChild(leave);
        world.Replaced += () => answered = DiaryFind.None;
    }

    /// <summary>Shows the pop-up while the player has a find waiting for an answer.</summary>
    public void Refresh() {
        var finding = world.Me.DiaryFinding;
        if (finding != answered) answered = DiaryFind.None;
        bool show = finding != DiaryFind.None && finding != answered;
        if (show && finding != shown) {
            shown = finding; line.Text = DiaryFindDef.Of(finding).Line;
            leave.Visible = finding == DiaryFind.Droppings;
            take.Text = leave.Visible ? "Yes" : "Take";
        }
        Visible = show;
    }
}
