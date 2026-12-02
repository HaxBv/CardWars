#if UNITY_EDITOR_WIN
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

internal static class BoardAdmissionStageAWire
{
    // The SDK string overload unwraps module JSON text before we bind typed fields.
    internal static (string recordId, string proof) ParseIssued(string json)
    {
        var value = JObject.Parse(json);
        var id = ReadString(value, "recordId");
        var proof = ReadString(value, "proof");
        if (!IsHex(id, 40) || !IsHex(proof, 64) || value["expiresAt"]?.Type != JTokenType.Integer)
            throw new InvalidDataException();
        return (id, proof);
    }

    internal static (string playerId, int seat) ParseVerified(string json)
    {
        var value = JObject.Parse(json);
        var id = ReadString(value, "playerId");
        var seat = value["seat"]?.Type == JTokenType.Integer ? (int)value["seat"] : 0;
        if (string.IsNullOrWhiteSpace(id) || (seat != 1 && seat != 2)) throw new InvalidDataException();
        return (id, seat);
    }

    private static string ReadString(JObject value, string key) =>
        value[key]?.Type == JTokenType.String ? (string)value[key] : null;

    private static bool IsHex(string value, int size) =>
        value?.Length == size && Regex.IsMatch(value, "\\A[0-9a-f]+\\z");
}
#endif
