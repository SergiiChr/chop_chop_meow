using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the named workers filling a building's crew slots and dims the ones left free.</summary>
internal sealed partial class WorkerHats : HBoxContainer {
    private readonly TextureRect[] hats;
    private readonly string?[] names;

    internal WorkerHats(int limit, string slotName) {
        AddThemeConstantOverride("separation", 8);
        hats = new TextureRect[limit];
        names = new string?[limit];
        var hardHat = Icons.Of("hardhat");
        for (int i = 0; i < limit; i++) {
            var hat = Style.Icon(hardHat, 30);
            hat.Name = $"{slotName}_{i + 1}";
            hat.MouseFilter = MouseFilterEnum.Pass;
            hat.Modulate = Style.Unready;
            AddChild(hats[i] = hat);
        }
    }

    /// <summary>Shows qualifying workers in crew order, returning how many qualified even if no slots remain.</summary>
    internal int Refresh(World world, Thing place, Func<Worker, Thing, bool> occupies) {
        int count = 0;
        foreach (var worker in world.Workers) {
            if (!occupies(worker, place)) continue;
            if (count < hats.Length) ShowHat(count, worker.Name);
            count++;
        }
        for (int i = count; i < hats.Length; i++) ShowHat(i, null);
        return count;
    }

    private void ShowHat(int index, string? name) {
        if (name == names[index]) return;
        names[index] = name;
        hats[index].Modulate = name == null ? Style.Unready : Colors.White;
        hats[index].TooltipText = name ?? "";
    }
}
