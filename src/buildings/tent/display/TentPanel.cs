namespace ChopChopMeow;

/// <summary>The roof a player can inspect from the surface.</summary>
internal partial class TentPanel(PageTools tools, Thing tent) : ThingPage(tools, tent) {
    protected override bool StoresFromHotbar => false;

    protected override void Body() => AddLabel("The 4 × 4 m roof keeps rain off the ground and equipment beneath it.");
}
