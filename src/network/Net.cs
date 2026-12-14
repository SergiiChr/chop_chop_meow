using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>The fog the host has uncovered so far, which a joining guest starts from; after that each machine works it out itself.</summary>
internal sealed class Fog {
    public byte[] Explored { get; set; } = [];
    public Dictionary<int, Thing> Remembered { get; set; } = new();
}

/// <summary>
/// Server-client play over ENet; the connection handling comes from This Scalpel Is Mine.
/// Every game runs on a <see cref="Server"/>, which has no player of its own: the window that started it joins it like anyone else.
/// The server's <see cref="World"/> is the only simulation. It sends each player what changed since the last update that player confirmed.
/// Updates are unreliable, so a lost one never holds up the next; the next simply carries its changes too.
/// A player merges them into its copy in place, so open panels and the view keep their objects, and glides what moves.
/// A player walks itself and streams where it stands; any other action goes to the server as a <see cref="Command"/>.
/// Joining sends the key of the player's machine, which the server finds that machine's player in the world's save by.
/// Leaving waits for the server to confirm, so actions still in flight are not lost.
/// Until the owner, the player whose window started the server, opens the game to the network, only this computer can join.
/// </summary>
public partial class Net : Node {
    /// <summary>
    /// The port a game's server takes first and the join popup offers.
    /// A check run passes its own with --default-port, so it stays clear of a game being played and of other check runs.
    /// </summary>
    public static readonly int DefaultPort = Launch.Value("--default-port") is string port ? int.Parse(port) : 24565;
    public const int MaxPlayers = 4;
    /// <summary>ENet drops a peer once a reliable packet stays unanswered this long (or TimeoutMinMsec after TimeoutLimit resends).</summary>
    private const int TimeoutLimit = 64, TimeoutMinMsec = 15000, TimeoutMaxMsec = 45000;
    private const int ThrottleIntervalMsec = 5000;
    /// <summary>Joining gives up on a host that never answers after this long, instead of waiting out the full timeout.</summary>
    private const float ConnectTimeout = 10;
    /// <summary>The pause between a dropped guest's tries to get back in.</summary>
    private const float RetrySeconds = 2;
    /// <summary>Seconds after an action that its answer should arrive in, on anything but a very slow line.</summary>
    public const float AnswerSeconds = .3f;
    public const string LostLine = "Lost the connection to the host.";
    public const string ServerStopped = "The game's server stopped.";
    private const string NotOpened = "The host has not opened the game to other players.";
    internal const float SnapshotInterval = 1 / 30f, InputInterval = .05f;
    private const int ServerId = 1;
    /// <summary>Raised whenever the messages change, so mismatched builds refuse each other.</summary>
    private const int Protocol = 74;
