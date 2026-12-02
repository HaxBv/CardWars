using System.Linq;
using CardWars.Profile;
using Unity.Services.CloudCode;
using UnityEngine;

public sealed class PlayerProfileTestPanel : MonoBehaviour
{
    [SerializeField] private PlayerAuthenticationTestPanel authenticationPanel;
    private PlayerProfileReader reader;

    private void Awake() => reader = new PlayerProfileReader(() =>
    {
        var auth = authenticationPanel != null ? authenticationPanel.Authentication : null;
        return (auth?.PlayerId, auth?.SessionRevision ?? 0);
    }, () => CloudCodeService.Instance.CallEndpointAsync<ProfileReply>(PlayerProfileReader.Endpoint));

    private void Update() => reader.Observe();
    private void OnDisable() => reader?.Clear();

    private void OnGUI()
    {
        var auth = authenticationPanel != null ? authenticationPanel.Authentication : null;
        var p = reader.Profile;
        GUILayout.BeginArea(new Rect(16, 480, 540, 285), GUI.skin.box);
        GUILayout.Label("PROTECTED PROFILE — DEVELOPMENT");
        GUILayout.Label($"Player: {auth?.Fingerprint ?? "—"}    {reader.Status}");
        GUI.enabled = auth?.Authorized == true && !auth.Busy && !reader.Busy;
        if (GUILayout.Button("Load / Reload profile")) _ = reader.ReloadAsync();
        GUI.enabled = true;
        if (p != null)
        {
            GUILayout.Label($"{p.displayName} · Schema {p.schemaVersion} · Level {p.level} · XP {p.xp}");
            GUILayout.Label($"Coins {p.coins} · Essence {p.essence} · Trophies {p.trophies}");
            GUILayout.Label($"Matches {p.matches} · Wins {p.wins} · Losses {p.losses}");
            GUILayout.Label($"Unopened Universal Packs: {p.unopenedUniversalPacks} · Discovered Secrets: {p.discoveredSecrets?.Length ?? 0}");
            GUILayout.Label($"Inventory: {p.inventory.Length} IDs, {p.inventory.Sum(card => (long)(card?.count ?? 0))} copies");
            GUILayout.Label($"Saved decks: {p.savedDecks.Length}/10 · Starter size: {p.savedDecks.FirstOrDefault(deck => deck?.id == "starter")?.cardIds?.Length ?? 0}");
        }
        GUILayout.EndArea();
    }
}
