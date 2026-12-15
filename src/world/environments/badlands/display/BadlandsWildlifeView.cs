using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Deer and boars posed against the ground with a four-beat walk.</summary>
internal sealed class BadlandsWildlifeView {
    private readonly Node3D group = new();
    private readonly WildlifeModel[] models = new WildlifeModel[BadlandsWildlife.Count];

    public BadlandsWildlifeView(Node3D scene) {
        scene.AddChild(group);
        for (int i = 0; i < models.Length; i++) {
            var animal = BadlandsWildlife.At(i, 0);
            int index = i;
            models[i] = new WildlifeModel(animal.Kind, animal.Antlers, BadlandsTerrain.Height,
                (distance, across) => BadlandsWildlife.FootAt(index, distance, across));
            group.AddChild(models[i].Root);
        }
    }

    public static void Warm(Node3D stage) {
        Stage(WildlifeKind.Deer, true); Stage(WildlifeKind.Deer, false); Stage(WildlifeKind.Boar, false);
        void Stage(WildlifeKind kind, bool antlers) {
            var model = new WildlifeModel(kind, antlers, BadlandsTerrain.Height);
            BuildShaders(model.Root);
            stage.AddChild(model.Root);
        }
    }

    /// <summary>The world's clock, run on between the server's updates so the animals walk smoothly.</summary>
    private readonly LocalClock clock = new(1);

    /// <summary>Poses every animal the player can see where the world's clock has it. The group hides with the Badlands.</summary>
    public void Update(World world, float dt, bool firstPerson) {
        float time = clock.Follow(world.Time, world.Time, dt);
        for (int i = 0; i < models.Length; i++) {
            var animal = BadlandsWildlife.At(i, time);
            var model = models[i];
            model.Root.Visible = firstPerson || world.Sees(animal.Position);
            if (model.Root.Visible) model.Show(animal.Position, animal.Heading, animal.Distance);
        }
    }

}
