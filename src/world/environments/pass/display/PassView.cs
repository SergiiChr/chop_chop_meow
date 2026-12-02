using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The rock sections that still stand on the pass, drawn with the Badlands' rock, and the ones a blast has just brought down while they sink.</summary>
internal sealed class PassView {
    /// <summary>Seconds a blasted section takes to sink to the trail.</summary>
    private const float CollapseSeconds = 1.1f;

    private readonly MeshInstance3D[] sections = new MeshInstance3D[MountainPass.Sections];
    /// <summary>Seconds each section still has to sink, or zero for one that stands or is gone.</summary>
    private readonly float[] sinking = new float[MountainPass.Sections];

    public PassView(Node3D scene) {
        for (int section = 0; section < sections.Length; section++) {
            sections[section] = new MeshInstance3D { Mesh = PassRockShape.Build(section), MaterialOverride = BadlandsView.GroundMaterial, Name = $"PassRock{section + 1}" };
            scene.AddChild(sections[section]);
        }
    }

    /// <summary>Starts a section that a blast has just brought down sinking, so what it leaves on the trail comes out of it.</summary>
    public void Collapse(int section) => sinking[section] = CollapseSeconds;

    /// <summary>Shows the sections no blast has brought down, and sinks the ones just blasted.</summary>
    public void Update(MountainPass pass, float dt) {
        for (int section = 0; section < sections.Length; section++) {
            var rock = sections[section];
            bool standing = !pass.Cleared(section);
            // Most frames nothing changes: a section stands as drawn, or is long gone.
            if (sinking[section] == 0 && rock.Visible == standing && rock.Scale.Y == 1) continue;
            sinking[section] = standing ? 0 : Math.Max(0, sinking[section] - dt);
            // The mesh is in the world's own coordinates, so it is squashed toward the trail's height under its middle.
            float left = standing ? 1 : Mathf.SmoothStep(0, 1, sinking[section] / CollapseSeconds);
            var (valley, badlands) = MountainPass.Span(section);
            float middle = (valley + badlands) / 2, floor = PassTerrain.Height(new Vector2(PassTerrain.Centre(middle), middle)) - .3f;
            rock.Scale = new Vector3(1, Math.Max(left, .001f), 1);
            rock.Position = new Vector3(0, floor * (1 - left), 0);
            rock.Visible = standing || sinking[section] > 0;
            if (!rock.Visible) rock.Scale = Vector3.One;
        }
    }
}
