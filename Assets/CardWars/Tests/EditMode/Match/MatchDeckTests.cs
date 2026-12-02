using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CardWars.Match.Tests
{
    public sealed class MatchDeckTests
    {
        private static readonly int[] Deck = { 10, 11, 12, 10, 11, 12, 10, 11, 12 };
        private static readonly IReadOnlyDictionary<int, MatchCardKind> Catalog = new Dictionary<int, MatchCardKind>
        {
            [10] = MatchCardKind.Troop, [11] = MatchCardKind.Spell, [12] = MatchCardKind.Domain
        };

        [Test]
        public void SameSeedReproducesIndependentDecksAndStableUniqueInstances()
        {
            var a = Initialize(Deck, Deck, 0);
            var b = Initialize(Deck, Deck, 0);
            Assert.That(Order(a.First), Is.EqualTo(Order(b.First)));
            Assert.That(Order(a.Second), Is.EqualTo(Order(b.Second)));
            Assert.That(Order(a.First), Is.Not.EqualTo(Order(Initialize(Deck, Deck, 1).First)));
            Assert.That(Order(a.Second), Is.EqualTo(Order(Initialize(Array.Empty<int>(), Deck, 0).Second)));
            Assert.That(Order(a.First).Concat(Order(a.Second)).Select(item => item.InstanceId).Distinct().Count(), Is.EqualTo(18));
            Assert.That(a.First.Hand.Count, Is.EqualTo(4));
            Assert.That(a.Second.Hand.Count, Is.EqualTo(4));
            Assert.That(a.First.Hand.Concat(a.First.Deck).All(card => card.OwnerActorId == "local"), Is.True);
            Assert.That(a.Second.Hand.Concat(a.Second.Deck).All(card => card.OwnerActorId == "other"), Is.True);
        }

        [Test]
        public void OpeningDrawHandlesShortAndEmptyDecksWithNoFatigue()
        {
            var match = new MatchCommandHandler(Initialize(new[] { 10, 11 }, Array.Empty<int>()));
            var before = match.State;
            Assert.That(before.First.Hand.Count, Is.EqualTo(2));
            Assert.That(before.Second.Hand, Is.Empty);
            Assert.That(match.TryEndPeriod(new MatchPeriodId(1, MatchPeriod.Alba)), Is.True);
            Assert.That(match.State.First, Is.SameAs(before.First));
            Assert.That(match.State.Second, Is.SameAs(before.Second));
            Assert.That(match.State.Turn, Is.SameAs(before.Turn));
            Assert.That(match.State.Revision, Is.EqualTo(1));
        }

        [Test]
        public void AlbaAndOcasoDrawOncePerSeatAndRejectDuplicatesAndGaps()
        {
            var original = Initialize(Deck, Deck);
            var match = new MatchCommandHandler(original);
            var alba = new MatchPeriodId(1, MatchPeriod.Alba);
            var ocaso = new MatchPeriodId(1, MatchPeriod.Ocaso);
            Assert.That(match.TryEndPeriod(ocaso), Is.False);
            Assert.That(match.TryEndPeriod(default), Is.False);
            Assert.That(match.State, Is.SameAs(original));
            Assert.That(match.TryEndPeriod(alba), Is.True);
            var afterAlba = match.State;
            Assert.That(match.TryEndPeriod(alba), Is.False);
            Assert.That(match.State, Is.SameAs(afterAlba));
            Assert.That(afterAlba.First.Hand.Last(), Is.SameAs(original.First.Deck[0]));
            Assert.That(afterAlba.Second.Hand.Last(), Is.SameAs(original.Second.Deck[0]));
            Assert.That(match.TryEndPeriod(ocaso), Is.True);
            Assert.That(match.TryEndPeriod(ocaso), Is.False);
            Assert.That(match.TryEndPeriod(alba), Is.False);
            Assert.That(match.State.First.Hand.Count, Is.EqualTo(6));
            Assert.That(match.State.Second.Hand.Count, Is.EqualTo(6));
            Assert.That(original.First.Hand.Count, Is.EqualTo(4));
            Assert.That(original.Second.Deck.Count, Is.EqualTo(5));
            Assert.That(match.State.LastEndedPeriod, Is.EqualTo(ocaso));
            Assert.That(match.State.Revision, Is.EqualTo(2));
        }

        [Test]
        public void FullHandRetainsItsNextCardWhileOtherSeatCanDraw()
        {
            var initial = Initialize(Deck, Deck);
            var reduced = new MatchPlayer("other", initial.Second.Side, initial.Second.Deck, initial.Second.Hand.Take(3));
            var snapshot = new MatchState(initial.MatchId, initial.First, reduced, initial.Turn);
            var match = new MatchCommandHandler(snapshot, ordinaryHandLimit: 4);
            Assert.That(match.TryEndPeriod(new MatchPeriodId(1, MatchPeriod.Alba)), Is.True);
            Assert.That(match.State.First, Is.SameAs(snapshot.First));
            Assert.That(match.State.Second.Hand.Count, Is.EqualTo(4));
            Assert.That(match.State.Second.Deck.Count, Is.EqualTo(4));
            var after = match.State;
            Assert.That(match.TryEndPeriod(new MatchPeriodId(1, MatchPeriod.Ocaso)), Is.True);
            Assert.That(match.State.First, Is.SameAs(after.First));
            Assert.That(match.State.Second, Is.SameAs(after.Second));
            Assert.That(match.State.Revision, Is.EqualTo(2));
        }

        [TestCase(MatchSide.Ally)]
        [TestCase(MatchSide.Enemy)]
        public void ViewExposesOnlyOwnCardsAndOpponentCounts(MatchSide localSide)
        {
            var match = new MatchCommandHandler(Initialize(Deck, new[] { 11 }, side: localSide));
            var local = match.GetHandView("local");
            var other = match.GetHandView("other");
            Assert.That(match.GetHandView("stranger"), Is.Null);
            Assert.That(local.Side, Is.EqualTo(localSide));
            Assert.That(other.Side, Is.Not.EqualTo(local.Side));
            Assert.That(local.Hand.Select(card => card.OwnerActorId).Distinct(), Is.EqualTo(new[] { "local" }));
            Assert.That(other.Hand.Select(card => card.OwnerActorId).Distinct(), Is.EqualTo(new[] { "other" }));
            Assert.That(local.DeckCount, Is.EqualTo(5));
            Assert.That(local.OpponentHandCount, Is.EqualTo(1));
            Assert.That(other.OpponentDeckCount, Is.EqualTo(5));
            Assert.That(typeof(MatchHandView).GetProperties().Select(property => property.Name), Is.EquivalentTo(new[]
                { "MatchId", "Revision", "ActorId", "Side", "Hand", "DeckCount", "OpponentHandCount", "OpponentDeckCount" }));
            match.TryEndPeriod(new MatchPeriodId(1, MatchPeriod.Alba));
            Assert.That(local.Revision, Is.Zero);
            Assert.That(local.Hand.Count, Is.EqualTo(4));
            Assert.That(match.GetHandView("local").Revision, Is.EqualTo(1));
        }

        [Test]
        public void RejectsUnknownIdsUnsupportedKindsAndUnsupportedShuffleVersion()
        {
            Assert.Throws<ArgumentException>(() => Initialize(Deck, new[] { 999 }));
            Assert.Throws<ArgumentException>(() => MatchDecks.Initialize("m", "local", MatchSide.Ally,
                new[] { 99 }, "other", Deck, new Dictionary<int, MatchCardKind> { [99] = (MatchCardKind)99 }, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => MatchDecks.Initialize("m", "local", MatchSide.Ally,
                Deck, "other", Deck, Catalog, 1, shuffleVersion: -1));
        }

        [Test]
        public void PeriodAndCommandsShareRevisionAndReceiptLifetime()
        {
            var state = Initialize(Deck, Deck);
            var match = new MatchCommandHandler(new MatchState(state.MatchId, state.First, state.Second,
                new MatchTurn(MatchPhase.TroopPreparation, "local")), new PassFixture());
            var pass = new MatchCommand("m", 0, "pass", MatchAction.Pass());
            var receipt = match.TryApply("local", pass);
            Assert.That(receipt.Accepted, Is.True);
            Assert.That(match.TryEndPeriod(new MatchPeriodId(1, MatchPeriod.Alba)), Is.True);
            Assert.That(match.TryApply("local", pass), Is.SameAs(receipt));
            var stale = new MatchCommand("m", 1, "other-pass", MatchAction.Pass());
            Assert.That(match.TryApply("local", stale).Rejection, Is.EqualTo(MatchRejection.StaleRevision));
            var next = new MatchCommand("m", 2, "other-pass", MatchAction.Pass());
            Assert.That(match.TryApply("local", next).Revision, Is.EqualTo(3));
            Assert.That(match.TryEndPeriod(new MatchPeriodId(1, MatchPeriod.Alba)), Is.False);

            var terminal = new MatchCommandHandler(new MatchState("m", state.First, state.Second, new MatchTurn(MatchPhase.Finished)));
            Assert.That(terminal.TryEndPeriod(new MatchPeriodId(1, MatchPeriod.Alba)), Is.False);
        }

        private static MatchState Initialize(int[] first, int[] second, ulong seed = 1, MatchSide side = MatchSide.Enemy) =>
            MatchDecks.Initialize("m", "local", side, first, "other", second, Catalog, seed);

        private static (string InstanceId, int GlobalCardId)[] Order(MatchPlayer player) =>
            player.Hand.Concat(player.Deck).Select(card => (card.InstanceId, card.GlobalCardId)).ToArray();

        private sealed class PassFixture : IMatchCommandRules
        {
            public bool TryPlan(MatchState state, MatchPlayer actor, MatchAction action, out MatchTurn nextTurn)
            {
                nextTurn = state.Turn;
                return action.Kind == MatchActionKind.Pass;
            }
        }
    }
}
