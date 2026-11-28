using Cna.Core.Campaigns;
using Cna.Core.Rules;

namespace Cna.Core.Exercises.Sequencing;

// Selection is history-derived. Retained fields only validate and supply the selected payload.
internal static class CheckpointDispatch
{
    internal static CheckpointKey Resolve(ExerciseSession session)
    {
        try
        {
            var key = PendingFromCursor.DeriveKey(session);
            var history = session.CurrentHistory;
            if (key == CheckpointKey.Legacy)
                return history.Any(IsNativeOccurrenceEvent) ? CheckpointKey.Invalid : key;
            var head = history[^1];
            var (predecessor, retainedHead) = RetainedBinding(session, key);
            if (predecessor is null || history.Count != predecessor.CurrentHistory.Count + 1
                || !history.Take(history.Count - 1).SequenceEqual(predecessor.CurrentHistory))
                return CheckpointKey.Invalid;
            if (!Equals(head, retainedHead) || !NativeStampBinds(session, predecessor, head))
                return CheckpointKey.Invalid;
            if (key.Mechanic is CheckpointMechanic.TurnBoundary or CheckpointMechanic.TurnSuccessor
                && !HistoryOnlyCursorBinds(predecessor, head)) return CheckpointKey.Invalid;
            if (head is CampaignNativeSecondMoveV44 { ReactionWindow: not null }
                or CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60)
            {
                if (!ReactionHeadBinds(session, predecessor, key)) return CheckpointKey.Invalid;
            }
            return key;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or ArithmeticException
            or System.Text.Json.JsonException or InvalidCampaignHistoryException or KeyNotFoundException)
        { return CheckpointKey.Invalid; }
    }

    private static (ExerciseSession? Predecessor, object? Head) RetainedBinding(ExerciseSession session, CheckpointKey key)
    {
        if (key.Mechanic is CheckpointMechanic.NativeReaction or CheckpointMechanic.Move)
        {
            if (session.CurrentHistory[^1] is CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60)
                return (session.NativeReactionPredecessor, session.CurrentHistory[^1]);
            if (key.Mechanic == CheckpointMechanic.NativeReaction)
                key = key with { Mechanic = CheckpointMechanic.Move };
        }
        return key switch
        {
            { Mechanic: CheckpointMechanic.TurnBoundary or CheckpointMechanic.TurnSuccessor } =>
                (session.TurnBoundaryPredecessor, session.CurrentHistory[^1]),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Assault } =>
                (session.StageEntrySecondAssaultPredecessor, session.CurrentStageEntrySecondAssault is { Events.Count: > 0 } runtime ? runtime.Events[^1] : null),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.NoAttack } =>
                (session.StageEntrySecondNoAttackPredecessor, session.CurrentStageEntrySecondNoAttackCompletion),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.CombatSelection } =>
                (session.StageEntrySecondCombatSelectionPredecessor, session.CurrentStageEntrySecondCombatDecision?.Decision),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Breakdown } =>
                (session.StageEntrySecondBreakdownPredecessor, session.CurrentStageEntrySecondBreakdown),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.MovementCompletion } =>
                (session.StageEntrySecondMovementCompletionPredecessor, session.CurrentStageEntrySecondMovementCompletion),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Move } =>
                (session.StageEntrySecondMovePredecessor, session.CurrentStageEntrySecondMove),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Reserve } =>
                (session.StageEntrySecondReservePredecessor, session.CurrentStageEntrySecondReserve),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Assault } =>
                (session.StageEntryAssaultPredecessor, session.CurrentStageEntryAssault is { Events.Count: > 0 } runtime ? runtime.Events[^1] : null),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.NoAttack } =>
                (session.StageEntryNoAttackPredecessor, session.CurrentStageEntryNoAttackCompletion),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Assault } =>
                (session.SecondAssaultPredecessor, session.CurrentSecondAssault is { Events.Count: > 0 } runtime ? runtime.Events[^1] : null),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.NoAttack } =>
                (session.SecondNoAttackPredecessor, session.CurrentSecondNoAttackCompletion),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.CombatSelection } =>
                (session.SecondCombatSelectionPredecessor, session.CurrentSecondCombatDecision?.Decision),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Breakdown } =>
                (session.SecondBreakdownPredecessor, session.CurrentSecondBreakdown),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.MovementCompletion } =>
                (session.SecondMovementCompletionPredecessor, session.CurrentSecondMovementCompletion),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Move } =>
                (session.SecondMovePredecessor, session.CurrentSecondMove),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Reserve } =>
                (session.SecondReservePredecessor, session.CurrentSecondReserve),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Breakdown } =>
                (session.ThirdStageSecondBreakdownPredecessor, session.CurrentThirdStageSecondBreakdown),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.MovementCompletion } =>
                (session.ThirdStageSecondMovementCompletionPredecessor, session.CurrentThirdStageSecondMovementCompletion),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Move } =>
                (session.ThirdStageSecondMovePredecessor, session.CurrentThirdStageSecondMove),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Reserve } =>
                (session.ThirdStageSecondReservePredecessor, session.CurrentThirdStageSecondReserve),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Assault } =>
                (session.ThirdStageSecondAssaultPredecessor, session.CurrentThirdStageSecondAssault is { Events.Count: > 0 } runtime ? runtime.Events[^1] : null),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.NoAttack } =>
                (session.ThirdStageSecondNoAttackPredecessor, session.CurrentThirdStageSecondNoAttackCompletion),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.CombatSelection } =>
                (session.ThirdStageSecondCombatSelectionPredecessor, session.CurrentThirdStageSecondCombatDecision?.Decision),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Assault } =>
                (session.ThirdStageAssaultPredecessor, session.CurrentThirdStageAssault is { Events.Count: > 0 } runtime ? runtime.Events[^1] : null),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.NoAttack } =>
                (session.ThirdStageNoAttackPredecessor, session.CurrentThirdStageNoAttackCompletion),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.CombatSelection } =>
                (session.ThirdStageCombatSelectionPredecessor, session.CurrentThirdStageCombatDecision?.Decision),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Breakdown } =>
                (session.ThirdStageBreakdownPredecessor, session.CurrentThirdStageBreakdown),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.MovementCompletion } =>
                (session.ThirdStageMovementCompletionPredecessor, session.CurrentThirdStageMovementCompletion),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Move } =>
                (session.ThirdStageMovePredecessor, session.CurrentThirdStageMove),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Reserve } =>
                (session.ThirdStageReservePredecessor, session.CurrentThirdStageReserve),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.FleetRepair } =>
                (session.ThirdStageNoObligationFleetRepairPredecessor, session.CurrentThirdStageNoObligationFleetRepair),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.FleetAssignment } =>
                (session.ThirdStageNoObligationFleetAssignmentPredecessor, session.CurrentThirdStageNoObligationFleetAssignment),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.NavalConvoyArrival } =>
                (session.ThirdStageNoObligationNavalConvoyArrivalPredecessor, session.CurrentThirdStageNoObligationNavalConvoyArrival),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.Organization } =>
                (session.ThirdStageNoObligationOrganizationPredecessor, session.CurrentThirdStageNoObligationOrganization),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.Weather } =>
                (session.ThirdStageWeatherPredecessor, session.CurrentThirdStageWeather),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.InitiativeDeclaration } =>
                (session.ThirdStageInitiativeDeclarationPredecessor, session.CurrentThirdStageInitiativeDeclaration),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.FleetRepair } =>
                (session.NoObligationFleetRepairPredecessor, session.CurrentNoObligationFleetRepair),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.FleetAssignment } =>
                (session.NoObligationFleetAssignmentPredecessor, session.CurrentNoObligationFleetAssignment),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.NavalConvoyArrival } =>
                (session.NoObligationNavalConvoyArrivalPredecessor, session.CurrentNoObligationNavalConvoyArrival),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.Organization } =>
                (session.NoObligationOrganizationPredecessor, session.CurrentNoObligationOrganization),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.Weather } =>
                (session.StageEntryWeatherPredecessor, session.CurrentStageEntryWeather),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.InitiativeDeclaration } =>
                (session.InitiativeDeclarationPredecessor, session.CurrentInitiativeDeclaration),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.CombatSelection } =>
                (session.StageEntryCombatSelectionPredecessor, session.CurrentStageEntryCombatDecision?.Decision),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Breakdown } =>
                (session.StageEntryBreakdownPredecessor, session.CurrentStageEntryBreakdown),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.MovementCompletion } =>
                (session.StageEntryMovementCompletionPredecessor, session.CurrentStageEntryMovementCompletion),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Move } =>
                (session.StageEntryMovePredecessor, session.CurrentStageEntryMove),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Reserve } =>
                (session.StageEntryReservePredecessor, session.CurrentStageEntryReserve),
            { Occurrence: CheckpointOccurrence.Legacy, Mechanic: CheckpointMechanic.PostCombatPass } =>
                (session.PostCombatPassPredecessor, session.CurrentPostCombatPass),
            { Occurrence: CheckpointOccurrence.Legacy, Mechanic: CheckpointMechanic.TruckConvoyPass } =>
                (session.TruckConvoyPassPredecessor, session.CurrentTruckConvoyPass),
            _ => (null, null),
        };
    }

    private static bool IsNativeOccurrenceEvent(object value) => value is
        CampaignNativeTruckConvoyPassV41 or CampaignNativePostCombatPassV42
        or CampaignNativeSecondReserveV43 or CampaignNativeSecondMoveV44
        or CampaignNativeSecondMovementCompletedV45 or CampaignNativeSecondBreakdownV46
        or CampaignNativeSecondCombatDecisionV47 or CampaignNativeInitiativeDeclarationV49
        or CampaignNativeWeatherDeterminationV50 or CampaignNativeNoObligationOrganizationV51
        or CampaignNativeNoObligationNavalConvoyArrivalV52 or CampaignNativeNoObligationFleetAssignmentV53
        or CampaignNativeNoObligationFleetRepairV54 or CampaignNativeEndOfTurnV55
        or CampaignNativeTurnInitiativeV56 or CampaignNativeNoObligationTurnPhaseV57
        or CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60;

    private static bool NativeStampBinds(ExerciseSession session, ExerciseSession predecessor, object head)
    {
        // The same version/campaign and prior-event link must describe the retained head and
        // the immediate history prefix. Rollover stamps bind the turn BEFORE the increment.
        (string CampaignId, long PriorVersion, string? PriorHash, int? GameTurn)? stamp = head switch
        {
            CampaignNativeCombatNoAttackCompletionV13 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatBarrageV14 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatRetreatDeclineV15 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatRetreatMoveV16 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatForceSealV17 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatForceCompletionV18 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatForceCancellationV19 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatAntiArmorV20 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatCancelledAssaultV21 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatAssaultResultV22 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatRetreatAfterAssaultV23 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatSettlementV24 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatCustodyDispositionV25 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatSuccessorV26 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeReserveReleaseEventV27 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCycleControlV28 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeCombatRbaCancellationV33 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeTruckConvoyPassV41 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, null),
            CampaignNativePostCombatPassV42 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, null),
            CampaignNativeSecondReserveV43 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, null),
            CampaignNativeSecondMoveV44 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, null),
            CampaignNativeSecondMovementCompletedV45 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, null),
            CampaignNativeSecondBreakdownV46 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, null),
            CampaignNativeSecondCombatDecisionV47 value => (value.CampaignId, value.PriorStateVersion, null, null),
            CampaignNativeInitiativeDeclarationV49 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeWeatherDeterminationV50 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeNoObligationOrganizationV51 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeNoObligationNavalConvoyArrivalV52 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeNoObligationFleetAssignmentV53 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeNoObligationFleetRepairV54 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeEndOfTurnV55 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeTurnInitiativeV56 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            CampaignNativeNoObligationTurnPhaseV57 value => (value.CampaignId, value.PriorStateVersion, value.PriorEventHash, value.GameTurn),
            _ => null,
        };
        if (stamp is not { } binding) return true;
        return binding.CampaignId == session.CurrentSnapshot.CampaignId
            && binding.PriorVersion == predecessor.CurrentContacts.AuthorityVersion
            && checked(binding.PriorVersion + 1) == session.CurrentContacts.AuthorityVersion
            && (binding.GameTurn is null || binding.GameTurn == CampaignGameTurn.CurrentGameTurn(predecessor))
            && (binding.PriorHash is null || binding.PriorHash == TurnBoundaryCanonical.Hash(
                CampaignCurrentEventSerializer.Serialize(predecessor.CurrentHistory[^1], predecessor.Context)));
    }

    private static bool HistoryOnlyCursorBinds(ExerciseSession predecessor, object head)
    {
        // These families retain only the chronological head. Unlike the occurrence slots,
        // there is no independent retained event object to bind to, so check the catalog edge.
        var before = predecessor.CurrentHistory[^1] switch
        {
            CampaignNativePostCombatPassV42 value => value.NextPositionId,
            CampaignNativeSecondReserveV43 value => value.NextPositionId,
            CampaignNativeSecondMoveV44 value => value.PositionId,
            CampaignNativeSecondMovementCompletedV45 value => value.NextPositionId,
            var boundary => CampaignGameTurn.BoundaryInfo(boundary).NextPositionId,
        };
        var (positionId, nextPositionId, within) = head switch
        {
            CampaignNativeSecondReserveV43 value => (value.PositionId, value.NextPositionId, !value.Completed),
            CampaignNativeSecondMoveV44 value => (value.PositionId, value.PositionId, true),
            CampaignNativeSecondMovementCompletedV45 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeInitiativeDeclarationV49 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeWeatherDeterminationV50 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeNoObligationOrganizationV51 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeNoObligationNavalConvoyArrivalV52 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeNoObligationFleetAssignmentV53 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeNoObligationFleetRepairV54 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeEndOfTurnV55 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeTurnInitiativeV56 value => (value.PositionId, value.NextPositionId, false),
            CampaignNativeNoObligationTurnPhaseV57 value => (value.PositionId, value.NextPositionId, false),
            _ => throw new InvalidOperationException("Unsupported history-only cursor."),
        };
        if (positionId != before) return false;
        var position = Cna1979LandSequenceV4.CreateTurn(CampaignGameTurn.CurrentGameTurn(predecessor))
            .Single(value => value.PositionId == positionId);
        return nextPositionId == (within ? positionId : Cna1979LandSequenceV4.GetNext(position).PositionId);
    }

    private static bool ReactionHeadBinds(ExerciseSession session, ExerciseSession predecessor, CheckpointKey key)
    {
        if (session.NativeReaction is not { } cut) return false;
        var head = session.CurrentHistory[^1];
        var gameTurn = CampaignGameTurn.CurrentGameTurn(session);
        var stamp = head switch
        {
            CampaignNativeSecondMoveV44 moved => (moved.CampaignId, moved.PriorStateVersion, moved.PriorEventHash, moved.ReactionWindow!.WindowId, gameTurn),
            CampaignNativeReactionMoveV59 moved => (moved.CampaignId, moved.PriorStateVersion, moved.PriorEventHash, moved.WindowId, moved.GameTurn),
            CampaignNativeReactionClosedV60 closed => (closed.CampaignId, closed.PriorStateVersion, closed.PriorEventHash, closed.WindowId, closed.GameTurn),
            _ => throw new InvalidOperationException("Not a Reaction event."),
        };
        if (stamp.CampaignId != session.CurrentSnapshot.CampaignId
            || stamp.PriorStateVersion != predecessor.CurrentContacts.AuthorityVersion
            || cut.StateVersion != session.CurrentContacts.AuthorityVersion
            || stamp.Item5 != gameTurn || cut.WindowId != stamp.WindowId
            || stamp.PriorEventHash != TurnBoundaryCanonical.Hash(CampaignCurrentEventSerializer.Serialize(predecessor.CurrentHistory[^1], predecessor.Context)))
            return false;
        if (head is not CampaignNativeSecondMoveV44 && predecessor.NativeReaction is not { IsOpen: true }) return false;
        if (head is not CampaignNativeSecondMoveV44 && predecessor.NativeReaction!.WindowId != stamp.WindowId) return false;
        var position = cut.Trigger.ReactionWindow!.ReactingPosition.SuspendedMovementPosition;
        if (position.GameTurn != gameTurn || position.PositionId != cut.PositionId
            || PendingOccurrenceTable.Find(position.OperationStage, position.ActorRole, CampaignGameTurn.IsInitialTurn(session))?.Slot != key.Occurrence)
            return false;
        cut.Trigger.ReactionWindow.ValidateIdentities(stamp.CampaignId, session.CurrentSnapshot.RulesetHash);
        cut.Window?.ValidateIdentities(stamp.CampaignId, session.CurrentSnapshot.RulesetHash);
        return head is CampaignNativeSecondMoveV44
            || CampaignExercises.ReconstructNativeReaction(session, includeStreamHash: false, predecessorVerified: true).IsVerified;
    }
}
