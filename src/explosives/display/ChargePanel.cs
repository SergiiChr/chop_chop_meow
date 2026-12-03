using Godot;

namespace ChopChopMeow;

/// <summary>An explosive charge on the ground: lighting its fuse, or picking it up while it is not lit.</summary>
public partial class ChargePanel(PageTools tools, Thing charge) : PagePanel(tools) {
    public override bool Current => world.Find(charge.Id) == charge;

    protected override void Build() {
        headingIcon.Texture = Icons.Of(Explosives.Item); headingIcon.Visible = true;
        headingIcon.TooltipText = world.Data.Items[Explosives.Item].Description;
        headingTitle.Text = world.Data.Name(charge.Kind);
        AddChild(new FuseGauge(() => Explosives.IsLit(charge) ? charge.Fuse / Explosives.FuseSeconds : 1));
        var light = kit.Button("Light the fuse", () => panel.Player.LightFuse(charge));
        light.Name = "light_fuse";
        AddChild(light);
        var note = Style.Wrapped("", 15);
        note.Name = "fuse_note";
        AddChild(note);
        var pickUp = kit.Button("Pick up", () => world.Explosives.PickUp(charge));
        pickUp.Name = "pick_up_charge";
        AddChild(pickUp);
        pickUp.Visible = charge.Kind == ThingKind.ExplosiveCharge;
        live.Watch(() => (Lit: Explosives.IsLit(charge), Striking: world.Explosives.Striking(charge)), now => {
            light.Disabled = now.Lit || now.Striking;
            pickUp.Disabled = now.Lit;
            note.Text = now.Lit ? $"{Explosives.FuseBurning} Get more than {Explosives.BlastRadius:0} m away."
                : $"It goes off {Explosives.FuseSeconds:0} seconds after the fuse is lit.";
        });
    }
}
