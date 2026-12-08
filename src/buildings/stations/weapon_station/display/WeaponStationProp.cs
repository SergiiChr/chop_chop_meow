using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// The weapon station: a crafting bench's timber table with a steel plate on its top, a shell press bolted to a
/// turning base in its middle, a tray of shells, a powder tin and a shotgun lying on a cradle at one end.
/// The press turns to whoever works it, and its long lever comes down toward them, driving the ram up into the die.
/// </summary>
public sealed class WeaponStationProp : Prop {
    /// <summary>How high the bench top stands, where the press's base sits.</summary>
    public const float Top = .815f;
    /// <summary>Degrees the lever leans toward the worker at rest, and held all the way down.</summary>
    private const float LeverUp = 54, LeverDown = 94;
    /// <summary>How long the lever is from its pin to the middle of its knob, and how far the ram rises.</summary>
    private const float LeverLength = .5f, RamTravel = .07f;
    private static readonly Vector3 LeverPin = new(0, .2f, .07f);
    private static readonly StandardMaterial3D Cast = Metal("a33b2c", .55f, .4f), Steel = Metal("8f9aa1", .4f, .8f), Dark = Metal("3c4043", .5f, .6f), Knob = Wood("d2a26a", .7f);

    /// <summary>The steel chisel and hammer lying on the top while slotted.</summary>
    public SlottedTool Chisel = null!, Hammer = null!;
    private readonly Node3D press, lever, ram, knob, shell;
    private float pressed;

    public WeaponStationProp() {
        var body = Body;
        Add(body, BenchShape.Wood, BenchShape.Timber, Vector3.Zero);
        Box(body, new Vector3(.5f, .012f, .5f), new Vector3(0, Top + .006f, 0), Dark);
        Chisel = new SlottedTool(body, new Vector3(-.3f, Top, .22f), 80, ("steel_chisel", .02f));
        Hammer = new SlottedTool(body, new Vector3(-.4f, Top, .02f), 100, ("steel_hammer", .034f));
        // A tray of finished shells and a tin of powder at one end.
        Box(body, new Vector3(.19f, .03f, .11f), new Vector3(.4f, Top + .015f, .2f), Knob);
        for (int i = 0; i < 8; i++) {
            var stood = ShotgunShape.Shell(true);
            stood.Position = new Vector3(.335f + i % 4 * .043f, Top + .02f, .178f + i / 4 * .045f);
            body.AddChild(stood);
        }
        Cylinder(body, .05f, .05f, .09f, new Vector3(.45f, Top + .045f, .02f), Dark, sides: 10);
        Cylinder(body, .044f, .044f, .004f, new Vector3(.45f, Top + .092f, .02f), Mat("2b2a2c", .95f), sides: 10);
        // A shotgun on two low cradles along one side of the top.
        foreach (float x in (ReadOnlySpan<float>)[-.33f, .22f]) Box(body, new Vector3(.03f, .04f, .09f), new Vector3(x, Top + .02f, -.23f), Knob);
        var rested = new ShotgunShape();
        rested.Root.Position = new Vector3(-.12f, Top + .075f, -.23f);
        rested.Root.RotationDegrees = new Vector3(0, 90, 0);
        body.AddChild(rested.Root);

        press = Pivot(body, new Vector3(0, Top + .012f, 0));
        Cylinder(press, .11f, .12f, .018f, new Vector3(0, .009f, 0), Dark, sides: 12);
        Box(press, new Vector3(.11f, .05f, .16f), new Vector3(0, .043f, 0), Cast);
        // A C-shaped frame: a back column up to a head that holds the die over the ram.
        Box(press, new Vector3(.07f, .32f, .045f), new Vector3(0, .2f, -.07f), Cast);
        Box(press, new Vector3(.09f, .05f, .15f), new Vector3(0, .355f, -.012f), Cast);
        Cylinder(press, .027f, .027f, .07f, new Vector3(0, .34f, .03f), Dark, sides: 10);
        ram = Pivot(press, new Vector3(0, .068f, .03f));
        Cylinder(ram, .017f, .017f, .16f, new Vector3(0, .08f, 0), Steel, sides: 10);
        Cylinder(ram, .03f, .03f, .012f, new Vector3(0, .166f, 0), Dark, sides: 10);
        shell = ShotgunShape.Shell(false);
        shell.Position = new Vector3(0, .172f, 0);
        ram.AddChild(shell);
        lever = Pivot(press, LeverPin);
        Cylinder(lever, .015f, .015f, LeverLength, new Vector3(0, LeverLength / 2, 0), Steel, sides: 8);
        Box(lever, new Vector3(.036f, .07f, .036f), new Vector3(0, .02f, 0), Dark);
        knob = Pivot(lever, new Vector3(0, LeverLength, 0));
        Sphere(knob, .04f, Vector3.Zero, Knob, segments: 8);
        Press(0);
    }

    /// <summary>The count of the shell being pressed, run on between the server's updates.</summary>
    public readonly LocalClock Pressing = new(.5f);
    /// <summary>Where the middle of the lever's knob is in the world, and a hand's width down the lever from it, for the hands that hold it.</summary>
    public Vector3 KnobAt => knob.GlobalPosition;
    public Vector3 BelowKnob => lever.GlobalTransform * new Vector3(0, LeverLength - .1f, 0);
    /// <summary>How far down the lever is held, from 0 at rest to 1.</summary>
    public float Pressed => pressed;

    /// <summary>Turns the press about the bench's middle so its lever comes down toward a spot on the ground.</summary>
    public void Face(Vector2 worker) {
        var local = Body.GlobalTransform.AffineInverse() * WorldView.To3(worker);
        press.Rotation = new Vector3(0, MathF.Atan2(local.X, local.Z), 0);
    }

    /// <summary>Sets the lever down by a share of its way, with the ram risen as far and a casing standing on it while a shell is pressed.</summary>
    public void Press(float share, bool loaded = false) {
        pressed = Math.Clamp(share, 0, 1);
        lever.RotationDegrees = new Vector3(Mathf.Lerp(LeverUp, LeverDown, pressed), 0, 0);
        ram.Position = new Vector3(0, .068f + RamTravel * pressed, .03f);
        shell.Visible = loaded;
    }
}
