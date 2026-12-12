using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private Task RunMangroveUIChecks() => TestClean(CheckExposedMangroveRootsOpenInspect);

    private async Task CheckExposedMangroveRootsOpenInspect() {
        var home = Hosted.Player;
        // These grassy spots are reached by the full moon's tide. Use one clear of the starting forest.
        var shore = new[] { new Vector2(197, 126), new Vector2(198, 135), new Vector2(197, 122) }.First(at =>
            Hosted.CanStand(at - Terrain.Seaward * 3) && Hosted.Things.All(t => !t.TakesGround || t.Pos.DistanceTo(at) > 2));
        Warp(Hosted, shore - Terrain.Seaward * 3);
        var subject = Hosted.Add(ThingKind.Tree, shore, World.TreeWood);
        await Frames(4);

        foreach (string title in new[] { "Mangrove", "Stump" }) {
            var model = view.PropOf(subject.Id);
            Require(model is { Shown: true }, $"the {title} should be drawn on the shore");
            // Aim at the face of an exposed root far to one side of the trunk, where the old trunk pick could not reach.
            var roots = model.Body.GetChildren().OfType<MeshInstance3D>().MaxBy(part => part.Mesh.GetAabb().Size.X);
            Require(roots != null, $"the {title} should have exposed roots");
            var centre = view.Screen(shore);
            var camera = GetViewport().GetCamera3D();
            var point = roots.Mesh.GetFaces().Chunk(3)
                .Select(face => roots.ToGlobal((face[0] + face[1] + face[2]) / 3))
                .Where(at => at.Y > .18f)
                .Select(camera.UnprojectPosition)
                .Where(Uncovered)
                .MaxBy(point => Mathf.Abs(point.X - centre.X));

            await Hover(point);
            Require(view.Hover == subject.Id, $"pointing at the outer {title} root should point at the {title}");
            await Click(point);
            Require(panel.Visible && panel.Selection.Thing == subject.Id && panel.HeadingTitle.Text == title,
                $"clicking the outer {title} root should open its Inspect page as {title}");
            await CloseWithEsc();

            if (subject.Kind == ThingKind.Tree) {
                subject = Fell(Hosted, subject);
                await Frames(4);
                await Until(() => view.Departing == 0, "the felled mangrove clearing its rooted stump", 5);
            }
        }

        Warp(Hosted, home);
        await Frames(4);
        RemoveThings(Hosted, t => t == subject);
        await Frames();
    }
}
