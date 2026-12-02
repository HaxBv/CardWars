using System.Net;
using System.Net.Sockets;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
public sealed class PvpConnectionSmokeTest : MonoBehaviour
{
    private const int Capacity = 2;
    private const string SnapshotMessage = "cardwars.connection-smoke.snapshot.v1";

    [SerializeField] private string address = "127.0.0.1";
    [SerializeField] private string port = "7777";

    private NetworkManager manager;
    private UnityTransport transport;
    private CustomMessagingManager registeredMessenger;
    private string status = "Idle";
    private bool leaving;
    public int Participants { get; private set; }
    public int Counter { get; private set; }
    public string Status => status;

    private void Awake()
    {
        manager = GetComponent<NetworkManager>();
        transport = GetComponent<UnityTransport>();
        manager.NetworkConfig.NetworkTransport = transport;
        manager.NetworkConfig.ConnectionApproval = true;
        manager.NetworkConfig.EnableSceneManagement = false;
    }

    private void OnEnable()
    {
        manager.ConnectionApprovalCallback = Approve;
        manager.OnServerStarted += RegisterSnapshot;
        manager.OnClientStarted += RegisterSnapshot;
        manager.OnClientStopped += ClientStopped;
        manager.OnConnectionEvent += ConnectionChanged;
        manager.OnTransportFailure += TransportFailed;
    }

    private void OnDisable()
    {
        manager.ConnectionApprovalCallback -= Approve;
        manager.OnServerStarted -= RegisterSnapshot;
        manager.OnClientStarted -= RegisterSnapshot;
        manager.OnClientStopped -= ClientStopped;
        manager.OnConnectionEvent -= ConnectionChanged;
        manager.OnTransportFailure -= TransportFailed;
        UnregisterSnapshot();
        if (manager.IsListening && !manager.ShutdownInProgress)
            manager.Shutdown();
    }

    public bool StartHost() => StartPeer(true);
    public bool StartClient() => StartPeer(false);

    private bool StartPeer(bool host)
    {
        if (!isActiveAndEnabled || manager.IsListening || manager.ShutdownInProgress)
            return false;
        if (!IPAddress.TryParse(address, out var endpoint) || endpoint.AddressFamily != AddressFamily.InterNetwork ||
            !IPAddress.IsLoopback(endpoint) || !ushort.TryParse(port, out var number) || number == 0)
        {
            status = "Use an IPv4 loopback address and port 1–65535.";
            return false;
        }

        leaving = false;
        Participants = 0;
        Counter = 0;
        transport.SetConnectionData(endpoint.ToString(), number, endpoint.ToString());
        status = host ? "Starting host…" : "Connecting…";
        bool started = host ? manager.StartHost() : manager.StartClient();
        if (!started)
            status = host ? "Host could not bind the endpoint. Check the port and Console." : "Client could not start. Check the Console.";
        return started;
    }

    public void Disconnect()
    {
        if (!manager.IsListening || manager.ShutdownInProgress)
            return;
        leaving = true;
        status = "Disconnecting…";
        manager.Shutdown();
    }

    public bool TryIncrement()
    {
        if (!manager.IsHost || manager.ShutdownInProgress || Counter == int.MaxValue)
            return false;
        Counter++;
        PublishSnapshot();
        return true;
    }

    private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        response.Approved = request.ClientNetworkId == NetworkManager.ServerClientId || manager.ConnectedClientsIds.Count < Capacity;
        response.CreatePlayerObject = false;
        response.Pending = false;
        if (!response.Approved)
            response.Reason = "Smoke test is full (2 participants including host).";
    }

    private void RegisterSnapshot()
    {
        var messenger = manager.CustomMessagingManager;
        if (messenger == null || messenger == registeredMessenger)
            return;
        UnregisterSnapshot();
        registeredMessenger = messenger;
        registeredMessenger.RegisterNamedMessageHandler(SnapshotMessage, ReceiveSnapshot);
    }

    private void UnregisterSnapshot()
    {
        registeredMessenger?.UnregisterNamedMessageHandler(SnapshotMessage);
        registeredMessenger = null;
    }

    private void ConnectionChanged(NetworkManager source, ConnectionEventData data)
    {
        if (source.ShutdownInProgress)
            return;
        if (source.IsHost && (data.EventType == ConnectionEvent.ClientConnected || data.EventType == ConnectionEvent.ClientDisconnected))
        {
            status = "Hosting";
            PublishSnapshot();
        }
        else if (data.EventType == ConnectionEvent.ClientConnected)
        {
            status = "Connected to host";
        }
    }

    private void PublishSnapshot()
    {
        Participants = manager.ConnectedClientsIds.Count;
        using var writer = new FastBufferWriter(sizeof(int) * 2, Allocator.Temp);
        writer.WriteValueSafe(Counter);
        writer.WriteValueSafe(Participants);
        foreach (ulong client in manager.ConnectedClientsIds)
            if (client != NetworkManager.ServerClientId)
                manager.CustomMessagingManager.SendNamedMessage(SnapshotMessage, client, writer);
    }

    private void ReceiveSnapshot(ulong sender, FastBufferReader reader)
    {
        // There is no client-to-host mutation command. Never consume a snapshot on the authority.
        if (manager.IsServer || sender != NetworkManager.ServerClientId || manager.ShutdownInProgress ||
            reader.Length - reader.Position != sizeof(int) * 2)
            return;
        reader.ReadValueSafe(out int counter);
        reader.ReadValueSafe(out int participants);
        if (counter >= 0 && participants >= 1 && participants <= Capacity)
        {
            Counter = counter;
            Participants = participants;
        }
    }

    private void ClientStopped(bool wasHost)
    {
        string reason = manager.DisconnectReason;
        status = leaving ? "Disconnected" : !string.IsNullOrEmpty(reason) ? reason :
            wasHost ? "Host stopped" : "Connection closed or timed out. Check the host endpoint.";
        UnregisterSnapshot();
        Participants = 0;
        Counter = 0;
    }

    private void TransportFailed() => status = "Transport failed. Check the endpoint and Console.";

    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(16, 16, 430, 305), GUI.skin.box);
        GUILayout.Label("CARD WARS — LOCAL CONNECTION SMOKE TEST");
        GUILayout.Label($"Status: {Status}");
        GUILayout.Label($"Participants: {Participants}/{Capacity}   |   Host counter: {Counter}");
        GUI.enabled = !manager.IsListening && !manager.ShutdownInProgress;
        GUILayout.Label("IPv4 loopback address");
        address = GUILayout.TextField(address, 15);
        GUILayout.Label("UDP port");
        port = GUILayout.TextField(port, 5);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Start Host")) StartHost();
        if (GUILayout.Button("Start Client")) StartClient();
        GUILayout.EndHorizontal();
        GUI.enabled = manager.IsListening && !manager.ShutdownInProgress;
        if (GUILayout.Button("Disconnect")) Disconnect();
        GUI.enabled = manager.IsHost && !manager.ShutdownInProgress;
        if (GUILayout.Button("Increment (host only)")) TryIncrement();
        GUI.enabled = true;
        GUILayout.EndArea();
    }
}
