using Godot;

namespace ChopChopMeow;

/// <summary>The page a new game opens on.</summary>
public partial class WelcomePage(PageTools tools) : PagePanel(tools) {
    protected override void Build() {
        AddLabel("The woods are quiet. For now.", 21);
        AddLabel("First, secure water, a cabin and a fire. Then build a workshop from split Wood and sell berries to buy tools from Town.", 16, Style.Beige);
        AddLabel("FIRST STEPS", 14);
        AddLabel("1  Collect water at the lake and keep a bottle filled. The sea is salt.\n2  Gather Wood and Stone and build a cabin and campfire before dusk.\n3  Fell a tree, cut its fallen trunk into Logs and split a grounded Log into Wood with your axe. Build a Crafting bench from Wood. Knap a Stone chisel and carve Wood parts for a Wooden mallet.\n4  Use the mallet at the bench to make Wood crates. Gather berries by hand and sell crates of them at the Trading post. Buy a handheld saw for Wood planks and a pickaxe for mining.\n5  Press Esc any time to open the Goal Log.");
        AddLabel("A bottle holds three liters and can be refilled at the lake. Without one, drink at the source. Each gathering action takes time, so plan ahead.", 15, Style.Beige);
        AddButton("Into the clearing", panel.Close);
    }
}
