using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Developer review fixture for <c>--shotgun-scene</c>: a player with a makeshift shotgun on open ground at dusk, moved
/// by a script through the game's own keys and rules, for a look at the aim, the stepping, the shot, the reload, the
/// kills from close by, the butt stroke and the weapon station's press.
/// </summary>
public sealed partial class ShotgunReview : Node {
    /// <summary>The scenes <c>--shotgun-scene</c> takes.</summary>
    public static readonly string[] Scenes = { "aim", "step", "shoot", "sprint", "kill", "people", "butt", "press" };
    public World World = null!;
    public WorldView View = null!;
    public string Scene = "";
    private readonly WalkKeys keys = new();
    private (float At, Action Do)[] script = Array.Empty<(float, Action)>();
    private int next;
    private float time;
    private string gun = "";
    /// <summary>Degrees a second the aim turns, and the wolf it stays on instead while one is given.</summary>
    private float sweep;
    private Wolf? target;

    public override void _Ready() {
        if (!Scenes.Contains(Scene)) throw new ArgumentException($"--shotgun-scene takes {string.Join(", ", Scenes)}, not {Scene}");
        // Dusk, when wolves are out and there is still light to see by, with the dens kept shut.
        World.S.Time = World.Data.DaySeconds * (World.Data.DuskStarts + .012f);
        World.S.DensOut = (1 << WolfPatrols.Dens.Length) - 1; World.S.DenHours = 24;
        World.S.Wolves.Clear();
        // Nothing waits to be made by hand, which would have the player squat over it.
        World.S.Actor.Crafting.Clear(); World.S.Actor.Making = "";
        World.Player = Terrain.Point(96, -3);
        World.S.Things.RemoveAll(thing => thing.Pos.DistanceTo(World.Player) < 16 && thing.Kind != ThingKind.Water);
        var carried = World.Shotguns.NewEmpty();
        carried.Contents!.Add(Shotguns.Shell, Shotguns.Barrels);
        World.S.Backpack.Add(carried); World.S.Backpack.Add(Shotguns.Shell, 8);
        gun = carried.Key;
        World.SelectInHand(gun);
        Aim(0);
        // With --shotgun-first-person the scene is seen from the player's eyes, looking the way it first aims.
        if (Launch.Has("--shotgun-first-person")) { View.FirstPersonPreview = true; View.Face(Vector2.Right); }
        script = Scene switch {
            // Standing, the aim goes right round and back.
            "aim" => new (float, Action)[] { (.6f, () => sweep = 120), (3.6f, () => sweep = -200), (5.4f, () => sweep = 0) },
            // The aim stays on a wolf while the player steps toward it, away from it and to each side, then stops.
            "step" => new (float, Action)[] {
                (0, () => target = Still(new Vector2(9, 0))),
                (.8f, () => keys.Hold(1, 0)), (2, () => keys.Hold(0, 1)), (3.2f, () => keys.Hold(-1, 0)), (4.4f, () => keys.Hold(0, -1)),
                (5.6f, () => keys.Hold(1, 1)), (6.6f, () => keys.Hold()),
            },
            // Both barrels at a wolf 11 m off, the reload, then one more on the move.
            "shoot" => new (float, Action)[] {
                (0, () => target = Still(new Vector2(11, 0))),
                (1, Shoot), (1.8f, Shoot), (5.2f, () => keys.Hold(0, 1)), (5.8f, Shoot), (6.6f, () => keys.Hold()),
            },
            // A sprint lowers the gun across the body; it comes back up when the sprint ends.
            "sprint" => new (float, Action)[] {
                (0, () => target = Still(new Vector2(14, 0))),
                (1, () => keys.Hold(1, 0, true)), (2.6f, () => keys.Hold(1, 0)), (3.4f, () => keys.Hold()), (4, () => keys.Hold(-1, 0, true)), (5.2f, () => keys.Hold()),
            },
            // Wolves come to 3 m one after another and each takes a shot.
            "kill" => new (float, Action)[] {
                (0, () => target = Still(new Vector2(3, 0))), (1, Shoot),
                (2, () => target = Still(new Vector2(0, 3))), (2.9f, Shoot),
                (6, () => target = Still(new Vector2(-3, 0))), (6.9f, Shoot),
                (7.9f, () => target = Still(new Vector2(0, -3))), (8.8f, Shoot),
            },
            // A worker and another player 3 m off each take a shot, beside two workers' bodies a close shot left
            // earlier: one with an arm off and one with a hole in the head.
            "people" => new (float, Action)[] {
                (0, () => {
                    World.S.Workers.Add(new Worker { Id = World.S.NextId++, Name = "Review worker", Pos = World.Player + new Vector2(3, 0) });
                    World.Arrive("review-guest", 7).Pos = World.Player + new Vector2(0, 3);
                    World.CombatCorpses.Leave(new Worker { Pos = World.Player + new Vector2(-2.5f, -1.5f) }, Vector2.Left, Wound.RightArm);
                    World.CombatCorpses.Leave(new Worker { Pos = World.Player + new Vector2(-2.5f, 1.5f) }, Vector2.Left, Wound.Head);
                }),
                (.5f, () => Aim(0)), (1.2f, Shoot), (2.2f, () => Aim(90)), (3, Shoot),
            },
            // The butt driven at a wolf an arm's length off.
            "butt" => new (float, Action)[] {
                (0, () => target = Still(new Vector2(1.1f, 0))),
                (1, Butt), (2.2f, Butt),
            },
            // The player works a weapon station's press through three shells.
            _ => new (float, Action)[] {
                (0, () => {
                    var station = World.Add(ThingKind.WeaponStation, World.Player + new Vector2(1.1f, 0));
                    station.Inventory.Add(Shotguns.Casing, 3); station.Inventory.Add(Explosives.Powder, 3); station.Inventory.Add("steel_parts", 3);
                    World.SelectInHand("");
                    World.QueueBatch(station, Shotguns.Shell, 3);
                }),
            },
        };
    }

    /// <summary>A wolf that stands where it is put, facing the player, for as long as the scene lasts.</summary>
    private Wolf Still(Vector2 from) {
        var wolf = new Wolf { Pos = World.Player + from, Heading = (-from).Angle(), Target = World.Me.Id, Howl = 60, HowlLength = 60 };
        World.S.Wolves.Add(wolf);
        return wolf;
    }

    /// <summary>Metres off the spot an aim with no wolf to follow is on, at the height of a wolf's body.</summary>
    private const float AimsOut = 10;

    private void Aim(float degrees) { target = null; View.ReviewAim = World.Shotguns.AimAtBody(World.Player + Vector2.FromAngle(Mathf.DegToRad(degrees)) * AimsOut); }

    private void Shoot() {
        if (View.ReviewAim is var (way, pitch)) World.Shotguns.Shoot(way, pitch, gun);
    }

    private void Butt() => World.Attack(View.ReviewAim?.Way ?? Vector2.Right, gun);

    /// <summary>Runs the script up to this frame and keeps the aim turning, or on the wolf it was given.</summary>
    public override void _Process(double delta) {
        float dt = Math.Min((float)delta, .1f);
        time += dt;
        while (next < script.Length && script[next].At <= time) script[next++].Do();
        // A scene keeps its player fed and whole, so it can be looked at for as long as it runs.
        World.S.Hunger = World.S.Thirst = 100;
        if (target != null && World.S.Wolves.Contains(target)) View.ReviewAim = World.Shotguns.AimAtBody(target.Pos);
        else if (sweep != 0 && View.ReviewAim is var (way, _))
            View.ReviewAim = World.Shotguns.AimAtBody(World.Player + way.Normalized().Rotated(Mathf.DegToRad(sweep) * dt) * AimsOut);
    }

    public override void _ExitTree() => keys.Hold();
}
