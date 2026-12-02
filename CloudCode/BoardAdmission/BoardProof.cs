using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Unity.Services.CloudCode.Core;

namespace CardWars.BoardAdmission;

public sealed class BoardProof
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false });
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient http;
    private readonly TimeProvider clock;

    public BoardProof() : this(Http, TimeProvider.System) { }
    internal BoardProof(HttpClient http, TimeProvider clock) => (this.http, this.clock) = (http, clock);

    public sealed record Issued(string RecordId, string Proof, long ExpiresAt);
    public sealed record Verified(string PlayerId, int Seat);
    internal sealed record Grant(string Project, string Environment, string Session, string Attempt,
        int Protocol, string Transcript, string Issuer, string Recipient, string Host, string Guest,
        long LobbyVersion, int Seat, long ExpiresAt, string Digest, bool Consumed);
    private sealed record Roster(string Host, string Guest, long Version);

    [CloudCodeFunction("IssueBoardProof")]
    public Task<Issued> IssueBoardProof(IExecutionContext context, string sessionId, string attemptId,
        int protocol, string transcriptHash) => Guard(async ct =>
    {
        Validate(context, sessionId, attemptId, protocol, transcriptHash);
        var roster = await Lobby(context, sessionId, ct);
        var issuer = context.PlayerId!;
        bool host = issuer == roster.Host;
        var recordId = RandomHex(20);
        var proof = RandomHex(32);
        var expiry = Now + 45;
        var grant = new Grant(context.ProjectId!, context.EnvironmentId!, sessionId, attemptId, protocol,
            transcriptHash, issuer, host ? roster.Guest : roster.Host, roster.Host, roster.Guest,
            roster.Version, host ? 1 : 2, expiry, Digest(proof), false);
        // Fresh server-generated key only. Cloud Save does not offer create-if-absent here.
        await Send(HttpMethod.Post, Items(context), context.ServiceToken,
            new { key = recordId, value = grant }, ct);
        return new Issued(recordId, proof, expiry);
    });

    [CloudCodeFunction("RedeemBoardProof")]
    public Task<Verified> RedeemBoardProof(IExecutionContext context, string sessionId, string attemptId,
        int protocol, string transcriptHash, string recordId, string proof) => Guard(async ct =>
    {
        Validate(context, sessionId, attemptId, protocol, transcriptHash);
        Require(Hex(recordId, 40) && Hex(proof, 64));
        var roster = await Lobby(context, sessionId, ct);
        using var data = await Read(Items(context) + "?keys=" + recordId, context.ServiceToken, ct);
        var items = data.RootElement.GetProperty("results");
        Require(items.GetArrayLength() == 1);
        var item = items[0];
        Require(item.GetProperty("key").GetString() == recordId);
        var writeLock = item.GetProperty("writeLock").GetString();
        Require(!string.IsNullOrWhiteSpace(writeLock));
        var grant = item.GetProperty("value").Deserialize<Grant>(Json)!;
        var issuer = context.PlayerId == roster.Host ? roster.Guest : roster.Host;
        Require(!grant.Consumed && grant.ExpiresAt > Now && grant.Project == context.ProjectId &&
            grant.Environment == context.EnvironmentId && grant.Session == sessionId && grant.Attempt == attemptId &&
            grant.Protocol == protocol && grant.Transcript == transcriptHash && grant.Recipient == context.PlayerId &&
            grant.Host == roster.Host && grant.Guest == roster.Guest && grant.LobbyVersion == roster.Version &&
            grant.Issuer == issuer && grant.Seat == (issuer == roster.Host ? 1 : 2) && Hex(grant.Digest, 64) &&
            CryptographicOperations.FixedTimeEquals(Convert.FromHexString(grant.Digest), Convert.FromHexString(Digest(proof))));
        await Send(HttpMethod.Post, Items(context), context.ServiceToken,
            new { key = recordId, value = grant with { Consumed = true }, writeLock }, ct);
        // Do not retry a timed-out write or return success after expiry.
        Require(grant.ExpiresAt > Now);
        return new Verified(grant.Issuer, grant.Seat);
    });

    private async Task<Roster> Lobby(IExecutionContext context, string id, CancellationToken ct)
    {
        using var data = await Read("https://lobby.services.api.unity.com/v1/" + id, context.AccessToken!, ct);
        var lobby = data.RootElement;
        Require(lobby.GetProperty("id").GetString() == id &&
            Guid.Parse(lobby.GetProperty("upid").GetString()!) == Guid.Parse(context.ProjectId!) &&
            Guid.Parse(lobby.GetProperty("environmentId").GetString()!) == Guid.Parse(context.EnvironmentId!) &&
            lobby.GetProperty("maxPlayers").GetInt32() == 2);
        var players = lobby.GetProperty("players");
        Require(players.GetArrayLength() == 2);
        var a = players[0].GetProperty("id").GetString();
        var b = players[1].GetProperty("id").GetString();
        var host = lobby.GetProperty("hostId").GetString();
        Require(Id(a) && Id(b) && a != b && (host == a || host == b) &&
            (context.PlayerId == a || context.PlayerId == b));
        return new Roster(host!, (host == a ? b : a)!, lobby.GetProperty("version").GetInt64());
    }

    private static void Validate(IExecutionContext context, string session, string attempt, int protocol, string transcript)
    {
        Require(context.EnvironmentName == "development" && Guid.TryParse(context.ProjectId, out _) &&
            Guid.TryParse(context.EnvironmentId, out _) && Id(context.PlayerId) &&
            !string.IsNullOrWhiteSpace(context.AccessToken) && !string.IsNullOrWhiteSpace(context.ServiceToken) &&
            Id(session) && Hex(attempt, 32) && protocol == 1 && Hex(transcript, 64));
    }

    private static string Items(IExecutionContext context) =>
        $"https://cloud-save.services.api.unity.com/v1/data/projects/{context.ProjectId}/custom/cw-boardproof-v1/private/items";

    private async Task<JsonDocument> Read(string url, string token, CancellationToken ct)
    {
        using var response = await Request(HttpMethod.Get, url, token, null, ct);
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
    }

    private async Task Send(HttpMethod method, string url, string token, object body, CancellationToken ct)
    {
        using var response = await Request(method, url, token, body, ct);
    }

    private async Task<HttpResponseMessage> Request(HttpMethod method, string url, string token, object? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = JsonContent.Create(body);
        var response = await http.SendAsync(request, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.OK) return response;
        response.Dispose();
        throw new InvalidOperationException();
    }

    private static async Task<T> Guard<T>(Func<CancellationToken, Task<T>> work)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        try { return await work(timeout.Token); }
        catch (Exception) { throw new InvalidOperationException("Board proof not accepted."); }
    }

    private long Now => clock.GetUtcNow().ToUnixTimeSeconds();
    private static bool Id(string? text) => text is { Length: > 0 and <= 64 } && Regex.IsMatch(text, "\\A[A-Za-z0-9_-]+\\z");
    private static bool Hex(string? text, int length) => text?.Length == length && Regex.IsMatch(text, "\\A[0-9a-f]+\\z");
    private static string RandomHex(int bytes) => Convert.ToHexString(RandomNumberGenerator.GetBytes(bytes)).ToLowerInvariant();
    private static string Digest(string proof) => Convert.ToHexString(SHA256.HashData(Convert.FromHexString(proof))).ToLowerInvariant();
    private static void Require(bool ok) { if (!ok) throw new InvalidOperationException(); }
}
