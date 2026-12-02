using System;
using System.Diagnostics;
using System.Text;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using Unity.Services.Relay;
using UnityEngine;
using Debug = UnityEngine.Debug;

public sealed partial class PvpOnlineSessionController
{
    private string publicDiagnosticStage;

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    private void TracePublicStage(string stage, string message)
    {
        if (!PublicMode) return;
        publicDiagnosticStage = stage;
        TracePublic(stage, message);
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    private void TracePublic(string stage, string message)
    {
        // PublicMode is driven by the development-only authentication harness.
        if (!PublicMode) return;
        Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, this, "[CardWars Public PvP][{0}] {1}", stage, message);
    }

    [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
    private void TracePublicFailure(Exception error, string stage = null)
    {
        if (!PublicMode) return;
        string details = FormatPublicFailure(error, out bool fallbackFrame, out bool networkFrame);
        if (fallbackFrame) TracePublic("public-create-fallback", "SDK CreateAsync appears in the failure stack");
        if (networkFrame) TracePublic("relay-ngo", "SDK network setup appears in the failure stack");
        TracePublic(stage ?? publicDiagnosticStage ?? "operation", details);
    }

    private static string FormatPublicFailure(Exception error, out bool fallbackFrame, out bool networkFrame)
    {
        fallbackFrame = networkFrame = false;
        var result = new StringBuilder();
        for (int depth = 0; error != null && depth < 8; depth++, error = error.InnerException)
        {
            string code = error switch
            {
                SessionException sessionError => $"{sessionError.Error} ({(int)sessionError.Error})",
                LobbyServiceException lobby => $"{lobby.Reason} ({lobby.ErrorCode})",
                RelayServiceException relay => $"{relay.Reason} ({relay.ErrorCode})",
                RequestFailedException request => request.ErrorCode.ToString(),
                _ => "unavailable"
            };
            result.Append(depth == 0 ? "exception=" : "\ninner exception=").Append(error.GetType().FullName)
                .Append("; code=").Append(code).Append("; message=").Append(RedactPublicMessage(error.Message));
            var frames = new StackTrace(error, false).GetFrames();
            result.Append("\nstack (method names only):");
            if (frames == null || frames.Length == 0) result.Append(" unavailable");
            if (frames == null) continue;
            foreach (var frame in frames)
            {
                var method = frame.GetMethod();
                if (method == null) continue;
                string type = method.DeclaringType?.FullName ?? "<unknown type>";
                // Never append paths, argument values, HTTP payloads or exception.ToString().
                result.Append("\n  at ").Append(type).Append('.').Append(method.Name);
                fallbackFrame |= type.StartsWith("Unity.Services.Multiplayer.SessionManager+<CreateAsync>", StringComparison.Ordinal) ||
                    (type == "Unity.Services.Multiplayer.SessionManager" && method.Name == "CreateAsync");
                networkFrame |= type.StartsWith("Unity.Services.Multiplayer.NetworkModule", StringComparison.Ordinal) ||
                    type.StartsWith("Unity.Services.Multiplayer.RelayHandler", StringComparison.Ordinal) ||
                    type.StartsWith("Unity.Services.Multiplayer.GameObjectsNetcodeNetworkHandler", StringComparison.Ordinal);
            }
        }
        return result.ToString();
    }

    private static string RedactPublicMessage(string message)
    {
        // SDK messages may contain arbitrary service response text. Keep only known static messages/prefixes.
        if (string.IsNullOrEmpty(message)) return "<empty>";
        if (message == "Invalid FilterField" || message == "Invalid FilterOperation" ||
            message == "Starting network failed." || message == "Joining network failed." ||
            message == "A task was canceled." || message == "The operation was canceled.") return message;
        const string modulePrefix = "Failed to initialize session modules:";
        if (message.StartsWith(modulePrefix, StringComparison.Ordinal)) return modulePrefix + " <redacted>";
        return "<redacted: unrecognized message>";
    }
}
