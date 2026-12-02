using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using CardWars.BoardAdmission;
using Unity.Services.CloudCode.Core;

var cases = new (string Name, Func<Fixture, Task> Run)[]
{
    ("valid both directions, private lobby", async f => {
        Check(await f.Redeem(await f.Issue()) == new BoardProof.Verified("host", 1));
        Check(await f.Redeem(await f.Issue("guest"), "host") == new BoardProof.Verified("guest", 2));
    }),
    ("public nonmember", async f => { f.Server.Private = false; await Deny(() => f.Issue("outsider")); Check(f.Server.Writes == 0); }),
    ("wrong recipient", async f => { var proof = await f.Issue(); await Deny(() => f.Redeem(proof, "host")); }),
    ("expired", async f => { var proof = await f.Issue(); f.Clock.Seconds = 45; await Deny(() => f.Redeem(proof)); }),
    ("cross-session, epoch, transcript, altered proof", async f => {
        var p = await f.Issue();
        await Deny(() => f.Redeem(p, session: "other"));
        await Deny(() => f.Redeem(p, attempt: new string('b', 32)));
        await Deny(() => f.Redeem(p, transcript: new string('b', 64)));
        await Deny(() => f.Redeem(p with { Proof = new string('0', 64) }));
    }),
    ("host changed", async f => { var p = await f.Issue(); f.Server.Host = "guest"; await Deny(() => f.Redeem(p)); }),
    ("roster changed", async f => { var p = await f.Issue(); f.Server.Guest = "newguest"; await Deny(() => f.Redeem(p, "newguest")); }),
    ("lobby revision changed", async f => { var p = await f.Issue(); f.Server.Version++; await Deny(() => f.Redeem(p)); }),
    ("replay", async f => { var p = await f.Issue(); await f.Redeem(p); await Deny(() => f.Redeem(p)); }),
    ("concurrent writeLock conflict", async f => {
        var p = await f.Issue(); f.Server.Race = true;
        async Task<bool> Run() { try { await f.Redeem(p); return true; } catch (InvalidOperationException) { return false; } }
        var results = await Task.WhenAll(Run(), Run());
        Check(results.Count(x => x) == 1 && f.Server.Conflicts == 1);
    }),
    ("permissions and 429", async f => {
        f.Server.LobbyError = HttpStatusCode.Forbidden; await Deny(() => f.Issue());
        f.Server.LobbyError = HttpStatusCode.OK; var p = await f.Issue();
        f.Server.SaveError = HttpStatusCode.Forbidden; await Deny(() => f.Redeem(p));
        f.Server.SaveError = HttpStatusCode.TooManyRequests; await Deny(() => f.Redeem(p));
        Check(f.Server.Writes == 1);
    }),
    ("ambiguous timeout after commit", async f => {
        var p = await f.Issue(); f.Server.TimeoutAfterCommit = true;
        await Deny(() => f.Redeem(p)); await Deny(() => f.Redeem(p)); Check(f.Server.Writes == 2);
    }),
    ("missing lock and non-development", async f => {
        var p = await f.Issue(); f.Server.OmitLock = true; await Deny(() => f.Redeem(p));
        await Deny(() => f.Issue(environment: "production")); Check(f.Server.Writes == 1);
    })
};
foreach (var test in cases)
{
    using var fixture = new Fixture();
    await test.Run(fixture);
    Console.WriteLine("PASS " + test.Name);
}
Console.WriteLine($"{cases.Length}/{cases.Length} passed (mock HTTP)");

static void Check(bool ok) { if (!ok) throw new Exception("Assertion failed"); }
static async Task Deny(Func<Task> run)
{
    try { await run(); }
    catch (InvalidOperationException e) when (e.Message == "Board proof not accepted.") { return; }
    throw new Exception("Expected denial");
}

sealed class Fixture : IDisposable
{
    public const string Project = "11111111-1111-1111-1111-111111111111";
    public const string Environment = "22222222-2222-2222-2222-222222222222";
    private static readonly string Attempt = new('a', 32), Transcript = new('a', 64);
    public readonly FakeHttp Server = new();
    public readonly FakeClock Clock = new();
    private readonly HttpClient http;
    private readonly BoardProof board;
    public Fixture() { http = new HttpClient(Server); board = new BoardProof(http, Clock); }
    public Task<BoardProof.Issued> Issue(string user = "host", string environment = "development") =>
        board.IssueBoardProof(Context.Make(user, environment), "lobby", Attempt, 1, Transcript);
    public Task<BoardProof.Verified> Redeem(BoardProof.Issued p, string user = "guest", string session = "lobby",
        string? attempt = null, string? transcript = null) =>
        board.RedeemBoardProof(Context.Make(user, "development"), session, attempt ?? Attempt, 1, transcript ?? Transcript, p.RecordId, p.Proof);
    public void Dispose() => http.Dispose();
}

public class Context : DispatchProxy
{
    private string user = "", environment = "";
    public static IExecutionContext Make(string user, string environment)
    {
        var proxy = Create<IExecutionContext, Context>();
        ((Context)(object)proxy).user = user;
        ((Context)(object)proxy).environment = environment;
        return proxy;
    }
    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_PlayerId" => user,
        "get_AccessToken" => "player-" + user,
        "get_ServiceToken" => "service-test",
        "get_ProjectId" => Fixture.Project,
        "get_EnvironmentId" => Fixture.Environment,
        "get_EnvironmentName" => environment,
        _ => throw new NotSupportedException()
    };
}

sealed class FakeClock : TimeProvider
{
    public int Seconds;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddSeconds(Seconds);
}

sealed class FakeHttp : HttpMessageHandler
{
    private readonly Dictionary<string, (JsonElement Value, int Revision)> items = new();
    private readonly TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int readers;
    public int Writes, Conflicts, Version = 1;
    public bool Private = true, Race, OmitLock, TimeoutAfterCommit;
    public string Host = "host", Guest = "guest";
    public HttpStatusCode LobbyError = HttpStatusCode.OK, SaveError = HttpStatusCode.OK;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri!;
        var token = request.Headers.Authorization?.Parameter;
        if (uri.Host == "lobby.services.api.unity.com")
        {
            if (LobbyError != HttpStatusCode.OK || token is null || !token.StartsWith("player-") ||
                (Private && token != "player-host" && token != "player-" + Guest))
                return Reply(LobbyError == HttpStatusCode.OK ? HttpStatusCode.Forbidden : LobbyError);
            return Reply(HttpStatusCode.OK, new { id = uri.Segments[^1], upid = Fixture.Project, environmentId = Fixture.Environment,
                maxPlayers = 2, hostId = Host, version = Version, players = new[] { new { id = "host" }, new { id = Guest } } });
        }
        if (uri.Host != "cloud-save.services.api.unity.com" || token != "service-test" ||
            uri.AbsolutePath != $"/v1/data/projects/{Fixture.Project}/custom/cw-boardproof-v1/private/items")
            return Reply(HttpStatusCode.Forbidden);
        if (SaveError != HttpStatusCode.OK) return Reply(SaveError);
        if (request.Method == HttpMethod.Get)
        {
            var id = uri.Query["?keys=".Length..];
            object[] results;
            lock (items)
                results = items.TryGetValue(id, out var row)
                    ? new object[] { new { key = id, value = row.Value, writeLock = OmitLock ? null : row.Revision.ToString() } }
                    : Array.Empty<object>();
            if (Race)
            {
                if (Interlocked.Increment(ref readers) == 2) gate.SetResult();
                await gate.Task.WaitAsync(ct);
            }
            return Reply(HttpStatusCode.OK, new { results });
        }
        var body = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var key = body.GetProperty("key").GetString()!;
        var value = body.GetProperty("value");
        var consuming = value.GetProperty("consumed").GetBoolean();
        lock (items)
        {
            if (consuming && (!items.TryGetValue(key, out var old) ||
                body.GetProperty("writeLock").GetString() != old.Revision.ToString()))
            { Conflicts++; return Reply(HttpStatusCode.Conflict); }
            items[key] = (value, consuming ? 2 : 1);
            Writes++;
        }
        if (consuming && TimeoutAfterCommit) await Task.Delay(Timeout.Infinite, ct);
        return Reply(HttpStatusCode.OK);
    }

    private static HttpResponseMessage Reply(HttpStatusCode code, object? body = null) =>
        new(code) { Content = JsonContent.Create(body ?? new { }) };
}
