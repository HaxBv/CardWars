using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Core.Environments;

namespace CardWars.Authentication
{
    public sealed class UnityPlayerAuthBackend : IPlayerAuthBackend
    {
        private static string selectedProfile;
        private static Task initialization;
        private static IAuthenticationService Active => initialization?.IsCompletedSuccessfully == true &&
            UnityServices.State == ServicesInitializationState.Initialized ? AuthenticationService.Instance : null;

        public static string SelectedProfile => selectedProfile;
        public bool Authorized => Active?.IsAuthorized == true;
        public bool Expired => Active?.IsExpired == true;
        public bool HasCachedSession => Active?.SessionTokenExists == true;
        public string PlayerId => Active?.PlayerId;

        public async Task InitializeAsync(string environment, string profile)
        {
            if (environment != PlayerAuthentication.Development) throw new InvalidOperationException();
            if (initialization == null)
            {
                if (UnityServices.State != ServicesInitializationState.Uninitialized) throw new InvalidOperationException();
                selectedProfile = profile;
                initialization = UnityServices.InitializeAsync(new InitializationOptions().SetEnvironmentName(environment).SetProfile(profile));
            }
            if (selectedProfile != profile) throw new InvalidOperationException();
            try { await initialization; }
            catch
            {
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                {
                    initialization = null;
                    selectedProfile = null;
                }
                throw;
            }
            if (Active?.Profile != profile) throw new InvalidOperationException();
        }

        public Task AnonymousAsync(bool allowNewAccount) => Active.SignInAnonymouslyAsync(new SignInOptions { CreateAccount = allowNewAccount });
        public Task LoginAsync(string username, string password) => Active.SignInWithUsernamePasswordAsync(username, password);
        public Task RegisterAsync(string username, string password) => Active.SignUpWithUsernamePasswordAsync(username, password);
        public Task LinkAsync(string username, string password) => Active.AddUsernamePasswordAsync(username, password);
        public void SignOut() => Active.SignOut(false);
        public void ForgetCache() => Active.ClearSessionToken();

        public async Task<AccountKind> ReadKindAsync()
        {
            var info = await Active.GetPlayerInfoAsync();
            if (info == null || info.Id != Active.PlayerId) return AccountKind.Unknown;
            if (!string.IsNullOrEmpty(info.Username)) return AccountKind.Registered;
            return info.Identities.Count == 0 ? AccountKind.Guest : AccountKind.OtherLinked;
        }

        public string DescribeError(Exception error, AuthAction action)
        {
            if (error is InvalidOperationException)
                return "Authentication profile is already fixed or services were initialized elsewhere. Restart Play Mode to choose a profile.";
            if (error is RequestFailedException failure)
            {
                int code = failure.ErrorCode;
                if (code == AuthenticationErrorCodes.AccountAlreadyLinked)
                    return "Username or identity already in use. No account was replaced.";
                if (code == AuthenticationErrorCodes.InvalidSessionToken || code == AuthenticationErrorCodes.ClientNoActiveSession)
                    return "Cached session is unavailable or expired. No new account was created by Resume.";
                if (code == CommonErrorCodes.InvalidToken || (action == AuthAction.Login && code == CommonErrorCodes.NotFound))
                    return "Sign-in failed. Check the username and password.";
                if (code == CommonErrorCodes.TransportError || code == CommonErrorCodes.Timeout || code == CommonErrorCodes.ServiceUnavailable)
                    return "Authentication service unreachable. Check the connection and retry.";
                if (code == CommonErrorCodes.Forbidden)
                    return "Request forbidden. Check access and the Username & Password provider in Dashboard.";
                return $"Authentication request failed (code {code}). Check the details and retry.";
            }
            return "Authentication could not complete. Check the configuration and retry.";
        }
    }
}
