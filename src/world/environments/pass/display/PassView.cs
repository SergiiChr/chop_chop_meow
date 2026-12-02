using Godot;

namespace ChopChopMeow;

/// <summary>The rock sections that still stand on the pass, drawn with the Badlands' rock.</summary>
internal sealed class PassView {
    private readonly MeshInstance3D[] sections = new MeshInstance3D[MountainPass.Sections];

    public PassView(Node3D scene) {
        for (int section = 0; section < sections.Length; section++) {
            sections[section] = new MeshInstance3D { Mesh = PassRockShape.Build(section), MaterialOverride = BadlandsView.GroundMaterial, Name = $"PassRock{section + 1}" };
            scene.AddChild(sections[section]);
        }
    }

    /// <summary>Shows the sections no blast has brought down.</summary>
    public void Update(MountainPass pass) {
        for (int section = 0; section < sections.Length; section++) {
            bool standing = !pass.Cleared(section);
            if (sections[section].Visible != standing) sections[section].Visible = standing;
        }
    }
}
