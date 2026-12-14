using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Materials are drawn from the receiving shelf when work first starts on this step.</summary>
internal sealed record WorkshopStep(string Name, float Seconds, Dictionary<string, int> Materials, string? Component = null, Vector3 ComponentAt = default);
