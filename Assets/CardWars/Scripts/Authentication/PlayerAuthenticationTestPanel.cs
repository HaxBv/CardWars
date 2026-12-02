using CardWars.Authentication;
using UnityEngine;

public sealed class PlayerAuthenticationTestPanel : MonoBehaviour
{
    [SerializeField] private string environment = PlayerAuthentication.Development;
    private int seat;
    private string username = "", password = "", confirmation = "";
    private bool consent;
    private PlayerAuthentication auth;
    public PlayerAuthentication Authentication => auth;
    public System.Func<bool> CanSignOut { get; set; }

    private void Awake() => auth = new PlayerAuthentication(new UnityPlayerAuthBackend());
    private void OnDisable() { ClearFields(); consent = false; }

    private void ClearFields() => username = password = confirmation = "";

    private void Submit(AuthAction action)
    {
        if (action == AuthAction.SignOut && CanSignOut?.Invoke() == false) return;
        var pending = auth.ExecuteAsync(action, environment, seat == 0 ? "cw-auth-a" : "cw-auth-b",
            username, password, confirmation, consent);
        ClearFields();
        consent = false;
        _ = pending;
    }

    private void OnGUI()
    {
        if (auth == null) return;
        GUILayout.BeginArea(new Rect(16, 16, 540, 470), GUI.skin.box);
        GUILayout.Label("CARD WARS — DEVELOPMENT AUTHENTICATION TEST");
        GUILayout.Label("Environment: " + environment);
        GUILayout.Label(auth.Expired ? "Session expired. Sign out, then resume manually." : auth.Status);
        GUILayout.Label(auth.Authorized ? $"Account: {auth.Kind} · ID: {auth.Fingerprint}" : "Signed out");
        GUI.enabled = !auth.Busy && UnityPlayerAuthBackend.SelectedProfile == null;
        seat = GUILayout.SelectionGrid(seat, new[] { "Seat A", "Seat B" }, 2);
        GUI.enabled = !auth.Busy;
        bool signedOut = !auth.Authorized && !auth.Expired;
        GUILayout.BeginHorizontal();
        GUI.enabled = !auth.Busy && signedOut && !auth.HasCachedSession;
        if (GUILayout.Button("Continue as Guest")) Submit(AuthAction.Guest);
        GUI.enabled = !auth.Busy && signedOut;
        if (GUILayout.Button("Resume session")) Submit(AuthAction.Resume);
        GUILayout.EndHorizontal();
        GUI.enabled = !auth.Busy && (signedOut || auth.Kind == AccountKind.Guest);
        GUILayout.Label("Login username (not your public display name)");
        username = GUILayout.TextField(username, 20);
        GUILayout.Label("Password");
        password = GUILayout.PasswordField(password, '*', 30);
        GUILayout.Label("Confirm password (registration / linking)");
        confirmation = GUILayout.PasswordField(confirmation, '*', 30);
        if (signedOut)
        {
            if (auth.HasCachedSession)
                consent = GUILayout.Toggle(consent, "Confirm changing or clearing saved login. An unlinked guest may be lost.");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Sign In")) Submit(AuthAction.Login);
            if (GUILayout.Button("Register")) Submit(AuthAction.Register);
            GUILayout.EndHorizontal();
            GUI.enabled = !auth.Busy && auth.HasCachedSession && consent;
            if (GUILayout.Button("Clear cached session")) Submit(AuthAction.ForgetCache);
        }
        else if (auth.Kind == AccountKind.Guest && GUILayout.Button("Link Account")) Submit(AuthAction.Link);
        GUI.enabled = !auth.Busy && auth.Authorized && auth.Kind == AccountKind.Unknown;
        if (GUILayout.Button("Retry account status")) Submit(AuthAction.RefreshIdentity);
        GUI.enabled = !auth.Busy && (auth.Authorized || auth.Expired) && CanSignOut?.Invoke() != false;
        if (GUILayout.Button("Sign Out")) Submit(AuthAction.SignOut);
        GUI.enabled = true;
        GUILayout.EndArea();
    }
}
