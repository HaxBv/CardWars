using System;
using System.Net;
using CardWars.OnlineBoard;
using NUnit.Framework;

public sealed class OnlineBoardBarrierTests
{
    private static BoardBarrier WithTwo(out BoardActor one, out BoardActor two)
    {
        var barrier = new BoardBarrier(Guid.NewGuid(), 3);
        one = new BoardActor(Guid.NewGuid(), BoardSeat.One);
        two = new BoardActor(Guid.NewGuid(), BoardSeat.Two);
        Assert.That(barrier.Bind(0, two), Is.True, "Host can be seat two");
        Assert.That(barrier.Bind(12, one), Is.True);
        return barrier;
    }

    [Test]
    public void FixtureProofWorksOnlyOnDirectIPv4LoopbackAndHasStableActor()
    {
        var one = Guid.NewGuid();
        var fixture = new LoopbackBoardFixture(one, Guid.NewGuid());
        var proof = one.ToByteArray();
        Assert.That(fixture.TryVerify(IPAddress.Parse("192.0.2.1"), true, proof, out _), Is.False);
        Assert.That(fixture.TryVerify(IPAddress.Loopback, false, proof, out _), Is.False);
        Assert.That(fixture.TryVerify(IPAddress.Loopback, true, Guid.NewGuid().ToByteArray(), out _), Is.False);
        Assert.That(fixture.TryVerify(IPAddress.Loopback, true, proof, out var first), Is.True);
        Assert.That(fixture.TryVerify(IPAddress.Loopback, true, proof, out var second), Is.True);
        Assert.That(second.Id, Is.EqualTo(first.Id));
        Assert.That(second.Seat, Is.EqualTo(BoardSeat.One));
    }

    [Test]
    public void RejectsDuplicatesAndUnboundOrStaleMessagesWithoutAdvancing()
    {
        var b = WithTwo(out var one, out var two);
        Assert.That(b.Bind(20, one), Is.False);
        Assert.That(b.Acknowledge(12, two.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility), Is.EqualTo(BoardAck.InvalidActor));
        Assert.That(b.Acknowledge(99, one.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility), Is.EqualTo(BoardAck.InvalidActor));
        Assert.That(b.Acknowledge(12, one.Id, Guid.NewGuid(), b.Epoch, BoardBarrier.Compatibility), Is.EqualTo(BoardAck.Outdated));
        Assert.That(b.Acknowledge(12, one.Id, b.MatchId, b.Epoch - 1, BoardBarrier.Compatibility), Is.EqualTo(BoardAck.Outdated));
        Assert.That(b.Acknowledge(12, one.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility + 1), Is.EqualTo(BoardAck.Incompatible));
        Assert.That(b.Acknowledge(12, one.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility), Is.EqualTo(BoardAck.Accepted));
        Assert.That(b.Acknowledge(12, one.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility), Is.EqualTo(BoardAck.Duplicate));
        Assert.That(b.AckCount, Is.EqualTo(1));
        Assert.That(b.TryStart(), Is.False);
    }

    [Test]
    public void RequiresSuccessfulLoadAndBothAcksAndStartsOnce()
    {
        var b = WithTwo(out var one, out var two);
        Assert.That(b.ConfirmSceneLoad(new ulong[] { 0 }, new ulong[] { 12 }), Is.False);
        Assert.That(b.ConfirmSceneLoad(new ulong[] { 0, 0 }, Array.Empty<ulong>()), Is.False);
        b.Acknowledge(0, two.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility);
        Assert.That(b.TryStart(), Is.False);
        b.Acknowledge(12, one.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility);
        Assert.That(b.TryStart(), Is.False);
        Assert.That(b.ConfirmSceneLoad(new ulong[] { 0, 12 }, Array.Empty<ulong>()), Is.True);
        Assert.That(b.TryStart(), Is.True);
        Assert.That(b.TryStart(), Is.False);
        Assert.That(OnlineBoardView.IsAlly(one.Seat, one.Seat) && !OnlineBoardView.IsAlly(one.Seat, two.Seat), Is.True);
        Assert.That(OnlineBoardView.IsAlly(two.Seat, two.Seat) && !OnlineBoardView.IsAlly(two.Seat, one.Seat), Is.True);
    }

    [Test]
    public void ClosedAttemptCannotBeRevivedByLateReady()
    {
        var b = WithTwo(out var one, out var two);
        b.ConfirmSceneLoad(new ulong[] { 0, 12 }, Array.Empty<ulong>());
        b.Acknowledge(0, two.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility);
        b.Close();
        Assert.That(b.Acknowledge(12, one.Id, b.MatchId, b.Epoch, BoardBarrier.Compatibility), Is.EqualTo(BoardAck.Closed));
        Assert.That(b.TryStart(), Is.False);
    }
}
