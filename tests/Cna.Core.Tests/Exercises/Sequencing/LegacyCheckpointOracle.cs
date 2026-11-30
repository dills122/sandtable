using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Frozen S4 baseline from 4378b4ad. Query payload and dispatch are unchanged.
// Reconstruction dispatch preserves the old subtype arms; those call the unchanged
// production payload routines so we compare outcomes without duplicating replay rules.
internal static class LegacyCheckpointOracle
{
    internal static ExerciseCheckpoint QueryCheckpoint(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.SourceTurn is { } sourceTurn) return new ExerciseCheckpoint(sourceTurn);
        if (session.SourceAuthority is { } sourceAuthority) return new ExerciseCheckpoint(sourceAuthority);
        if (session.Pregame is { } pregame) return new ExerciseCheckpoint(pregame);
        // S3: the accepted history cursor selects Pending. The selected arm still reads its
        // retained payload; S4 migrates this dispatch separately.
        // Exhaustiveness: every PendingDecision subtype (PendingDecision.cs) has a case
        // below -- one case per sealed record there, no wildcard/default arm.
        // This stays a switch STATEMENT rather than a switch EXPRESSION on purpose: converting
        // it to `session.Pending switch { ... }` so the compiler could flag a future missing
        // case via CS8509 was tried and reverted, because Roslyn's switch-expression
        // completeness check does not recognize sealed-record/class hierarchies as closed --
        // CS8509 ("not exhaustive") fires on a bare type-pattern switch over such a hierarchy
        // even when every subtype is already covered (confirmed with a minimal repro: 3
        // sealed records under one abstract record, all 3 matched, still CS8509). Since
        // Directory.Build.props already sets <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
        // repo-wide, that conversion simply fails to build; the only way to silence it is a wildcard arm,
        // which is exactly the runtime-only safety net this hardening was meant to remove.
        // So: no case here is missing today, and a future missing case for a new subtype
        // still needs a human (or a test) to catch, not the compiler -- there is currently no
        // C# construct that enforces this at compile time without reintroducing a wildcard.
        // E4b: the head of an open or just-closed Reaction cut owns the checkpoint.
        if (session.NativeReaction is { } nativeReaction)
            return nativeReaction.Checkpoint(session.CurrentSnapshot);
        switch (LegacyPendingOracle.Resolve(session))
        {
            case NativeReactionPending:
                throw new InvalidOperationException("An open native Reaction window must retain its cut.");
            case TurnBoundaryPending:
                return new ExerciseCheckpoint(CampaignGameTurn.BoundaryInfo(session.CurrentHistory[^1]), session.CurrentSnapshot);
            case TurnSuccessorPending:
                return session.CurrentHistory[^1] switch
                {
                    CampaignNativeSecondReserveV43 reserve => new ExerciseCheckpoint(reserve, session.CurrentSnapshot),
                    CampaignNativeSecondMoveV44 move => new ExerciseCheckpoint(move, session.CurrentSnapshot),
                    CampaignNativeSecondMovementCompletedV45 done => new ExerciseCheckpoint(done, session.CurrentSnapshot),
                    _ => throw new InvalidOperationException("Unsupported successor-turn head."),
                };
            case StageEntrySecondAssaultPending:
                return ExerciseCheckpoint.ForSecondAssault(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection)!);
            case StageEntrySecondNoAttackPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection)!);
            case StageEntrySecondCombatSelectionPending:
                return new ExerciseCheckpoint(session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection)!);
            case StageEntrySecondBreakdownPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown)!, session.CurrentSnapshot);
            case StageEntrySecondMovementCompletionPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.MovementCompletion)!, session.CurrentSnapshot);
            case StageEntrySecondMovePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move)!, session.CurrentSnapshot);
            case StageEntrySecondReservePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve)!, session.CurrentSnapshot);
            case StageEntryAssaultPending:
                return ExerciseCheckpoint.ForSecondAssault(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection)!);
            case StageEntryNoAttackPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection)!);
            case SecondAssaultPending:
                return ExerciseCheckpoint.ForSecondAssault(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault)!, session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection)!);
            case SecondNoAttackPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.Second, CheckpointMechanic.NoAttack)!, session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection)!);
            case SecondCombatSelectionPending:
                return new ExerciseCheckpoint(session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection)!);
            case SecondBreakdownPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.Second, CheckpointMechanic.Breakdown)!, session.CurrentSnapshot);
            case SecondMovementCompletionPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.Second, CheckpointMechanic.MovementCompletion)!, session.CurrentSnapshot);
            case SecondMovePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.Second, CheckpointMechanic.Move)!, session.CurrentSnapshot);
            case SecondReservePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.Second, CheckpointMechanic.Reserve)!, session.CurrentSnapshot);
            case ThirdStageSecondBreakdownPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Breakdown)!, session.CurrentSnapshot);
            case ThirdStageSecondMovementCompletionPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.MovementCompletion)!, session.CurrentSnapshot);
            case ThirdStageSecondMovePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Move)!, session.CurrentSnapshot);
            case ThirdStageSecondReservePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve)!, session.CurrentSnapshot);
            case ThirdStageSecondAssaultPending:
                return ExerciseCheckpoint.ForSecondAssault(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection)!);
            case ThirdStageSecondNoAttackPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.NoAttack)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection)!);
            case ThirdStageSecondCombatSelectionPending:
                return new ExerciseCheckpoint(session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection)!);
            case ThirdStageAssaultPending:
                return ExerciseCheckpoint.ForSecondAssault(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection)!);
            case ThirdStageNoAttackPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.NoAttack)!,
                    session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection)!);
            case ThirdStageCombatSelectionPending:
                return new ExerciseCheckpoint(session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection)!);
            case ThirdStageBreakdownPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Breakdown)!, session.CurrentSnapshot);
            case ThirdStageMovementCompletionPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.MovementCompletion)!, session.CurrentSnapshot);
            case ThirdStageMovePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move)!, session.CurrentSnapshot);
            case ThirdStageReservePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve)!, session.CurrentSnapshot);
            case ThirdStageNoObligationFleetRepairPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationFleetRepairV54>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair)!, session.CurrentSnapshot);
            case ThirdStageNoObligationFleetAssignmentPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationFleetAssignmentV53>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment)!, session.CurrentSnapshot);
            case ThirdStageNoObligationNavalConvoyArrivalPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationNavalConvoyArrivalV52>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival)!, session.CurrentSnapshot);
            case ThirdStageNoObligationOrganizationPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationOrganizationV51>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization)!, session.CurrentSnapshot);
            case ThirdStageWeatherPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeWeatherDeterminationV50>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather)!, session.CurrentSnapshot);
            case ThirdStageInitiativeDeclarationPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration)!, session.CurrentSnapshot);
            case NoObligationFleetRepairPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationFleetRepairV54>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair)!, session.CurrentSnapshot);
            case NoObligationFleetAssignmentPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationFleetAssignmentV53>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment)!, session.CurrentSnapshot);
            case NoObligationNavalConvoyArrivalPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationNavalConvoyArrivalV52>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival)!, session.CurrentSnapshot);
            case NoObligationOrganizationPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeNoObligationOrganizationV51>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization)!, session.CurrentSnapshot);
            case StageEntryWeatherPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeWeatherDeterminationV50>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather)!, session.CurrentSnapshot);
            case InitiativeDeclarationPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration)!, session.CurrentSnapshot);
            case StageEntryCombatSelectionPending:
                return new ExerciseCheckpoint(session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection)!);
            case StageEntryBreakdownPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown)!, session.CurrentSnapshot);
            case StageEntryMovementCompletionPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMovementCompletedV45>(CheckpointOccurrence.StageEntry, CheckpointMechanic.MovementCompletion)!, session.CurrentSnapshot);
            case StageEntryMovePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondMoveV44>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Move)!, session.CurrentSnapshot);
            case StageEntryReservePending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve)!, session.CurrentSnapshot);
            case PostCombatPassPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativePostCombatPassV42>(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass)!, session.CurrentSnapshot);
            case TruckConvoyPassPending:
                return new ExerciseCheckpoint(session.RetainedEvent<CampaignNativeTruckConvoyPassV41>(CheckpointOccurrence.Legacy, CheckpointMechanic.TruckConvoyPass)!, session.CurrentSnapshot);
        }
        if (session.CurrentPostRepeatEvents.Count > 0
            && session.CurrentPostRepeat?.ActiveAssault is null)
        {
            var decision = session.CurrentCombatDecision!;
            var later = session.CurrentPostRepeat!;
            return session.CurrentPostRepeatEvents[^1] switch
            {
                CampaignNativeReserveReleaseEventV27 =>
                    new ExerciseCheckpoint(later.Release, decision),
                CampaignNativeCycleControlV28 control =>
                    new ExerciseCheckpoint(control, decision),
                CampaignNativeRepeatMovementV29 movement =>
                    new ExerciseCheckpoint(movement, decision),
                CampaignNativeRepeatBreakdownV30 breakdown =>
                    new ExerciseCheckpoint(breakdown, decision),
                CampaignNativeRepeatCombatDecisionV31 selection =>
                    new ExerciseCheckpoint(selection, decision),
                CampaignNativeRepeatCombatNoAttackV32 laterCompletion =>
                    new ExerciseCheckpoint(laterCompletion, decision),
                _ => throw new InvalidCampaignHistoryException(
                    "Later cycle checkpoint has an unsupported event."),
            };
        }
        if (session.CurrentRepeatAssault is { Release: { } repeatedRelease }
            && (session.CurrentRepeatAssaultEvents is [.., CampaignNativeReserveReleaseEventV27]
                || session.CurrentPostRepeatEvents is [.., CampaignNativeReserveReleaseEventV27]))
            return new ExerciseCheckpoint(
                session.CurrentPostRepeat?.Release ?? repeatedRelease,
                session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Control is { } repeatedControl)
            return new ExerciseCheckpoint(repeatedControl, session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.RbaCancellation is { } repeatedRbaCancellation)
            return new ExerciseCheckpoint(repeatedRbaCancellation,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.CancelledAssault is { } repeatedCancelled)
            return new ExerciseCheckpoint(repeatedCancelled,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Successor is { } repeatedSuccessor)
            return new ExerciseCheckpoint(repeatedSuccessor,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Custody is { } repeatedCustody)
            return new ExerciseCheckpoint(repeatedCustody,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Settlement is { } repeatedSettlement)
            return new ExerciseCheckpoint(repeatedSettlement,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.PostResultRetreat is { } repeatedPostResult)
            return new ExerciseCheckpoint(repeatedPostResult,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Result is { } repeatedResult)
            return new ExerciseCheckpoint(repeatedResult,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.AntiArmor is { } repeatedAntiArmor)
            return new ExerciseCheckpoint(repeatedAntiArmor,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.ForceCancellation is { } repeatedCancellation)
            return new ExerciseCheckpoint(repeatedCancellation,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.ForceCompletion is { } repeatedForceCompletion)
            return new ExerciseCheckpoint(repeatedForceCompletion,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Seals is { Count: > 0 } repeatedSeals)
            return new ExerciseCheckpoint(repeatedSeals[^1],
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Decline is { } repeatedDecline)
            return new ExerciseCheckpoint(repeatedDecline,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.RetreatMoves is { Count: > 0 } repeatedMoves)
            return new ExerciseCheckpoint(repeatedMoves[^1],
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatAssault?.Barrage is { } repeatedBarrage)
            return new ExerciseCheckpoint(repeatedBarrage,
                (session.CurrentPostRepeat?.Selection ?? session.CurrentRepeatCombatSelection!), session.CurrentSnapshot);
        if (session.CurrentRepeatNoAttack is { } repeatNoAttack)
            return new ExerciseCheckpoint(repeatNoAttack,
                session.CurrentCombatDecision!);
        if (session.CurrentRepeatCombatSelection is { } repeatSelection)
            return new ExerciseCheckpoint(repeatSelection,
                session.CurrentCombatDecision!);
        if (session.CurrentRepeatBreakdown is { } repeatBreakdown)
            return new ExerciseCheckpoint(repeatBreakdown, session.CurrentCombatDecision!);
        if (session.CurrentRepeatMove is { } repeatedMove)
            return new ExerciseCheckpoint(repeatedMove, session.CurrentCombatDecision!);
        if (session.CurrentCycleControl is { } cycleControl)
            return new ExerciseCheckpoint(cycleControl, session.CurrentCombatDecision!);
        if (session.CurrentReserveRelease is { } reserveRelease)
            return new ExerciseCheckpoint(reserveRelease, session.CurrentCombatDecision!);
        if (session.CurrentCombatSuccessor is { } successor)
            return new ExerciseCheckpoint(successor, session.CurrentCombatDecision!);
        if (session.CurrentCombatCustodyDisposition is { } custody)
            return new ExerciseCheckpoint(custody, session.CurrentCombatDecision!);
        if (session.CurrentCombatSettlement is { } settlement)
            return new ExerciseCheckpoint(settlement, session.CurrentCombatDecision!);
        if (session.CurrentCombatPostResultRetreat is { } postResultRetreat)
            return new ExerciseCheckpoint(postResultRetreat, session.CurrentCombatDecision!);
        if (session.CurrentCombatAssaultResult is { } result)
            return new ExerciseCheckpoint(result, session.CurrentCombatDecision!);
        if (session.CurrentCombatCancelledAssault is { } cancelledAssault)
            return new ExerciseCheckpoint(cancelledAssault, session.CurrentCombatDecision!);
        if (session.CurrentCombatAntiArmor is { } antiArmor)
            return new ExerciseCheckpoint(antiArmor, session.CurrentCombatDecision!);
        if (session.CurrentCombatForceCancellation is { } forceCancellation)
            return new ExerciseCheckpoint(forceCancellation, session.CurrentCombatDecision!);
        if (session.CurrentCombatForceCompletion is { } forceCompletion)
            return new ExerciseCheckpoint(forceCompletion, session.CurrentCombatDecision!);
        if (session.CurrentCombatForceSeals.Count > 0)
            return new ExerciseCheckpoint(session.CurrentCombatForceSeals[^1],
                session.CurrentCombatDecision!);
        if (session.CurrentCombatRbaCancellation is { } rbaCancellation)
            return new ExerciseCheckpoint(rbaCancellation, session.CurrentCombatDecision!);
        if (session.CurrentCombatRetreatDecline is { } decline)
            return new ExerciseCheckpoint(decline, session.CurrentCombatDecision!);
        if (session.CurrentCombatRetreatMove is { } retreatMove)
            return new ExerciseCheckpoint(retreatMove, session.CurrentCombatDecision!);
        if (session.CurrentNoAttackCompletion is { } completion)
            return new ExerciseCheckpoint(completion, session.CurrentCombatDecision!);
        if (session.CurrentCombatBarrage is { } barrage)
            return new ExerciseCheckpoint(barrage, session.CurrentCombatDecision!);
        return session.CurrentCombatDecision is { } selected
            ? new ExerciseCheckpoint(selected)
            : new ExerciseCheckpoint(session.CurrentSnapshot);
    }

    internal static (CheckpointKey Key, string Arm) ReconstructionSelection(ExerciseSession session)
    {
        if (session.CurrentHistory is { Count: > 0 } history && history.Any(e => e is CampaignNativeEndOfTurnV55))
        {
            if (history[^1] is CampaignNativeSecondMoveV44 { ReactionWindow: not null })
                return (CheckpointKey.TurnSuccessor, nameof(TurnSuccessorPending));
            if (history[^1] is CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60)
                return (CheckpointKey.TurnSuccessorReaction, nameof(NativeReactionPending));
        }
        var pending = session.NativeReaction is { Last: CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60 }
            ? new NativeReactionPending(session.NativeReaction?.OpenPredecessor) : LegacyPendingOracle.Resolve(session, false);
        return pending switch
        {
            NativeReactionPending => (new CheckpointKey(ReactionOccurrence(session), CheckpointMechanic.NativeReaction), nameof(NativeReactionPending)),
            TurnBoundaryPending => (new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary), nameof(TurnBoundaryPending)),
            TurnSuccessorPending => (new CheckpointKey(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.TurnSuccessor), nameof(TurnSuccessorPending)),
            StageEntrySecondAssaultPending => (new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault), nameof(StageEntrySecondAssaultPending)),
            StageEntrySecondNoAttackPending => (new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack), nameof(StageEntrySecondNoAttackPending)),
            StageEntrySecondCombatSelectionPending => (new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection), nameof(StageEntrySecondCombatSelectionPending)),
            StageEntrySecondBreakdownPending => (new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown), nameof(StageEntrySecondBreakdownPending)),
            StageEntrySecondMovementCompletionPending => (new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.MovementCompletion), nameof(StageEntrySecondMovementCompletionPending)),
            StageEntrySecondMovePending => (new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move), nameof(StageEntrySecondMovePending)),
            StageEntrySecondReservePending => (new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve), nameof(StageEntrySecondReservePending)),
            StageEntryAssaultPending => (new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault), nameof(StageEntryAssaultPending)),
            StageEntryNoAttackPending => (new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack), nameof(StageEntryNoAttackPending)),
            SecondAssaultPending => (new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Assault), nameof(SecondAssaultPending)),
            SecondNoAttackPending => (new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.NoAttack), nameof(SecondNoAttackPending)),
            SecondCombatSelectionPending => (new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection), nameof(SecondCombatSelectionPending)),
            SecondBreakdownPending => (new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Breakdown), nameof(SecondBreakdownPending)),
            SecondMovementCompletionPending => (new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.MovementCompletion), nameof(SecondMovementCompletionPending)),
            SecondMovePending => (new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Move), nameof(SecondMovePending)),
            SecondReservePending => (new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Reserve), nameof(SecondReservePending)),
            ThirdStageSecondBreakdownPending => (new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Breakdown), nameof(ThirdStageSecondBreakdownPending)),
            ThirdStageSecondMovementCompletionPending => (new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.MovementCompletion), nameof(ThirdStageSecondMovementCompletionPending)),
            ThirdStageSecondMovePending => (new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Move), nameof(ThirdStageSecondMovePending)),
            ThirdStageSecondReservePending => (new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve), nameof(ThirdStageSecondReservePending)),
            ThirdStageSecondAssaultPending => (new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault), nameof(ThirdStageSecondAssaultPending)),
            ThirdStageSecondNoAttackPending => (new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.NoAttack), nameof(ThirdStageSecondNoAttackPending)),
            ThirdStageSecondCombatSelectionPending => (new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection), nameof(ThirdStageSecondCombatSelectionPending)),
            ThirdStageAssaultPending => (new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault), nameof(ThirdStageAssaultPending)),
            ThirdStageNoAttackPending => (new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.NoAttack), nameof(ThirdStageNoAttackPending)),
            ThirdStageCombatSelectionPending => (new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection), nameof(ThirdStageCombatSelectionPending)),
            ThirdStageBreakdownPending => (new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Breakdown), nameof(ThirdStageBreakdownPending)),
            ThirdStageMovementCompletionPending => (new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.MovementCompletion), nameof(ThirdStageMovementCompletionPending)),
            ThirdStageMovePending => (new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move), nameof(ThirdStageMovePending)),
            ThirdStageReservePending => (new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve), nameof(ThirdStageReservePending)),
            ThirdStageNoObligationFleetRepairPending => (new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair), nameof(ThirdStageNoObligationFleetRepairPending)),
            ThirdStageNoObligationFleetAssignmentPending => (new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment), nameof(ThirdStageNoObligationFleetAssignmentPending)),
            ThirdStageNoObligationNavalConvoyArrivalPending => (new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival), nameof(ThirdStageNoObligationNavalConvoyArrivalPending)),
            ThirdStageNoObligationOrganizationPending => (new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization), nameof(ThirdStageNoObligationOrganizationPending)),
            ThirdStageWeatherPending => (new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather), nameof(ThirdStageWeatherPending)),
            ThirdStageInitiativeDeclarationPending => (new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration), nameof(ThirdStageInitiativeDeclarationPending)),
            NoObligationFleetRepairPending => (new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair), nameof(NoObligationFleetRepairPending)),
            NoObligationFleetAssignmentPending => (new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment), nameof(NoObligationFleetAssignmentPending)),
            NoObligationNavalConvoyArrivalPending => (new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival), nameof(NoObligationNavalConvoyArrivalPending)),
            NoObligationOrganizationPending => (new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization), nameof(NoObligationOrganizationPending)),
            StageEntryWeatherPending => (new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather), nameof(StageEntryWeatherPending)),
            InitiativeDeclarationPending => (new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration), nameof(InitiativeDeclarationPending)),
            StageEntryCombatSelectionPending => (new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection), nameof(StageEntryCombatSelectionPending)),
            StageEntryBreakdownPending => (new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown), nameof(StageEntryBreakdownPending)),
            StageEntryMovementCompletionPending => (new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.MovementCompletion), nameof(StageEntryMovementCompletionPending)),
            StageEntryMovePending => (new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Move), nameof(StageEntryMovePending)),
            StageEntryReservePending => (new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve), nameof(StageEntryReservePending)),
            PostCombatPassPending => (new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass), nameof(PostCombatPassPending)),
            TruckConvoyPassPending => (new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.TruckConvoyPass), nameof(TruckConvoyPassPending)),
            null => (CheckpointKey.Legacy, "Legacy"),
            _ => throw new InvalidOperationException("Unmapped legacy reconstruction arm."),
        };
    }

    private static CheckpointOccurrence ReactionOccurrence(ExerciseSession session) => session.NativeReaction!.Slot switch
    {
        CheckpointOccurrence.Second => CheckpointOccurrence.Second,
        CheckpointOccurrence.StageEntry => CheckpointOccurrence.StageEntry,
        CheckpointOccurrence.StageEntrySecond => CheckpointOccurrence.StageEntrySecond,
        CheckpointOccurrence.ThirdStage => CheckpointOccurrence.ThirdStage,
        CheckpointOccurrence.ThirdStageSecond => CheckpointOccurrence.ThirdStageSecond,
        CheckpointOccurrence.TurnSuccessor => CheckpointOccurrence.TurnSuccessor,
        _ => throw new InvalidOperationException("Unmapped legacy Reaction slot."),
    };

    internal static ExerciseReconstructionResult ReconstructOne(ExerciseSession session) =>
        CampaignExercises.ReconstructCheckpointPayload(session, ReconstructionSelection(session).Key,
            includeStreamHash: true, predecessorVerified: true);
}
