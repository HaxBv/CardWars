using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;
using Unity.Services.Multiplayer;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(NetworkManager), typeof(UnityTransport))]
public sealed partial class PvpOnlineSessionController : MonoBehaviour
{
    private const int Capacity = 2;
    private const string Snapshot = "cardwars.online-smoke.snapshot.v1";
    private static string initializedEnvironment;
    private static string initializedProfile;
    private static Task initialization;

    [SerializeField] private NetworkManager manager;
    [SerializeField] private UnityTransport transport;
    [SerializeField] private string testEnvironment = "";
    private string profile = "cw-seat-a";
    private string inputCode = "";
    private ISession session;
    private CustomMessagingManager messenger;
    private CancellationTokenSource operation;
    private bool canCancel;
    private bool createdHere;
    private string termination;
    private int remoteCount;
    private int counter;
    private string displayId;

    public string Status { get; private set; } = "Enter the authorized UGS test environment and select a profile.";
    public bool Busy => operation != null;
    public bool Connected => manager != null && manager.IsConnectedClient && !manager.ShutdownInProgress;
    private bool SignedIn => initializedEnvironment != null && UnityServices.State == ServicesInitializationState.Initialized &&
        AuthenticationService.Instance.IsAuthorized && AuthenticationService.Instance.Profile == initializedProfile;

    private void Awake()
    {
        manager.NetworkConfig.NetworkTransport = transport;
        manager.NetworkConfig.EnableSceneManagement = false;
        manager.NetworkConfig.ConnectionApproval = false;
        manager.NetworkConfig.PlayerPrefab = null;
    }

    private void OnEnable()
    {
        if (PublicMode) publicAuthentication.CanSignOut = CanSignOutOfPublicHarness;
        manager.OnClientStarted += Register;
        manager.OnClientStopped += ClientStopped;
        manager.OnConnectionEvent += ConnectionChanged;
        manager.OnTransportFailure += TransportFailed;
        if (manager.IsListening)
            Register();
    }

    private void OnDisable()
    {
#if UNITY_EDITOR_WIN
        stageAPanel?.Cancel();
        stageAOpen = false;
#endif
        if (PublicMode) publicAuthentication.CanSignOut = null;
        manager.OnClientStarted -= Register;
        manager.OnClientStopped -= ClientStopped;
        manager.OnConnectionEvent -= ConnectionChanged;
        manager.OnTransportFailure -= TransportFailed;
        Unregister();
        if (Busy)
            operation.Cancel();
        else if (session != null && (!PublicMode || !publicCleanupFailed && !Application.exitCancellationToken.IsCancellationRequested))
            _ = Run("Leaving session…", _ => CloseSession("Session closed."), allowDisabled: true);
    }

    public Task SignInAsync(string environment, string seatProfile)
    {
        if (PublicMode) return Reject("Use the development authentication panel.");
        if (!isActiveAndEnabled || Busy || session != null || SignedIn)
            return Task.CompletedTask;
        string target = environment?.Trim();
        if (string.IsNullOrEmpty(target) || string.Equals(target, "production", StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(target, @"\A[a-zA-Z0-9_-]+\z"))
            return Reject("Enter an explicit, authorized non-production UGS environment.");
        if (seatProfile == null || !Regex.IsMatch(seatProfile, @"\A[a-zA-Z0-9_-]{1,30}\z"))
            return Reject("Invalid profile. Select a development seat.");

        return Run("Initializing / signing in…", async token =>
        {
            if (initialization == null)
            {
                if (UnityServices.State != ServicesInitializationState.Uninitialized)
                    throw new InvalidOperationException();
                initializedEnvironment = target;
                initializedProfile = seatProfile;
                initialization = UnityServices.InitializeAsync(new InitializationOptions().SetEnvironmentName(target).SetProfile(seatProfile));
            }
            if (initializedEnvironment != target || initializedProfile != seatProfile)
            {
                Status = "Environment and profile are fixed for this run. Restart Play Mode to change them.";
                return;
            }
            try { await initialization; }
            catch
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    initialization = null;
                    initializedEnvironment = initializedProfile = null;
                }
                throw;
            }
            token.ThrowIfCancellationRequested();
            if (AuthenticationService.Instance.Profile != seatProfile)
                throw new InvalidOperationException();
            if (!AuthenticationService.Instance.IsAuthorized)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            displayId = ShortId(AuthenticationService.Instance.PlayerId);
            Status = "Signed in. Create a private session or enter its code.";
        });
    }

    public Task CreateAsync() => OpenAsync(true, null);

    public Task JoinAsync(string code)
    {
        if (!isActiveAndEnabled || Busy || session != null)
            return Task.CompletedTask;
        string normalized = code?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalized) || !Regex.IsMatch(normalized, @"\A[A-Z0-9]{1,32}\z"))
            return Reject("Enter an alphanumeric session code.");
        return OpenAsync(false, normalized);
    }

    private Task OpenAsync(bool host, string code)
    {
        if (PublicMode) return Reject("Private invitations are not used in this scene.");
        if (!isActiveAndEnabled || Busy || session != null)
            return Task.CompletedTask;
        if (!SignedIn)
            return Reject("Initialize and sign in first.");
        if (manager.IsListening || manager.ShutdownInProgress)
            return Reject("Wait until the previous network has stopped.");

        counter = remoteCount = 0;
        termination = null;
        return Run(host ? "Creating private Relay session…" : "Joining private Relay session…", async token =>
        {
            var api = MultiplayerService.Instance;
            if (!await HasFreeAdmissionAsync(api, token)) return;
            session = host
                ? await api.CreateSessionAsync(new SessionOptions { MaxPlayers = Capacity, IsPrivate = true }.WithRelayNetwork(), token)
                : await api.JoinSessionByCodeAsync(code, null, token);
            createdHere = host;
            session.Deleted += SessionRemoved;
            session.RemovedFromSession += SessionRemoved;
            session.SessionHostChanged += HostChanged;

            if (token.IsCancellationRequested || !session.IsPrivate || session.MaxPlayers != Capacity)
            {
                await CloseSession(token.IsCancellationRequested ? "Session operation cancelled." : "Expected a private two-seat session.");
                return;
            }
            Status = host ? "Private session created." : "Joined private session.";
            Publish();
        }, cancellable: true, admission: true);
    }

    public Task LeaveAsync() => session == null ? Reject("No session to leave.") :
        Run("Leaving session…", _ => CloseSession("Session closed.", retryPublic: publicCleanupFailed));

    public bool CancelPending()
    {
        if (!Busy || !canCancel || operation.IsCancellationRequested)
            return false;
        Status = "Cancelling…";
        cancelledByUser = true;
        operation.Cancel();
        return true;
    }

    private async Task Run(string message, Func<CancellationToken, Task> work, bool cancellable = false, bool allowDisabled = false,
        bool admission = false, int timeoutSeconds = 0)
    {
        if (Busy || (!isActiveAndEnabled && !allowDisabled))
            return;
        if (admission && activeAdmission != null)
        {
            Status = "A session request is already running.";
            return;
        }
        using var source = new CancellationTokenSource();
        if (admission) activeAdmission = this;
        if (timeoutSeconds > 0) source.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        operation = source;
        cancelledByUser = false;
        canCancel = cancellable;
        Status = message;
        TracePublicStage("operation", message);
        try { await work(source.Token); }
        catch (OperationCanceledException error)
        {
            TracePublicFailure(error);
            Status = CancellationStatus(timeoutSeconds);
        }
        catch (SessionException error)
        {
            TracePublicFailure(error);
            Status = source.IsCancellationRequested ? CancellationStatus(timeoutSeconds) :
                HasFullLobbyError(error) ? "The session is full (2/2)." :
                PublicMode ? $"Public session request failed ({error.Error}). Check service access and the development diagnostics." :
                error.Error == SessionError.SessionNotFound || error.Error == SessionError.SessionDeleted
                ? "Session not found or already closed. Check the code."
                : $"Session request failed ({error.Error}). Check the code, available seats and service access.";
        }
        catch (RequestFailedException error)
        {
            TracePublicFailure(error);
            Status = HasFullLobbyError(error) ? "The private session is full (2/2)." : $"Unity Services request failed (code {error.ErrorCode}).";
        }
        catch (Exception error)
        {
            TracePublicFailure(error);
            Status = $"Operation failed ({error.GetType().Name}). Check profile, environment and connection.";
        }
        finally
        {
            if (source.IsCancellationRequested && !isActiveAndEnabled && session != null &&
                (!PublicMode || !publicCleanupFailed && !Application.exitCancellationToken.IsCancellationRequested))
            {
                try { await CloseSession("Session closed."); }
                catch (Exception error) { TracePublicFailure(error, "cleanup"); if (!PublicMode) Detach(); }
            }
            canCancel = false;
            operation = null;
            if (admission) activeAdmission = null;
        }
    }

    private static bool HasFullLobbyError(Exception error)
    {
        for (; error != null; error = error.InnerException)
            if (error is Unity.Services.Lobbies.LobbyServiceException lobby && lobby.Reason == Unity.Services.Lobbies.LobbyExceptionReason.LobbyFull)
                return true;
        return false;
    }

    private async Task CloseSession(string message, bool retryPublic = false)
    {
        if (PublicMode)
        {
            await ClosePublicSessionAsync(message, retryPublic);
            return;
        }
        var current = session;
        try
        {
            if (current != null && current.IsMember && current.State != SessionState.Deleted)
            {
                TracePublicStage("cleanup", createdHere && current.IsHost ? "delete own host session" : "leave acquired session");
                if (createdHere && current.IsHost)
                    await current.AsHost().DeleteAsync();
                else
                    await current.LeaveAsync();
            }
        }
        catch (SessionException error) when (error.Error == SessionError.SessionNotFound || error.Error == SessionError.SessionDeleted ||
            error.Error == SessionError.NotInLobby) { TracePublicFailure(error, "cleanup"); }
        Detach();
        Status = message;
    }

    private void Detach()
    {
        if (session != null)
        {
            session.Deleted -= SessionRemoved;
            session.RemovedFromSession -= SessionRemoved;
            session.SessionHostChanged -= HostChanged;
        }
        session = null;
        termination = null;
        createdHere = false;
        publicSessionId = null;
        counter = remoteCount = 0;
    }

    private void SessionRemoved() => termination = "The session ended. Create or join a new one.";
    private void HostChanged(string _) => termination = "The host left. Create or join a new session.";
    private void TransportFailed()
    {
        TracePublic("relay-ngo", "transport failure or NGO client stopped");
        termination = "Relay transport stopped. Create or join a new session.";
    }
    private void ClientStopped(bool _) { Unregister(); if (!Busy) TransportFailed(); }

    private void Update()
    {
        if (PublicMode) UpdatePublicSession();
        if (!Busy && session != null && termination != null)
        {
            if (PublicMode && publicCleanupFailed) return;
            string message = termination;
            if (PublicMode)
            {
                _ = Run("Closing disconnected session…", _ => CloseSession(message));
                return;
            }
            termination = null;
            _ = Run("Closing disconnected session…", _ => CloseSession(message));
        }
    }

    public bool TryIncrement()
    {
        if (session == null || !createdHere || termination != null || Busy || !Connected || !manager.IsHost ||
            (PublicMode && !PublicReady) || counter == int.MaxValue)
            return false;
        counter++;
        Publish();
        return true;
    }

    private void Register()
    {
        var active = manager.CustomMessagingManager;
        if (active == null || active == messenger)
            return;
        TracePublic("relay-ngo", $"NGO messaging initialized; host={manager.IsHost}, listening={manager.IsListening}");
        Unregister();
        messenger = active;
        messenger.RegisterNamedMessageHandler(Snapshot, Receive);
    }

    private void Unregister()
    {
        messenger?.UnregisterNamedMessageHandler(Snapshot);
        messenger = null;
    }

    private void ConnectionChanged(NetworkManager source, ConnectionEventData data)
    {
        TracePublic("relay-ngo", $"NGO connection event={data.EventType}");
        if (source.IsHost && (data.EventType == ConnectionEvent.ClientConnected || data.EventType == ConnectionEvent.ClientDisconnected))
            Publish();
    }

    private void Publish()
    {
        if (session == null || !createdHere || !manager.IsHost || manager.ShutdownInProgress || messenger == null)
            return;
        using var writer = new FastBufferWriter(sizeof(int) * 2, Allocator.Temp);
        writer.WriteValueSafe(counter);
        writer.WriteValueSafe(manager.ConnectedClientsIds.Count);
        foreach (ulong id in manager.ConnectedClientsIds)
            if (id != NetworkManager.ServerClientId)
                messenger.SendNamedMessage(Snapshot, id, writer, NetworkDelivery.ReliableSequenced);
    }

    private void Receive(ulong sender, FastBufferReader buffer)
    {
        if (manager.IsServer || sender != NetworkManager.ServerClientId || manager.ShutdownInProgress ||
            buffer.Length - buffer.Position != sizeof(int) * 2)
            return;
        buffer.ReadValueSafe(out int receivedCounter);
        buffer.ReadValueSafe(out int participants);
        if (receivedCounter >= 0 && participants >= 1 && participants <= Capacity)
        {
            counter = receivedCounter;
            remoteCount = participants;
        }
    }

    private Task Reject(string reason)
    {
        if (!Busy)
            Status = reason;
        return Task.CompletedTask;
    }

    private static string ShortId(string id)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id ?? "")), 0, 3).Replace("-", "");
    }

#if UNITY_EDITOR_WIN
    private BoardAdmissionStageAPanel stageAPanel;
    private bool stageAOpen;

    // The public panel's authentication backend only initializes UGS in development.
    private bool StageAAvailable => Application.isPlaying && isActiveAndEnabled &&
        (PublicMode ? publicAuthentication.Authentication?.Authorized == true : initializedEnvironment == "development" && SignedIn);

    private void DrawStageAButton()
    {
        if (StageAAvailable && GUILayout.Button("Board Admission Stage A"))
        {
            stageAPanel ??= new BoardAdmissionStageAPanel(() => StageAAvailable, () => session);
            stageAOpen = true;
        }
    }

    private bool DrawStageAIfOpen()
    {
        if (!stageAOpen) return false;
        if (!StageAAvailable)
        {
            stageAPanel.Cancel();
            stageAOpen = false;
            return false;
        }

        GUILayout.BeginArea(new Rect(16, 16, Mathf.Min(515, Mathf.Max(1, Screen.width - 32)),
            Mathf.Min(460, Mathf.Max(1, Screen.height - 32))), GUI.skin.box);
        GUILayout.Label("Board Admission Stage A — development");
        bool back = GUILayout.Button("Volver al panel PvP");
        stageAPanel.Draw();
        GUILayout.EndArea();
        if (back)
        {
            stageAPanel.Cancel();
            stageAOpen = false;
        }
        return true;
    }
#endif

    private void OnGUI()
    {
#if UNITY_EDITOR_WIN
        if (DrawStageAIfOpen()) return;
#endif
        if (PublicMode) { DrawPublicPanel(); return; }
        GUILayout.BeginArea(new Rect(16, 16, 515, 365), GUI.skin.box);
        GUILayout.Label("CARD WARS — PRIVATE RELAY SESSION TEST");
#if UNITY_EDITOR_WIN
        DrawStageAButton();
#endif
        GUILayout.Label(Status);
        GUILayout.Label(SignedIn ? $"Signed in: {initializedProfile} · {displayId ?? ShortId(AuthenticationService.Instance.PlayerId)}" : "Signed out");
        GUILayout.Label($"Session seats: {session?.PlayerCount ?? 0}/{Capacity}   |   NGO ready: {(Connected ? "yes" : "no")}");
        int peers = !Connected ? 0 : manager.IsHost ? manager.ConnectedClientsIds.Count : remoteCount;
        GUILayout.Label($"Connected peers: {peers}/{Capacity}   |   Host counter: {counter}");
        GUI.enabled = !Busy && initialization == null;
        GUILayout.Label("Authorized non-production UGS environment");
        testEnvironment = GUILayout.TextField(testEnvironment, 64);
        if (GUILayout.SelectionGrid(profile == "cw-seat-b" ? 1 : 0, new[] { "Seat A", "Seat B" }, 2) == 1)
            profile = "cw-seat-b";
        else
            profile = "cw-seat-a";
        GUI.enabled = !Busy && !SignedIn;
        if (GUILayout.Button("Initialize / Sign In")) _ = SignInAsync(testEnvironment, profile);
        GUI.enabled = SignedIn && !Busy && session == null && !manager.IsListening && !manager.ShutdownInProgress;
        if (GUILayout.Button("Create Private Session")) _ = CreateAsync();
        GUILayout.BeginHorizontal();
        inputCode = GUILayout.TextField(inputCode, 32);
        if (GUILayout.Button("Join")) _ = JoinAsync(inputCode);
        GUILayout.EndHorizontal();
        GUI.enabled = true;
        if (session != null && createdHere)
            GUILayout.TextField(session.Code ?? "");
        GUI.enabled = !Busy && session != null;
        if (GUILayout.Button("Leave")) _ = LeaveAsync();
        GUI.enabled = Busy && canCancel && !operation.IsCancellationRequested;
        if (GUILayout.Button("Cancel Create / Join")) CancelPending();
        GUI.enabled = !Busy && session != null && createdHere && Connected && manager.IsHost;
        if (GUILayout.Button("Increment (host only)")) TryIncrement();
        GUI.enabled = true;
        GUILayout.EndArea();
    }
}
