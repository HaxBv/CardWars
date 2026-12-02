#if UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CardWars.Profile;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.Networking;

// Stage A only. No session mutations and no traffic through NGO or Relay.
internal sealed class BoardAdmissionStageAPanel
{
    private const string Module = "BoardAdmission";
    private readonly Func<bool> available;
    private readonly Func<ISession> currentSession;
    private readonly List<string> results = new();
    private CancellationTokenSource run;
    private string publicLobbyId = "";
    private Vector2 scroll;

    private enum Case : byte { Normal, RaceAndReplay, Expiration }


    internal BoardAdmissionStageAPanel(Func<bool> available, Func<ISession> currentSession)
    {
        this.available = available;
        this.currentSession = currentSession;
    }

    internal void Cancel() => run?.Cancel();

    private bool Available => available();
    private ISession CurrentSession() => currentSession();

    internal void Draw()
    {
        if (!Available) return;
        var session = CurrentSession();
        bool paired = session?.Players.Count == 2;
        bool wasEnabled = GUI.enabled;
        scroll = GUILayout.BeginScrollView(scroll);
        GUI.enabled = wasEnabled && run == null;
        if (GUILayout.Button("Comprobar GetOrCreateProfile")) RunOperation(CheckProfile);
        GUI.enabled = wasEnabled && run == null && paired;
        if (GUILayout.Button("1. Esperar prueba (destinatario)")) RunOperation(Receive);
        if (GUILayout.Button("2a. Emitir: canje simple")) RunOperation(ct => Issue(Case.Normal, ct));
        if (GUILayout.Button("2b. Emitir: carrera + repetición + privacidad")) RunOperation(ct => Issue(Case.RaceAndReplay, ct));
        if (GUILayout.Button("2c. Emitir: expiración")) RunOperation(ct => Issue(Case.Expiration, ct));
        if (paired && !session.IsPrivate && GUILayout.Button("Copiar ID del lobby público (solo C)"))
            GUIUtility.systemCopyBuffer = session.Id;
        GUI.enabled = wasEnabled && run == null && session == null;
        GUILayout.Label("Lobby público para C");
        publicLobbyId = GUILayout.TextField(publicLobbyId, 64);
        if (GUILayout.Button("Comprobar no miembro (C)")) RunOperation(CheckOutsider);
        GUI.enabled = wasEnabled;
        if (run != null && GUILayout.Button("Cancelar espera")) run.Cancel();
        foreach (var result in results) GUILayout.Label(result);
        GUILayout.EndScrollView();
    }

    private async void RunOperation(Func<CancellationToken, Task> operation)
    {
        if (!Available || run != null) return;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        run = timeout;
        try { await operation(timeout.Token); }
        catch (OperationCanceledException) { Report("Cancelado/timeout: sin resultado confirmado."); }
        catch (CloudCodeException e) { Report($"Inconcluso: Cloud Code {e.Reason} ({e.ErrorCode})."); }
        catch (Exception e) { Report("Inconcluso: " + e.GetType().Name + "."); }
        finally { run = null; }
    }

    private void Report(string text)
    {
        if (results.Count == 25) results.RemoveAt(0);
        results.Add(text);
    }

    private ISession Paired()
    {
        if (!Available) throw new OperationCanceledException();
        var s = CurrentSession();
        if (s?.Players.Count != 2 || !s.Players.Any(p => p.Id == AuthenticationService.Instance.PlayerId))
            throw new InvalidOperationException();
        return s;
    }

    private static string Mailbox(string session, string receiver)
    {
        using var sha = SHA256.Create();
        return Path.Combine(Path.GetTempPath(), "cw-stage-a-" + Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(session + ":" + receiver))));
    }

    private static string Hex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    private static string RandomHex(int size)
    {
        var bytes = new byte[size];
        using var rng = RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Hex(bytes);
    }

    private static Dictionary<string, object> Args(string session, string attempt, string hash) => new()
        { ["sessionId"] = session, ["attemptId"] = attempt, ["protocol"] = 1, ["transcriptHash"] = hash };

    private async Task Issue(Case mode, CancellationToken ct)
    {
        var s = Paired();
        var self = AuthenticationService.Instance.PlayerId;
        var recipient = s.Players.Single(p => p.Id != self).Id;
        var mailbox = Mailbox(s.Id, recipient);
        var rendezvous = File.ReadAllText(mailbox + ".ready");
        if (!IsHex(rendezvous, 32)) throw new InvalidDataException();
        var attempt = RandomHex(16);
        var hash = RandomHex(32); // Synthetic binding for Stage A, not a transport transcript.
        var sw = Stopwatch.StartNew();
        var issued = BoardAdmissionStageAWire.ParseIssued(await CloudCodeService.Instance.CallModuleEndpointAsync(Module, "IssueBoardProof", Args(s.Id, attempt, hash)));
        ct.ThrowIfCancellationRequested();
        if (Paired() != s || AuthenticationService.Instance.PlayerId != self) throw new InvalidOperationException();
        if (File.ReadAllText(mailbox + ".ready") != rendezvous) throw new OperationCanceledException();
        var bytes = Encoding.ASCII.GetBytes((char)('0' + (int)mode) + attempt + hash + issued.recordId + issued.proof);
        var staged = mailbox + "." + RandomHex(16) + ".tmp";
        var destination = mailbox + "." + rendezvous + ".proof";
        try
        {
            File.WriteAllBytes(staged, Protect(bytes, false));
            File.Move(staged, destination);
            if (!File.Exists(mailbox + ".ready") || File.ReadAllText(mailbox + ".ready") != rendezvous)
                File.Delete(destination);
        }
        finally { File.Delete(staged); Array.Clear(bytes, 0, bytes.Length); }
        Report($"Emisión {mode}: OK ({sw.ElapsedMilliseconds} ms), entregada por buzón cifrado local.");
    }

    // Unity's Windows Mono does not implement NamedPipeServerStream.CurrentUserOnly.
    // DPAPI keeps the mailbox ciphertext scoped to the current Windows user.
    [StructLayout(LayoutKind.Sequential)] private struct Blob { public int Length; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptProtectData(ref Blob source, IntPtr description, IntPtr entropy, IntPtr reserved,
        IntPtr prompt, int flags, out Blob result);
    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref Blob source, IntPtr description, IntPtr entropy, IntPtr reserved,
        IntPtr prompt, int flags, out Blob result);
    [DllImport("kernel32.dll")] private static extern IntPtr LocalFree(IntPtr memory);

    private static byte[] Protect(byte[] bytes, bool decrypt)
    {
        var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var input = new Blob { Length = bytes.Length, Data = handle.AddrOfPinnedObject() };
            var zero = IntPtr.Zero;
            bool ok = decrypt ? CryptUnprotectData(ref input, zero, zero, zero, zero, 1, out var output)
                : CryptProtectData(ref input, zero, zero, zero, zero, 1, out output); // UI forbidden; CurrentUser scope.
            if (!ok) throw new CryptographicException();
            try
            {
                var result = new byte[output.Length];
                Marshal.Copy(output.Data, result, 0, result.Length);
                return result;
            }
            finally
            {
                if (decrypt) Marshal.Copy(new byte[output.Length], 0, output.Data, output.Length);
                LocalFree(output.Data);
            }
        }
        finally { handle.Free(); }
    }

    private async Task Receive(CancellationToken ct)
    {
        var s = Paired();
        var self = AuthenticationService.Instance.PlayerId;
        var issuer = s.Players.Single(p => p.Id != self).Id;
        int expectedSeat = s.Host == issuer ? 1 : 2;
        var mailbox = Mailbox(s.Id, self);
        var rendezvous = RandomHex(16);
        var ready = mailbox + ".ready";
        var payload = mailbox + "." + rendezvous + ".proof";
        using (var marker = new FileStream(ready, FileMode.CreateNew))
        {
            var markerBytes = Encoding.ASCII.GetBytes(rendezvous);
            marker.Write(markerBytes, 0, markerBytes.Length);
        }
        string text;
        try
        {
            Report("Esperando emisor local…");
            while (!File.Exists(payload)) await Task.Delay(150, ct);
            if (new FileInfo(payload).Length > 4096) throw new InvalidDataException();
            var clear = Protect(File.ReadAllBytes(payload), true);
            try { text = Encoding.ASCII.GetString(clear); }
            finally { Array.Clear(clear, 0, clear.Length); }
        }
        finally { File.Delete(ready); File.Delete(payload); }
        if (text.Length != 201 || text[0] < '0' || text[0] > '2' || !IsHex(text.Substring(1), 200)) throw new InvalidDataException();
        var mode = (Case)(text[0] - '0');
        var record = text.Substring(97, 40);
        var args = Args(s.Id, text.Substring(1, 32), text.Substring(33, 64));
        args["recordId"] = record;
        args["proof"] = text.Substring(137, 64);

        async Task<int> Redeem()
        {
            ct.ThrowIfCancellationRequested();
            if (Paired() != s || AuthenticationService.Instance.PlayerId != self) throw new InvalidOperationException();
            try
            {
                var reply = BoardAdmissionStageAWire.ParseVerified(await CloudCodeService.Instance.CallModuleEndpointAsync(Module, "RedeemBoardProof", args));
                ct.ThrowIfCancellationRequested();
                return reply.playerId == issuer && reply.seat == expectedSeat ? 1 : -1;
            }
            catch (CloudCodeException e) when (e.Reason == CloudCodeExceptionReason.ScriptError) { return 0; }
        }

        if (mode == Case.Expiration)
        {
            Report("Expiración: esperando 47 s…");
            await Task.Delay(47000, ct);
            Report(await Redeem() == 0 ? "Expiración: rechazo de script observado." : "Expiración: FALLO, respondió con éxito.");
            return;
        }
        var sw = Stopwatch.StartNew();
        if (mode == Case.Normal)
        {
            Report(await Redeem() == 1 ? $"Canje correcto, asiento {expectedSeat} ({sw.ElapsedMilliseconds} ms)." : "Canje: FALLO/inconcluso.");
            return;
        }
        var pair = await Task.WhenAll(Redeem(), Redeem());
        bool one = pair.Count(x => x == 1) == 1 && pair.Count(x => x == 0) == 1;
        Report(one ? $"Carrera: 1 éxito (asiento {expectedSeat}), 1 rechazo ({sw.ElapsedMilliseconds} ms)." : "Carrera: FALLO/inconcluso.");
        if (one) Report(await Redeem() == 0 ? "Repetición: rechazo observado." : "Repetición: FALLO, respondió con éxito.");
        await CheckPrivate(record, ct);
    }

    private static bool IsHex(string value, int size) => value?.Length == size && Regex.IsMatch(value, "\\A[0-9a-f]+\\z");

    private async Task CheckPrivate(string record, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!Available || !Guid.TryParse(Application.cloudProjectId, out var project)) throw new InvalidOperationException();
        using var request = UnityWebRequest.Get($"https://cloud-save.services.api.unity.com/v1/data/projects/{project:D}/custom/cw-boardproof-v1/private/items?keys={record}");
        request.redirectLimit = 0;
        request.timeout = 8;
        request.SetRequestHeader("Authorization", "Bearer " + AuthenticationService.Instance.AccessToken);
        var op = request.SendWebRequest();
        while (!op.isDone) await Task.Delay(100, ct);
        Report(request.responseCode is 401 or 403 ? $"Private directo: denegado ({request.responseCode})." :
            $"Private directo: FALLO/inconcluso (HTTP {request.responseCode}).");
    }

    private async Task CheckOutsider(CancellationToken ct)
    {
        var id = publicLobbyId.Trim();
        if (!Regex.IsMatch(id, "\\A[A-Za-z0-9_-]{1,64}\\z") || CurrentSession() != null) throw new InvalidOperationException();
        var lobby = await LobbyService.Instance.GetLobbyAsync(id);
        ct.ThrowIfCancellationRequested();
        if (lobby.IsPrivate || lobby.Players.Count != 2 || lobby.Players.Any(p => p.Id == AuthenticationService.Instance.PlayerId))
            throw new InvalidOperationException();
        try
        {
            _ = await CloudCodeService.Instance.CallModuleEndpointAsync(Module, "IssueBoardProof", Args(id, RandomHex(16), RandomHex(32)));
            Report("No miembro: FALLO, el módulo respondió con éxito.");
        }
        catch (CloudCodeException e) when (e.Reason == CloudCodeExceptionReason.ScriptError)
        { Report("No miembro: lobby público legible, emisión rechazada por el script."); }
    }

    private async Task CheckProfile(CancellationToken ct)
    {
        var profile = await CloudCodeService.Instance.CallEndpointAsync<ProfileReply>(PlayerProfileReader.Endpoint);
        ct.ThrowIfCancellationRequested();
        Report(profile?.status == "loaded" && profile.profile?.schemaVersion == 1 && profile.profile.level > 0 &&
            profile.profile.inventory != null && profile.profile.savedDecks != null ?
            "GetOrCreateProfile: perfil Protected existente cargado (v1)." : "GetOrCreateProfile: resultado no esperado.");
    }
}
#endif
