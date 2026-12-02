using System;
using System.Collections.Generic;
using System.Linq;

namespace CardWars.Match
{
    public interface IMatchCommandRules
    {
        // Pure preview against this revision: no writes, RNG consumption or Unity calls that change the scene.
        // Must validate terrain, Team, occupancy, resources or choice target as applicable, and plan the next turn.
        // Return false when any applicable rule is unavailable. No production rules are provided in this increment.
        bool TryPlan(MatchState state, MatchPlayer actor, MatchAction action, out MatchTurn nextTurn);
    }

    // In-memory, single-writer boundary. The host must serialize calls; persistence is a later increment.
    public sealed class MatchCommandHandler
    {
        private readonly IMatchCommandRules rules;
        private readonly int ordinaryHandLimit;
        private readonly Dictionary<(string ActorId, string Key), (MatchCommand Command, MatchCommandResult Result)> receipts
            = new Dictionary<(string, string), (MatchCommand, MatchCommandResult)>();

        public MatchState State { get; private set; }

        public MatchCommandHandler(MatchState state, IMatchCommandRules rules = null, int ordinaryHandLimit = 8)
        {
            if (ordinaryHandLimit < 0)
                throw new ArgumentOutOfRangeException(nameof(ordinaryHandLimit));
            State = state ?? throw new ArgumentNullException(nameof(state));
            this.rules = rules;
            this.ordinaryHandLimit = ordinaryHandLimit;
        }

        // Host-only lifecycle operation; not a MatchAction. Shares the command revision and writer.
        public bool TryEndPeriod(MatchPeriodId period)
        {
            if (State.Turn.Phase == MatchPhase.Finished || State.Revision == long.MaxValue ||
                !period.IsValid || period.Sequence != (State.LastEndedPeriod?.Sequence ?? 0) + 1)
                return false;

            State = State.EndPeriod(period, ordinaryHandLimit);
            return true;
        }

        public MatchHandView GetHandView(string actorId)
        {
            var player = State.FindPlayer(actorId);
            if (player == null)
                return null;
            var opponent = player == State.First ? State.Second : State.First;
            return new MatchHandView(State, player, opponent);
        }

        public MatchCommandResult TryApply(string actorId, MatchCommand command)
        {
            if (command?.Action == null || string.IsNullOrWhiteSpace(command.IdempotencyKey))
                return Reject(MatchRejection.InvalidCommand);
            if (command.MatchId != State.MatchId)
                return Reject(MatchRejection.WrongMatch);
            var actor = State.FindPlayer(actorId);
            if (actor == null)
                return Reject(MatchRejection.UnknownActor);

            var key = (actorId, command.IdempotencyKey);
            if (receipts.TryGetValue(key, out var receipt))
                return receipt.Command.ExpectedRevision == command.ExpectedRevision &&
                    receipt.Command.Action.SameAs(command.Action) ? receipt.Result : Reject(MatchRejection.KeyReuse);
            if (command.ExpectedRevision != State.Revision)
                return Reject(MatchRejection.StaleRevision);

            var rejection = Validate(actor, command.Action, out var card, out var nextTurn);
            if (rejection != MatchRejection.None)
                return Reject(rejection);

            var nextState = State.Advance(actor, card, nextTurn);
            var result = new MatchCommandResult(MatchRejection.None, nextState.Revision);
            receipts.Add(key, (command, result));
            State = nextState;
            return result;
        }

        public IReadOnlyList<MatchAction> GetLegalActions(string actorId)
        {
            var actor = State.FindPlayer(actorId);
            if (actor == null || State.Turn.Phase == MatchPhase.Finished)
                return Array.Empty<MatchAction>();

            var actions = new List<MatchAction>();
            var choice = State.Turn.PendingChoice;
            if (choice != null)
            {
                if (actorId == choice.OwnerActorId)
                    foreach (var option in choice.OptionIds)
                        AddIfLegal(MatchAction.Choose(choice.RequestId, option));
            }
            else if (actorId == State.Turn.ActiveActorId)
            {
                if (State.Turn.Phase == MatchPhase.TroopPreparation)
                    foreach (var card in actor.Hand.Where(card => card.Kind == MatchCardKind.Troop))
                        for (int lane = 1; lane <= 8; lane++)
                            for (int slot = 1; slot <= 2; slot++)
                                AddIfLegal(MatchAction.DeployTroop(card.InstanceId, lane, slot));
                AddIfLegal(MatchAction.Pass());
            }
            return actions.AsReadOnly();

            void AddIfLegal(MatchAction action)
            {
                if (Validate(actor, action, out _, out _) == MatchRejection.None)
                    actions.Add(action);
            }
        }

        private MatchRejection Validate(MatchPlayer actor, MatchAction action, out MatchCard card, out MatchTurn nextTurn)
        {
            card = null;
            nextTurn = null;
            var turn = State.Turn;
            if (turn.Phase == MatchPhase.Finished)
                return MatchRejection.Finished;

            if (action.Kind == MatchActionKind.Choose)
            {
                var choice = turn.PendingChoice;
                if (choice == null)
                    return MatchRejection.InvalidChoice;
                if (actor.ActorId != choice.OwnerActorId)
                    return MatchRejection.WrongActor;
                if (action.RequestId != choice.RequestId || !choice.OptionIds.Contains(action.OptionId))
                    return MatchRejection.InvalidChoice;
            }
            else
            {
                if (turn.PendingChoice != null)
                    return MatchRejection.ChoicePending;
                if (turn.Phase != MatchPhase.TroopPreparation &&
                    (action.Kind != MatchActionKind.Pass || turn.Phase != MatchPhase.SpellAndDomainPreparation))
                    return MatchRejection.WrongPhase;
                if (actor.ActorId != turn.ActiveActorId)
                    return MatchRejection.WrongActor;

                if (action.Kind == MatchActionKind.DeployTroop)
                {
                    card = actor.Hand.FirstOrDefault(entry => entry.InstanceId == action.CardInstanceId);
                    if (card == null)
                        return MatchRejection.CardNotOwnedInHand;
                    if (card.Kind != MatchCardKind.Troop)
                        return MatchRejection.NotTroop;
                    if (action.LaneId < 1 || action.LaneId > 8 || action.Slot < 1 || action.Slot > 2)
                        return MatchRejection.InvalidPlacement;
                }
            }

            if (rules == null || !rules.TryPlan(State, actor, action, out nextTurn))
                return MatchRejection.RuleUnavailableOrRejected;
            if (nextTurn == null || !nextTurn.IsValidFor(State.First, State.Second) || State.Revision == long.MaxValue ||
                (action.Kind == MatchActionKind.Choose && nextTurn.PendingChoice?.RequestId == action.RequestId))
                return MatchRejection.InvalidTransition;
            return MatchRejection.None;
        }

        private MatchCommandResult Reject(MatchRejection rejection) => new MatchCommandResult(rejection, State.Revision);
    }
}
