using System;
using System.Collections.Generic;
using System.Globalization;

namespace CardWars.Match
{
    public enum MatchPeriod { Alba, Ocaso }

    public readonly struct MatchPeriodId
    {
        public int Round { get; }
        public MatchPeriod Period { get; }
        internal bool IsValid => Round > 0 && (Period == MatchPeriod.Alba || Period == MatchPeriod.Ocaso);
        internal long Sequence => (Round - 1L) * 2 + (Period == MatchPeriod.Alba ? 1 : 2);

        public MatchPeriodId(int round, MatchPeriod period)
        {
            Round = round;
            Period = period;
            if (!IsValid)
                throw new ArgumentOutOfRangeException(nameof(round), "Expected a positive round and Alba or Ocaso.");
        }
    }

    // Only the requesting player's cards are present; no seed, deck order or opposing identities.
    public sealed class MatchHandView
    {
        public string MatchId { get; }
        public long Revision { get; }
        public string ActorId { get; }
        public MatchSide Side { get; }
        public IReadOnlyList<MatchCard> Hand { get; }
        public int DeckCount { get; }
        public int OpponentHandCount { get; }
        public int OpponentDeckCount { get; }

        internal MatchHandView(MatchState state, MatchPlayer player, MatchPlayer opponent)
        {
            MatchId = state.MatchId;
            Revision = state.Revision;
            ActorId = player.ActorId;
            Side = player.Side;
            Hand = player.Hand;
            DeckCount = player.Deck.Count;
            OpponentHandCount = opponent.Hand.Count;
            OpponentDeckCount = opponent.Deck.Count;
        }
    }

    public static class MatchDecks
    {
        public const int ShuffleVersion = 1;
        public const int OpeningCards = 4;

        public static MatchState Initialize(string matchId, string firstActor, MatchSide firstSide,
            IReadOnlyList<int> firstDeck, string secondActor, IReadOnlyList<int> secondDeck,
            IReadOnlyDictionary<int, MatchCardKind> catalog, ulong seed, int shuffleVersion = ShuffleVersion)
        {
            if (shuffleVersion != ShuffleVersion)
                throw new ArgumentOutOfRangeException(nameof(shuffleVersion));
            if (catalog == null)
                throw new ArgumentNullException(nameof(catalog));

            var first = Create(firstActor, firstSide, firstDeck, catalog, "1:", seed ^ 0x243F6A8885A308D3UL);
            var second = Create(secondActor, firstSide == MatchSide.Ally ? MatchSide.Enemy : MatchSide.Ally,
                secondDeck, catalog, "2:", seed ^ 0x13198A2E03707344UL);
            return new MatchState(matchId, first, second, new MatchTurn(MatchPhase.Transition));
        }

        private static MatchPlayer Create(string actor, MatchSide side, IReadOnlyList<int> ids,
            IReadOnlyDictionary<int, MatchCardKind> catalog, string prefix, ulong seed)
        {
            if (ids == null)
                throw new ArgumentNullException(nameof(ids));
            var cards = new MatchCard[ids.Count];
            for (int i = 0; i < cards.Length; i++)
            {
                int id = ids[i];
                if (!catalog.TryGetValue(id, out var kind) || !Enum.IsDefined(typeof(MatchCardKind), kind))
                    throw new ArgumentException($"Unknown or unsupported global card ID {id}.", nameof(ids));
                cards[i] = new MatchCard(prefix + i.ToString(CultureInfo.InvariantCulture), id, actor, kind);
            }

            // Version 1: Fisher–Yates, SplitMix64, rejection sampling for unbiased index selection.
            for (int i = cards.Length - 1; i > 0; i--)
            {
                ulong bound = (ulong)i + 1;
                ulong threshold = unchecked(0UL - bound) % bound;
                ulong sample;
                do { sample = Next(ref seed); } while (sample < threshold);
                int j = (int)(sample % bound);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }

            return new MatchPlayer(actor, side, cards, Array.Empty<MatchCard>()).Draw(OpeningCards, OpeningCards);
        }

        private static ulong Next(ref ulong state)
        {
            unchecked
            {
                ulong value = state += 0x9E3779B97F4A7C15UL;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }
    }
}
