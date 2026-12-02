using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace CardWars.Match.Tests
{
    public sealed class MatchCommandTests
    {
        [Test]
        public void SameCatalogCardHasIndependentInstancesAndOnlyActorsHandChanges()
        {
            var handler = Create();
            var before = handler.State;
            Assert.That(before.First.Hand[0].GlobalCardId, Is.EqualTo(before.Second.Hand[0].GlobalCardId));

            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 3, 1)).Accepted, Is.True);

            Assert.That(handler.State.First.Hand.Select(card => card.InstanceId), Is.EqualTo(new[] { "a-spell" }));
            Assert.That(handler.State.First.Deck.Single().InstanceId, Is.EqualTo("a-deck"));
            Assert.That(handler.State.First.Played.Single().InstanceId, Is.EqualTo("a-hand"));
            Assert.That(handler.State.Second, Is.SameAs(before.Second));
            Assert.That(before.First.Hand.Count, Is.EqualTo(2));
        }

        [Test]
        public void SnapshotsCopyInputAndRejectDuplicateInstancesAndSides()
        {
            var hand = new List<MatchCard> { Card("unique", "a") };
            var first = new MatchPlayer("a", MatchSide.Enemy, Array.Empty<MatchCard>(), hand);
            hand.Clear();
            Assert.That(first.Hand.Count, Is.EqualTo(1));
            Assert.Throws<ArgumentException>(() => new MatchPlayer("b", MatchSide.Ally, first.Hand, hand));
            var duplicate = new MatchPlayer("b", MatchSide.Ally, new[] { Card("unique", "b") }, hand);
            var sameSide = new MatchPlayer("b", MatchSide.Enemy, hand, hand);
            var turn = new MatchTurn(MatchPhase.TroopPreparation, "a");
            Assert.Throws<ArgumentException>(() => new MatchState("match", first, duplicate, turn));
            Assert.Throws<ArgumentException>(() => new MatchState("match", first, sameSide, turn));
        }

        [Test]
        public void InvalidCommandsLeaveTheSnapshotAndReceiptKeyUntouched()
        {
            var handler = Create();
            var before = handler.State;
            var legalDeploy = MatchAction.DeployTroop("a-hand", 3, 1);
            Assert.That(Apply(handler, "outsider", legalDeploy).Rejection, Is.EqualTo(MatchRejection.UnknownActor));
            Assert.That(Apply(handler, "b", MatchAction.Pass()).Rejection, Is.EqualTo(MatchRejection.WrongActor));
            Assert.That(Apply(handler, "a", legalDeploy, revision: 1).Rejection, Is.EqualTo(MatchRejection.StaleRevision));
            Assert.That(handler.TryApply("a", new MatchCommand("other", 0, "key", legalDeploy)).Rejection,
                Is.EqualTo(MatchRejection.WrongMatch));
            foreach (string id in new[] { "b-hand", "a-deck", "missing" })
                Assert.That(Apply(handler, "a", MatchAction.DeployTroop(id, 3, 1)).Rejection,
                    Is.EqualTo(MatchRejection.CardNotOwnedInHand));
            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-spell", 3, 1)).Rejection,
                Is.EqualTo(MatchRejection.NotTroop));
            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 9, 1)).Rejection,
                Is.EqualTo(MatchRejection.InvalidPlacement));
            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 3, 3)).Rejection,
                Is.EqualTo(MatchRejection.InvalidPlacement));
            Assert.That(handler.State, Is.SameAs(before));
            Assert.That(Apply(handler, "a", legalDeploy).Accepted, Is.True);
        }

        [Test]
        public void IdenticalRetryReturnsOriginalReceiptAfterAnotherCommand()
        {
            var handler = Create();
            var action = MatchAction.DeployTroop("a-hand", 3, 1);
            var receipt = Apply(handler, "a", action);
            Assert.That(receipt.Accepted, Is.True);
            Assert.That(Apply(handler, "a", MatchAction.Pass(), "pass").Accepted, Is.True);
            var after = handler.State;

            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 3, 1), revision: 0), Is.SameAs(receipt));
            Assert.That(Apply(handler, "a", action, revision: 2).Rejection, Is.EqualTo(MatchRejection.KeyReuse));
            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 3, 2), revision: 0).Rejection,
                Is.EqualTo(MatchRejection.KeyReuse));
            Assert.That(Apply(handler, "b", MatchAction.Pass()).Accepted, Is.True, "Keys are scoped to the authenticated actor.");
            Assert.That(after.Revision, Is.EqualTo(2));
            Assert.That(handler.State.Revision, Is.EqualTo(3));
            Assert.That(handler.State.First.Played.Count, Is.EqualTo(1));
        }

        [Test]
        public void PreparationAndCombatEnforceDifferentActions()
        {
            var spells = Create(new MatchTurn(MatchPhase.SpellAndDomainPreparation, "a"));
            Assert.That(Apply(spells, "a", MatchAction.DeployTroop("a-hand", 3, 1)).Rejection, Is.EqualTo(MatchRejection.WrongPhase));
            Assert.That(spells.GetLegalActions("a").Single().Kind, Is.EqualTo(MatchActionKind.Pass));

            var combat = Create(new MatchTurn(MatchPhase.Combat));
            Assert.That(Apply(combat, "a", MatchAction.Pass()).Rejection, Is.EqualTo(MatchRejection.WrongPhase));
            Assert.That(combat.GetLegalActions("a"), Is.Empty);
        }

        [Test]
        public void PendingChoiceBlocksPreparationAndIsConsumedOnlyByItsOwner()
        {
            var turn = new MatchTurn(MatchPhase.TroopPreparation, "a", new MatchChoice("request", "b", new[] { "valid", "expired" }));
            var handler = Create(turn);
            var before = handler.State;
            Assert.That(Apply(handler, "a", MatchAction.Pass()).Rejection, Is.EqualTo(MatchRejection.ChoicePending));
            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 3, 1)).Rejection, Is.EqualTo(MatchRejection.ChoicePending));
            Assert.That(Apply(handler, "a", MatchAction.Choose("request", "valid")).Rejection, Is.EqualTo(MatchRejection.WrongActor));
            Assert.That(Apply(handler, "b", MatchAction.Choose("wrong", "valid")).Rejection, Is.EqualTo(MatchRejection.InvalidChoice));
            Assert.That(Apply(handler, "b", MatchAction.Choose("request", "absent")).Rejection, Is.EqualTo(MatchRejection.InvalidChoice));
            Assert.That(Apply(handler, "b", MatchAction.Choose("request", "expired")).Rejection,
                Is.EqualTo(MatchRejection.RuleUnavailableOrRejected));
            Assert.That(handler.State, Is.SameAs(before));
            Assert.That(handler.GetLegalActions("a"), Is.Empty);
            var choice = handler.GetLegalActions("b").Single();
            Assert.That(choice.OptionId, Is.EqualTo("valid"));
            Assert.That(Apply(handler, "b", choice).Accepted, Is.True);
            Assert.That(handler.State.Turn.PendingChoice, Is.Null);
            Assert.That(Apply(handler, "b", choice, "second").Rejection, Is.EqualTo(MatchRejection.InvalidChoice));
        }

        [Test]
        public void CombatAcceptsAChoiceButTerminalStateRejectsAllNewActions()
        {
            var combat = Create(new MatchTurn(MatchPhase.Combat, pendingChoice: new MatchChoice("request", "b", new[] { "valid" })));
            Assert.That(Apply(combat, "b", combat.GetLegalActions("b").Single()).Accepted, Is.True);

            var finished = Create(new MatchTurn(MatchPhase.Finished));
            var before = finished.State;
            foreach (var action in new[] { MatchAction.Pass(), MatchAction.Choose("request", "valid"), MatchAction.DeployTroop("a-hand", 3, 1) })
                Assert.That(Apply(finished, "a", action).Rejection, Is.EqualTo(MatchRejection.Finished));
            Assert.That(finished.GetLegalActions("a"), Is.Empty);
            Assert.That(finished.State, Is.SameAs(before));
        }

        [Test]
        public void NoRulesMeansNoLegalActionsAndNoMutation()
        {
            var before = Create().State;
            var handler = new MatchCommandHandler(before);
            Assert.That(handler.GetLegalActions("a"), Is.Empty);
            Assert.That(Apply(handler, "a", MatchAction.Pass()).Rejection, Is.EqualTo(MatchRejection.RuleUnavailableOrRejected));
            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 3, 1)).Rejection,
                Is.EqualTo(MatchRejection.RuleUnavailableOrRejected));
            Assert.That(handler.State, Is.SameAs(before));
        }

        [Test]
        public void EnumeratedActionsApplyAgainstSameSnapshotAndRespectDerivedSide()
        {
            var handler = Create();
            var snapshot = handler.State;
            Assert.That(snapshot.First.Side, Is.EqualTo(MatchSide.Enemy), "The first player need not occupy the ally side.");
            var legal = handler.GetLegalActions("a");
            Assert.That(legal.Select(action => action.Kind), Is.EqualTo(new[] { MatchActionKind.DeployTroop, MatchActionKind.Pass }));
            Assert.That(legal[0].LaneId, Is.EqualTo(3));
            Assert.That(legal[0].Slot, Is.EqualTo(1));
            foreach (var action in legal)
                Assert.That(Apply(new MatchCommandHandler(snapshot, new FixtureRules()), "a", action).Accepted, Is.True);
            Assert.That(Apply(handler, "a", MatchAction.DeployTroop("a-hand", 3, 2)).Rejection,
                Is.EqualTo(MatchRejection.RuleUnavailableOrRejected));
            Assert.That(handler.GetLegalActions("b"), Is.Empty);
            Assert.That(handler.State, Is.SameAs(snapshot));
        }

        private static MatchCommandHandler Create(MatchTurn turn = null)
        {
            var first = new MatchPlayer("a", MatchSide.Enemy, new[] { Card("a-deck", "a") },
                new[] { Card("a-hand", "a"), new MatchCard("a-spell", 33, "a", MatchCardKind.Spell) });
            var second = new MatchPlayer("b", MatchSide.Ally, new[] { Card("b-deck", "b") }, new[] { Card("b-hand", "b") });
            return new MatchCommandHandler(new MatchState("match", first, second,
                turn ?? new MatchTurn(MatchPhase.TroopPreparation, "a")), new FixtureRules());
        }

        private static MatchCard Card(string id, string owner) => new MatchCard(id, 10, owner, MatchCardKind.Troop);

        private static MatchCommandResult Apply(MatchCommandHandler handler, string actor, MatchAction action,
            string key = "key", long? revision = null) => handler.TryApply(actor,
                new MatchCommand("match", revision ?? handler.State.Revision, key, action));

        // Test-only stub: arbitrary placements and turn changes; not CardWars gameplay rules.
        private sealed class FixtureRules : IMatchCommandRules
        {
            public bool TryPlan(MatchState state, MatchPlayer actor, MatchAction action, out MatchTurn nextTurn)
            {
                nextTurn = state.Turn;
                switch (action.Kind)
                {
                    case MatchActionKind.DeployTroop:
                        return action.LaneId == 3 && action.Slot == (actor.Side == MatchSide.Enemy ? 1 : 2);
                    case MatchActionKind.Pass:
                        nextTurn = new MatchTurn(state.Turn.Phase, actor == state.First ? state.Second.ActorId : state.First.ActorId);
                        return true;
                    case MatchActionKind.Choose:
                        nextTurn = new MatchTurn(state.Turn.Phase, state.Turn.ActiveActorId);
                        return action.OptionId == "valid";
                    default:
                        return false;
                }
            }
        }
    }
}
