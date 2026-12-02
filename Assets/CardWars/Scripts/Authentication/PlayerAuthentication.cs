using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CardWars.Authentication
{
    public enum AccountKind { Unknown, Guest, Registered, OtherLinked }
    public enum AuthAction { Guest, Resume, Login, Register, Link, SignOut, ForgetCache, RefreshIdentity }

    public interface IPlayerAuthBackend
    {
        bool Authorized { get; }
        bool Expired { get; }
        bool HasCachedSession { get; }
        string PlayerId { get; }
        Task InitializeAsync(string environment, string profile);
        Task AnonymousAsync(bool allowNewAccount);
        Task LoginAsync(string username, string password);
        Task RegisterAsync(string username, string password);
        Task LinkAsync(string username, string password);
        Task<AccountKind> ReadKindAsync();
        void SignOut();
        void ForgetCache();
        string DescribeError(Exception error, AuthAction action);
    }

    public sealed class PlayerAuthentication
    {
        public const string Development = "development";
        private readonly IPlayerAuthBackend backend;
        private string verifiedId;
        private AccountKind verifiedKind;

        public bool Busy { get; private set; }
        public long SessionRevision { get; private set; }
        public bool Authorized => backend.Authorized;
        public bool Expired => backend.Expired;
        public bool HasCachedSession => backend.HasCachedSession;
        public AccountKind Kind => Authorized && backend.PlayerId == verifiedId ? verifiedKind : AccountKind.Unknown;
        // Trusted integration callers only. UI renders Fingerprint, not this property.
        public string PlayerId => Authorized ? backend.PlayerId : null;
        public string Fingerprint => PlayerId == verifiedId ? fingerprint : "—";
        private string fingerprint = "—";
        public string Status { get; private set; } = "Choose a development profile and an action.";

        public PlayerAuthentication(IPlayerAuthBackend backend) => this.backend = backend ?? throw new ArgumentNullException(nameof(backend));

        public async Task<bool> ExecuteAsync(AuthAction action, string environment, string profile,
            string username = null, string password = null, string confirmation = null, bool confirmCacheLoss = false)
        {
            if (Busy) return false;
            if (environment != Development) return Reject("This prototype only uses the development environment.");
            if (profile == null || !Regex.IsMatch(profile, @"\A[A-Za-z0-9_-]{1,30}\z"))
                return Reject("Invalid development profile (1–30 letters, digits, dashes or underscores).");
            if (action == AuthAction.Login || action == AuthAction.Register || action == AuthAction.Link)
            {
                if (username == null || !Regex.IsMatch(username, @"\A[A-Za-z0-9.\-@_]{3,20}\z"))
                    return Reject("Username: 3–20 letters, digits or . - @ _.");
                if (!ValidPassword(password))
                    return Reject("Password: 8–30 characters, with uppercase, lowercase, a digit and a symbol.");
                if (action != AuthAction.Login && password != confirmation)
                    return Reject("Password confirmation does not match.");
            }

            Busy = true;
            Status = "Working…";
            try
            {
                await backend.InitializeAsync(environment, profile);
                switch (action)
                {
                    case AuthAction.Guest:
                    case AuthAction.Resume:
                    case AuthAction.Login:
                    case AuthAction.Register:
                        if (Authorized) return Reject("Sign out before entering another account.");
                        if (Expired) return Reject("Sign out to preserve the cached session, then resume explicitly.");
                        if (action == AuthAction.Guest && HasCachedSession)
                            return Reject("This profile has a saved session. Use Resume to recover it.");
                        if (action == AuthAction.Resume && !HasCachedSession)
                            return Reject("No cached session exists in this profile.");
                        if ((action == AuthAction.Login || action == AuthAction.Register) && HasCachedSession && !confirmCacheLoss)
                            return Reject("Resume or explicitly confirm replacing this profile's cached session.");
                        if (action == AuthAction.Login) await backend.LoginAsync(username, password);
                        else if (action == AuthAction.Register) await backend.RegisterAsync(username, password);
                        else await backend.AnonymousAsync(action == AuthAction.Guest);
                        SessionRevision++;
                        return await ReadIdentityAsync("Signed in.");
                    case AuthAction.Link:
                        if (Kind != AccountKind.Guest) return Reject("Link requires a verified unlinked guest.");
                        string original = backend.PlayerId;
                        await backend.LinkAsync(username, password);
                        if (!Authorized || backend.PlayerId != original)
                        {
                            SessionRevision++;
                            backend.SignOut();
                            return Reject("Link identity could not be verified. Signed out for safety.");
                        }
                        verifiedKind = AccountKind.Registered;
                        Status = "Credentials linked. Player identity preserved.";
                        return true;
                    case AuthAction.SignOut:
                        if (!Authorized && !Expired) return Reject("Already signed out.");
                        SessionRevision++;
                        backend.SignOut();
                        Status = "Signed out. Cached session kept; resume is manual.";
                        return true;
                    case AuthAction.ForgetCache:
                        if (Authorized || Expired || !HasCachedSession || !confirmCacheLoss)
                            return Reject("Sign out and explicitly confirm clearing the saved session.");
                        backend.ForgetCache();
                        Status = "Cached session cleared.";
                        return true;
                    case AuthAction.RefreshIdentity:
                        return await ReadIdentityAsync("Account status refreshed.");
                    default:
                        return Reject("Unknown authentication action.");
                }
            }
            catch (Exception error) { return Reject(backend.DescribeError(error, action)); }
            finally { Busy = false; }
        }

        private async Task<bool> ReadIdentityAsync(string success)
        {
            string id = PlayerId;
            if (string.IsNullOrEmpty(id)) return Reject("No active player identity. Sign in or resume first.");
            verifiedId = id;
            verifiedKind = AccountKind.Unknown;
            using (var sha = SHA256.Create())
                fingerprint = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(id)), 0, 4).Replace("-", "");
            try { verifiedKind = await backend.ReadKindAsync(); }
            catch { return Reject("Signed in, but account type could not be verified. Retry account status."); }
            if (!Authorized || backend.PlayerId != id) return Reject("Session changed while verifying account status.");
            Status = success;
            return true;
        }

        private bool Reject(string message) { Status = message; return false; }

        public static bool ValidPassword(string value) => value != null && value.Length >= 8 && value.Length <= 30 &&
            value.Any(char.IsUpper) && value.Any(char.IsLower) && value.Any(char.IsDigit) &&
            value.Any(c => char.IsPunctuation(c) || char.IsSymbol(c));
    }
}
