using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// Keeps the water out of anything that floats.
/// An unseen sheet over a hull's opening marks what lies under it, and the water is not drawn there, so a wave that
/// rises past the hull's sides never shows on its floor or deck.
/// </summary>
internal static class WaterMask {
    private static ShaderMaterial? material;

    /// <summary>Adds the sheet over a hull's opening: <paramref name="opening"/> spans it at the height of the hull's sides, facing up.</summary>
    internal static MeshInstance3D Add(Node3D hull, Mesh opening, Vector3 at = default) {
        material ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/environment/lake/water_mask.gdshader") };
        var sheet = ModelKit.Add(hull, opening, material, at);
        sheet.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        return sheet;
    }
}
