using System;
using System.Threading.Tasks;
using CardWars.Profile;
using NUnit.Framework;

public sealed class PlayerProfileReaderTests
{
    private static ProfileReply Reply(int coins, int version = 1) => new ProfileReply
    {
        status = "loaded", profile = new ProfileDocument
        { schemaVersion = version, level = 1, coins = coins, savedDecks = Array.Empty<SavedDeck>(), inventory = Array.Empty<OwnedCard>() }
    };

    [Test]
    public async Task SignedOutCannotReadAndExpirationClearsLoadedProfile()
    {
        (string id, long revision) session = (null, 0);
        int calls = 0;
        var reader = new PlayerProfileReader(() => session, () => { calls++; return Task.FromResult(Reply(300)); });
        Assert.That(await reader.ReloadAsync(), Is.False);
        Assert.That(calls, Is.Zero);
        session = ("a", 1);
        Assert.That(await reader.ReloadAsync(), Is.True);
        Assert.That(reader.Profile.coins, Is.EqualTo(300));
        session = (null, 1);
        Assert.That(reader.Profile, Is.Null);
    }

    [TestCase("a")]
    [TestCase("b")]
    public async Task StaleReplyCannotCrossAuthenticationRevisionOrIdentity(string nextPlayer)
    {
        (string, long) session = ("a", 1);
        var delayed = new TaskCompletionSource<ProfileReply>();
        int calls = 0;
        var reader = new PlayerProfileReader(() => session, () => calls++ == 0 ? delayed.Task : Task.FromResult(Reply(42)));
        var old = reader.ReloadAsync();
        Assert.That(await reader.ReloadAsync(), Is.False);
        session = (nextPlayer, 2);
        Assert.That(await reader.ReloadAsync(), Is.True);
        delayed.SetResult(Reply(300));
        Assert.That(await old, Is.False);
        Assert.That(reader.Profile.coins, Is.EqualTo(42));
        Assert.That(reader.Busy, Is.False);
    }

    [Test]
    public async Task ErrorCanBeRetriedAndUnsupportedSchemaIsNotDisplayed()
    {
        int calls = 0;
        var reader = new PlayerProfileReader(() => ("a", 1), () => ++calls switch
        {
            1 => Task.FromException<ProfileReply>(new Exception("private failure")),
            2 => Task.FromResult(Reply(123, 2)),
            _ => Task.FromResult(Reply(42))
        });
        Assert.That(await reader.ReloadAsync(), Is.False);
        StringAssert.DoesNotContain("private failure", reader.Status);
        Assert.That(await reader.ReloadAsync(), Is.False);
        StringAssert.Contains("schema", reader.Status);
        Assert.That(reader.Profile, Is.Null);
        Assert.That(await reader.ReloadAsync(), Is.True);
        Assert.That(reader.Profile.coins, Is.EqualTo(42));
    }
}
