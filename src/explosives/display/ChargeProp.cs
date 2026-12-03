using Godot;

namespace ChopChopMeow;

/// <summary>A charge set on the ground. A spark runs down its fuse as it burns.</summary>
internal sealed class ChargeProp : Prop {
    private readonly MeshInstance3D spark;
    private static readonly StandardMaterial3D Glow = new() {
        AlbedoColor = new Color("ffd36b"),
        EmissionEnabled = true,
        Emission = new Color("ff9a2e"),
        EmissionEnergyMultiplier = 6,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    internal ChargeProp() {
        ModelKit.Add(Body, ItemShape.Piece(Explosives.Item), ItemShape.Material(Explosives.Item, "")!, Vector3.Zero);
        spark = ModelKit.Sphere(Body, .03f, Vector3.Zero, Glow, null, 6);
        spark.Visible = false;
    }

    /// <summary>Puts the flickering spark as far down the fuse as it has burned.</summary>
    internal void Show(Thing charge, float time) {
        bool lit = Explosives.IsLit(charge);
        if (spark.Visible != lit) spark.Visible = lit;
        if (!lit) return;
        spark.Position = new Vector3(0, ChargeShape.Height + ChargeShape.FuseLength * charge.Fuse / Explosives.FuseSeconds, 0);
        spark.Scale = Vector3.One * (.8f + .4f * Mathf.Sin(time * 47));
    }
}
