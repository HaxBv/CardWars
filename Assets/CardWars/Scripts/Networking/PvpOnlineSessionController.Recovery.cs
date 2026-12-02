using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Multiplayer;
using UnityEngine;

public sealed partial class PvpOnlineSessionController
{
    private const string LocalRecoveryMessage = "No remote memberships. The SDK still holds a local session. Restart this Play Mode instance, sign in again and retry.";
    private const string RemoteRecoveryMessage = "Remote membership still exists. Leave it from the instance that owns it, then check again.";
    private bool publicAdmissionBlocked;
    private double nextMembershipRead;

    private async Task<List<string>> ReadPublicMembershipsAsync(IMultiplayerService api, string stage, CancellationToken token)
    {
        // MPS limits this endpoint to one call per second per player.
        int delay = (int)Math.Ceiling((nextMembershipRead - Time.realtimeSinceStartupAsDouble) * 1000);
        if (delay > 0) await Task.Delay(delay, token);
        token.ThrowIfCancellationRequested();
        nextMembershipRead = Time.realtimeSinceStartupAsDouble + 1.1;
        TracePublicStage(stage, "GetJoinedSessionIdsAsync start");
        var joined = await api.GetJoinedSessionIdsAsync();
        token.ThrowIfCancellationRequested();
        TracePublic(stage, $"remote memberships={joined.Count}");
        return joined;
    }

    private async Task<bool> CheckPublicAdmissionAsync(IMultiplayerService api, CancellationToken token)
    {
        publicAdmissionBlocked = true;
        var joined = await ReadPublicMembershipsAsync(api, "membership-before", token);
        int local = api.Sessions.Count;
        int localOnly = api.Sessions.Values.Count(handle => !joined.Contains(handle.Id));
        TracePublic("membership-before", $"local sessions={local}, local-only handles={localOnly}");
        publicAdmissionBlocked = local != 0 || joined.Count != 0;
        if (!publicAdmissionBlocked) return true;
        Status = joined.Count == 0 ? LocalRecoveryMessage : RemoteRecoveryMessage;
        return false;
    }

    public Task CheckSessionRecoveryAsync()
    {
        if (!PublicMode || !isActiveAndEnabled || Busy || (session != null && !publicCleanupFailed)) return Task.CompletedTask;
        var auth = publicAuthentication.Authentication;
        if (auth?.Authorized != true || auth.Busy) return Reject("Sign in to check this account's sessions.");
        string player = auth.PlayerId;
        long revision = auth.SessionRevision;
        return Run("Checking session recovery…", async token =>
        {
            bool free = await CheckPublicAdmissionAsync(MultiplayerService.Instance, token);
            if (auth.PlayerId != player || auth.SessionRevision != revision)
                Status = "Recovery stopped: authenticated identity changed.";
            else if (free)
                Status = session == null ? "No local or remote sessions. You can try Find Match again once NGO has stopped." :
                    "No local or remote sessions remain. Use Retry Cleanup to release the retained handle.";
        }, admission: true);
    }

    private enum PublicCloseResult { Confirmed, RemotePending, LocalPending }

    // Keep the app handle until both the service and the SDK registry have released this specific session.
    private static async Task<PublicCloseResult> ReconcilePublicCloseAsync(string id, Func<Task<List<string>>> read,
        Func<Task<bool>> leaveOwned, Func<bool> registered, Func<Task> waitForSdk)
    {
        if ((await read()).Contains(id))
        {
            if (!await leaveOwned() || (await read()).Contains(id)) return PublicCloseResult.RemotePending;
        }
        if (registered()) await waitForSdk();
        return registered() ? PublicCloseResult.LocalPending : PublicCloseResult.Confirmed;
    }

    private async Task ClosePublicSessionAsync(string message, bool retry)
    {
        var current = session;
        if (current == null) return;
        publicCleanupFailed = true;
        termination ??= message;
        string id = publicSessionId;
        var auth = publicAuthentication.Authentication;
        var exit = Application.exitCancellationToken;
        bool SameIdentity() => auth?.Authorized == true && auth.PlayerId == admittedPlayer && auth.SessionRevision == admittedRevision;
        if (string.IsNullOrEmpty(id) || current.Id != id || !SameIdentity() || exit.IsCancellationRequested)
        {
            Status = "Cleanup could not verify this session or identity. Retry Cleanup after restoring the connection.";
            return;
        }
        var api = MultiplayerService.Instance;
        bool Registered() => api.Sessions.Values.Any(handle => ReferenceEquals(handle, current) || handle.Id == id);
        async Task<List<string>> Read()
        {
            if (!SameIdentity()) throw new InvalidOperationException("Cleanup identity changed.");
            var joined = await ReadPublicMembershipsAsync(api, "cleanup-membership", exit);
            if (!SameIdentity()) throw new InvalidOperationException("Cleanup identity changed.");
            return joined;
        }
        bool CanLeave() => SameIdentity() && !exit.IsCancellationRequested && current.Id == id && !current.IsServer &&
            current.State != SessionState.Deleted && api.Sessions.Values.Any(handle => ReferenceEquals(handle, current));

        PublicCloseResult result;
        try
        {
            result = await ReconcilePublicCloseAsync(id, Read, async () =>
            {
                if (!CanLeave()) return false;
                if (!current.IsMember && retry)
                {
                    TracePublicStage("cleanup", "refresh retained session before retry");
                    await current.RefreshAsync();
                }
                if (!CanLeave() || !current.IsMember) return false;
                TracePublicStage("cleanup", "leave own membership through SDK; no explicit room deletion");
                try { await current.LeaveAsync(); }
                catch (SessionException error) when (error.Error == SessionError.SessionNotFound ||
                    error.Error == SessionError.SessionDeleted || error.Error == SessionError.NotInLobby)
                {
                    TracePublicFailure(error, "cleanup"); // Verify remote absence; this does not unregister the SDK handle.
                }
                return true;
            }, Registered, () => Task.Delay(1500, exit));
        }
        catch (Exception error)
        {
            TracePublicFailure(error, "cleanup");
            Status = "Cleanup could not be confirmed. Use Retry Cleanup after restoring the connection.";
            return;
        }
        TracePublic("cleanup", $"release result={result}");
        if (result != PublicCloseResult.Confirmed)
        {
            Status = result == PublicCloseResult.LocalPending
                ? "This session is absent remotely, but the SDK still holds it. Use Retry Cleanup. If it persists, check all memberships before restarting."
                : "This session remains joined remotely. Use Retry Cleanup or leave from the owning instance.";
            if (result == PublicCloseResult.LocalPending)
            {
                // The read-only recovery button can check all memberships even while the app retains this handle.
                publicAdmissionBlocked = true;
            }
            return;
        }
        Detach();
        publicCleanupFailed = false;
        publicAdmissionBlocked = false;
        Status = message;
    }
}
