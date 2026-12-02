using Godot;

namespace ChopChopMeow;

/// <summary>An explosive charge on the ground: lighting its fuse with a burning torch, or picking it up while it is not lit.</summary>
public partial class ChargePanel(PageTools tools, Thing charge) : PagePanel(tools) {
    public override bool Current => world.Find(charge.Id) == charge;

    protected override void Build() {
        headingIcon.Texture = Icons.Of(Explosives.Item); headingIcon.Visible = true;
        headingIcon.TooltipText = world.Data.Items[Explosives.Item].Description;
        headingTitle.Text = world.Data.Items[Explosives.Item].Name;
        var light = kit.Button("Light the fuse", () => world.Explosives.Light(charge));
        light.Name = "light_fuse";
        AddChild(light);
        var note = Style.Wrapped("", 15);
        note.Name = "fuse_note";
        AddChild(note);
        var pickUp = kit.Button("Pick up", () => world.Explosives.PickUp(charge));
        pickUp.Name = "pick_up_charge";
        AddChild(pickUp);
        live.Watch(() => (Lit: Explosives.IsLit(charge), Torch: world.TorchLit), now => {
            light.Disabled = now.Lit || !now.Torch;
            pickUp.Disabled = now.Lit;
            note.Text = now.Lit ? $"{Explosives.FuseBurning} Get more than {Explosives.BlastRadius:0} m away."
                : now.Torch ? $"It goes off {Explosives.FuseSeconds:0} seconds after the fuse is lit." : Explosives.NeedsTorch;
        });
    }
}
