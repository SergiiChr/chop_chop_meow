using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the rats, owls and firebugs a tree has killed: flat on the ground in their blood, or on their side where the branches killed them.</summary>
internal sealed class CrushedAnimalsView {
    private sealed record Remains(Node3D Root, Node3D Animal, CrushedBody Body) { public int Seen; }

    private readonly Dictionary<int, Remains> shown = new();
    private readonly List<int> gone = new();
    private int revision;

    internal void Sync(World world, Node3D scene, Func<Vector2, bool> drawsAt) {
        revision++;
        foreach (var animal in world.TreeFalls.Crushed) {
            // A Badlands deer is drawn with the other deer there.
            if (animal.Kind == StruckAnimalKind.BadlandsDeer) continue;
            bool visible = !world.Caves.Underground && drawsAt(animal.Pos);
            if (!shown.TryGetValue(animal.Id, out var remains)) {
                if (!visible) continue;
                remains = Build(animal);
                remains.Root.Position = WorldView.To3(animal.Pos, world.WalkingHeight(animal.Pos));
                scene.AddChild(remains.Root);
                shown.Add(animal.Id, remains);
            }
            remains.Seen = revision;
            remains.Root.Visible = visible;
            if (!visible) continue;
            float since = world.Time - animal.At;
            if (animal.Whole) continue;
            remains.Animal.Scale = CrushedBody.Squash(since);
            remains.Body.Show(since);
        }

        gone.Clear();
        foreach (var (id, remains) in shown) if (remains.Seen != revision) gone.Add(id);
        foreach (int id in gone) {
            shown[id].Root.QueueFree();
            shown.Remove(id);
        }
    }

    private static Remains Build(CrushedAnimal animal) {
        var root = new Node3D();
        var squashed = new Node3D();
        root.AddChild(squashed);
        float blood;
        switch (animal.Kind) {
            case StruckAnimalKind.Rat:
                var rat = new RatModel();
                rat.Pose(0, false, 0);
                rat.Root.Rotation = new Vector3(0, MathF.PI / 2 - animal.Heading, 0);
                squashed.AddChild(rat.Root);
                blood = .24f;
                break;
            case StruckAnimalKind.Owl:
                var owl = new OwlModel();
                // Its wings stay spread as it is pressed into the ground.
                owl.Pose(0, 0, 0);
                owl.Root.Rotation = new Vector3(0, MathF.PI / 2 - animal.Heading, 0);
                owl.Root.Position = Vector3.Up * .12f;
                squashed.AddChild(owl.Root);
                blood = .62f;
                break;
            default:
                var bug = FirebugShape.Build();
                bug.Halo.Hide(); bug.Lantern.Hide();
                bug.Fly.Position = Vector3.Up * .03f;
                squashed.AddChild(bug.Root);
                blood = .07f;
                break;
        }
        if (animal.Whole && animal.Kind == StruckAnimalKind.Rat) KnockedOver.Tip(squashed, 1, .05f);
        return new(root, squashed, new CrushedBody(root, blood, animal.Id) { Visible = !animal.Whole });
    }
}
