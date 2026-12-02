namespace CardWars.Match
{
    public enum MatchActionKind { DeployTroop, Pass, Choose }

    public sealed class MatchAction
    {
        public MatchActionKind Kind { get; }
        public string CardInstanceId { get; }
        public int LaneId { get; }
        public int Slot { get; }
        public string RequestId { get; }
        public string OptionId { get; }

        private MatchAction(MatchActionKind kind, string cardInstanceId = null, int laneId = 0, int slot = 0,
            string requestId = null, string optionId = null)
        {
            Kind = kind;
            CardInstanceId = cardInstanceId;
            LaneId = laneId;
            Slot = slot;
            RequestId = requestId;
            OptionId = optionId;
        }

        // Lane/slot are interpreted on the trusted actor's side, never a side from the command.
        public static MatchAction DeployTroop(string cardInstanceId, int laneId, int slot) =>
            new MatchAction(MatchActionKind.DeployTroop, cardInstanceId, laneId, slot);

        public static MatchAction Pass() => new MatchAction(MatchActionKind.Pass);

        public static MatchAction Choose(string requestId, string optionId) =>
            new MatchAction(MatchActionKind.Choose, requestId: requestId, optionId: optionId);

        internal bool SameAs(MatchAction other) => Kind == other.Kind && CardInstanceId == other.CardInstanceId
            && LaneId == other.LaneId && Slot == other.Slot && RequestId == other.RequestId && OptionId == other.OptionId;
    }

    public sealed class MatchCommand
    {
        public string MatchId { get; }
        public long ExpectedRevision { get; }
        public string IdempotencyKey { get; }
        public MatchAction Action { get; }

        public MatchCommand(string matchId, long expectedRevision, string idempotencyKey, MatchAction action)
        {
            MatchId = matchId;
            ExpectedRevision = expectedRevision;
            IdempotencyKey = idempotencyKey;
            Action = action;
        }
    }

    public enum MatchRejection
    {
        None, InvalidCommand, WrongMatch, UnknownActor, KeyReuse, StaleRevision, Finished,
        WrongPhase, WrongActor, ChoicePending, InvalidChoice, CardNotOwnedInHand, NotTroop,
        InvalidPlacement, RuleUnavailableOrRejected, InvalidTransition
    }

    public sealed class MatchCommandResult
    {
        public bool Accepted => Rejection == MatchRejection.None;
        public MatchRejection Rejection { get; }
        public long Revision { get; }

        internal MatchCommandResult(MatchRejection rejection, long revision)
        {
            Rejection = rejection;
            Revision = revision;
        }
    }
}
