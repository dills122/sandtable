using Cna.Core.Campaigns;
using Cna.Core.Exercises;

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
            return new TurnBoundaryPending(session.TurnBoundaryPredecessor);
        // Successor-turn play: derived from the latest event, so earlier-turn retained fields cannot shadow it.
        if (session.IsTurnSuccessorHead)
            return new TurnSuccessorPending(session.TurnBoundaryPredecessor);
        // E4b: an open Reaction window outranks every retained stage cut; openness is derived
        // from the last accepted event, never from a never-reset field.
        if (includeReaction && session.NativeReaction is { IsOpen: true } reaction)
            return new NativeReactionPending(reaction.OpenPredecessor);
        // Stage 3's own second-acting-side cuts (S3-6..S3-9) are chronologically
        // latest of all, so they come first, most-recent-first.
        if (session.CurrentThirdStageSecondAssault is { Events.Count: > 0 })
            return new ThirdStageSecondAssaultPending(session.ThirdStageSecondAssaultPredecessor);
        if (session.CurrentThirdStageSecondNoAttackCompletion is not null)
            return new ThirdStageSecondNoAttackPending(session.ThirdStageSecondNoAttackPredecessor);
        if (session.CurrentThirdStageSecondCombatDecision is not null)
            return new ThirdStageSecondCombatSelectionPending(session.ThirdStageSecondCombatSelectionPredecessor);
        if (session.CurrentThirdStageSecondBreakdown is not null)
            return new ThirdStageSecondBreakdownPending(session.ThirdStageSecondBreakdownPredecessor);
        if (session.CurrentThirdStageSecondMovementCompletion is not null)
            return new ThirdStageSecondMovementCompletionPending(session.ThirdStageSecondMovementCompletionPredecessor);
        if (session.CurrentThirdStageSecondMove is not null)
            return new ThirdStageSecondMovePending(session.ThirdStageSecondMovePredecessor);
        if (session.CurrentThirdStageSecondReserve is not null)
            return new ThirdStageSecondReservePending(session.ThirdStageSecondReservePredecessor);
        // Stage 3's own first-acting-side cuts (S3-1..S3-3) are chronologically
        // latest, so they come first, most-recent-first.
        if (session.CurrentThirdStageAssault is { Events.Count: > 0 })
            return new ThirdStageAssaultPending(session.ThirdStageAssaultPredecessor);
        if (session.CurrentThirdStageNoAttackCompletion is not null)
            return new ThirdStageNoAttackPending(session.ThirdStageNoAttackPredecessor);
        if (session.CurrentThirdStageCombatDecision is not null)
            return new ThirdStageCombatSelectionPending(session.ThirdStageCombatSelectionPredecessor);
        if (session.CurrentThirdStageBreakdown is not null)
            return new ThirdStageBreakdownPending(session.ThirdStageBreakdownPredecessor);
        if (session.CurrentThirdStageMovementCompletion is not null)
            return new ThirdStageMovementCompletionPending(session.ThirdStageMovementCompletionPredecessor);
        if (session.CurrentThirdStageMove is not null)
            return new ThirdStageMovePending(session.ThirdStageMovePredecessor);
        if (session.CurrentThirdStageReserve is not null)
            return new ThirdStageReservePending(session.ThirdStageReservePredecessor);
        // Later-stage preamble cuts take precedence over every retained Stage 2 cut.
        // Same staleness shape as the Stage 2 preamble group further down:
        // these fields are never reset, so once Stage 3's own Reserve exists
        // (that group's first field) they must not shadow it.
        if (session.CurrentThirdStageReserve is null && session.CurrentThirdStageNoObligationFleetRepair is not null)
            return new ThirdStageNoObligationFleetRepairPending(session.ThirdStageNoObligationFleetRepairPredecessor);
        if (session.CurrentThirdStageReserve is null && session.CurrentThirdStageNoObligationFleetAssignment is not null)
            return new ThirdStageNoObligationFleetAssignmentPending(session.ThirdStageNoObligationFleetAssignmentPredecessor);
        if (session.CurrentThirdStageReserve is null && session.CurrentThirdStageNoObligationNavalConvoyArrival is not null)
            return new ThirdStageNoObligationNavalConvoyArrivalPending(session.ThirdStageNoObligationNavalConvoyArrivalPredecessor);
        if (session.CurrentThirdStageReserve is null && session.CurrentThirdStageNoObligationOrganization is not null)
            return new ThirdStageNoObligationOrganizationPending(session.ThirdStageNoObligationOrganizationPredecessor);
        if (session.CurrentThirdStageReserve is null && session.CurrentThirdStageWeather is not null)
            return new ThirdStageWeatherPending(session.ThirdStageWeatherPredecessor);
        if (session.CurrentThirdStageReserve is null && session.CurrentThirdStageInitiativeDeclaration is not null)
            return new ThirdStageInitiativeDeclarationPending(session.ThirdStageInitiativeDeclarationPredecessor);
        if (session.CurrentStageEntrySecondAssault is { Events.Count: > 0 })
            return new StageEntrySecondAssaultPending(session.StageEntrySecondAssaultPredecessor);
        if (session.CurrentStageEntrySecondNoAttackCompletion is not null)
            return new StageEntrySecondNoAttackPending(session.StageEntrySecondNoAttackPredecessor);
        if (session.CurrentStageEntrySecondCombatDecision is not null)
            return new StageEntrySecondCombatSelectionPending(session.StageEntrySecondCombatSelectionPredecessor);
        if (session.CurrentStageEntrySecondBreakdown is not null)
            return new StageEntrySecondBreakdownPending(session.StageEntrySecondBreakdownPredecessor);
        if (session.CurrentStageEntrySecondMovementCompletion is not null)
            return new StageEntrySecondMovementCompletionPending(session.StageEntrySecondMovementCompletionPredecessor);
        if (session.CurrentStageEntrySecondMove is not null)
            return new StageEntrySecondMovePending(session.StageEntrySecondMovePredecessor);
        if (session.CurrentStageEntrySecondReserve is not null)
            return new StageEntrySecondReservePending(session.StageEntrySecondReservePredecessor);
        if (session.CurrentStageEntryAssault is { Events.Count: > 0 })
            return new StageEntryAssaultPending(session.StageEntryAssaultPredecessor);
        if (session.CurrentStageEntryNoAttackCompletion is not null)
            return new StageEntryNoAttackPending(session.StageEntryNoAttackPredecessor);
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
        if (session.CurrentInitiativeDeclaration is null && session.CurrentSecondAssault is { Events.Count: > 0 })
            return new SecondAssaultPending(session.SecondAssaultPredecessor);
        if (session.CurrentInitiativeDeclaration is null && session.CurrentSecondNoAttackCompletion is not null)
            return new SecondNoAttackPending(session.SecondNoAttackPredecessor);
        if (session.CurrentInitiativeDeclaration is null && session.CurrentSecondCombatDecision is not null)
            return new SecondCombatSelectionPending(session.SecondCombatSelectionPredecessor);
        if (session.CurrentInitiativeDeclaration is null && session.CurrentSecondBreakdown is not null)
            return new SecondBreakdownPending(session.SecondBreakdownPredecessor);
        if (session.CurrentInitiativeDeclaration is null && session.CurrentSecondMovementCompletion is not null)
            return new SecondMovementCompletionPending(session.SecondMovementCompletionPredecessor);
        if (session.CurrentInitiativeDeclaration is null && session.CurrentSecondMove is not null)
            return new SecondMovePending(session.SecondMovePredecessor);
        if (session.CurrentInitiativeDeclaration is null && session.CurrentSecondReserve is not null)
            return new SecondReservePending(session.SecondReservePredecessor);
        // Same staleness shape one more time: the six-event preamble chain's
        // own fields (through CurrentInitiativeDeclaration) are never reset
        // either, so once Stage 2's own StageEntry chain (Reserve onward)
        // has actually started, these would otherwise permanently shadow it
        // the same way the "Second*" group above would shadow this preamble
        // chain. CurrentStageEntryReserve is this next group's own first
        // field, the same role CurrentInitiativeDeclaration itself plays as
        // guard for the group above.
        if (session.CurrentStageEntryReserve is null && session.CurrentNoObligationFleetRepair is not null)
            return new NoObligationFleetRepairPending(session.NoObligationFleetRepairPredecessor);
        if (session.CurrentStageEntryReserve is null && session.CurrentNoObligationFleetAssignment is not null)
            return new NoObligationFleetAssignmentPending(session.NoObligationFleetAssignmentPredecessor);
        if (session.CurrentStageEntryReserve is null && session.CurrentNoObligationNavalConvoyArrival is not null)
            return new NoObligationNavalConvoyArrivalPending(session.NoObligationNavalConvoyArrivalPredecessor);
        if (session.CurrentStageEntryReserve is null && session.CurrentNoObligationOrganization is not null)
            return new NoObligationOrganizationPending(session.NoObligationOrganizationPredecessor);
        if (session.CurrentStageEntryReserve is null && session.CurrentStageEntryWeather is not null)
            return new StageEntryWeatherPending(session.StageEntryWeatherPredecessor);
        if (session.CurrentStageEntryReserve is null && session.CurrentInitiativeDeclaration is not null)
            return new InitiativeDeclarationPending(session.InitiativeDeclarationPredecessor);
        if (session.CurrentStageEntryCombatDecision is not null)
            return new StageEntryCombatSelectionPending(session.StageEntryCombatSelectionPredecessor);
        if (session.CurrentStageEntryBreakdown is not null)
            return new StageEntryBreakdownPending(session.StageEntryBreakdownPredecessor);
        if (session.CurrentStageEntryMovementCompletion is not null)
            return new StageEntryMovementCompletionPending(session.StageEntryMovementCompletionPredecessor);
        if (session.CurrentStageEntryMove is not null)
            return new StageEntryMovePending(session.StageEntryMovePredecessor);
        if (session.CurrentStageEntryReserve is not null)
            return new StageEntryReservePending(session.StageEntryReservePredecessor);
        if (session.CurrentPostCombatPass is not null)
            return new PostCombatPassPending(session.PostCombatPassPredecessor);
        if (session.CurrentTruckConvoyPass is not null)
            return new TruckConvoyPassPending(session.TruckConvoyPassPredecessor);
        return null;
    }
}
