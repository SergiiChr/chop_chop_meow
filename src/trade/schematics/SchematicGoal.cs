using System;

namespace ChopChopMeow;

/// <summary>A book's goal reveals the first build or recipe once the settlement reads it.</summary>
internal sealed record SchematicGoal(string Book, string RevealMilestone, string FirstStep, Func<World, bool> FirstStepComplete);
