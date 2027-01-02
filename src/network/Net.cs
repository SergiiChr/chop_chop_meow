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
    public byte[]? BadlandsExplored { get; set; }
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
    private const int Protocol = 153;
    /// <summary>Furthest anything glides; anything further jumps.</summary>
    internal const float MaxStep = 3;
    /// <summary>Updates both sides remember, about six seconds' worth; a player that confirmed none of the last this many gets the whole world again.</summary>
    private const int History = 192;
    /// <summary>Largest update sent unreliably; ENet splits anything bigger, and losing any piece loses all of it.</summary>
    private const int PacketSize = 1200;
    /// <summary>How long leaving waits for the server to confirm it has every action sent.</summary>
    private const int FarewellMsec = 2000;
    // Updates and the steady streams go on their own channels: unreliable messages wait behind a lost reliable one on the same channel.
    private const int StreamChannel = 1, BulkChannel = 2;

    public World World = null!;
    /// <summary>The key this machine joins with, which the server's world stores its player under.</summary>
    public string Key = "";
    /// <summary>Tells this window from another on the same machine, which has the same key.</summary>
    private static readonly int Window = OS.GetProcessId();
    /// <summary>Seconds a dropped guest keeps trying to get back in; the network check shortens it to see a guest give up.</summary>
    public float ReconnectLimit = 120;
    public event Action<string>? Said;
    /// <summary>The server made a mine or worker for this player, which an update will bring.</summary>
    public event Action<int>? Made;
    public event Action<string, Vector2>? Heard;
    public event Action<int, ActorAction, Vector2>? Acted;
    /// <summary>The local swing request can be shown provisionally before it reaches the server.</summary>
    internal event Action<int, Command>? WindupRequested;
    /// <summary>The server started the requested swing, before the usual action notification.</summary>
    internal event Action<int, ActorAction, Vector2>? WindupConfirmed;
    internal event Action<int>? WindupRejected;
    internal event Action<CombatImpact>? CombatImpacted;
    internal event Action<WorkerSafetyIncident>? WorkerSafetyIncidentSeen;
    /// <summary>A player's shotgun went off on the server.</summary>
    public event Action<Shot>? ShotSeen;
    public event Action<bool>? Joined;
    /// <summary>A joined game's line dropped and the guest has started trying to get back in.</summary>
    public event Action? Disconnected;
    /// <summary>Whole seconds left of trying to get back in, raised as they change.</summary>
    public event Action<int>? Reconnecting;
    /// <summary>A joined game ended; the reason says why.</summary>
    public event Action<string>? Left;
    public event Action<string>? Failed;
    /// <summary>Server: saves the world to a slot the owner asked for and returns what to tell them.</summary>
    public Func<int, string>? Saver;
    /// <summary>Server: the owner has gone, which ends the game.</summary>
    public event Action? OwnerLeft;

    private int port;
    // Guest: time left to get back in after a drop, the pause before the next try and the seconds last shown.
    private float reconnectLeft, retryIn;
    private int shownLeft;
    private bool welcomed, leaving, farewell;
    private float sendClock, answerLeft;
    // Guest: counts what it sends, so the host can tell a position report from before an action.
    private int stamp;
    private readonly HashSet<int> pendingWindups = new();
    // Server: the request a swing can confirm while its command runs synchronously.
    private (int Player, int Order) answeringWindup;
    private SceneTreeTimer? connectTimer;
    private ulong joinStarted;
    // A guest's copy glides workers, wolves and the other players toward where the host last put them.
    private readonly Dictionary<object, Vector2> goals = new();
    // The host glides each guest toward where it says it stands, while no respawn or other move by the simulation has come since.
    private readonly Dictionary<int, (Vector2 At, int Warp)> walks = new();
    // Server: the latest stamp heard from each player, and the players holding the game with a menu open.
    private readonly Dictionary<int, int> heard = new();
    private readonly HashSet<int> holding = new();
    // Server: sounds the world has made, so an action can tell whether it made one.
    private int echoes;
    // Server: the window each player plays from.
    private readonly Dictionary<int, int> windows = new();
    // Server: the owner's machine key, its peer once joined, and whether other computers may join.
    private string owner = "";
    private int ownerId;
    private bool open;
    // Host: the world by entry as each recent update had it, and the last update each guest confirmed.
    private int sequence;
    private readonly Dictionary<int, Snapshot> sent = new();
    private readonly Dictionary<int, int> acked = new();
    // Guest: the world by entry as recent updates had it, and the update its copy shows now.
    private readonly Dictionary<int, Snapshot> received = new();
    private Snapshot applied;
    private int appliedSequence;
    private int torchCancelOrder, torchCanceledThrough;
    private int recipePickOrder;
    private (int Station, int LastUpdate, bool Blocked, bool Fuel)? recipePickReply;
    private Dictionary<int, int> work = new();
    private readonly WorldUpdates updates = new();
    // Reused while a guest merges an update into its copy.
    private readonly List<EntryKey> differing = new();
    private readonly List<object> gone = new();
    private bool geologistBite;
    private readonly HashSet<int> biteTargets = new();

    /// <remarks>
    /// It runs ahead of every other node each frame, so the copy has glided on before the view draws it, and every body is
    /// drawn where the copy has it that frame.
    /// </remarks>
    public Net() { applied = updates.Empty(); ProcessPriority = -1; }

    public bool Online => Multiplayer.MultiplayerPeer is not OfflineMultiplayerPeer;
    /// <summary>Kept apart from IsServer, which errors once a lost connection has closed the peer.</summary>
    public bool Hosting { get; private set; }
    public bool Connecting => Online && !Hosting && !welcomed;
    public bool Retrying => reconnectLeft > 0;
    /// <summary>The server's address as typed, set once joined, for the popup to offer next time.</summary>
    public string Address { get; private set; } = "";
    /// <summary>The port of the game this window joined.</summary>
    public int Port => port;
    /// <summary>The server says this window's player owns the game, so it saves, loads and opens it to others.</summary>
    public bool Owning { get; private set; }
    /// <summary>The owner has opened the game to other players.</summary>
    public bool Opened { get; private set; }
    /// <summary>An action went out just now, so the screen should show its answer as soon as it comes.</summary>
    public bool AwaitingAnswer => answerLeft > 0;
    /// <summary>Server: the last update sent.</summary>
    public int LastUpdate => sequence;
    /// <summary>The update this window's copy shows.</summary>
    public int ShownUpdate => appliedSequence;
    /// <summary>Server: whether every player has a menu open, which holds the world still.</summary>
    public bool Held {
        get {
            foreach (var p in World.Players) if (!holding.Contains(p.Id)) return false;
            return World.Players.Count > 0;
        }
    }

    public override void _Ready() {
        // Guests only hear about each other from the host's messages and updates.
        if (Multiplayer is SceneMultiplayer scene) scene.ServerRelay = false;
        // A server saying goodbye before it closes keeps its players as they are, as closing at once did.
        Multiplayer.PeerDisconnected += id => { if (Hosting && !leaving) { Log($"Server: peer {id} disconnected."); Forget((int)id); } };
        Multiplayer.ConnectedToServer += () => {
            Log($"Reached {Address}:{port} in {Time.GetTicksMsec() - joinStarted} ms; saying hello with protocol {Protocol}, key {Short(Key)}, window {Window}.");
            connectTimer = null; RpcId(ServerId, MethodName.Hello, Protocol, Key, Window);
        };
        Multiplayer.ConnectionFailed += () => Fail("Could not reach the host.");
        Multiplayer.ServerDisconnected += Dropped;
        Multiplayer.PeerConnected += id => {
            if (!Hosting || Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer enet) return;
            var peer = enet.GetPeer((int)id);
            Log($"Server: peer {id} connected from {peer.GetRemoteAddress()}:{peer.GetRemotePort()}.");
            TolerateLag(peer); SendEveryUpdate(peer);
        };
    }

    /// <summary>Prints a line about joining, hosting or leaving, stamped with the clock time so the window's and server's lines line up.</summary>
    public static void Log(string message) => GD.Print($"NET {DateTime.Now:HH:mm:ss.fff}: {message}");

    /// <summary>The start of a machine key, enough to tell machines apart in the log.</summary>
    private static string Short(string key) => key.Length > 8 ? key[..8] : key;

    private static void TolerateLag(ENetPacketPeer peer) => peer.SetTimeout(TimeoutLimit, TimeoutMinMsec, TimeoutMaxMsec);

    /// <summary>
    /// ENet reads a hitch, such as loading a game, as a slow line and sends one update in 32 for seconds; each is small and the next replaces it, so this turns that off.
    /// Both ends take the setting from this call, which needs a line that is up.
    /// </summary>
    private static void SendEveryUpdate(ENetPacketPeer peer) => peer.ThrottleConfigure(ThrottleIntervalMsec, (int)ENetPacketPeer.PacketThrottleScale, 0);

    /// <summary>Server: takes players, only from this computer until the player whose machine has <paramref name="ownerKey"/> opens the game.</summary>
    public Error Serve(int port, string ownerKey) {
        var peer = new ENetMultiplayerPeer();
        var error = peer.CreateServer(port, MaxPlayers);
        if (error != Error.Ok) { Log($"Server: could not serve on port {port}: {error}."); return error; }
        Log($"Server: listening on UDP port {port} on every address, owner key {Short(ownerKey)}.");
        Multiplayer.MultiplayerPeer = peer; Hosting = true; owner = ownerKey;
        World.Relay = Tell; World.Made = (player, id) => RpcId(player, MethodName.MadeForYou, id);
        World.PlaceBiteTarget = PlaceBiteTarget;
        return Error.Ok;
    }

    public Error Join(string ip, int port) {
        Disconnect();
        Log($"Joining {ip}:{port}.");
        var peer = new ENetMultiplayerPeer();
        var error = peer.CreateClient(ip, port);
        if (error != Error.Ok) { Log($"Could not start a connection to {ip}:{port}: {error}."); return error; }
        if (peer.GetPeer(ServerId) is { } host) TolerateLag(host);
        Multiplayer.MultiplayerPeer = peer;
        Address = ip; this.port = port; joinStarted = Time.GetTicksMsec();
        // The connect attempt itself would wait out the whole lag timeout; a host that never answers fails sooner.
        var timer = GetTree().CreateTimer(ConnectTimeout); connectTimer = timer;
        timer.Timeout += () => {
            if (timer != connectTimer || !Connecting) return;
            // A dropped guest's tries most likely meet a host that is restarting or loading, not a blocked port.
            if (!Retrying) Log($"Nothing at {ip}:{port} answered over UDP: no game is served there, or a firewall or router drops the packets.");
            Fail($"The host didn't answer within {ConnectTimeout:0} seconds.");
        };
        return Error.Ok;
    }

    /// <summary>Ends a joined game, after the server has every action already sent.</summary>
    /// <param name="comingBack">The player may come back, so the owner's server stays up a while for them.</param>
    public void Leave(bool comingBack = false) {
        reconnectLeft = 0;
        Disconnect(comingBack);
    }

    /// <summary>Closes the line to a server that has died, which would never answer a goodbye.</summary>
    public void Abandon() {
        welcomed = false;
        Leave();
    }

    /// <summary>Closes the line and clears what belonged to it, keeping any tries to get back in going.</summary>
    private void Disconnect(bool comingBack = false) {
        if (leaving) return;
        leaving = true;
        if (welcomed && Multiplayer.MultiplayerPeer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected) {
            // Actions already sent arrive before this, so the player the server keeps has them all.
            farewell = false; RpcId(ServerId, MethodName.Bye, comingBack);
            // The owner's server closes instead of answering, unless they are coming back, so the line going tells that window it is done.
            for (ulong until = Time.GetTicksMsec() + FarewellMsec; !farewell && Multiplayer.MultiplayerPeer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected && Time.GetTicksMsec() < until; OS.DelayMsec(5)) Multiplayer.Poll();
            if (farewell || !Owning || comingBack) Log(farewell ? "The server confirmed the goodbye." : "Left without the server confirming the goodbye.");
        }
        if (Hosting && Multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet) {
            // Closing tells each guest once, and a guest that misses it waits over a minute for ENet to give up on the line.
            // A disconnect ENet resends until the guest answers reaches it even on a lossy line, so guests hear first.
            foreach (int id in Multiplayer.GetPeers()) enet.GetPeer(id)?.PeerDisconnect();
            for (ulong until = Time.GetTicksMsec() + FarewellMsec; Multiplayer.GetPeers().Length > 0 && Time.GetTicksMsec() < until; OS.DelayMsec(5)) Multiplayer.Poll();
        }
        if (Online) { Log(Hosting ? "Server: closed." : "Closed the line to the server."); Multiplayer.MultiplayerPeer.Close(); }
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer(); Hosting = false;
        World.Host = null; World.Relay = null; World.Made = null; World.LocalId = 1;
        World.PlaceBiteTarget = null;
        foreach (int order in pendingWindups) WindupRejected?.Invoke(order);
        pendingWindups.Clear();
        welcomed = farewell = open = false; Owning = Opened = false; owner = ""; ownerId = 0; connectTimer = null; stamp = 0; goals.Clear(); walks.Clear(); heard.Clear(); holding.Clear(); windows.Clear();
        sequence = 0; acked.Clear(); appliedSequence = 0; work = new(); World.ReportedCrossings.Clear();
        torchCancelOrder = torchCanceledThrough = 0;
        recipePickOrder = 0; recipePickReply = null; World.PendingRecipePick = null;
        foreach (var snapshot in sent.Values) updates.Release(snapshot);
        foreach (var snapshot in received.Values) updates.Release(snapshot);
        sent.Clear(); received.Clear(); applied = updates.Empty();
        leaving = false;
    }

    /// <summary>Server: a player has gone, by saying goodbye or losing the line.</summary>
    private void Forget(int id) {
        walks.Remove(id); acked.Remove(id); heard.Remove(id); holding.Remove(id); windows.Remove(id);
        if (World.PlayerById(id) is PlayerState player) player.ReportedCrossing = default;
        World.Depart(id);
        if (id != ownerId) return;
        Log("Server: the owner left, which ends the game.");
        OwnerLeft?.Invoke();
    }

    private void Fail(string reason) { Log(Retrying ? $"A try to get back in failed: {reason}" : $"Join failed: {reason}"); Disconnect(); Failed?.Invoke(reason); }

    private void End(string reason) { Log($"Left the game: {reason}"); Leave(); Left?.Invoke(reason); }

    /// <summary>The line to the host closed: a guest that was in the game tries to get back in on its own.</summary>
    private void Dropped() {
        // The farewell's wait polls the line, so a drop can arrive inside Disconnect, which finishes on its own.
        if (leaving) return;
        Log("The server closed the line.");
        if (Retrying) Disconnect();
        // Nothing brings a stopped server on this computer back, so its window does not wait for one.
        else if (Owning) End(ServerStopped);
        else if (!welcomed) End(LostLine);
        else {
            Disconnect();
            Log($"Trying to get back in for {ReconnectLimit:0} seconds.");
            reconnectLeft = ReconnectLimit; retryIn = RetrySeconds; shownLeft = 0;
            Disconnected?.Invoke();
        }
    }

    private void Retry(float dt) {
        reconnectLeft -= dt;
        if (reconnectLeft <= 0) { End(LostLine); return; }
        int left = (int)MathF.Ceiling(reconnectLeft);
        if (left != shownLeft) { shownLeft = left; Reconnecting?.Invoke(left); }
        if (!Online && (retryIn -= dt) <= 0) { retryIn = RetrySeconds; Join(Address, port); }
    }

    // ---------- Joining ----------

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Hello(int protocol, string key, int window) {
        int id = Multiplayer.GetRemoteSenderId();
        // Closing still polls the line for goodbyes, when every guest's side of it is already going, so nobody can be welcomed.
        if (!Hosting || leaving || World.Players.Any(p => p.Id == id)) return;
        Log($"Server: hello from peer {id} on {(Local(id) ? "this computer" : "another computer")}: protocol {protocol}, key {Short(key)}, window {window}.");
        var stale = World.Players.Find(p => p.Key == key);
        string? refusal = protocol != Protocol ? "The host runs a different version of the game."
            // Until the owner opens the game, only the owner's own window gets in; another window on the same machine waits like any guest.
            : !open && (key != owner || !Local(id)) ? NotOpened
            : key == "" ? "This computer has no key to join with."
            // Another window on the same machine has the same key, and must not take the player from the one playing.
            : stale != null && windows.GetValueOrDefault(stale.Id) != window ? "This computer is already in this game."
            : null;
        if (refusal != null) { Log($"Server: refused peer {id}: {refusal}"); RpcId(id, MethodName.Refused, refusal); return; }
        if (key == owner) ownerId = id;
        // A machine back after its line dropped takes its player over from the old line, which the server may not have noticed has gone.
        if (stale != null) {
            Forget(stale.Id);
            if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet) enet.GetPeer(stale.Id)?.PeerDisconnectNow();
        }
        World.Arrive(key, id); windows[id] = window;
        // The welcome is the guest's first update, which later ones build on.
        var entries = Remember(updates.Capture(World, Held));
        acked[id] = sequence;
        var world = updates.Delta(entries, null).ToArray();
        var fog = WorldUpdates.Pack(new Fog { Explored = World.S.Explored, BadlandsExplored = World.S.BadlandsExplored, Remembered = World.S.Remembered });
        Log($"Server: welcomed peer {id}{(key == owner ? " as the owner" : "")}{(stale != null ? ", back from a dropped line" : "")}, sending {world.Length + fog.Length} bytes of world and fog.");
        RpcId(id, MethodName.Welcome, id, key == owner, sequence, world, fog);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Refused(string reason) {
        Log($"The server refused: {reason}");
        // A host that loaded a game has not opened it again yet, so a dropped guest goes on trying.
        if (Retrying && reason == NotOpened) Disconnect();
        else if (Retrying) End(reason); else Fail(reason);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Welcome(int id, bool owning, int update, byte[] packed, byte[] fog) {
        Log($"Welcomed as player {id}{(owning ? ", owning the game" : "")}, {Time.GetTicksMsec() - joinStarted} ms after starting to join, with {packed.Length + fog.Length} bytes of world and fog.");
        var uncovered = WorldUpdates.Unpack<Fog>(fog);
        // An empty world with a stand-in for this player, which the first update fills in.
        var state = new SaveState { Explored = uncovered.Explored, BadlandsExplored = uncovered.BadlandsExplored, Remembered = uncovered.Remembered };
        state.Players[0].Id = id;
        World.Mirror(state, state.Players, id);
        welcomed = true; Owning = owning;
        Take(update, 0, packed);
        World.Host = Send;
        bool back = Retrying;
        reconnectLeft = 0;
        Joined?.Invoke(back);
    }

    /// <summary>Whether a peer joins from this computer.</summary>
    private bool Local(int id) => Multiplayer.MultiplayerPeer is ENetMultiplayerPeer enet && enet.GetPeer(id)?.GetRemoteAddress() is "127.0.0.1" or "::1";

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Bye(bool comingBack) {
        if (!Hosting || Guest() is not PlayerState p) return;
        Log($"Server: peer {p.Id} said goodbye{(comingBack ? ", coming back" : "")}.");
        // The owner's next hello makes them the owner again.
        if (comingBack && p.Id == ownerId) ownerId = 0;
        if (p.Id != ownerId) RpcId(p.Id, MethodName.Farewell);
        Forget(p.Id);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Farewell() => farewell = true;

    // ---------- What only the owner, or each player, asks of the server ----------

    /// <summary>Lets other computers join this game.</summary>
    public void Open() { RpcId(ServerId, MethodName.Opening); Opened = true; }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Opening() {
        if (!Hosting || Multiplayer.GetRemoteSenderId() != ownerId) return;
        open = true;
        Log("Server: the owner opened the game to other computers.");
    }

    /// <summary>Asks the server to save the world to a slot; the server says how it went.</summary>
    public void Save(int slot) => RpcId(ServerId, MethodName.Saving, slot);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Saving(int slot) {
        int id = Multiplayer.GetRemoteSenderId();
        if (Hosting && id == ownerId && Saver?.Invoke(slot) is string said) RpcId(id, MethodName.Told, said);
    }

    /// <summary>Server: tells the owner something, such as how an autosave went.</summary>
    public void TellOwner(string message) { if (ownerId != 0) RpcId(ownerId, MethodName.Told, message); }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void MadeForYou(int id) => Made?.Invoke(id);

    /// <summary>Tells the server this player has a menu open or closed; the world stands still while everyone has one open.</summary>
    public void Hold(bool held) { if (welcomed) RpcId(ServerId, MethodName.Holding, held); }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Holding(bool held) {
        if (!Hosting || Guest() is not PlayerState p) return;
        if (held) holding.Add(p.Id); else holding.Remove(p.Id);
    }

    // ---------- Running ----------

    public override void _Process(double delta) {
        if (Retrying) Retry((float)delta);
        answerLeft -= (float)delta;
        if (!Online) return;
        float dt = Math.Min((float)delta, .1f);
        foreach (var (owner, goal) in goals) Place(owner, Glide(Position(owner), goal, dt));
        if (!Hosting) World.DoorTug.KeepHeld();
        foreach (var p in World.Players)
            if (walks.TryGetValue(p.Id, out var walk) && walk.Warp == p.Warp) using (World.ActAs(p))
                if (p.CaveFloor == null) World.MoveTo(Glide(p.Pos, walk.At, dt));
        if (World.Remote) World.Look();
        sendClock += dt;
        if (Hosting && sendClock >= SnapshotInterval) {
            // Only the remainder is dropped: starting again from zero would lose a frame's worth and send far fewer updates.
            sendClock %= SnapshotInterval;
            SendUpdates();
        } else if (welcomed && sendClock >= InputInterval) {
            sendClock = 0;
            var me = World.Me;
            int stepAndIceSite = (int)me.Step | me.LakeIceGatherOrder << 8;
            if (me.SurfaceCrossing.Crossing is SurfaceCrossing crossing)
                RpcId(ServerId, MethodName.CrossingWalked, ++stamp, me.Pos, me.Warp, me.GatherTarget, me.Selected,
                    me.Sprinting, stepAndIceSite, me.CaveFloor ?? float.NaN, me.CaveYaw, me.Aim, me.AimPitch, appliedSequence,
                    crossing.Start, crossing.End, me.SurfaceCrossing.MovingOn, me.SurfaceCrossing.Phase, me.SurfaceCrossing.TravelOn);
            // Godot copies a call of more than ten values, the peer and method included, to the heap.
            // So the report sent many times a second packs its numbers into vectors, which keeps walking within its allocation budget.
            else RpcId(ServerId, MethodName.Walked, ++stamp, appliedSequence, me.Pos, new Vector4I(me.Warp, me.GatherTarget, stepAndIceSite, me.HeavyCarryId),
                me.Selected, me.Sprinting, new Vector4(me.CaveFloor ?? float.NaN, me.CaveYaw, me.Aim, me.AimPitch), me.CarryDirection);
        }
    }

    /// <summary>Most of the way there each frame, so thirty updates a second read as steady movement; a long way off is a jump.</summary>
    internal static Vector2 Glide(Vector2 from, Vector2 to, float dt) => from.DistanceTo(to) > MaxStep ? to : from.Lerp(to, 1 - MathF.Exp(-dt * GlideRate));
    /// <summary>How fast a copy glides to each update, as a rate a second.</summary>
    internal const float GlideRate = 12;

    /// <summary>Sends an action with the player's position and sprint state rather than waiting for the next walk report.</summary>
    private void Send(Command c) {
        int order = ++stamp;
        var me = World.Me;
        if (c.Verb == Verb.CancelTorchKindling) {
            torchCancelOrder = order; torchCanceledThrough = int.MaxValue;
            me.TorchKindling = 0;
        }
        if (c.Verb == Verb.PickRecipe) {
            recipePickOrder = order; recipePickReply = null;
            World.PendingRecipePick = World.Find(c.Target) is Thing station && !World.PickRecipeBlocked(station, c.Item)
                ? (c.Target, c.Item) : null;
        }
        bool windup = c.Verb == Verb.Attack || c.Verb == Verb.Torch && me.TorchLit;
        if (windup) {
            pendingWindups.Add(order);
            WindupRequested?.Invoke(order, c);
        }
        RpcId(ServerId, MethodName.Do, order, me.Pos, me.Warp, (int)c.Verb, c.Target, c.Other, c.Item, c.Count, c.At,
            c.Held, c.Spares, c.Rotation, (int)c.PipeShape, me.CaveFloor ?? float.NaN, me.CaveYaw, me.Sprinting, windup);
        answerLeft = AnswerSeconds;
    }

    /// <summary>Server: the player a message came from, or null while the server closes, when an answer has no line left to go on.</summary>
    private PlayerState? Guest() => leaving ? null : World.PlayerById(Multiplayer.GetRemoteSenderId());

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = StreamChannel)]
    /// <summary>A walk report: <paramref name="place"/> holds warp, gather target, step with the ice hole site, and heavy carry, <paramref name="view"/> cave floor, yaw, aim and pitch.</summary>
    private void Walked(int order, int seen, Vector2 at, Vector4I place, string selected, bool sprinting, Vector4 view, Vector2 direction) =>
        ReceiveWalk(order, at, place.X, place.Y, selected, sprinting, place.Z, view.X, view.Y, view.Z, view.W, seen, default, place.W, direction);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = StreamChannel)]
    private void CrossingWalked(int order, Vector2 at, int warp, int gathering, string selected, bool sprinting, int step,
            float caveFloor, float yaw, float aim, float pitch, int seen, Vector2 crossingStart, Vector2 crossingEnd, bool movingOn,
            float phase, float travelOn) =>
        ReceiveWalk(order, at, warp, gathering, selected, sprinting, step, caveFloor, yaw, aim, pitch, seen,
            new CrossingRange(crossingStart, crossingEnd, movingOn, phase, travelOn));

    private void ReceiveWalk(int order, Vector2 at, int warp, int gathering, string selected, bool sprinting, int step,
            float caveFloor, float yaw, float aim, float pitch, int seen, CrossingRange range, int carry = 0, Vector2 direction = default) {
        if (!Hosting || Guest() is not PlayerState p) return;
        if (sent.ContainsKey(seen) && seen > acked.GetValueOrDefault(p.Id)) acked[p.Id] = seen;
        // An action on the other channel may have overtaken this report and already put the guest further along.
        if (order < heard.GetValueOrDefault(p.Id)) return;
        heard[p.Id] = order;
        if (p.HeavyCarryId != 0) {
            if (p.Warp == warp) World.HeavyCarry.Intent(p, carry, direction);
            return;
        }
        if (World.Rescue.PatientOf(p) != null) {
            if (p.Warp == warp) TemperatureRescue.Steer(p, direction);
            return;
        }
        if (!Stand(p, at, warp) || p.SleepingAt != 0) return;
        using (World.ActAs(p))
            World.Caves.MoveGuest(at, float.IsNaN(caveFloor) ? null : caveFloor, yaw);
        int lakeIceOrder = step >> 8;
        if (!World.LakeIce.Frozen || !LakeIce.ValidSite(LakeIce.SiteOfOrder(lakeIceOrder)) || World.Find(gathering)?.Kind != ThingKind.Water) lakeIceOrder = 0;
        if (p.LakeIceGatherOrder != lakeIceOrder) p.GatherClock = 0;
        p.LakeIceGatherOrder = lakeIceOrder;
        p.GatherTarget = gathering; p.Selected = selected; p.Sprinting = sprinting && Barrel.In(p.Backpack) == null; p.Step = (MoveStep)(step & byte.MaxValue);
        if (float.IsFinite(aim)) p.Aim = aim;
        if (float.IsFinite(pitch)) p.AimPitch = Math.Clamp(pitch, -Shotguns.MostPitch, Shotguns.MostPitch);
        p.ReportedCrossing = p.CaveFloor == null && World.Footing.Reported(p, range) is { } crossing
            && crossing.BodyAt(World, range.Phase, range.TravelOn).At.DistanceSquaredTo(at) <= .12f * .12f ? range : default;
        p.ReportedCrossingWarp = warp;
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Do(int order, Vector2 standing, int warp, int verb, int target, int other, string item, int count, Vector2 at, bool held, bool spares, float rotation, int pipeShape,
            float caveFloor, float yaw, bool sprinting, bool windup) {
        if (!Hosting || Guest() is not PlayerState p) return;
        if ((Verb)verb == Verb.CancelTorchKindling) {
            // Cancelling has no reach check and must not roll back movement if a newer walk arrived first.
            if (p.Warp == warp) p.TorchKindling = 0;
            RpcId(p.Id, MethodName.ConfirmTorchCancellation, order, sequence);
            return;
        }
        bool latest = order >= heard.GetValueOrDefault(p.Id);
        if (latest) heard[p.Id] = order;
        // The action happened where the guest stood, so it goes there at once.
        if (Stand(p, standing, warp)) {
            using (World.ActAs(p))
                if (!World.Caves.MoveGuest(standing, float.IsNaN(caveFloor) ? null : caveFloor, yaw)) World.MoveTo(standing);
            if (latest && (Verb)verb == Verb.Torch) p.Sprinting = sprinting && Barrel.In(p.Backpack) == null;
        }
        var before = new Dictionary<string, int>(p.Backpack.Items);
        int made = echoes;
        var command = new Command((Verb)verb, target, other, item, count, at, held, spares, rotation, (PipeShape)pipeShape);
        answeringWindup = windup && command.Verb is Verb.Attack or Verb.Torch ? (p.Id, order) : default;
        bool rejected;
        try {
            World.Run(p, command);
            rejected = answeringWindup.Player != 0;
        } finally { answeringWindup = default; }
        if (rejected) RpcId(p.Id, MethodName.RejectWindup, order);
        if (command.Verb == Verb.PickRecipe) {
            var station = World.Find(command.Target);
            bool blocked = station != null && World.PickRecipeBlocked(station, command.Item);
            bool fuel = blocked && World.FuelBlocksPick(station!, World.Data.Recipes[command.Item]);
            RpcId(p.Id, MethodName.ConfirmRecipePick, order, command.Target, sequence, blocked, fuel);
        }
        // Only moving items by hand sounds like them: not what placing things spends, or picking them up off the ground gives.
        bool placing = (Verb)verb is Verb.Build or Verb.PlaceCrate or Verb.PickUp or Verb.PickUpCrate or Verb.PlaceBarrel or Verb.PickUpBarrel or Verb.PlaceLantern or Verb.PickUpLantern or Verb.PlaceCharge or Verb.PickUpCharge;
        if (!placing && echoes == made && MostMoved(before, p.Backpack) is string moved) RpcId(p.Id, MethodName.Hear, Sounds.ForItem(moved), p.Pos);
    }

    /// <summary>Releases the window's immediate cancellation once no older update can bring the strikes back.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ConfirmTorchCancellation(int order, int lastUpdate) {
        if (welcomed && order == torchCancelOrder) torchCanceledThrough = lastUpdate;
    }

    /// <summary>Releases the guest's recipe pick once its world shows an update made after the server handled that click.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ConfirmRecipePick(int order, int station, int lastUpdate, bool blocked, bool fuel) {
        if (!welcomed || order != recipePickOrder) return;
        recipePickReply = (station, lastUpdate, blocked, fuel);
        FinishRecipePick();
    }

    private void FinishRecipePick() {
        if (recipePickReply is not { } reply || appliedSequence <= reply.LastUpdate) return;
        recipePickReply = null;
        World.PendingRecipePick = null;
        if (reply.Blocked) World.RecipePickRefused?.Invoke(reply.Station, reply.Fuel);
    }

    /// <summary>The item a backpack changed by most, whose sound an action gets when it made none of its own; null when it did not change.</summary>
    private static string? MostMoved(Dictionary<string, int> before, Inventory now) =>
        now.Items.Keys.Union(before.Keys).Where(id => now[id] != before.GetValueOrDefault(id)).OrderByDescending(id => Math.Abs(now[id] - before.GetValueOrDefault(id))).FirstOrDefault();

    /// <summary>
    /// Where a guest says it stands, unless a respawn or other move by the simulation came since.
    /// A long way from the last report, after a stall on the line, is still where it stands: the glide jumps there.
    /// </summary>
    private bool Stand(PlayerState p, Vector2 at, int warp) {
        if (warp != p.Warp || !at.IsFinite() || p.BoatId != 0 || p.PierShed != 0 || p.TemperatureCollapsed || p.IceFall.HasValue || p.Shove.HasValue || p.HeavyCarryId != 0 || World.Workshops.Building(p) || World.Rescue.PatientOf(p) != null) return false;
        walks[p.Id] = (at, warp);
        return true;
    }

    /// <summary>The bite uses the newest report while the rest of the player's walk glides.</summary>
    private void PlaceBiteTarget(PlayerState player) {
        if (player.CaveFloor == null && walks.TryGetValue(player.Id, out var walk) && walk.Warp == player.Warp)
            World.MoveTo(walk.At);
    }

    /// <summary>Host: passes a message on to one guest, or all of them.</summary>
    private void Tell(PlayerState? to, string message) {
        foreach (var p in World.Players) if (to == null || p == to) RpcId(p.Id, MethodName.Told, message);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Told(string message) => Said?.Invoke(message);

    /// <summary>Host: lets the guests hear a sound of the world.</summary>
    public void Echo(string sound, Vector2 at) {
        if (!Hosting) return;
        echoes++;
        // A first hit can finish its brief wince between snapshots, and a snarl is the only warning of a bite that is heard.
        if (sound is "tool_air_swing" or "wolf_hit" or "wolf_snarl" or "bucket_hit" or "explosion" or "rock_blast" or "shotgun_shot") Rpc(MethodName.HearReliably, sound, at);
        else Rpc(MethodName.Hear, sound, at);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable, TransferChannel = StreamChannel)]
    private void Hear(string sound, Vector2 at) { if (welcomed) Heard?.Invoke(sound, at); }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void HearReliably(string sound, Vector2 at) => Hear(sound, at);

    /// <summary>Host: lets the guests see a player's one-off action, such as a swing or a pump stroke.</summary>
    public void Echo(int player, ActorAction action, Vector2 at) {
        if (!Hosting) return;
        if (!Swings.IsSwing(action)) { Rpc(MethodName.See, player, (int)action, at); return; }
        int order = 0;
        if (answeringWindup.Player == player) {
            order = answeringWindup.Order;
            answeringWindup = default;
        }
        Rpc(MethodName.SeeSwing, player, (int)action, at, order);
    }

    // Keep the attack pose, its whoosh and its impact in order, even if their first packet is lost.
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SeeSwing(int player, int action, Vector2 at, int order) {
        if (!welcomed) return;
        if (player == World.LocalId && pendingWindups.Remove(order)) WindupConfirmed?.Invoke(order, (ActorAction)action, at);
        Acted?.Invoke(player, (ActorAction)action, at);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RejectWindup(int order) {
        if (welcomed && pendingWindups.Remove(order)) WindupRejected?.Invoke(order);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable, TransferChannel = StreamChannel)]
    private void See(int player, int action, Vector2 at) { if (welcomed) Acted?.Invoke(player, (ActorAction)action, at); }

    [Flags]
    private enum ImpactFlags { Fatal = 1, BoarCharge = 2, Blood = 4 }

    /// <summary>Host: sends the hit to every window, including the player who was hit.</summary>
    internal void Echo(CombatImpact impact) {
        if (!Hosting) return;
        var flags = (impact.Fatal ? ImpactFlags.Fatal : 0) | (impact.BoarCharge ? ImpactFlags.BoarCharge : 0) | (impact.Blood ? ImpactFlags.Blood : 0);
        Rpc(MethodName.SeeImpact, (int)impact.Kind, impact.Id, impact.At, impact.Height,
            impact.CaveFloor ?? float.NaN, impact.Direction, impact.Damage, (int)impact.Wound, (int)flags);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SeeImpact(int kind, int id, Vector2 at, float height, float caveFloor,
        Vector2 direction, float damage, int wound, int flags) {
        if (!welcomed || kind < (int)CombatantKind.Player || kind > (int)CombatantKind.Deer || id < 0 ||
            !at.IsFinite() || !float.IsFinite(height) || float.IsInfinity(caveFloor) || !direction.IsFinite() ||
            !float.IsFinite(damage) || damage <= 0 || !Enum.IsDefined((Wound)wound) ||
            (flags & ~(int)(ImpactFlags.Fatal | ImpactFlags.BoarCharge | ImpactFlags.Blood)) != 0) return;
        var impact = (ImpactFlags)flags;
        bool fatal = impact.HasFlag(ImpactFlags.Fatal);
        var recipient = (CombatantKind)kind;
        if (id == 0 && recipient is CombatantKind.Player or CombatantKind.Worker or CombatantKind.Deer || (Wound)wound == Wound.BothHands && (!fatal || recipient != CombatantKind.Player)) return;
        CombatImpacted?.Invoke(new CombatImpact(recipient, id, at, height,
            float.IsNaN(caveFloor) ? null : caveFloor, direction, damage, fatal, (Wound)wound,
            impact.HasFlag(ImpactFlags.BoarCharge), impact.HasFlag(ImpactFlags.Blood)));
    }

    /// <summary>Host: reports a one-off workplace incident even if an update misses the moment it happened.</summary>
    internal void Echo(WorkerSafetyIncident incident) {
        if (!Hosting) return;
        if (incident.Sound.Length > 0) echoes++;
        Rpc(MethodName.SeeWorkerSafetyIncident, (int)incident.Kind, incident.StationId, incident.At,
            incident.OperatorId, incident.Cue, incident.Sound, incident.Message);
    }

    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SeeWorkerSafetyIncident(int kind, int station, Vector2 at, int workerOperator, string cue, string sound, string message) {
        if (!welcomed || kind < 0 || kind >= Kinds.All.Length || station <= 0 || workerOperator < 0 || !at.IsFinite() ||
            string.IsNullOrWhiteSpace(cue) || string.IsNullOrWhiteSpace(message)) return;
        WorkerSafetyIncidentSeen?.Invoke(new((ThingKind)kind, station, at, workerOperator, cue, sound, message));
    }

    /// <summary>Host: sends a shot to every window, so each draws its flash, smoke and pellets.</summary>
    public void Echo(Shot shot) {
        if (!Hosting) return;
        var pellets = shot.Pellets;
        var angles = new float[pellets.Length]; var pitches = new float[pellets.Length]; var reaches = new float[pellets.Length]; var ends = new byte[pellets.Length];
        for (int i = 0; i < pellets.Length; i++) (angles[i], pitches[i], reaches[i], ends[i]) = (pellets[i].Angle, pellets[i].Pitch, pellets[i].Reach, (byte)pellets[i].End);
        Rpc(MethodName.SeeShot, shot.Shooter, shot.From, shot.Height, shot.Aim, shot.Pitch, shot.CaveFloor ?? float.NaN, angles, pitches, reaches, ends);
    }

    // Reliable, as the hits it explains are.
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void SeeShot(int shooter, Vector2 from, float height, Vector2 aim, float pitch, float caveFloor, float[] angles, float[] pitches, float[] reaches, byte[] ends) {
        if (!welcomed || !from.IsFinite() || !aim.IsFinite() || !float.IsFinite(height) || !float.IsFinite(pitch) || float.IsInfinity(caveFloor) || angles.Length > 64
            || pitches.Length != angles.Length || reaches.Length != angles.Length || ends.Length != angles.Length) return;
        var pellets = new Pellet[angles.Length];
        for (int i = 0; i < pellets.Length; i++) {
            if (!float.IsFinite(angles[i]) || !float.IsFinite(pitches[i]) || Math.Abs(pitches[i]) > Shotguns.MostPelletPitch + .001f || !float.IsFinite(reaches[i]) || reaches[i] < 0 || !Enum.IsDefined((PelletEnd)ends[i])) return;
            pellets[i] = new(angles[i], pitches[i], reaches[i], (PelletEnd)ends[i]);
        }
        ShotSeen?.Invoke(new Shot(shooter, from, height, aim, pitch, float.IsNaN(caveFloor) ? null : caveFloor, pellets));
    }

    // ---------- Updates ----------

    private void Work() {
        foreach (var w in World.Workers) w.WorkUpdate = work.GetValueOrDefault(w.Id);
    }

    /// <summary>Host: keeps a snapshot as the next update, forgetting those no player can still build on.</summary>
    private Snapshot Remember(Snapshot entries) {
        sent[++sequence] = entries;
        // Confirmations only move forward, so nobody builds on anything older than the slowest player's.
        int slowest = sequence;
        foreach (var p in World.Players) slowest = Math.Min(slowest, acked.GetValueOrDefault(p.Id));
        foreach (var (old, snapshot) in sent) if (old < slowest || old <= sequence - History) { sent.Remove(old); updates.Release(snapshot); }
        return entries;
    }

    /// <summary>How many updates were too big for one packet.</summary>
    internal int BigUpdates { get; private set; }

    /// <summary>Server: sends each player what changed since the last update they confirmed.</summary>
    public void SendUpdates() {
        if (World.Players.Count == 0) return;
        var entries = Remember(updates.Capture(World, Held));
        // Guests that confirmed the same update get the same changes.
        int builtOn = -1; byte[] delta = [];
        foreach (var p in World.Players) {
            int baseline = acked.GetValueOrDefault(p.Id);
            var known = sent.GetValueOrDefault(baseline);
            if (baseline != builtOn) { delta = updates.Delta(entries, known).ToArray(); builtOn = baseline; }
            if (known != null && delta.Length <= PacketSize) { RpcId(p.Id, MethodName.Refresh, sequence, baseline, delta); continue; }
            // Big updates go on their own reliable channel, so messages and actions never queue behind them.
            if (known == null) Log($"Server: player {p.Id} confirmed no recent update; sending the whole world, {delta.Length} bytes.");
            RpcId(p.Id, MethodName.RefreshReliably, sequence, known == null ? 0 : baseline, delta);
            // It is sure to arrive, so later updates build on it. Sending the same changes again until the guest confirms them
            // would fill the line, and everything else reliable, such as a swing, would wait behind them.
            acked[p.Id] = sequence;
            BigUpdates++;
        }
    }

    /// <param name="baseline">The update the changes are against, which this guest confirmed; zero when they are the whole world.</param>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered, TransferChannel = StreamChannel)]
    private void Refresh(int update, int baseline, byte[] packed) => Take(update, baseline, packed);

    /// <summary>The whole world again after a long stall, or a change too big for one packet.</summary>
    [Rpc(TransferMode = MultiplayerPeer.TransferModeEnum.Reliable, TransferChannel = BulkChannel)]
    private void RefreshReliably(int update, int baseline, byte[] packed) => Take(update, baseline, packed);

    private void Take(int update, int baseline, byte[] packed) {
        if (!welcomed || update <= appliedSequence) return;
        // An update against one this machine has forgotten waits for the host to catch up with the confirmations.
        if (baseline != 0 && !received.ContainsKey(baseline)) return;
        var entries = updates.Merge(baseline == 0 ? null : received[baseline], packed);
        received[update] = entries;
        // Confirmations only move forward, so the host never builds on anything older than this update did.
        foreach (var (old, snapshot) in received) if (old < baseline || old <= update - History) { received.Remove(old); if (snapshot != applied) updates.Release(snapshot); }
        Apply(entries);
        if (update <= torchCanceledThrough) World.Me.TorchKindling = 0;
        var was = applied;
        applied = entries; appliedSequence = update;
        FinishRecipePick();
        if (!received.ContainsValue(was)) updates.Release(was);
    }

    /// <summary>Brings the guest's copy from the entries it shows now to <paramref name="entries"/>, touching only what differs.</summary>
    private void Apply(Snapshot entries) {
        var s = World.S;
        differing.Clear();
        foreach (var (key, value) in entries) if (!Shown(key, value)) differing.Add(key);
        foreach (var key in applied.Keys) if (!entries.ContainsKey(key)) differing.Add(key);
        var stateKey = new EntryKey(EntryKey.State, 0);
        if (Changed(entries, stateKey) is byte[] state && !SetInPlace(s, stateKey, state)) CopyExcept(s, WorldUpdates.ReadState(state), WorldUpdates.OutsideStateEntry);
        if (Changed(entries, new EntryKey(EntryKey.Clock, 0)) is byte[] clock) WorldUpdates.ReadClock(s, clock);
        var splitKey = new EntryKey(EntryKey.LogSplits, 0);
        if (Changed(entries, splitKey) is byte[] splitData) {
            s.LogSplits.Clear();
            s.LogSplits.AddRange(WorldUpdates.Read<List<LogSplit>>(splitData));
        } else if (!entries.ContainsKey(splitKey)) s.LogSplits.Clear();
        var struckKey = new EntryKey(EntryKey.StruckAnimals, 0);
        if (Changed(entries, struckKey) is byte[] struckData) {
            var struck = WorldUpdates.Read<List<StruckAnimal>>(struckData);
            if (!TreeFalls.ValidStruck(struck, s.Time)) throw new JsonException("Invalid animals under falling trees.");
            s.StruckAnimals = struck;
        } else if (!entries.ContainsKey(struckKey)) s.StruckAnimals.Clear();
        var iceKey = new EntryKey(EntryKey.LakeIce, 0);
        var refreezingKey = new EntryKey(EntryKey.LakeIce, 1);
        if (Changed(entries, iceKey) is byte[] ice) s.LakeIceHoles = WorldUpdates.Read<HashSet<int>>(ice);
        else if (!entries.ContainsKey(iceKey)) s.LakeIceHoles = null;
        if (Changed(entries, refreezingKey) is byte[] patches) s.RefreezingIce = WorldUpdates.Read<Dictionary<int, int>>(patches);
        else if (!entries.ContainsKey(refreezingKey)) s.RefreezingIce = null;
        var cracksKey = new EntryKey(EntryKey.LakeIce, 2);
        if (Changed(entries, cracksKey) is byte[] cracks) s.IceCracks = WorldUpdates.Read<Dictionary<int, IceCrack>>(cracks);
        else if (!entries.ContainsKey(cracksKey)) s.IceCracks = null;
        if ((differing.Contains(iceKey) || differing.Contains(refreezingKey) || differing.Contains(cracksKey)) && !LakeIce.ValidSaved(s, World.Day))
            throw new JsonException("Invalid ice holes.");
        Sync(s.Things, EntryKey.Thing, static t => t.Id, entries, false, null, null);
        Sync(s.Workers, EntryKey.Worker, static w => w.Id, entries, true, null, null);
        biteTargets.Clear();
        geologistBite = false;
        Sync(s.Wolves, EntryKey.Wolf, static w => w.Id, entries, true, null, null);
        Sync(s.ValleyDeer, EntryKey.Deer, static deer => deer.Id, entries, false, null, null);
        if (!WolfPatrols.Valid(s, World.Day)) throw new JsonException("Invalid wolf patrol schedule.");
        foreach (var deer in s.ValleyDeer) if (!deer.Valid || deer.MeatDepletedDay > World.Day) throw new JsonException("Invalid deer.");
        Sync(s.RatBurrows, EntryKey.RatBurrow, static b => b.Id, entries, false, null, null);
        foreach (var burrow in s.RatBurrows) if (!burrow.Valid()) throw new JsonException("Invalid rat burrow.");
        Sync(s.Owls, EntryKey.Owl, static owl => owl.Id, entries, false, null, null);
        foreach (var owl in s.Owls) if (!owl.Valid()) throw new JsonException("Invalid owl flight.");
        foreach (var wolf in s.Wolves)
            if (wolf.Jump is { Valid: false } || !WolfDeer.Valid(wolf)) throw new JsonException("Invalid wolf movement.");
        Sync(s.Boars, EntryKey.Boar, static boar => boar.Id, entries, true, null, null);
        foreach (var boar in s.Boars) if (!boar.Valid()) throw new JsonException("Invalid Badlands boar.");
        Sync(s.Orders, EntryKey.Order, static o => o.Id, entries, true, null, null);
        Sync(s.Ferries, EntryKey.Ferry, static f => f.Id, entries, false, null, null);
        if (Changed(entries, new EntryKey(EntryKey.Work, 0)) is byte[] working) work = WorldUpdates.Read<Dictionary<int, int>>(working);
        if (Changed(entries, new EntryKey(EntryKey.CampfireMusic, 0)) is byte[] campfireMusic) {
            var playing = WorldUpdates.Read<CampfireMusicState>(campfireMusic);
            if (!playing.Valid()) throw new JsonException("Invalid campfire music.");
            World.CampfireMusic.State = playing;
        }
        if (Changed(entries, new EntryKey(EntryKey.FishNets, 0)) is byte[] nets) {
            var deployed = WorldUpdates.Read<List<FishNet>>(nets);
            if (!FishNets.Valid(deployed, s.NextId)) throw new JsonException("Invalid Nettle fish nets.");
            s.FishNets = deployed;
        }
        if (Changed(entries, new EntryKey(EntryKey.Paths, 0)) is byte[] paths) s.GravelPaths = WorldUpdates.Read<List<int>>(paths);
        var geologistKey = new EntryKey(EntryKey.Geologist, 0);
        var surveys = Changed(entries, new EntryKey(EntryKey.Surveys, 0));
        var geologist = Changed(entries, geologistKey);
        if (surveys != null || differing.Contains(geologistKey)) {
            var orders = surveys == null ? s.GeologicalSurveyOrders : WorldUpdates.Read<List<GeologicalSurveyOrder>>(surveys);
            var visit = geologist != null ? WorldUpdates.Read<GeologistVisit>(geologist) : entries.ContainsKey(geologistKey) ? s.GeologistVisit : default;
            if (!GeologicalSurveys.Valid(orders, visit, World.Day, s.Things)) throw new JsonException("Invalid geological survey visit.");
            s.GeologicalSurveyOrders = orders;
            if (geologist != null && visit is { Escape: { PinYaw: null }, Geologist: Worker moving } &&
                s.GeologistVisit.Geologist is Worker last && last.Id == moving.Id && !geologistBite) {
                goals[moving] = moving.Pos;
                moving.Pos = last.Pos;
            }
            s.GeologistVisit = visit;
        }
        if (Changed(entries, new EntryKey(EntryKey.Sand, 0)) is byte[] sand) {
            var squares = WorldUpdates.Read<HashSet<int>>(sand);
            if (!Beach.Valid(squares)) throw new JsonException("Invalid stripped beach sand.");
            s.StrippedSand = squares;
        }
        if (Changed(entries, new EntryKey(EntryKey.FishSchoolRelocations, 0)) is byte[] fishSchools) {
            var relocations = WorldUpdates.Read<Dictionary<int, FishSchoolRelocation>>(fishSchools);
            if (!FishSchools.ValidRelocations(relocations, s.Time)) throw new JsonException("Invalid fish school relocations.");
            s.FishSchoolRelocations = relocations;
        }
        var pipes = Changed(entries, new EntryKey(EntryKey.Pipes, 0));
        var repairs = Changed(entries, new EntryKey(EntryKey.PipeRepairs, 0));
        var wet = Changed(entries, new EntryKey(EntryKey.PipeWater, 0));
        var jam = Changed(entries, new EntryKey(EntryKey.PipeJam, 0));
        if (pipes != null || wet != null || jam != null || repairs != null) {
            var layout = pipes == null ? s.SteelPipes : WorldUpdates.Read<Dictionary<int, PipeTile>>(pipes);
            var stored = wet == null ? s.PipeWater : WorldUpdates.Read<Dictionary<int, double>>(wet);
            var storedJam = jam == null ? s.PipeJam : WorldUpdates.Read<Dictionary<int, double>>(jam);
            var work = repairs == null ? s.PipeRepairs : WorldUpdates.Read<Dictionary<int, RepairWork>>(repairs);
            if (pipes != null && !SteelPipes.ValidLayout(layout) || !World.SteelPipes.ValidContents(stored, storedJam, layout, work))
                throw new JsonException("Invalid steel pipes, liquids or repairs.");
            s.SteelPipes = layout; s.PipeWater = stored; s.PipeJam = storedJam;
            if (repairs != null) World.SteelPipes.SyncRepairs(work);
        }
        var me = World.Me;
        // This machine walks its own player and keeps its selection; only a move the simulation made, such as a respawn, comes back.
        // Hotbar slots come from the server, which binds them to backpack stacks.
        // The welcome's first update brings all of it, over the stand-in this copy started with.
        bool joining = applied.Count == 0;
        var own = (me.Pos, me.Warp, me.ActiveHotbar, me.InHand, me.GatherTarget, me.LakeIceGatherOrder, me.Selected, me.Sprinting, me.Step, me.Aim, me.AimPitch);
        var below = (me.CaveFloor, me.CaveYaw);
        Sync(s.Players, EntryKey.Player, static p => p.Id, entries, true, me, PlayerApart);
        foreach (var key in differing) {
            if (key.Prefix == EntryKey.Backpack && World.PlayerById(key.Id) is PlayerState owner && entries.TryGetValue(key, out var bag))
                CopyExcept(owner.Backpack, WorldUpdates.Read<Inventory>(bag), null);
            else if (key.Prefix == EntryKey.Temperature && World.PlayerById(key.Id) is PlayerState player && entries.TryGetValue(key, out var reading)) {
                var temperature = WorldUpdates.Read<PlayerTemperature>(reading);
                if (!temperature.Valid) throw new JsonException("Invalid player temperature.");
                player.TemperatureReading = temperature;
            } else if (key.Prefix == EntryKey.DeerHoofprints) {
                int at = s.DeerHoofprints.Count - 1;
                while (at >= 0 && s.DeerHoofprints[at].Bush != key.Id) at--;
                if (!entries.TryGetValue(key, out var marks)) {
                    if (at >= 0) s.DeerHoofprints.RemoveAt(at);
                    continue;
                }
                var trail = WorldUpdates.Read<DeerHoofprints>(marks);
                if (!trail.Valid || trail.Bush != key.Id) throw new JsonException("Invalid deer hoofprints.");
                if (at >= 0) s.DeerHoofprints[at] = trail; else s.DeerHoofprints.Add(trail);
            } else if (key.Prefix == EntryKey.Crossings) {
                if (!entries.TryGetValue(key, out var bytes)) { World.ReportedCrossings.Remove(key.Id); continue; }
                var range = WorldUpdates.Read<CrossingRange>(bytes);
                if (key.Id == 0 || !range.Valid) throw new JsonException("Invalid surface crossing.");
                World.ReportedCrossings[key.Id] = range;
            }
        }
        foreach (int id in biteTargets)
            if (World.PlayerById(id) is PlayerState target && target != me && goals.Remove(target, out var at))
                Place(target, at);
        if (!joining && me.Warp == own.Warp && !me.TemperatureCollapsed && !me.IceFall.HasValue && me.BoatId == 0 && me.PierShed == 0 && !me.Shove.HasValue && me.HeavyCarryId == 0 && !World.Workshops.Building(me) && World.Rescue.PatientOf(me) == null) {
            me.Pos = own.Pos;
            (me.CaveFloor, me.CaveYaw) = below;
        }
        if (!joining) (me.ActiveHotbar, me.InHand, me.GatherTarget, me.LakeIceGatherOrder, me.Selected, me.Sprinting, me.Step, me.Aim, me.AimPitch) = (own.ActiveHotbar, own.InHand, own.GatherTarget, own.LakeIceGatherOrder, own.Selected, own.Sprinting, own.Step, own.Aim, own.AimPitch);
        if (me.TemperatureCollapsed || me.IceFall.HasValue || me.Shove.HasValue) { me.GatherTarget = 0; me.LakeIceGatherOrder = 0; me.Sprinting = false; me.Step = MoveStep.None; }
        gone.Clear();
        foreach (var o in goals.Keys) if (o is Worker w ? w != s.GeologistVisit.Geologist && !s.Workers.Contains(w) : o is Wolf wolf ? !s.Wolves.Contains(wolf) : o is BadlandsBoar boar ? !s.Boars.Contains(boar) : o is TradeOrder cart ? !s.Orders.Contains(cart) : o is PlayerState p && !s.Players.Contains(p)) gone.Add(o);
        foreach (var o in gone) goals.Remove(o);
        s.Actor = me;
        Work();
    }

    /// <summary>The entry when it differs from what the copy shows now, or null.</summary>
    private byte[]? Changed(Snapshot entries, EntryKey key) => entries.TryGetValue(key, out var value) && !Shown(key, value) ? value : null;

    private bool Shown(EntryKey key, byte[] value) => applied.TryGetValue(key, out var before) && Snapshot.Same(before, value);

    /// <summary>
    /// Updates the members of <paramref name="list"/> whose entries differ from what the copy shows, in place, adds new ones and drops those without an entry.
    /// Updated members that <paramref name="glide"/> other than <paramref name="except"/> glide from where they were.
    /// A member read whole keeps the properties named in <paramref name="apart"/>, which come in entries of their own.
    /// </summary>
    private void Sync<T>(IList<T> list, byte prefix, Func<T, int> id, Snapshot entries, bool glide, T? except, HashSet<string>? apart) where T : class {
        foreach (var key in differing) {
            if (key.Prefix != prefix) continue;
            int at = list.Count - 1;
            while (at >= 0 && id(list[at]) != key.Id) at--;
            if (!entries.TryGetValue(key, out var json)) { if (at >= 0) list.RemoveAt(at); continue; }
            if (at < 0) { list.Add(WorldUpdates.Read<T>(json)); continue; }
            var old = list[at];
            var from = Position(old);
            bool recoveringFromShove = old is PlayerState { Shove: not null };
            bool wasRoaming = old is BadlandsBoar { Mode: BoarMode.Roaming };
            var (attacking, recovery, tugging, pinning) = old is Wolf before
                ? (WolfSnap.Active(before), before.Recover, before.Tugging, before.Pinning) : default;
            // Setting numbers leaves those that did not change, so a glider starts from the last update's position, not from how far it has glided.
            if (glide && goals.TryGetValue(old, out var goal)) Place(old, goal);
            if (!SetInPlace(old, key, json)) CopyExcept(old, WorldUpdates.Read<T>(json), apart);
            if (!glide || old == except) continue;
            if (old is BadlandsBoar boar && (wasRoaming || boar.Mode is BoarMode.Roaming or BoarMode.Dead)
                || recoveringFromShove || old is PlayerState { Shove: not null } or PlayerState { IceFall: not null }) {
                goals.Remove(old);
                continue;
            }
            // At landing, use one snapshot for the wolf's place and the target's feet.
            if (old is Wolf wolf && (WolfSnap.Landed(wolf, attacking) || wolf.Recover > recovery
                || wolf.Tugging && !tugging || wolf.Pinning && !pinning)) {
                goals.Remove(old);
                if (wolf.Mode == WolfMode.Geologist) geologistBite = true;
                else biteTargets.Add(wolf.Target);
            } else { goals[old] = Position(old); Place(old, from); }
        }
    }

    /// <summary>Properties that reach the guest in their own entries.</summary>
    private static readonly HashSet<string> PlayerApart = [
        nameof(PlayerState.Backpack), nameof(PlayerState.Temperature), nameof(PlayerState.SunExposure),
        nameof(PlayerState.TemperatureExposure), nameof(PlayerState.TemperatureTrend), nameof(PlayerState.TemperatureCollapse)
    ];

    /// <summary>Sets the numbers that differ from the entry this copy shows, or says the new entry must be read whole.</summary>
    private bool SetInPlace<T>(T target, EntryKey key, byte[] json) where T : class => applied.TryGetValue(key, out var before) && updates.SetNumbers(target, before, json);

    // ---------- Merging into a guest's copy ----------

    private static Vector2 Position(object o) => o switch { Worker w => w.Pos, Wolf w => w.Pos, BadlandsBoar boar => boar.Pos, PlayerState p => p.Pos, TradeOrder cart => cart.Pos, _ => Vector2.Zero };

    private static void Place(object o, Vector2 at) {
        if (o is Worker w) w.Pos = at; else if (o is Wolf wolf) wolf.Pos = at; else if (o is BadlandsBoar boar) boar.Pos = at; else if (o is PlayerState p) p.Pos = at; else if (o is TradeOrder cart) cart.Pos = at;
    }

    private static readonly Dictionary<Type, PropertyInfo[]> properties = new();

    /// <summary>Copies every saved property; inventories are copied into the ones already there, which open panels hold on to.</summary>
    private static void CopyExcept(object target, object source, HashSet<string>? skip) {
        var type = target.GetType();
        if (!properties.TryGetValue(type, out var list))
            properties[type] = list = type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite && p.GetIndexParameters().Length == 0 && (p.GetMethod!.IsPublic || p.GetCustomAttribute<JsonIncludeAttribute>() != null)
                    && p.GetCustomAttribute<JsonIgnoreAttribute>() is not { Condition: JsonIgnoreCondition.Always }).ToArray();
        foreach (var property in list) {
            if (skip?.Contains(property.Name) == true) continue;
            var value = property.GetValue(source);
            if (value is Inventory inventory && property.GetValue(target) is Inventory existing) CopyExcept(existing, inventory, null);
            else if (value is WeaponServiceState service && property.GetValue(target) is WeaponServiceState existingService) CopyExcept(existingService, service, null);
            else property.SetValue(target, value);
        }
    }
}
