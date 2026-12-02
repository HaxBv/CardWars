using System;
using System.Threading.Tasks;
using CardWars.Authentication;
using NUnit.Framework;

public sealed class PlayerAuthenticationTests
{
    // Synthetic input for the fake only. The fake never invokes Unity Services.
    private static string Example => "A!" + new string('x', 5) + '1';
    private static Task<bool> Act(PlayerAuthentication auth, AuthAction action, bool consent = false) =>
        auth.ExecuteAsync(action, PlayerAuthentication.Development, "fixture", "Test.Name", Example, Example, consent);

    [Test]
    public async Task InvalidInputsDoNotInitializeBackend()
    {
        var fake = new FakeBackend();
        var auth = new PlayerAuthentication(fake);
        Assert.That(await auth.ExecuteAsync(AuthAction.Guest, "production", "fixture"), Is.False);
        Assert.That(await auth.ExecuteAsync(AuthAction.Guest, "development", "bad profile"), Is.False);
        Assert.That(await auth.ExecuteAsync(AuthAction.Login, "development", "fixture", "inválido", Example), Is.False);
        Assert.That(await auth.ExecuteAsync(AuthAction.Register, "development", "fixture", "ready", "weak"), Is.False);
        Assert.That(await auth.ExecuteAsync(AuthAction.Link, "development", "fixture", "ready", Example, "different"), Is.False);
        Assert.That(fake.Initializations, Is.Zero);
    }

    [Test]
    public async Task ResumeCannotCreateAndCorrectlyIdentifiesRegisteredSession()
    {
        var fake = new FakeBackend { Kind = AccountKind.Registered };
        var auth = new PlayerAuthentication(fake);
        Assert.That(await Act(auth, AuthAction.Resume), Is.False);
        Assert.That(fake.AnonymousCalls, Is.Zero);
        fake.Cached = true;
        Assert.That(await Act(auth, AuthAction.Guest), Is.False);
        Assert.That(await Act(auth, AuthAction.Resume), Is.True);
        Assert.That(fake.NewAccountAllowed, Is.False);
        Assert.That(auth.Kind, Is.EqualTo(AccountKind.Registered));
    }

    [Test]
    public async Task GuestCollisionPreservesIdAndUpgradeAllowsLoginToSameAccount()
    {
        var fake = new FakeBackend();
        var auth = new PlayerAuthentication(fake);
        Assert.That(await Act(auth, AuthAction.Guest), Is.True);
        Assert.That(fake.NewAccountAllowed, Is.True);
        string before = auth.PlayerId;
        fake.RejectLink = true;
        Assert.That(await Act(auth, AuthAction.Link), Is.False);
        Assert.That(auth.PlayerId, Is.EqualTo(before));
        Assert.That(auth.Kind, Is.EqualTo(AccountKind.Guest));
        fake.RejectLink = false;
        Assert.That(await Act(auth, AuthAction.Link), Is.True);
        Assert.That(auth.PlayerId, Is.EqualTo(before));
        Assert.That(auth.Kind, Is.EqualTo(AccountKind.Registered));
        Assert.That(await Act(auth, AuthAction.SignOut), Is.True);
        Assert.That(auth.Authorized, Is.False);
        Assert.That(auth.HasCachedSession, Is.True);
        Assert.That(await Act(auth, AuthAction.Login, consent: true), Is.True);
        Assert.That(auth.PlayerId, Is.EqualTo(before));
    }

    [Test]
    public async Task LinkThatChangesIdentityDoesNotReportSuccess()
    {
        var fake = new FakeBackend { ReplaceOnLink = true };
        var auth = new PlayerAuthentication(fake);
        await Act(auth, AuthAction.Guest);
        Assert.That(await Act(auth, AuthAction.Link), Is.False);
        Assert.That(auth.Authorized, Is.False);
        Assert.That(auth.Kind, Is.EqualTo(AccountKind.Unknown));
    }

    [Test]
    public async Task CachedGuestCannotBeReplacedOrClearedWithoutConsent()
    {
        var fake = new FakeBackend { Cached = true };
        var auth = new PlayerAuthentication(fake);
        Assert.That(await Act(auth, AuthAction.Register), Is.False);
        Assert.That(await Act(auth, AuthAction.Login), Is.False);
        Assert.That(await Act(auth, AuthAction.ForgetCache), Is.False);
        Assert.That(fake.CredentialCalls, Is.Zero);
        Assert.That(fake.Cached, Is.True);
        Assert.That(await Act(auth, AuthAction.ForgetCache, consent: true), Is.True);
        Assert.That(fake.Cached, Is.False);
    }

    [Test]
    public async Task DuplicateSubmitAndExpiredIdentityDoNotStartNewSession()
    {
        var fake = new FakeBackend { Pending = new TaskCompletionSource<bool>() };
        var auth = new PlayerAuthentication(fake);
        var first = Act(auth, AuthAction.Guest);
        Assert.That(await Act(auth, AuthAction.Guest), Is.False);
        Assert.That(fake.Initializations, Is.EqualTo(1));
        fake.Pending.SetResult(true);
        Assert.That(await first, Is.True);
        fake.Expired = true;
        fake.Authorized = false;
        Assert.That(await Act(auth, AuthAction.Login, consent: true), Is.False);
        Assert.That(await Act(auth, AuthAction.SignOut), Is.True);
        Assert.That(fake.Cached, Is.True);
    }

    private sealed class FakeBackend : IPlayerAuthBackend
    {
        public bool Authorized { get; set; }
        public bool Expired { get; set; }
        public bool Cached;
        public bool RejectLink;
        public bool ReplaceOnLink;
        public int Initializations, AnonymousCalls, CredentialCalls;
        public bool NewAccountAllowed;
        public TaskCompletionSource<bool> Pending;
        public AccountKind Kind = AccountKind.Guest;
        public bool HasCachedSession => Cached;
        public string PlayerId { get; private set; } = "fixture-player";
        public Task InitializeAsync(string environment, string profile) { Initializations++; return Pending?.Task ?? Task.CompletedTask; }
        public Task AnonymousAsync(bool allowNewAccount) { AnonymousCalls++; NewAccountAllowed = allowNewAccount; Authorized = Cached = true; return Task.CompletedTask; }
        public Task LoginAsync(string username, string password) { CredentialCalls++; Kind = AccountKind.Registered; Authorized = Cached = true; return Task.CompletedTask; }
        public Task RegisterAsync(string username, string password) => LoginAsync(username, password);
        public Task LinkAsync(string username, string password)
        {
            if (RejectLink) throw new InvalidOperationException();
            if (ReplaceOnLink) PlayerId = "unexpected-player";
            Kind = AccountKind.Registered;
            return Task.CompletedTask;
        }
        public Task<AccountKind> ReadKindAsync() => Task.FromResult(Kind);
        public void SignOut() => Authorized = Expired = false;
        public void ForgetCache() => Cached = false;
        public string DescribeError(Exception error, AuthAction action) => "Simulated rejection.";
    }
}
