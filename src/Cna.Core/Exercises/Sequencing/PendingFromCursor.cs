using Cna.Core.Campaigns;
using Cna.Core.Rules;

namespace Cna.Core.Exercises.Sequencing;

/// <summary>
/// Derives pending ownership from accepted history and the catalog cursor. No retained
/// occurrence field participates in selecting the occurrence/mechanic key (DET-001/DET-002).
/// </summary>
internal static class PendingFromCursor
{
    private enum Mechanic { Reserve, MovementCompletion, Breakdown, CombatSelection, Combat, Truck, PostCombat }

    /// <summary>The PendingDecision subtype name for a session, or null when no decision is pending.</summary>
    internal static string? Derive(ExerciseSession session, bool includeReaction = true) =>
        DeriveKey(session, includeReaction).PendingName;

    internal static CheckpointKey DeriveKey(ExerciseSession session, bool includeReaction = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.CurrentHistory is not { Count: > 0 } history) return CheckpointKey.Legacy;
        var head = history[^1];
        var initialTurn = CampaignGameTurn.IsInitialTurn(session);
        if (head is CampaignNativeEndOfTurnV55 or CampaignNativeTurnInitiativeV56 or CampaignNativeNoObligationTurnPhaseV57
            || !initialTurn && head is CampaignNativeInitiativeDeclarationV49 or CampaignNativeWeatherDeterminationV50
                or CampaignNativeNoObligationOrganizationV51 or CampaignNativeNoObligationNavalConvoyArrivalV52
                or CampaignNativeNoObligationFleetAssignmentV53 or CampaignNativeNoObligationFleetRepairV54)
            return new(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary);
        if (!initialTurn && head is CampaignNativeSecondReserveV43 or CampaignNativeSecondMoveV44
            or CampaignNativeSecondMovementCompletedV45 or CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60)
            return includeReaction && head is CampaignNativeSecondMoveV44 { ReactionWindow: not null }
                or CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60 { WindowAfter: not null }
                ? CheckpointKey.TurnSuccessorReaction : CheckpointKey.TurnSuccessor;

        if (!initialTurn && head is CampaignNativeSecondBreakdownV46)
            return CheckpointKey.TurnSuccessorBreakdown;
        if (!initialTurn && head is CampaignNativeSecondCombatDecisionV47)
            return CheckpointKey.TurnSuccessorSelection;
        if (!initialTurn && head is CampaignNativeRepeatMovementV29 or CampaignNativeRepeatBreakdownV30
            or CampaignNativeRepeatCombatDecisionV31 or CampaignNativeRepeatCombatNoAttackV32)
            return CheckpointKey.TurnSuccessorRepeat;
        if (!initialTurn && head is CampaignNativeTruckConvoyPassV41 or CampaignNativePostCombatPassV42)
            return history.LastOrDefault(value => value is CampaignNativeSecondCombatDecisionV47 or CampaignNativeRepeatCombatDecisionV31)
                is CampaignNativeRepeatCombatDecisionV31 ? CheckpointKey.TurnSuccessorRepeat
                : new(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.Assault);

        // These events carry the next catalog cursor directly. Do not call QueryCheckpoint:
        // that method consumes this key while its payload comes from the retained slots.
        var positionId = head switch
        {
            CampaignNativeSecondReserveV43 e => e.NextPositionId,
            CampaignNativeSecondMoveV44 e => e.PositionId,
            CampaignNativeReactionMoveV59 e => e.WindowAfter?.ReactingPosition.SuspendedMovementPosition.PositionId,
            CampaignNativeReactionClosedV60 e => e.ResumePositionId,
            CampaignNativeSecondMovementCompletedV45 e => e.NextPositionId,
            CampaignNativeSecondBreakdownV46 e => e.NextPositionId,
            CampaignNativeSecondCombatDecisionV47 e => e.NextPositionId,
            CampaignNativeInitiativeDeclarationV49 e => e.NextPositionId,
            CampaignNativeWeatherDeterminationV50 e => e.NextPositionId,
            CampaignNativeNoObligationOrganizationV51 e => e.NextPositionId,
            CampaignNativeNoObligationNavalConvoyArrivalV52 e => e.NextPositionId,
            CampaignNativeNoObligationFleetAssignmentV53 e => e.NextPositionId,
            CampaignNativeNoObligationFleetRepairV54 e => e.NextPositionId,
            CampaignNativeTruckConvoyPassV41 e => e.NextPositionId,
            CampaignNativePostCombatPassV42 e => e.NextPositionId,
            _ => null,
        };
        if (positionId is not null)
        {
            var turn = Cna1979LandSequenceV4.CreateTurn(CampaignGameTurn.CurrentGameTurn(session));
            var key = DeriveKey(turn, positionId, PendingLastEventClassifier.Classify(session), initialTurn);
            // Open Reaction owns the transition; a closed window resumes the stage Move.
            if (includeReaction && head is CampaignNativeSecondMoveV44 { ReactionWindow: not null }
                or CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60 { WindowAfter: not null })
                return key with { Mechanic = CheckpointMechanic.NativeReaction };
            return key;
        }

        // Inside an advanced decision runtime, the accepted selection owns the occurrence even
        // when an event stays at the same position or jumps back for Repeat. V12/V31 belong to
        // the legacy first-side runtime and never produce a PendingDecision.
        if (head is CampaignNativeCombatNoAttackCompletionV13 or CampaignNativeCombatBarrageV14
            or CampaignNativeCombatRetreatDeclineV15 or CampaignNativeCombatRetreatMoveV16
            or CampaignNativeCombatForceSealV17 or CampaignNativeCombatForceCompletionV18
            or CampaignNativeCombatForceCancellationV19 or CampaignNativeCombatAntiArmorV20
            or CampaignNativeCombatCancelledAssaultV21 or CampaignNativeCombatAssaultResultV22
            or CampaignNativeCombatRetreatAfterAssaultV23 or CampaignNativeCombatSettlementV24
            or CampaignNativeCombatCustodyDispositionV25 or CampaignNativeCombatSuccessorV26
            or CampaignNativeReserveReleaseEventV27 or CampaignNativeCycleControlV28
            or CampaignNativeCombatRbaCancellationV33)
        {
            var selection = history.LastOrDefault(value => value is CampaignNativeSecondCombatDecisionV47
                or CampaignNativeCombatDecisionV12 or CampaignNativeRepeatCombatDecisionV31);
            if (!initialTurn && selection is CampaignNativeRepeatCombatDecisionV31)
                return CheckpointKey.TurnSuccessorRepeat;
            if (selection is CampaignNativeSecondCombatDecisionV47 native)
            {
                var turn = Cna1979LandSequenceV4.CreateTurn(CampaignGameTurn.CurrentGameTurn(session));
                var occurrence = turn.Single(position => position.PositionId == native.PositionId);
                if (PendingOccurrenceTable.Find(occurrence.OperationStage, occurrence.ActorRole, initialTurn)
                    is { Slot: not CheckpointOccurrence.Legacy } owner && owner.CombatArms)
                    return new(owner.Slot, CheckpointMechanic.Assault);
            }
        }

        return CheckpointKey.Legacy;
    }

    internal static string? Derive(IReadOnlyList<LandSequencePosition> turn, string checkpointPositionId, PendingLastEvent last, bool isFirstTurn = true) =>
        DeriveKey(turn, checkpointPositionId, last, isFirstTurn).PendingName;

    private static CheckpointKey DeriveKey(IReadOnlyList<LandSequencePosition> turn, string checkpointPositionId, PendingLastEvent last, bool isFirstTurn)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var index = IndexOf(turn, checkpointPositionId);
        if (index < 0) throw new ArgumentException("Position is not in this turn.", nameof(checkpointPositionId));
        var at = turn[index];

        if (last == PendingLastEvent.MoveWithinPosition)
            return IsMovement(at) && FindCatalogOccurrence(at, isFirstTurn) is { Slot: not CheckpointOccurrence.Legacy } move
                ? new(move.Slot, CheckpointMechanic.Move) : CheckpointKey.Legacy;

        // A Repeat cursor returns to Movement while the existing runtime owns the occurrence.
        // This catalog-only overload classifies the cursor, not whether Repeat is admissible.
        // The history overload uses the accepted selection to preserve that ownership.
        if (last == PendingLastEvent.CycleRepeat)
            return IsMovement(at) && FindCatalogOccurrence(at, isFirstTurn) is { Slot: not CheckpointOccurrence.Legacy, CombatArms: true } repeat
                ? new(repeat.Slot, CheckpointMechanic.Assault) : CheckpointKey.Legacy;

        // A Reserve event either designated an element (cursor stays on Reserve Designation) or completed
        // the phase (cursor advanced; the generic completed-position path below applies).
        if (last == PendingLastEvent.ReserveWithinPosition && at.PhaseId == LandPhaseIds.ReserveDesignation
            && FindCatalogOccurrence(at, isFirstTurn) is { Slot: not CheckpointOccurrence.Legacy } reserve)
            return new(reserve.Slot, CheckpointMechanic.Reserve);

        if (index == 0 && isFirstTurn) return CheckpointKey.Legacy;
        var done = index == 0 ? Cna1979LandSequenceV4.CreateTurn(at.GameTurn - 1)[^1] : turn[index - 1];

        if (done.ActorRole is LandActorRole.FirstActingSide or LandActorRole.SecondActingSide)
        {
            if (FindCatalogOccurrence(done, isFirstTurn) is not { } occurrence) return CheckpointKey.Legacy;
            if (MechanicOf(done) is not { } mechanic) return CheckpointKey.Legacy;
            if (!occurrence.CombatArms && mechanic is Mechanic.CombatSelection or Mechanic.Combat or Mechanic.Truck or Mechanic.PostCombat)
                return CheckpointKey.Legacy;
            if (occurrence.Slot == CheckpointOccurrence.Legacy)
                return mechanic switch
                {
                    Mechanic.Truck => new(occurrence.Slot, CheckpointMechanic.TruckConvoyPass),
                    Mechanic.PostCombat => new(occurrence.Slot, CheckpointMechanic.PostCombatPass),
                    _ => CheckpointKey.Legacy,
                };
            return new(occurrence.Slot, mechanic switch
            {
                Mechanic.Reserve => CheckpointMechanic.Reserve,
                Mechanic.MovementCompletion => CheckpointMechanic.MovementCompletion,
                Mechanic.Breakdown => CheckpointMechanic.Breakdown,
                Mechanic.CombatSelection => CheckpointMechanic.CombatSelection,
                _ => CheckpointMechanic.Assault,
            });
        }

        return PendingPreambleTable.Find(done.OperationStage, done.PhaseId, done.SegmentId, isFirstTurn);
    }

    // Shared successor-turn addresses require an accepted head, not just a catalog cursor.
    // The role row binds the Reaction position, but cannot invent a legacy per-mechanic key.
    private static PendingOccurrence? FindCatalogOccurrence(LandSequencePosition position, bool isFirstTurn) =>
        PendingOccurrenceTable.Find(position.OperationStage, position.ActorRole, isFirstTurn) is { Slot: not CheckpointOccurrence.TurnSuccessor } occurrence
            ? occurrence : null;

    private static int IndexOf(IReadOnlyList<LandSequencePosition> turn, string positionId)
    {
        for (var i = 0; i < turn.Count; i++)
            if (turn[i].PositionId == positionId) return i;
        return -1;
    }

    private static bool IsMovement(LandSequencePosition p) =>
        p.PhaseId == LandPhaseIds.MovementAndCombat && p.SegmentId == LandSegmentIds.Movement;

    private static Mechanic? MechanicOf(LandSequencePosition p)
    {
        if (p.PhaseId == LandPhaseIds.ReserveDesignation) return Mechanic.Reserve;
        if (p.PhaseId == LandPhaseIds.MovementAndCombat)
        {
            if (p.SegmentId == LandSegmentIds.Movement) return Mechanic.MovementCompletion;
            if (p.SegmentId == LandSegmentIds.BreakdownDetermination) return Mechanic.Breakdown;
            if (p.SegmentId == LandSegmentIds.Combat && p.StepId == LandStepIds.PositionDetermination) return Mechanic.CombatSelection;
            return Mechanic.Combat;
        }
        if (p.PhaseId == LandPhaseIds.TruckConvoyMovement) return Mechanic.Truck;
        if (p.PhaseId == LandPhaseIds.CommonwealthRailMovement || p.PhaseId == LandPhaseIds.Repair || p.PhaseId == LandPhaseIds.Patrol)
            return Mechanic.PostCombat;
        return null;
    }
}
