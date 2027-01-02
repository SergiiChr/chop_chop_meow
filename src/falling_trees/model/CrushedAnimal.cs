using System;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>A wild animal a tree killed, left where it was until a day has passed.</summary>
/// <param name="Id">Tells it apart from the others for every window.</param>
/// <param name="Animal">The Badlands animal it was, by its place in <see cref="BadlandsWildlife"/>, or zero for the other kinds.</param>
/// <param name="Whole">Whether the branches killed it, so it lies on its side unflattened.</param>
public readonly record struct CrushedAnimal(int Id, StruckAnimalKind Kind, float X, float Y, float Heading, float At, int Animal = 0, bool Whole = false) {
    [JsonIgnore] public Vector2 Pos => new(X, Y);

    internal bool Valid(float now) => Id > 0 && Enum.IsDefined(Kind) && Pos.IsFinite() && float.IsFinite(Heading) && At <= now
        && Animal >= 0 && Animal < BadlandsWildlife.Count;
}
