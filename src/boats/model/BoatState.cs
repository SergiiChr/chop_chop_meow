namespace ChopChopMeow;

/// <summary>A boat's bow points from world X toward world Z as its heading increases. A free boat has no pier.</summary>
public sealed class BoatState {
    public float Heading { get; set; }
    public float Speed { get; set; }
    public float TurnSpeed { get; set; }
    public int Thrust { get; set; }
    public int Helm { get; set; }
    public int PierId { get; set; }
    public int Berth { get; set; }
}
