using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The rock that closes the pass in <paramref name="world"/>: sections in a row along the trail, each of which a blast
/// within reach brings down for good.
/// </summary>
public sealed class MountainPass(World world) {
    /// <summary>How many sections of rock stand on the trail.</summary>
    public const int Sections = 7;
    /// <summary>The world's Y at the valley's side of the first section and at the Badlands' side of the last.</summary>
    private const float From = 9, To = -41;
    /// <summary>Metres of trail one section covers.</summary>
    public const float SectionLength = (From - To) / Sections;

    /// <summary>The world's Y at a section's valley side and at its Badlands side.</summary>
    public static (float Valley, float Badlands) Span(int section) => (From - section * SectionLength, From - (section + 1) * SectionLength);

    /// <summary>Whether a blast has brought a section down.</summary>
    public bool Cleared(int section) => (world.S.PassCleared >> section & 1) != 0;

    /// <summary>Whether every section is down, so the valley and the Badlands are joined.</summary>
    public bool Open => world.S.PassCleared == (1 << Sections) - 1;

    /// <summary>Whether standing rock is in the way at a point of the trail.</summary>
    public bool Blocks(Vector2 at) =>
        at.Y < From && at.Y > To && PassTerrain.Contains(at) && !Cleared(Math.Min(Sections - 1, (int)((From - at.Y) / SectionLength)));

    /// <summary>Metres from standing rock at which a player on the trail is told what it takes.</summary>
    private const float NoticeReach = 2;
    internal const string Notice = "Rock blocks the trail. An explosive charge could bring it down.";

    /// <summary>Tells the acting player once, each time they walk up to standing rock on the trail, what could clear it.</summary>
    internal void Tick() {
        var person = world.S.Actor;
        var at = person.Pos;
        bool near = person.CaveFloor == null && PassTerrain.Contains(at)
            && (Blocks(at + Vector2.Up * NoticeReach) || Blocks(at + Vector2.Down * NoticeReach));
        if (near && !person.PassNotice) world.Say(Notice);
        person.PassNotice = near;
    }

    /// <summary>Brings down every standing section within a surface blast's reach, and tells which came down, one bit each.</summary>
    internal int Blast(Vector2 at, float? caveFloor) {
        if (caveFloor != null) return 0;
        int before = world.S.PassCleared;
        for (int section = 0; section < Sections; section++) {
            var (valley, badlands) = Span(section);
            float y = Math.Clamp(at.Y, badlands, valley), middle = PassTerrain.Centre(y);
            var nearest = new Vector2(Math.Clamp(at.X, middle - PassTerrain.HalfWidth, middle + PassTerrain.HalfWidth), y);
            if (at.DistanceSquaredTo(nearest) <= Explosives.BlastRadius * Explosives.BlastRadius) world.S.PassCleared |= 1 << section;
        }
        int fallen = world.S.PassCleared & ~before;
        for (int section = 0; section < Sections; section++) if ((fallen >> section & 1) != 0) Litter(section);
        return fallen;
    }

    /// <summary>Stone in each loose heap a fallen section leaves, and how far from the trail's middle its small deposits lie, which leaves the middle to walk.</summary>
    private const int LooseStone = 2;
    private const float DepositAside = 1.35f;

    /// <summary>
    /// Leaves what a fallen section breaks into where it stood: two small stone deposits by the trail's edges and three
    /// heaps of loose stone, all in its middle third, which leaves room at each end to put the next charge down.
    /// That charge's blast reaches them as it does any stone.
    /// </summary>
    private void Litter(int section) {
        var (valley, badlands) = Span(section);
        for (int deposit = 0; deposit < 2; deposit++) {
            // The two lie on opposite sides, and the sides swap from one section to the next.
            float side = (deposit + section) % 2 == 0 ? DepositAside : -DepositAside;
            world.Add(ThingKind.Stone, On(.38f + .24f * deposit, side), World.SmallStonePile).Small = true;
        }
        for (int heap = 0; heap < 3; heap++)
            world.Add(ThingKind.LooseStone, On(.35f + .15f * heap, .9f * MathF.Sin(section * 2.3f + heap * 1.9f)), LooseStone);

        Vector2 On(float along, float aside) {
            float y = Mathf.Lerp(valley, badlands, along);
            return new Vector2(PassTerrain.Centre(y) + aside, y);
        }
    }

    /// <summary>Whether a save's cleared sections are ones the pass has.</summary>
    internal static bool Valid(int cleared) => (uint)cleared < 1u << Sections;
}
