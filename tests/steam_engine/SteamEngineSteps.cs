using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static PlayerSteps;
using static SetupSteps;
using static WorldSteps;

internal static class SteamEngineSteps {
    // Look down on the open mold from just below the spout. The long beam uses the whole bed.
    internal static (float Center, float Wing, float Edge, float Rim, float Island) MoldProfile(IndustrialCokeFurnaceProp prop) {
        var heights = new float[5];
        Vector2[] points = [new(.009f, .01f), new(-.93f, .01f), new(-.85f, .21f), new(-.361f, .008f), new(.154f, .121f)];
        foreach (var mesh in ModelSteps.AllMeshes(prop.Body)) {
            if (mesh.Mesh == null) continue;
            var at = mesh.Transform;
            Node3D parent = mesh.GetParentNode3D();
            while (parent != prop.Body && parent.Visible) {
                at = parent.Transform * at;
                parent = parent.GetParentNode3D();
            }
            if (!mesh.Visible || !parent.Visible) continue;
            var faces = mesh.Mesh.GetFaces();
            for (int j = 0; j < points.Length; j++) {
                var from = WorldView.To3(IndustrialCokeFurnace.MoldCenter + points[j], .5f);
                for (int i = 0; i < faces.Length; i += 3)
                    if (Geometry3D.RayIntersectsTriangle(from, Vector3.Down, at * faces[i], at * faces[i + 1], at * faces[i + 2]).Obj is Vector3 hit)
                        heights[j] = Mathf.Max(heights[j], hit.Y);
            }
        }
        return (heights[0], heights[1], heights[2], heights[3], heights[4]);
    }

    internal static void CheckEnginePartClearsTheMold(IndustrialCokeFurnaceProp prop, string part, int frame) {
        var casting = ModelSteps.AllMeshes(prop.Body).Find(mesh => mesh.Visible && mesh.MaterialOverride == prop.CastingSteel && mesh.GetParent() == prop.Body);
        Require(casting != null, $"The {part} should remain visible while tipping.");
        var local = prop.Mold.Transform.AffineInverse() * casting.Transform;
        var onTray = true;
        foreach (var vertex in casting.Mesh.GetFaces()) {
            var point = local * vertex;
            if (point.Y < .2f) {
                if (part == SteamEngines.Flywheel) {
                    float r = new Vector2(point.X, point.Z).Length();
                    Require(r <= .331f || r >= .41f, $"The flywheel clipped its mold rim at frame {frame} at {point}.");
                } else Require(Mathf.Abs(point.Z) <= .173f || Mathf.Abs(point.Z) >= .261f,
                    $"The cylinder clipped its mold rim at frame {frame} at {point}.");
            }
            var at = casting.Transform * vertex;
            Require(at.Y >= .012f, $"The {part} passed through the tray at frame {frame}.");
            if (at.Z < 1.44f) onTray = false;
        }
        if (frame == 114) Require(onTray, $"The {part} must leave the mold and rest on the tray.");
    }

    internal static void LearnSteamTechnology(World world) {
        // The reveal and book order belong to progression. Start with the settlement having read the book.
        Achieve(world, Schematics.SteamTechnologyRead);
        Require(world.SteamEngines.Known, "Reading the delivered Steam technology book should unlock engine assembly.");
    }

    internal static void MakeSteelFromGatheredOre(World world) {
        Give(world, "steel_pick");
        GatherUntil(world, world.Add(ThingKind.Iron, new Vector2(11, 12), 16), "iron_ore", 16);
        GatherUntil(world, world.Add(ThingKind.Coal, new Vector2(13, 12), 24), "coal", 24);

        var furnace = world.Add(ThingKind.Furnace, new Vector2(15, 14));
        world.Player = furnace.Pos + Vector2.Down;
        world.SetRecipe(furnace, "iron_bar");
        world.LoadBatch(furnace, 8);
        CompleteBatches(world, furnace, "iron_bar", 8);
        world.Collect(furnace);

        var reinforced = world.Add(ThingKind.Reinforced, new Vector2(19, 14));
        world.Player = reinforced.ToWorld(World.BellowsStand);
        world.SetRecipe(reinforced, "steel_bar");
        world.LoadBatch(reinforced, 4);
        CompleteBatches(world, reinforced, "steel_bar", 8, pump: true);
        world.Collect(reinforced);
        Require(world.Backpack["steel_bar"] == 8 && world.Backpack["coal"] == 4,
            "The manual steel line should leave eight Steel bars and four Coal from the gathered ore and Coal.");
    }

    internal static void MakePartsAtAnvil(World world) {
        var anvil = world.Add(ThingKind.Anvil, new Vector2(17, 16));
        world.Player = anvil.Pos + Vector2.Down;
        Give(world, "steel_hammer");
        Require(world.SlotTool(anvil, "steel_hammer"), "The manual Anvil should accept its steel hammer.");
        world.QueueBatch(anvil, "steel_parts", 2);
        CompleteBatches(world, anvil, "steel_parts", 2);
        world.Collect(anvil);
        world.QueueBatch(anvil, "steel_sheet");
        CompleteBatches(world, anvil, "steel_sheet", 2);
        world.Collect(anvil);
        Require(world.Backpack["steel_parts"] == 2 && world.Backpack["steel_sheet"] == 2,
            "The manual Anvil should supply both Workshop materials.");
    }

    internal static void MakeCokeFromGatheredCoal(World world) {
        var oven = CokeOvenSteps.Oven(world);
        world.Player = BeehiveCokeOven.Stand(oven);
        Require(world.LoadInput(oven, "coal", 4) == 4, "The oven should accept the remaining gathered Coal.");
        world.CokeOven.Load(oven);
        CokeOvenSteps.WaitForCoke(world, oven);
        world.Player = CokeOvenWindow.At(oven);
        world.Collect(oven);
        SafeTick(world, CokeOvenWindow.Seconds + .5f, until: () => world.Backpack["coke"] == 3);
        Require(world.Backpack["coke"] == 3, "The player should collect the Coke made by the oven.");
    }

    internal static void CastEnginePart(World world, Thing furnace, string part) {
        world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
        world.CokeFurnace.SelectMold(furnace, part);
        Require(IndustrialCokeFurnace.PatternId(furnace) == part, "The furnace should switch to the selected mold.");
        Require(world.LoadInput(furnace, "steel_bar", 2) == 2 && world.LoadInput(furnace, "coke", 1) == 1,
            "The mold should accept two of the Steel bars and one Coke made by the player.");
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        world.Collect(furnace);
        Require(world.Backpack[part] == 1, $"The sound pour should yield one {part} for the Workshop.");
    }

    internal static void StartAssembly(World world, Thing workshop) {
        world.Player = world.SteamEngines.Stand(workshop);
        world.SteamEngines.Toggle(workshop);
        Require(workshop.WorkshopWork is { Project: SteamEngines.Item, Step: 0, Progress: 0 },
            "The Workshop should start an engine at the base step.");
    }

    internal static void DeliverEngineParts(World world, Thing workshop) {
        foreach (var (item, count) in (System.ReadOnlySpan<(string, int)>)[("steel_sheet", 2), (SteamEngines.Cylinder, 1), (SteamEngines.Flywheel, 1), ("steel_parts", 2)])
            Require(world.Transfer(world.Backpack, workshop.Inventory, item, count) == count, $"The receiving shelf should take {count} {item}.");
    }

    internal static void FinishAssembly(World world, Thing workshop) {
        world.Player = world.SteamEngines.Stand(workshop);
        world.SteamEngines.Toggle(workshop);
        SafeTick(world, 28, until: () => workshop.WorkshopWork == null);
        Require(workshop.WorkshopWork == null, "The player should complete the fitting steps and move the engine outside.");
    }
}
