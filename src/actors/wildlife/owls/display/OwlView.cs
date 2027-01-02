using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the server's owl flights between world updates.</summary>
internal sealed class OwlView {
    private sealed class Flight {
        public readonly OwlModel Model = new();
        public int Seen;
        public float Age, Climbing;
    }

    private readonly Dictionary<int, Flight> flights = new();
    private readonly List<int> gone = new();
    private int revision;

    public void Sync(World world, Node3D scene, float dt, bool replaced, Func<Vector2, bool> drawsAt) {
        if (replaced) {
            foreach (var flight in flights.Values) flight.Model.Root.QueueFree();
            flights.Clear();
        }
        revision++;
        foreach (var owl in world.Owls.Flights) {
            bool visible = !world.Caves.Underground && drawsAt(owl.Pos);
            if (!flights.TryGetValue(owl.Id, out var flight)) {
                if (!visible) continue;
                flight = new Flight();
                flight.Model.Root.Position = owl.FlightPosition;
                flight.Model.Root.Rotation = new Vector3(owl.Pitch, MathF.PI / 2 - owl.Heading, 0);
                scene.AddChild(flight.Model.Root);
                flights.Add(owl.Id, flight);
            }
            var root = flight.Model.Root;
            flight.Seen = revision;
            if (!visible) { root.Hide(); continue; }
            float blend = root.Visible ? 1 - MathF.Exp(-28 * dt) : 1;
            root.Show();
            root.Position = root.Position.Lerp(owl.FlightPosition, blend);
            root.Rotation = new Vector3(Mathf.Lerp(root.Rotation.X, owl.Pitch, blend),
                Mathf.LerpAngle(root.Rotation.Y, MathF.PI / 2 - owl.Heading, blend), 0);
            // Branches bring one down flat with its wings spread.
            bool downed = world.TreeFalls.Downed(StruckAnimalKind.Owl, owl.Id) != null;
            if (!downed) flight.Age += dt;
            flight.Climbing = Mathf.MoveToward(flight.Climbing, owl.Hunting || downed ? 0 : 1, 6 * dt);
            flight.Model.Pose(flight.Age, root.Position.Y - world.WalkingHeight(new Vector2(root.Position.X, root.Position.Z)), flight.Climbing);
        }

        gone.Clear();
        foreach (var (id, flight) in flights) if (flight.Seen != revision) gone.Add(id);
        foreach (int id in gone) {
            flights[id].Model.Root.QueueFree();
            flights.Remove(id);
        }
    }
}
