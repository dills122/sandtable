using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Frozen S3 baseline: copied from ExerciseSession.ComputePending at a4a0118.
// This intentionally preserves ordering and all staleness guards. Do not update
// it to match the cursor resolver.
internal static class LegacyPendingOracle
{
    internal static PendingDecision? Resolve(ExerciseSession session, bool includeReaction = true)
    {
        if (session.CurrentHistory is { Count: > 0 } && (session.CurrentHistory[^1] is CampaignNativeEndOfTurnV55
                or CampaignNativeTurnInitiativeV56 or CampaignNativeNoObligationTurnPhaseV57
            || (session.CurrentHistory[^1] is CampaignNativeInitiativeDeclarationV49 or CampaignNativeWeatherDeterminationV50
                or CampaignNativeNoObligationOrganizationV51 or CampaignNativeNoObligationNavalConvoyArrivalV52
                or CampaignNativeNoObligationFleetAssignmentV53 or CampaignNativeNoObligationFleetRepairV54
                && session.CurrentHistory.Any(value => value is CampaignNativeEndOfTurnV55))))
            return new TurnBoundaryPending(session.RetainedTurnEvent(CheckpointKey.TurnBoundary)?.Predecessor);
        // A2-1: new histories only, never previously accepted by the frozen baseline. Assert the
        // overlay's pending and stage bindings separately without changing any earlier-turn branch.
        if (session.CurrentHistory is { Count: > 0 } history
            && history.Any(value => value is CampaignNativeEndOfTurnV55)
            && history[^1] is CampaignNativeSecondMoveV44 { ReactionWindow: not null }
                or CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60)
        {
            var trigger = history.OfType<CampaignNativeSecondMoveV44>().Last();
            var turn = trigger.ReactionWindow!.ReactingPosition.SuspendedMovementPosition.GameTurn;
            var open = history[^1] is not CampaignNativeReactionClosedV60 { WindowAfter: null };
            var family = includeReaction && open && history[^1] is not CampaignNativeSecondMoveV44
                ? CheckpointKey.TurnSuccessorReaction : CheckpointKey.TurnSuccessor;
            var predecessor = session.RetainedEvents.Find(new OccurrenceEventAddress(family, turn, trigger.PositionId))?.Predecessor;
            return includeReaction && open ? new NativeReactionPending(predecessor) : new TurnSuccessorPending(predecessor);
        }
        // Successor-turn play: derived from the latest event, so earlier-turn retained fields cannot shadow it.
        if (session.IsTurnSuccessorHead)
            return new TurnSuccessorPending(session.RetainedTurnEvent(CheckpointKey.TurnSuccessor)?.Predecessor);
        // E4b: an open Reaction window outranks every retained stage cut; openness is derived
        // from the last accepted event, never from a never-reset field.
        if (includeReaction && session.NativeReaction is { IsOpen: true } reaction)
            return new NativeReactionPending(reaction.OpenPredecessor);
        // Stage 3's own second-acting-side cuts (S3-6..S3-9) are chronologically
        // latest of all, so they come first, most-recent-first.
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault) is { Events.Count: > 0 })
            return new ThirdStageSecondAssaultPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault));
        if (session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.NoAttack) is not null)
            return new ThirdStageSecondNoAttackPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.NoAttack));
        if (session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection) is not null)
            return new ThirdStageSecondCombatSelectionPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection));
        if (session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Breakdown) is not null)
            return new ThirdStageSecondBreakdownPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Breakdown));
        if (session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.MovementCompletion) is not null)
            return new ThirdStageSecondMovementCompletionPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.MovementCompletion));
        if (session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Move) is not null)
            return new ThirdStageSecondMovePending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Move));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve) is not null)
            return new ThirdStageSecondReservePending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve));
        // Stage 3's own first-acting-side cuts (S3-1..S3-3) are chronologically
        // latest, so they come first, most-recent-first.
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault) is { Events.Count: > 0 })
            return new ThirdStageAssaultPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault));
        if (session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.NoAttack) is not null)
            return new ThirdStageNoAttackPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStage, CheckpointMechanic.NoAttack));
        if (session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection) is not null)
            return new ThirdStageCombatSelectionPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection));
        if (session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Breakdown) is not null)
            return new ThirdStageBreakdownPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Breakdown));
        if (session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.MovementCompletion) is not null)
            return new ThirdStageMovementCompletionPending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStage, CheckpointMechanic.MovementCompletion));
        if (session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move) is not null)
            return new ThirdStageMovePending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve) is not null)
            return new ThirdStageReservePending(session.RetainedPredecessor(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve));
        // Later-stage preamble cuts take precedence over every retained Stage 2 cut.
        // Same staleness shape as the Stage 2 preamble group further down:
        // these fields are never reset, so once Stage 3's own Reserve exists
        // (that group's first field) they must not shadow it.
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationFleetRepairV54>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair) is not null)
            return new ThirdStageNoObligationFleetRepairPending(session.RetainedPredecessor(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationFleetAssignmentV53>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment) is not null)
            return new ThirdStageNoObligationFleetAssignmentPending(session.RetainedPredecessor(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationNavalConvoyArrivalV52>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival) is not null)
            return new ThirdStageNoObligationNavalConvoyArrivalPending(session.RetainedPredecessor(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationOrganizationV51>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization) is not null)
            return new ThirdStageNoObligationOrganizationPending(session.RetainedPredecessor(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeWeatherDeterminationV50>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather) is not null)
            return new ThirdStageWeatherPending(session.RetainedPredecessor(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration) is not null)
            return new ThirdStageInitiativeDeclarationPending(session.RetainedPredecessor(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration));
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is { Events.Count: > 0 })
            return new StageEntrySecondAssaultPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault));
        if (session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack) is not null)
            return new StageEntrySecondNoAttackPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack));
        if (session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection) is not null)
            return new StageEntrySecondCombatSelectionPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection));
        if (session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown) is not null)
            return new StageEntrySecondBreakdownPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown));
        if (session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.MovementCompletion) is not null)
            return new StageEntrySecondMovementCompletionPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.MovementCompletion));
        if (session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move) is not null)
            return new StageEntrySecondMovePending(session.RetainedPredecessor(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve) is not null)
            return new StageEntrySecondReservePending(session.RetainedPredecessor(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve));
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is { Events.Count: > 0 })
            return new StageEntryAssaultPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault));
        if (session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack) is not null)
            return new StageEntryNoAttackPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack));
        // See this property's remarks: guarded so a stale, never-reset
        // CurrentSecondAssault cannot intercept the chronologically later
        // preamble chain below (mirrors ReconstructOne's MTS-TASK-003 fix).
        // Stage 3 scoping verification (2026-11-23,
        // docs/work/plans/2026-11-23-stage-3-scoping-verification.md): the
        // same staleness applies to every one of this field's siblings below
        // (SecondNoAttack/SecondCombatSelection/SecondBreakdown/
        // SecondMovementCompletion/SecondMove/SecondReserve) -- the
        // 2026-11-23 Reconstruct cascade ordering audit assumed this whole
        // cascade was already fully correct (its own "Method" section took
        // QueryCheckpoint as ground truth without re-checking it) and so
        // never looked for this; it only ever surfaces once a real session
        // reaches Stage 2's own second-acting-side close-out, which no test
        // drove until this one.
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is { Events.Count: > 0 })
            return new SecondAssaultPending(session.RetainedPredecessor(CheckpointOccurrence.Second, CheckpointMechanic.Assault));
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.Second, CheckpointMechanic.NoAttack) is not null)
            return new SecondNoAttackPending(session.RetainedPredecessor(CheckpointOccurrence.Second, CheckpointMechanic.NoAttack));
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection) is not null)
            return new SecondCombatSelectionPending(session.RetainedPredecessor(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection));
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.Second, CheckpointMechanic.Breakdown) is not null)
            return new SecondBreakdownPending(session.RetainedPredecessor(CheckpointOccurrence.Second, CheckpointMechanic.Breakdown));
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.Second, CheckpointMechanic.MovementCompletion) is not null)
            return new SecondMovementCompletionPending(session.RetainedPredecessor(CheckpointOccurrence.Second, CheckpointMechanic.MovementCompletion));
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.Second, CheckpointMechanic.Move) is not null)
            return new SecondMovePending(session.RetainedPredecessor(CheckpointOccurrence.Second, CheckpointMechanic.Move));
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.Second, CheckpointMechanic.Reserve) is not null)
            return new SecondReservePending(session.RetainedPredecessor(CheckpointOccurrence.Second, CheckpointMechanic.Reserve));
        // Same staleness shape one more time: the six-event preamble chain's
        // own fields (through CurrentInitiativeDeclaration) are never reset
        // either, so once Stage 2's own StageEntry chain (Reserve onward)
        // has actually started, these would otherwise permanently shadow it
        // the same way the "Second*" group above would shadow this preamble
        // chain. CurrentStageEntryReserve is this next group's own first
        // field, the same role CurrentInitiativeDeclaration itself plays as
        // guard for the group above.
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationFleetRepairV54>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair) is not null)
            return new NoObligationFleetRepairPending(session.RetainedPredecessor(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationFleetAssignmentV53>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment) is not null)
            return new NoObligationFleetAssignmentPending(session.RetainedPredecessor(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationNavalConvoyArrivalV52>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival) is not null)
            return new NoObligationNavalConvoyArrivalPending(session.RetainedPredecessor(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeNoObligationOrganizationV51>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization) is not null)
            return new NoObligationOrganizationPending(session.RetainedPredecessor(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeWeatherDeterminationV50>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather) is not null)
            return new StageEntryWeatherPending(session.RetainedPredecessor(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve) is null && session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is not null)
            return new InitiativeDeclarationPending(session.RetainedPredecessor(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration));
        if (session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection) is not null)
            return new StageEntryCombatSelectionPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection));
        if (session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown) is not null)
            return new StageEntryBreakdownPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown));
        if (session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.StageEntry, CheckpointMechanic.MovementCompletion) is not null)
            return new StageEntryMovementCompletionPending(session.RetainedPredecessor(CheckpointOccurrence.StageEntry, CheckpointMechanic.MovementCompletion));
        if (session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Move) is not null)
            return new StageEntryMovePending(session.RetainedPredecessor(CheckpointOccurrence.StageEntry, CheckpointMechanic.Move));
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve) is not null)
            return new StageEntryReservePending(session.RetainedPredecessor(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve));
        if (session.RetainedEvent<CampaignNativePostCombatPassV42>(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass) is not null)
            return new PostCombatPassPending(session.RetainedPredecessor(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass));
        if (session.RetainedEvent<CampaignNativeTruckConvoyPassV41>(CheckpointOccurrence.Legacy, CheckpointMechanic.TruckConvoyPass) is not null)
            return new TruckConvoyPassPending(session.RetainedPredecessor(CheckpointOccurrence.Legacy, CheckpointMechanic.TruckConvoyPass));
        return null;
    }
}
