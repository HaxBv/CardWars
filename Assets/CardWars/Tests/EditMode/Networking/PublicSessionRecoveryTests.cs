using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;

public sealed class PublicSessionRecoveryTests
{
    // The scene controller lives in Assembly-CSharp, which asmdef tests cannot reference directly.
    private static async Task<string> ReconcileAsync(Func<Task<List<string>>> read, Func<Task<bool>> leave,
        Func<bool> registered, Func<Task> waitForSdk)
    {
        var controller = Type.GetType("PvpOnlineSessionController, Assembly-CSharp", throwOnError: true);
        var method = controller.GetMethod("ReconcilePublicCloseAsync", BindingFlags.NonPublic | BindingFlags.Static);
        var task = (Task)method.Invoke(null, new object[] { "owned", read, leave, registered, waitForSdk });
        await task;
        return task.GetType().GetProperty("Result").GetValue(task).ToString();
    }

    [Test]
    public async Task MissingOwnedMembershipNeverLeavesUnrelatedSessionAndWaitsForSdkEvent()
    {
        bool registered = true;
        var result = await ReconcileAsync(() => Joined("unrelated"),
            () => throw new AssertionException("Remote-absent membership must not be changed"),
            () => registered, () => { registered = false; return Task.CompletedTask; });
        Assert.That(result, Is.EqualTo("Confirmed"));
    }

    [Test]
    public async Task LocalOnlyHandleStaysPendingWithoutAServiceWrite()
    {
        var result = await ReconcileAsync(() => Joined(),
            () => throw new AssertionException("Stale local handles must not trigger writes"),
            () => true, () => Task.CompletedTask);
        Assert.That(result, Is.EqualTo("LocalPending"));
    }

    [Test]
    public async Task ALeaveResponseIsNotEnoughIfRemoteMembershipStillExists()
    {
        int attempts = 0;
        var result = await ReconcileAsync(() => Joined("owned", "unrelated"),
            () => { attempts++; return Task.FromResult(true); }, () => false,
            () => throw new AssertionException("Must verify remote removal first"));
        Assert.That(attempts, Is.EqualTo(1));
        Assert.That(result, Is.EqualTo("RemotePending"));
    }

    [Test]
    public async Task FailedLeaveCanBeRetriedAndConfirmedOnTheSameHandle()
    {
        Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await ReconcileAsync(() => Joined("owned"), () => throw new InvalidOperationException("Simulated lost response"),
                () => true, () => Task.CompletedTask);
        });
        bool stillJoined = true;
        var result = await ReconcileAsync(() => stillJoined ? Joined("owned") : Joined(),
            () => { stillJoined = false; return Task.FromResult(true); }, () => stillJoined, () => Task.CompletedTask);
        Assert.That(result, Is.EqualTo("Confirmed"));
    }

    [Test]
    public async Task ActiveRemoteMembershipWithoutAnEligibleOwnedHandleStaysBlocked()
    {
        var result = await ReconcileAsync(() => Joined("owned"), () => Task.FromResult(false), () => false,
            () => throw new AssertionException("Do not clear an active remote membership"));
        Assert.That(result, Is.EqualTo("RemotePending"));
    }

    private static Task<List<string>> Joined(params string[] ids) => Task.FromResult(new List<string>(ids));
}
