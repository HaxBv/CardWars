using System;
using System.Threading.Tasks;

namespace CardWars.Profile
{
    [Serializable]
    public sealed class ProfileDocument
    {
        public int schemaVersion, level, xp, coins, essence, trophies, wins, losses, matches, unopenedUniversalPacks;
        public string displayName;
        public int[] discoveredSecrets;
        public OwnedCard[] inventory;
        public SavedDeck[] savedDecks;
    }

    [Serializable]
    public sealed class OwnedCard { public int cardId, count; }

    [Serializable]
    public sealed class SavedDeck { public string id, name; public int[] cardIds; }

    [Serializable]
    public sealed class ProfileReply { public string status; public ProfileDocument profile; }

    public sealed class PlayerProfileReader
    {
        public const string Endpoint = "GetOrCreateProfile";
        private readonly Func<(string PlayerId, long Revision)> session;
        private readonly Func<Task<ProfileReply>> request;
        private (string PlayerId, long Revision) observed;
        private long generation;
        private ProfileDocument profile;

        public bool Busy { get; private set; }
        public string Status { get; private set; } = "Sign in to load your profile.";
        public ProfileDocument Profile { get { Observe(); return profile; } }

        public PlayerProfileReader(Func<(string, long)> session, Func<Task<ProfileReply>> request)
        {
            this.session = session ?? throw new ArgumentNullException(nameof(session));
            this.request = request ?? throw new ArgumentNullException(nameof(request));
        }

        public void Observe()
        {
            var next = session();
            if (next == observed) return;
            observed = next;
            Clear();
        }

        public void Clear()
        {
            generation++;
            profile = null;
            Busy = false;
            Status = observed.PlayerId == null ? "Sign in to load your profile." : "Profile not loaded.";
        }

        public async Task<bool> ReloadAsync()
        {
            Observe();
            if (Busy || string.IsNullOrEmpty(observed.PlayerId)) return false;
            long attempt = ++generation;
            Busy = true;
            Status = "Loading profile…";
            try
            {
                var reply = await request();
                Observe();
                if (attempt != generation) return false;
                if (reply != null && (reply.status == "loaded" || reply.status == "created") &&
                    reply.profile?.schemaVersion == 1 && reply.profile.level > 0 && reply.profile.inventory != null &&
                    reply.profile.savedDecks != null && reply.profile.savedDecks.Length <= 10)
                {
                    profile = reply.profile;
                    Status = reply.status == "created" ? "Profile created." : "Protected profile loaded.";
                    return true;
                }
                profile = null;
                Status = reply?.status switch
                {
                    "initialization_blocked" => "New profile blocked: starter approval and safe initialization required.",
                    "unsupported_schema" => "Profile schema is not supported.",
                    _ => reply?.profile?.schemaVersion > 1 ? "Profile schema is not supported." : "Invalid profile response."
                };
                return false;
            }
            catch (Exception)
            {
                Observe();
                if (attempt == generation) Status = "Profile service unavailable. Check deployment and retry.";
                return false;
            }
            finally { if (attempt == generation) Busy = false; }
        }
    }
}
