using Cna.Core.Campaigns;
using Cna.Core.Rules;

namespace Cna.Core.Exercises.Sequencing;

/// <summary>
/// Derives pending ownership from accepted history and the catalog cursor. No retained
/// occurrence field participates in selecting a pending subtype (DET-001/DET-002).
/// </summary>
internal static class PendingFromCursor
{
    private enum Mechanic { Reserve, MovementCompletion, Breakdown, CombatSelection, Combat, Truck, PostCombat }

    /// <summary>The PendingDecision subtype name for a session, or null when no decision is pending.</summary>
    internal static string? Derive(ExerciseSession session, bool includeReaction = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.CurrentHistory is not { Count: > 0 } history) return null;
        var head = history[^1];
        var initialTurn = CampaignGameTurn.IsInitialTurn(session);
        if (head is CampaignNativeEndOfTurnV55 or CampaignNativeTurnInitiativeV56 or CampaignNativeNoObligationTurnPhaseV57
            || !initialTurn && head is CampaignNativeInitiativeDeclarationV49 or CampaignNativeWeatherDeterminationV50
                or CampaignNativeNoObligationOrganizationV51 or CampaignNativeNoObligationNavalConvoyArrivalV52
                or CampaignNativeNoObligationFleetAssignmentV53 or CampaignNativeNoObligationFleetRepairV54)
            return nameof(TurnBoundaryPending);
        if (!initialTurn && head is CampaignNativeSecondReserveV43 or CampaignNativeSecondMoveV44
            or CampaignNativeSecondMovementCompletedV45)
            return nameof(TurnSuccessorPending);

        // Reaction suspends Movement; a closed window returns to the same occurrence.
        if (includeReaction && head is CampaignNativeSecondMoveV44 { ReactionWindow: not null }
            or CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60 { WindowAfter: not null })
            return nameof(NativeReactionPending);

        // These events carry the next catalog cursor directly. Do not call QueryCheckpoint:
        // that method consumes Pending and its payload still comes from the retained slots (S4).
        var positionId = head switch
        {
            CampaignNativeSecondReserveV43 e => e.NextPositionId,
            CampaignNativeSecondMoveV44 e => e.PositionId,
            CampaignNativeReactionMoveV59 e => e.WindowAfter.ReactingPosition.SuspendedMovementPosition.PositionId,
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
            return Derive(turn, positionId, PendingLastEventClassifier.Classify(session), initialTurn);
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
            if (selection is CampaignNativeSecondCombatDecisionV47 native)
            {
                var turn = Cna1979LandSequenceV4.CreateTurn(CampaignGameTurn.CurrentGameTurn(session));
                var occurrence = turn.Single(position => position.PositionId == native.PositionId);
                if (PendingOccurrenceTable.Find(occurrence.OperationStage, occurrence.ActorRole, initialTurn)
                    is { Prefix: { } prefix, CombatArms: true })
                    return prefix + "AssaultPending";
            }
        }

        return null;
    }

    internal static string? Derive(IReadOnlyList<LandSequencePosition> turn, string checkpointPositionId, PendingLastEvent last, bool isFirstTurn = true)
    {
        ArgumentNullException.ThrowIfNull(turn);
        var index = IndexOf(turn, checkpointPositionId);
        if (index < 0) throw new ArgumentException("Position is not in this turn.", nameof(checkpointPositionId));
        var at = turn[index];

        if (last == PendingLastEvent.MoveWithinPosition)
            return IsMovement(at) && PendingOccurrenceTable.Find(at.OperationStage, at.ActorRole, isFirstTurn) is { Prefix: { } movePrefix }
                ? movePrefix + "MovePending" : null;

        // Repeat returns the cursor to Movement while the cycle's Assault runtime is retained; the
        // occurrence's Assault arm owns it. UNVERIFIED for non-legacy occurrences: S0 can only drive
        // a Repeat on the legacy first side (Pending null), so the non-legacy answer is a hypothesis.
        if (last == PendingLastEvent.CycleRepeat)
            return IsMovement(at) && PendingOccurrenceTable.Find(at.OperationStage, at.ActorRole, isFirstTurn) is { Prefix: { } repeatPrefix, CombatArms: true }
                ? repeatPrefix + "AssaultPending" : null;

        // A Reserve event either designated an element (cursor stays on Reserve Designation) or completed
        // the phase (cursor advanced; the generic completed-position path below applies).
        if (last == PendingLastEvent.ReserveWithinPosition && at.PhaseId == LandPhaseIds.ReserveDesignation
            && PendingOccurrenceTable.Find(at.OperationStage, at.ActorRole, isFirstTurn) is { Prefix: { } reservePrefix })
            return reservePrefix + "ReservePending";

        if (index == 0 && isFirstTurn) return null;
        var done = index == 0 ? Cna1979LandSequenceV4.CreateTurn(at.GameTurn - 1)[^1] : turn[index - 1];

        if (done.ActorRole is LandActorRole.FirstActingSide or LandActorRole.SecondActingSide)
        {
            if (PendingOccurrenceTable.Find(done.OperationStage, done.ActorRole, isFirstTurn) is not { } occurrence) return null;
            if (MechanicOf(done) is not { } mechanic) return null;
            if (!occurrence.CombatArms && mechanic is Mechanic.CombatSelection or Mechanic.Combat or Mechanic.Truck or Mechanic.PostCombat)
                return null;
            if (occurrence.Prefix is null)
                return mechanic switch { Mechanic.Truck => "TruckConvoyPassPending", Mechanic.PostCombat => "PostCombatPassPending", _ => null };
            return mechanic switch
            {
                Mechanic.Reserve => occurrence.Prefix + "ReservePending",
                Mechanic.MovementCompletion => occurrence.Prefix + "MovementCompletionPending",
                Mechanic.Breakdown => occurrence.Prefix + "BreakdownPending",
                Mechanic.CombatSelection => occurrence.Prefix + "CombatSelectionPending",
                _ => occurrence.Prefix + "AssaultPending",
            };
        }

        return PendingPreambleTable.Find(done.OperationStage, done.PhaseId, done.SegmentId, isFirstTurn);
    }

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
