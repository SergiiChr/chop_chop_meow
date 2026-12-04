using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The lamp on the front of a worker's hard hat, aimed where their head turns.</summary>
internal sealed class TunnelHeadlamp {
    private static readonly Material Housing = Mat("484644", .66f);
    private static readonly Material Lens = Mat("aaa498", .27f);
    private static readonly Material LitLens = Mat("ffe5ad", .27f, glow: 1.2f);
    private readonly MeshInstance3D lens;
    private readonly SpotLight3D beam;
    private readonly OmniLight3D spill;

    internal TunnelHeadlamp(Node3D head) {
        Cylinder(head, .049f, .043f, .067f, new Vector3(0, .22f, .158f), Housing, new Vector3(90, 0, 0), 10);
        lens = Cylinder(head, .036f, .036f, .008f, new Vector3(0, .22f, .196f), Lens, new Vector3(90, 0, 0), 10);
        beam = new SpotLight3D {
            Name = "TunnelHeadlampBeam",
            Position = new Vector3(0, .22f, .21f),
            Basis = Basis.LookingAt(new Vector3(0, -.43f, 1), Vector3.Up),
            SpotRange = 5.5f,
            SpotAngle = 39,
            SpotAttenuation = 1.6f,
            LightColor = new Color("ffe4b9"),
            LightEnergy = 3.4f,
            ShadowEnabled = true,
            ShadowBias = .01f,
            ShadowNormalBias = .02f,
            LightVolumetricFogEnergy = 0,
            Visible = false,
        };
        spill = new OmniLight3D {
            Position = new Vector3(0, .20f, .34f),
            OmniRange = 1.8f,
            OmniAttenuation = 1.45f,
            LightColor = beam.LightColor,
            LightEnergy = .72f,
            LightVolumetricFogEnergy = 0,
            Visible = false,
        };
        head.AddChild(beam); head.AddChild(spill);
    }

    internal void Light(bool on) {
        if (beam.Visible == on) return;
        beam.Visible = spill.Visible = on;
        lens.MaterialOverride = on ? LitLens : Lens;
    }
}
