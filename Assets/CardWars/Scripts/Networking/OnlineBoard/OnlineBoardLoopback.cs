using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace CardWars.OnlineBoard
{
    [DisallowMultipleComponent, RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
    public sealed partial class OnlineBoardLoopback : MonoBehaviour
    {
        public const string BootstrapPath = "Assets/CardWars/Scenes/OnlineBoardLoopback.unity";
        public const string BoardPath = "Assets/CardWars/Scenes/OnlineBoardView.unity";

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private const string Loopback = "127.0.0.1";
        private const string MessageName = "cardwars.board.local.v1";
        private const string BoardName = "OnlineBoardView";
        private NetworkManager manager;
        private UnityTransport transport;
        private CustomMessagingManager messenger;
        private NetworkSceneManager sceneManager;
        private IBoardAdmissionVerifier verifier;
        private BoardBarrier barrier;
        private BoardWire offer;
        private BoardSeat hostSeat = BoardSeat.Two;
        private Guid invite;
        private string proofText = "";
        private string portText = "7789";
        private string status = "Idle";
        private uint epoch;
        private bool host, loadIssued, viewConfigured, ackSent, ready, cleanup;
        private AsyncOperation unload;
        private string abortReason;
        private float readyAt, deadline;
        private float readyDelay;
        private uint clientCompatibility = BoardBarrier.Compatibility;
        private int managerId;
        private int totalReady;
        private const float Timeout = 30;

        private void Awake()
        {
            manager = GetComponent<NetworkManager>();
            transport = GetComponent<UnityTransport>();
            managerId = manager.GetInstanceID();
        }

        private void Start() => StartAutomation();

        private bool StartPeer(bool asHost, ushort port, Guid proof, IBoardAdmissionVerifier admission = null)
        {
            if (manager.IsListening || manager.ShutdownInProgress || cleanup || port == 0 || proof == Guid.Empty ||
                transform.parent != null || !SingleManager() || transport.Protocol != UnityTransport.ProtocolType.UnityTransport ||
                UnityEngine.SceneManagement.SceneUtility.GetBuildIndexByScenePath(BoardPath) < 0 || (asHost && admission == null)) return false;
            host = asHost;
            verifier = admission;
            offer = default;
            abortReason = null;
            loadIssued = viewConfigured = ackSent = ready = false;
            barrier = host ? new BoardBarrier(Guid.NewGuid(), ++epoch) : null;
            transport.UseWebSockets = false;
            transport.SetConnectionData(true, Loopback, port, Loopback);
            if (!host && automationCase == "probes") transport.SetDebugSimulatorParameters(250, 0, 0);
            manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = true;
            manager.NetworkConfig.ConnectionApproval = true;
            manager.NetworkConfig.PlayerPrefab = null;
            manager.NetworkConfig.ConnectionData = BoardWire.Proof(proof, host ? BoardBarrier.Compatibility : clientCompatibility);
            manager.ConnectionApprovalCallback = Approve;
            manager.OnServerStarted += Register;
            manager.OnClientStarted += Register;
            manager.OnClientStopped += Stopped;
            manager.OnConnectionEvent += ConnectionChanged;
            manager.OnTransportFailure += TransportFailed;
            Application.runInBackground = true;
            status = host ? "Waiting for one loopback peer" : "Connecting to loopback host";
            if (host ? manager.StartHost() : manager.StartClient()) return true;
            ReleaseHandlers();
            status = "NGO did not start; check the UDP port.";
            return false;
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool direct = transport.Protocol == UnityTransport.ProtocolType.UnityTransport &&
                transport.ConnectionData.Address == Loopback && transport.ConnectionData.ServerListenAddress == Loopback;
            bool localHost = request.ClientNetworkId == NetworkManager.ServerClientId;
            // UTP is bound to IPv4 loopback, never wildcard. Verify the remote endpoint as well.
            string address = localHost ? Loopback : transport.GetEndpoint(request.ClientNetworkId).ToFixedStringNoPort().ToString();
            bool compatible = BoardWire.TryProof(request.Payload, out var proof, out var version) && version == BoardBarrier.Compatibility;
            response.Approved = !loadIssued && compatible && System.Net.IPAddress.TryParse(address, out var peer) &&
                verifier.TryVerify(peer, direct, proof, out var actor) && barrier.Bind(request.ClientNetworkId, actor);
            response.CreatePlayerObject = false;
            response.Pending = false;
            if (!response.Approved)
            {
                response.Reason = compatible ? "Invalid actor or unavailable seat" : "Incompatible board protocol";
                Trace("Admission rejected: " + response.Reason);
            }
        }

        private void Register()
        {
            if (messenger != null) return;
            messenger = manager.CustomMessagingManager;
            sceneManager = manager.SceneManager;
            messenger.RegisterNamedMessageHandler(MessageName, Receive);
            sceneManager.OnLoadEventCompleted += SceneLoadedByPeers;
        }

        private void ReleaseHandlers()
        {
            messenger?.UnregisterNamedMessageHandler(MessageName);
            if (sceneManager != null) sceneManager.OnLoadEventCompleted -= SceneLoadedByPeers;
            messenger = null;
            sceneManager = null;
            manager.ConnectionApprovalCallback -= Approve;
            manager.OnServerStarted -= Register;
            manager.OnClientStarted -= Register;
            manager.OnClientStopped -= Stopped;
            manager.OnConnectionEvent -= ConnectionChanged;
            manager.OnTransportFailure -= TransportFailed;
        }

        private void Update()
        {
            if (abortReason != null) { Abort(abortReason); abortReason = null; }
            if (cleanup && !manager.IsListening && !manager.ShutdownInProgress)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BoardPath);
                if (unload == null && scene.isLoaded)
                    unload = UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(scene);
                if (!scene.IsValid() && (unload == null || unload.isDone)) { cleanup = false; unload = null; }
            }
            if (manager.IsListening && !cleanup && !manager.ShutdownInProgress)
            {
                if (host && !loadIssued && barrier.Count == 2 && manager.ConnectedClientsIds.Count == 2) LoadBoard();
                if (offer.Match != Guid.Empty && !ackSent) PrepareView();
                if (loadIssued && !ready && Time.realtimeSinceStartup >= deadline) QueueAbort("Board readiness timed out");
                if (host && barrier.TryStart()) AnnounceReady();
            }
            PollAutomation();
        }

        private void LoadBoard()
        {
            loadIssued = true;
            deadline = Time.realtimeSinceStartup + Timeout;
            var result = sceneManager.LoadScene(BoardPath, UnityEngine.SceneManagement.LoadSceneMode.Additive);
            if (result != SceneEventProgressStatus.Started) { QueueAbort("NGO load failed: " + result); return; }
            foreach (ulong connection in manager.ConnectedClientsIds)
            {
                if (!barrier.TryGetActor(connection, out var actor)) { QueueAbort("Actor binding missing"); return; }
                var message = new BoardWire { Kind = BoardWire.Assign, Match = barrier.MatchId, Epoch = barrier.Epoch,
                    Version = BoardBarrier.Compatibility, Actor = actor.Id, Seat = (byte)actor.Seat };
                if (connection == NetworkManager.ServerClientId) SetOffer(message);
                else Send(connection, message);
            }
            Trace("NGO additive load requested");
        }

        private void SceneLoadedByPeers(string scene, UnityEngine.SceneManagement.LoadSceneMode mode,
            System.Collections.Generic.List<ulong> completed, System.Collections.Generic.List<ulong> timedOut)
        {
            if (!host || !loadIssued || (scene != BoardName && scene != BoardPath) || mode != UnityEngine.SceneManagement.LoadSceneMode.Additive) return;
            if (!barrier.ConfirmSceneLoad(completed, timedOut)) QueueAbort("NGO scene load not completed by both bound peers");
            else Trace("NGO load completed by both peers");
        }

        private void SetOffer(BoardWire message)
        {
            offer = message;
            loadIssued = true;
            deadline = Time.realtimeSinceStartup + Timeout;
            status = $"Loading board for seat {(BoardSeat)offer.Seat}";
        }

        private void PrepareView()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BoardPath);
            if (!scene.isLoaded) return;
            if (!viewConfigured)
            {
                OnlineBoardView view = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    var found = root.GetComponentsInChildren<OnlineBoardView>(true);
                    if (found.Length > 1 || (found.Length == 1 && view != null)) { QueueAbort("Multiple board views"); return; }
                    if (found.Length == 1) view = found[0];
                }
                if (!SingleManager() || !view || !view.Configure((BoardSeat)offer.Seat)) { QueueAbort("Board layout is incompatible"); return; }
                viewConfigured = true;
                readyAt = Time.realtimeSinceStartup + readyDelay;
                Trace($"View loaded: ally={(BoardSeat)offer.Seat}; enemy={(offer.Seat == 1 ? BoardSeat.Two : BoardSeat.One)}; managers=1; delay={readyDelay:F1}s");
            }
            if (Time.realtimeSinceStartup < readyAt) return;
            ackSent = true;
            var ack = offer;
            ack.Kind = BoardWire.Ready;
            ack.Seat = 0;
            if (host) ReceiveAck(NetworkManager.ServerClientId, ack);
            else
            {
                if (automationCase == "probes") SendProbes(ack);
                Send(NetworkManager.ServerClientId, ack);
                if (automationCase == "probes") Send(NetworkManager.ServerClientId, ack);
            }
            status = "Local view ready; waiting for both seats";
        }

        private void SendProbes(BoardWire ack)
        {
            var probe = ack; probe.Epoch--; Send(NetworkManager.ServerClientId, probe);
            probe = ack; probe.Match = Guid.NewGuid(); Send(NetworkManager.ServerClientId, probe);
            probe = ack; probe.Actor = Guid.NewGuid(); Send(NetworkManager.ServerClientId, probe);
            probe = ack; probe.Version++; Send(NetworkManager.ServerClientId, probe);
        }

        private void Receive(ulong sender, FastBufferReader reader)
        {
            if (cleanup || abortReason != null || !BoardWire.Read(reader, out var message)) return;
            if (host)
            {
                if (message.Kind == BoardWire.Ready && loadIssued && offer.Match != Guid.Empty) ReceiveAck(sender, message);
                return;
            }
            if (sender != NetworkManager.ServerClientId) return;
            if (message.Kind == BoardWire.Assign && !loadIssued && message.Match != Guid.Empty && message.Epoch != 0 &&
                message.Actor != Guid.Empty && message.Version == BoardBarrier.Compatibility && (message.Seat == 1 || message.Seat == 2))
                SetOffer(message);
            else if (message.Kind == BoardWire.Begin && ackSent && message.Matches(offer)) MarkReady();
        }

        private void ReceiveAck(ulong sender, BoardWire message)
        {
            BoardAck result = barrier.Acknowledge(sender, message.Actor, message.Match, message.Epoch, message.Version);
            Trace($"Ready ACK: {result}; total={barrier.AckCount}/2");
        }

        private void AnnounceReady()
        {
            if (!SingleManager() || manager.ConnectedClientsIds.Count != 2) { QueueAbort("Peer or manager lost"); return; }
            foreach (ulong connection in manager.ConnectedClientsIds)
            {
                if (connection == NetworkManager.ServerClientId) continue;
                barrier.TryGetActor(connection, out var actor);
                var start = offer;
                start.Kind = BoardWire.Begin;
                start.Actor = actor.Id;
                start.Seat = (byte)actor.Seat;
                Send(connection, start);
            }
            MarkReady();
        }

        private void MarkReady()
        {
            if (ready || !SingleManager()) return;
            ready = true;
            status = "BoardReady — view only";
            Trace($"BoardReady count={++totalReady}; match={offer.Match:N}; epoch={offer.Epoch}; managers=1; seat={(BoardSeat)offer.Seat}");
        }

        private void Send(ulong connection, BoardWire message)
        {
            using var writer = new FastBufferWriter(BoardWire.Size, Unity.Collections.Allocator.Temp);
            writer.WriteValueSafe(message);
            messenger.SendNamedMessage(MessageName, connection, writer, NetworkDelivery.ReliableSequenced);
        }

        private bool SingleManager() => manager && manager.GetInstanceID() == managerId && NetworkManager.Singleton == manager &&
            FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 1;

        private void ConnectionChanged(NetworkManager source, ConnectionEventData evt)
        {
            if (!cleanup && host && evt.EventType == ConnectionEvent.ClientDisconnected &&
                barrier.TryGetActor(evt.ClientId, out _)) QueueAbort(ready ? "Peer left board" : "Peer disconnected before readiness");
        }

        private void TransportFailed() => QueueAbort("Loopback transport failed");
        private void QueueAbort(string reason) { if (!cleanup && abortReason == null) abortReason = reason; }

        private void Abort(string reason)
        {
            status = reason;
            Trace(reason);
            cleanup = true;
            ready = false;
            barrier?.Close();
            if (manager.IsListening && !manager.ShutdownInProgress) manager.Shutdown();
        }

        private void Stopped(bool _)
        {
            if (!cleanup)
            {
                status = string.IsNullOrEmpty(manager.DisconnectReason) ? "Connection closed" : manager.DisconnectReason;
                Trace(status);
                cleanup = true;
            }
            barrier?.Close();
            ready = false;
            verifier = null;
            invite = Guid.Empty;
            ReleaseHandlers();
        }

        private void OnDestroy() { if (manager) ReleaseHandlers(); }
        private static void Trace(string text) => Debug.Log("[CardWars Board] " + text);

        private void OnGUI()
        {
            if (!manager) return;
            bool compact = manager.IsListening && ready;
            float width = Mathf.Min(Screen.width - 16, compact ? 220 : 295);
            GUILayout.BeginArea(new Rect(8, 8, width, Screen.height - 16));
            GUILayout.BeginVertical(GUI.skin.box);
            if (!compact) GUILayout.Label("CARD WARS — LOOPBACK (127.0.0.1)");
            GUILayout.Label(status);
            if (!manager.IsListening && !cleanup && !manager.ShutdownInProgress)
            {
                GUILayout.BeginHorizontal(); GUILayout.Label("UDP"); portText = GUILayout.TextField(portText, 5); GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal(); GUILayout.Label("Ready delay (s)"); readyDelay = GUILayout.HorizontalSlider(readyDelay, 0, 8); GUILayout.Label(readyDelay.ToString("0.0")); GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button($"Host seat: {hostSeat}")) hostSeat = hostSeat == BoardSeat.One ? BoardSeat.Two : BoardSeat.One;
                if (GUILayout.Button("Host") && ushort.TryParse(portText, out var port))
                {
                    Guid local = Guid.NewGuid(); invite = Guid.NewGuid();
                    var fixture = hostSeat == BoardSeat.One ? new LoopbackBoardFixture(local, invite) : new LoopbackBoardFixture(invite, local);
                    if (!StartPeer(true, port, local, fixture)) status = "Cannot start. Include board in the test build scene list.";
                }
                GUILayout.EndHorizontal();
                proofText = GUILayout.TextField(proofText, 32);
                if (GUILayout.Button("Join with local proof") && Guid.TryParseExact(proofText, "N", out var proof) && ushort.TryParse(portText, out var target))
                {
                    proofText = "";
                    if (!StartPeer(false, target, proof)) status = "Cannot start. Include board in the test build scene list.";
                }
            }
            else if (manager.IsListening)
            {
                if (host && !loadIssued && invite != Guid.Empty) GUILayout.TextField(invite.ToString("N"));
                if (offer.Seat != 0) GUILayout.Label($"Allied seat: {(BoardSeat)offer.Seat}  |  Ready count: {totalReady}");
                if (GUILayout.Button("Disconnect")) QueueAbort(ready ? "Left board" : "Disconnected before readiness (local)");
            }
            GUILayout.EndVertical();
            GUILayout.EndArea();
        }
#endif
    }
}
