using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The trade carts on their trips: a courier pulls each from its trading post to the ferry, rides to Town and back,
/// and pulls it home, where the order is settled.
/// </summary>
public sealed class Carts(World world) {
    /// <summary>How many carts Town has: as many orders can be out at once.</summary>
    public const int Count = 3;
    /// <summary>Metres a second a courier pulls a cart.</summary>
    public const float Speed = 2.2f;
    /// <summary>Where a cart stands by its trading post, measured from the post.</summary>
    internal static readonly Vector2 Stand = Vector2.One;
    /// <summary>Metres from a spot within which a cart is at it, and from its trading post within which it counts as home when it can get no closer.</summary>
    private const float There = .6f, HomeEnough = 2.5f;
    /// <summary>More cells than any order fills, for a box taking a whole load.</summary>
    private const int BoxSlots = 1000;
    internal const string NoWay = "A cart cannot get through. Clear a way between the trading post and the ferry.";

    /// <summary>Where an order's cart sets out from and comes home to.</summary>
    internal Vector2 Home(TradeOrder order) => (world.Find(order.Signpost)?.Pos ?? Terrain.Spawn) + Stand;

    internal void Tick(TradeOrder order, float dt) {
        order.Elapsed += dt;
        if (order.Shove is { } fall) {
            float age = fall.Age + dt;
            order.Shove = age < fall.Duration ? fall with { Age = age } : null;
            return;
        }
        if (world.TreeFalls.Escape.Run(order, dt)) return;
        switch (order.Passage) {
            case Passage.None when order.Back:
                if (Roll(order, Home(order), dt, HomeEnough)) world.Arrive(order);
                break;
            case Passage.None: world.Ferries.Depart(order); break;
            case Passage.Town:
                // A cart whose ferry was lost with its Pier comes back from Town on another.
                order.Back = true;
                world.Ferries.ComeBack(order, Home(order));
                break;
            default: world.Ferries.Advance(order, dt); break;
        }
    }

    /// <summary>
    /// Pulls a cart toward a spot over ground and stairs it can roll on, and returns whether it is there.
    /// One that can get no closer counts as there within <paramref name="nearEnough"/> metres, and as stuck further off.
    /// </summary>
    internal bool Roll(TradeOrder order, Vector2 to, float dt, float nearEnough) {
        float distance = order.Pos.DistanceTo(to);
        if (distance < There) { order.Stuck = false; return true; }
        float step = dt * Speed * world.GravelPaths.SpeedAt(order.Pos) * world.WadingPace(order.Pos);
        bool stuck = !world.Travel(order, to, Math.Min(step, distance), step);
        if (stuck && distance < nearEnough) { order.Stuck = false; return true; }
        if (stuck && !order.Stuck) world.Say(NoWay);
        order.Stuck = stuck;
        return false;
    }

    /// <summary>
    /// A falling tree kills the courier and ends their order. What was on the cart waits in a box beside them:
    /// the crates on the way to Town, what was bought on the way back, or the coins.
    /// </summary>
    internal void Crush(TradeOrder order, Vector2 way) => Die(order, way, Wound.Crushed);

    /// <summary>A falling crown takes a share of a courier's full health and knocks them down beside their cart, which waits for them.</summary>
    internal void HurtByCrown(TradeOrder order, Vector2 away, float share) {
        order.Health -= Worker.FullHealth * share;
        if (order.Health <= 0) Die(order, away, Wound.None);
        else order.Shove ??= new(order.Pos.X, order.Pos.Y, away.Angle(), 0, Left: (order.Id & 1) == 0, Knockdown: true);
    }

    private void Die(TradeOrder order, Vector2 way, Wound wound) {
        var box = world.Add(ThingKind.Grave, world.TreeFalls.BoxSpot(order.Pos, way));
        world.CombatCorpses.Leave(order, way, wound);
        world.S.Orders.Remove(order);
        if (!order.Buying && !order.Back && order.Cargo is Inventory crates) box.Inventory = crates;
        else {
            box.Inventory.Slots = BoxSlots;
            if (order.Buying && order.Back) world.UnloadPurchase(order, box.Inventory, box.Pos);
            else box.Inventory.Add(Inventory.Coins, (int)order.Value);
        }
        bool empty = box.Inventory.UsedSlots == 0;
        if (empty) world.S.Things.Remove(box);
        else box.Inventory.Slots = box.Inventory.UsedSlots + 1;
        world.SayToAll(empty ? "A falling tree killed a courier." : "A falling tree killed a courier. What was on the cart is in a box beside them.");
    }

    /// <summary>About how many seconds until an order's cart is home.</summary>
    public float SecondsLeft(TradeOrder order) => world.Ferries.TripLeft(order, order.Back, Home(order), Speed);
}
