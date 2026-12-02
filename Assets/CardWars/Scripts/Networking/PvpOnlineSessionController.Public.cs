using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Multiplayer;
using UnityEngine;

public sealed partial class PvpOnlineSessionController
{
    private const string QueueKey = "cw_queue";
    private const string QueueVersion = "cardwars-public-smoke-v1";
    private const string QueueCapacityKey = "cw_capacity";
    private static readonly string QueueCapacity = Capacity.ToString(CultureInfo.InvariantCulture);
    private const int SearchTimeout = 25;
    private const int ReadyTimeout = 60;
    private static PvpOnlineSessionController activeAdmission;

    [SerializeField] private PlayerAuthenticationTestPanel publicAuthentication;
    private bool cancelledByUser;
    private string admittedPlayer;
    private long admittedRevision;
    private float readinessDeadline;
    private bool publicWasReady;
    private bool publicCleanupFailed;
    private string publicSessionId;

    public bool PublicMode => publicAuthentication != null;
    private int ConnectedPeers => !Connected ? 0 : manager.IsHost ? manager.ConnectedClientsIds.Count : remoteCount;
    private bool PublicReady => session?.PlayerCount == Capacity && ConnectedPeers == Capacity &&
        HasDistinctMembers(session, admittedPlayer) && termination == null;

    private bool CanSignOutOfPublicHarness() => !Busy && session == null && !manager.IsListening && !manager.ShutdownInProgress;

    private string CancellationStatus(int timeoutSeconds) => timeoutSeconds > 0 && !cancelledByUser && isActiveAndEnabled
        ? "Search timed out. Try Find Match again." : "Session operation cancelled.";

    private async Task<bool> HasFreeAdmissionAsync(IMultiplayerService api, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int localCount = api.Sessions.Count;
        TracePublicStage("membership-before", $"local sessions={localCount}");
        if (localCount == 0)
        {
            TracePublicStage("membership-before", "GetJoinedSessionIdsAsync start");
            int remoteCount = (await api.GetJoinedSessionIdsAsync()).Count;
            TracePublic("membership-before", $"remote memberships={remoteCount}");
            if (remoteCount == 0)
            {
                token.ThrowIfCancellationRequested();
                return true;
            }
        }
        TracePublic("membership-before", "admission blocked by existing membership");
        Status = "This account already belongs to a session. Leave it before trying again.";
        return false;
    }

    public Task FindMatchAsync()
    {
        if (!PublicMode || !isActiveAndEnabled || Busy || session != null) return Task.CompletedTask;
        var auth = publicAuthentication.Authentication;
        string player = auth?.PlayerId;
        if (string.IsNullOrEmpty(player) || auth.Busy) return Reject("Sign in with a distinct development account first.");
        if (manager.IsListening || manager.ShutdownInProgress) return Reject("Wait for the previous Relay connection to close.");
        long revision = auth.SessionRevision;

        return Run("Searching for a compatible public session…", async token =>
        {
            TracePublicStage("membership-before", "resolve multiplayer service");
            var api = MultiplayerService.Instance;
            if (!await CheckPublicAdmissionAsync(api, token)) return;
            if (auth.PlayerId != player || auth.SessionRevision != revision)
            {
                Status = "Search stopped: authenticated identity changed.";
                return;
            }
            counter = remoteCount = 0;
            termination = null;
            publicCleanupFailed = false;
            TracePublicStage("quick-join", $"request: S1={QueueVersion}, N1={QueueCapacity}, available slots > 0, search window=5s");
            TracePublic("public-create-fallback", $"enabled in SDK: public, max players={Capacity}; SDK owns the attempt");
            TracePublic("relay-ngo", $"SDK setup requested; listening={manager.IsListening}, transport configured={transport != null}");
            session = await api.MatchmakeSessionAsync(PublicQuickJoinOptions(), PublicSessionOptions(), token);

            publicSessionId = session.Id;
            createdHere = session.IsHost;
            if (createdHere) TracePublic("public-create-fallback", "SDK returned a host session");
            else TracePublic("quick-join", "SDK returned a joined session");
            TracePublicStage("session-validation", $"SDK setup returned; listening={manager.IsListening}, connected={Connected}");
            session.Deleted += SessionRemoved;
            session.RemovedFromSession += SessionRemoved;
            session.SessionHostChanged += HostChanged;
            admittedPlayer = player;
            admittedRevision = revision;
            publicWasReady = false;

            if (token.IsCancellationRequested || !isActiveAndEnabled)
            {
                await CloseSession(CancellationStatus(SearchTimeout));
                return;
            }
            if (auth.PlayerId != player || auth.SessionRevision != revision || !HasDistinctMembers(session, player) ||
                session.IsPrivate || session.MaxPlayers != Capacity ||
                !session.Properties.TryGetValue(QueueKey, out var queue) || queue.Value != QueueVersion)
            {
                TracePublic("session-validation", "privacy, capacity, queue or identity check rejected admission");
                await CloseSession("Session rejected: incompatible queue or player identity.");
                return;
            }
            // Recheck service membership after the admission; never leave an unrelated session on the player's behalf.
            List<string> joined;
            try
            {
                joined = await ReadPublicMembershipsAsync(api, "membership-after", token);
                TracePublic("membership-after", $"remote memberships={joined.Count}, exclusively acquired session={joined.Count == 1 && joined[0] == session.Id}");
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                await CloseSession(CancellationStatus(SearchTimeout));
                return;
            }
            catch
            {
                termination ??= "Could not verify exclusive session membership. Closing the connection test.";
                throw;
            }
            if (token.IsCancellationRequested || auth.PlayerId != player || auth.SessionRevision != revision ||
                joined.Count != 1 || joined[0] != session.Id)
            {
                await CloseSession(token.IsCancellationRequested ? CancellationStatus(SearchTimeout) : "Another session or identity is active.");
                return;
            }
            if (termination != null)
            {
                await CloseSession(termination);
                return;
            }
            readinessDeadline = Time.realtimeSinceStartup + ReadyTimeout;
            Status = "Public session found. Waiting for two connected players…";
            Publish();
        }, cancellable: true, admission: true, timeoutSeconds: SearchTimeout);
    }

    private static QuickJoinOptions PublicQuickJoinOptions() => new QuickJoinOptions
    {
        CreateSession = true,
        Timeout = TimeSpan.FromSeconds(5),
        Filters = new List<FilterOption>
        {
            new FilterOption(FilterField.StringIndex1, QueueVersion, FilterOperation.Equal),
            // MPS 2.5.0 declares MaxPlayers but its Lobby converter rejects it.
            // Index our advertised capacity and still check the session's actual MaxPlayers after admission.
            new FilterOption(FilterField.NumberIndex1, QueueCapacity, FilterOperation.Equal),
            new FilterOption(FilterField.AvailableSlots, "0", FilterOperation.Greater)
        }
    };

    private static SessionOptions PublicSessionOptions() => new SessionOptions
    {
        Name = "Card Wars Public Connection Test",
        IsPrivate = false, MaxPlayers = Capacity,
        SessionProperties = new Dictionary<string, SessionProperty>
        {
            [QueueKey] = new SessionProperty(QueueVersion, VisibilityPropertyOptions.Public, PropertyIndex.String1),
            [QueueCapacityKey] = new SessionProperty(QueueCapacity, VisibilityPropertyOptions.Public, PropertyIndex.Number1)
        }
    }.WithRelayNetwork();

    private static bool HasDistinctMembers(ISession current, string localPlayer)
    {
        var players = current.Players;
        return players != null && players.Count >= 1 && players.Count <= Capacity &&
            current.CurrentPlayer?.Id == localPlayer && players.Any(p => p.Id == localPlayer) &&
            players.All(p => !string.IsNullOrEmpty(p.Id)) && players.Select(p => p.Id).Distinct().Count() == players.Count;
    }

    public bool CancelSearch()
    {
        if (!PublicMode) return false;
        if (CancelPending()) return true;
        if (Busy || session == null || PublicReady || publicWasReady || termination != null) return false;
        _ = Run("Leaving waiting room…", _ => CloseSession("Search cancelled."));
        return true;
    }

    private void UpdatePublicSession()
    {
        if (Busy || session == null || termination != null) return;
        var auth = publicAuthentication.Authentication;
        if (auth?.PlayerId != admittedPlayer || auth.SessionRevision != admittedRevision || !HasDistinctMembers(session, admittedPlayer))
            termination = "Session identity or membership changed. Closing this connection test.";
        else if (PublicReady)
        {
            if (!publicWasReady)
            {
                Status = "Match ready: two distinct players connected.";
                TracePublic("relay-ngo", "match ready: two session members and two NGO peers");
            }
            publicWasReady = true;
        }
        else if (publicWasReady)
            termination = "A peer disconnected. Closing this connection test.";
        else if (Time.realtimeSinceStartup >= readinessDeadline)
            termination = "Timed out waiting for two connected players.";
    }

    private void DrawPublicPanel()
    {
        var auth = publicAuthentication.Authentication;
        GUILayout.BeginArea(new Rect(570, 16, 410, 350), GUI.skin.box);
        GUILayout.Label("CARD WARS — PUBLIC MATCHMAKING / DEVELOPMENT");
#if UNITY_EDITOR_WIN
        DrawStageAButton();
#endif
        GUILayout.Label(Status);
        GUILayout.Label($"Player: {auth?.Fingerprint ?? "—"}");
        GUILayout.Label($"Session seats: {session?.PlayerCount ?? 0}/{Capacity}   |   NGO ready: {(Connected ? "yes" : "no")}");
        GUILayout.Label($"Connected peers: {ConnectedPeers}/{Capacity}   |   Host counter: {counter}");
        GUI.enabled = auth?.Authorized == true && !auth.Busy && CanSignOutOfPublicHarness();
        if (GUILayout.Button("Find Match")) _ = FindMatchAsync();
        GUI.enabled = (Busy && canCancel && !operation.IsCancellationRequested) ||
            (!Busy && session != null && !PublicReady && !publicWasReady && termination == null);
        if (GUILayout.Button("Cancel Search")) CancelSearch();
        GUI.enabled = !Busy && session != null;
        if (GUILayout.Button(publicCleanupFailed && session != null ? "Retry Cleanup" : "Leave Session")) _ = LeaveAsync();
        if (publicAdmissionBlocked || publicCleanupFailed || (session == null && (manager.IsListening || manager.ShutdownInProgress)))
        {
            GUI.enabled = !Busy && auth?.Authorized == true && !auth.Busy;
            if (GUILayout.Button("Check Session Recovery")) _ = CheckSessionRecoveryAsync();
        }
        GUI.enabled = !Busy && PublicReady && createdHere && manager.IsHost;
        if (GUILayout.Button("Increment (host only)")) TryIncrement();
        GUI.enabled = true;
        GUILayout.EndArea();
    }
}
