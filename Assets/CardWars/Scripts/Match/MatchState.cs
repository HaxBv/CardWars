using System;
using System.Collections.Generic;
using System.Linq;

namespace CardWars.Match
{
    public enum MatchSide { Ally, Enemy }
    public enum MatchCardKind { Troop, Spell, Domain }
    public enum MatchPhase { Transition, TroopPreparation, SpellAndDomainPreparation, Combat, Finished }

    public sealed class MatchCard
    {
        public string InstanceId { get; }
        public int GlobalCardId { get; }
        public string OwnerActorId { get; }
        public MatchCardKind Kind { get; }

        public MatchCard(string instanceId, int globalCardId, string ownerActorId, MatchCardKind kind)
        {
            if (string.IsNullOrWhiteSpace(instanceId) || string.IsNullOrWhiteSpace(ownerActorId))
                throw new ArgumentException("Card instance and owner IDs are required.");
            if (!Enum.IsDefined(typeof(MatchCardKind), kind))
                throw new ArgumentOutOfRangeException(nameof(kind));

            InstanceId = instanceId;
            GlobalCardId = globalCardId;
            OwnerActorId = ownerActorId;
            Kind = kind;
        }
    }

    public sealed class MatchPlayer
    {
        public string ActorId { get; }
        public MatchSide Side { get; }
        public IReadOnlyList<MatchCard> Deck { get; }
        public IReadOnlyList<MatchCard> Hand { get; }
        public IReadOnlyList<MatchCard> Played { get; }

        public MatchPlayer(string actorId, MatchSide side, IEnumerable<MatchCard> deck,
            IEnumerable<MatchCard> hand, IEnumerable<MatchCard> played = null)
        {
            if (string.IsNullOrWhiteSpace(actorId))
                throw new ArgumentException("An actor ID is required.", nameof(actorId));
            if (!Enum.IsDefined(typeof(MatchSide), side))
                throw new ArgumentOutOfRangeException(nameof(side));

            ActorId = actorId;
            Side = side;
            Deck = CopyZone(deck);
            Hand = CopyZone(hand);
            Played = CopyZone(played ?? Array.Empty<MatchCard>());
        }

        private IReadOnlyList<MatchCard> CopyZone(IEnumerable<MatchCard> cards)
        {
            if (cards == null)
                throw new ArgumentNullException(nameof(cards));
            var copy = cards.ToArray();
            if (copy.Any(card => card == null || card.OwnerActorId != ActorId))
                throw new ArgumentException("Every card in a player zone must belong to that player.", nameof(cards));
            return Array.AsReadOnly(copy);
        }

        internal IEnumerable<MatchCard> AllCards => Deck.Concat(Hand).Concat(Played);

        internal MatchPlayer Play(MatchCard card) => new MatchPlayer(ActorId, Side, Deck,
            Hand.Where(entry => entry.InstanceId != card.InstanceId), Played.Append(card));

        internal MatchPlayer Draw(int count, int limit)
        {
            int drawn = Math.Min(count, Math.Min(Deck.Count, Math.Max(0, limit - Hand.Count)));
            return drawn == 0 ? this : new MatchPlayer(ActorId, Side, Deck.Skip(drawn),
                Hand.Concat(Deck.Take(drawn)), Played);
        }
    }

    public sealed class MatchChoice
    {
        public string RequestId { get; }
        public string OwnerActorId { get; }
        public IReadOnlyList<string> OptionIds { get; }

        public MatchChoice(string requestId, string ownerActorId, IEnumerable<string> optionIds)
        {
            if (string.IsNullOrWhiteSpace(requestId) || string.IsNullOrWhiteSpace(ownerActorId))
                throw new ArgumentException("Choice request and owner IDs are required.");
            var copy = (optionIds ?? throw new ArgumentNullException(nameof(optionIds))).ToArray();
            if (copy.Length == 0 || copy.Any(string.IsNullOrWhiteSpace) ||
                new HashSet<string>(copy, StringComparer.Ordinal).Count != copy.Length)
                throw new ArgumentException("A choice needs distinct, non-empty option IDs.", nameof(optionIds));

            RequestId = requestId;
            OwnerActorId = ownerActorId;
            OptionIds = Array.AsReadOnly(copy);
        }
    }

    public sealed class MatchTurn
    {
        public MatchPhase Phase { get; }
        public string ActiveActorId { get; }
        public MatchChoice PendingChoice { get; }

        public MatchTurn(MatchPhase phase, string activeActorId = null, MatchChoice pendingChoice = null)
        {
            Phase = phase;
            ActiveActorId = activeActorId;
            PendingChoice = pendingChoice;
        }

        internal bool IsValidFor(MatchPlayer first, MatchPlayer second)
        {
            bool preparation = Phase == MatchPhase.TroopPreparation || Phase == MatchPhase.SpellAndDomainPreparation;
            return Enum.IsDefined(typeof(MatchPhase), Phase)
                && (preparation ? IsParticipant(ActiveActorId) : ActiveActorId == null)
                && (PendingChoice == null || (Phase != MatchPhase.Finished && IsParticipant(PendingChoice.OwnerActorId)));

            bool IsParticipant(string actorId) => actorId == first.ActorId || actorId == second.ActorId;
        }
    }

    // Trusted snapshot; never send it directly to either player.
    public sealed class MatchState
    {
        public string MatchId { get; }
        public long Revision { get; }
        public MatchPlayer First { get; }
        public MatchPlayer Second { get; }
        public MatchTurn Turn { get; }
        public MatchPeriodId? LastEndedPeriod { get; }

        public MatchState(string matchId, MatchPlayer first, MatchPlayer second, MatchTurn turn, long revision = 0)
            : this(matchId, first, second, turn, revision, null) { }

        private MatchState(string matchId, MatchPlayer first, MatchPlayer second, MatchTurn turn,
            long revision, MatchPeriodId? lastEndedPeriod)
        {
            if (string.IsNullOrWhiteSpace(matchId))
                throw new ArgumentException("A match ID is required.", nameof(matchId));
            if (revision < 0)
                throw new ArgumentOutOfRangeException(nameof(revision));
            First = first ?? throw new ArgumentNullException(nameof(first));
            Second = second ?? throw new ArgumentNullException(nameof(second));
            if (first.ActorId == second.ActorId || first.Side == second.Side)
                throw new ArgumentException("The two players must have distinct actor IDs and sides.");
            Turn = turn ?? throw new ArgumentNullException(nameof(turn));
            if (!turn.IsValidFor(first, second))
                throw new ArgumentException("Invalid phase, active actor or choice owner.", nameof(turn));
            var instanceIds = new HashSet<string>(StringComparer.Ordinal);
            if (first.AllCards.Concat(second.AllCards).Any(card => !instanceIds.Add(card.InstanceId)))
                throw new ArgumentException("Card instance IDs must be unique within the match.");

            MatchId = matchId;
            Revision = revision;
            LastEndedPeriod = lastEndedPeriod;
        }

        public MatchPlayer FindPlayer(string actorId) => actorId == First.ActorId ? First :
            actorId == Second.ActorId ? Second : null;

        internal MatchState Advance(MatchPlayer actor, MatchCard card, MatchTurn nextTurn)
        {
            var updated = card == null ? actor : actor.Play(card);
            return new MatchState(MatchId, actor == First ? updated : First,
                actor == Second ? updated : Second, nextTurn, Revision + 1, LastEndedPeriod);
        }

        internal MatchState EndPeriod(MatchPeriodId period, int handLimit) => new MatchState(MatchId,
            First.Draw(1, handLimit), Second.Draw(1, handLimit), Turn, Revision + 1, period);
    }
}
