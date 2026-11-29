using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;
using Cna.Core.Visibility;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Frozen from merged S7a (dbfb06b5). The legacy constructor-owned runtime
// fields remain unchanged; their original coalescing is reproduced here.
internal static class LegacyTailRoutingOracle
{
    private static bool IsExpectedCampaignException(Exception exception) =>
        exception is ArgumentException or ArithmeticException or InvalidCampaignHistoryException
            or InvalidOperationException or JsonException;

    private static bool IsStageThreeCombatUnwired(ExerciseSession session) =>
        session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration) is not null;

    internal static CampaignNativeRepeatAssaultRuntime? FirstSideRepeatAssault(ExerciseSession session) =>
        session.CurrentPostRepeat is { } later ? later.ActiveAssault : session.CurrentFirstRepeatAssault;

    internal static CampaignNativeRepeatAssaultRuntime? CurrentRepeatAssault(ExerciseSession session) =>
        // At Stage 3 entry, retained Stage 2 runtimes are stale. Resolve only the current
        // Stage 3 occurrence's runtime, and only while it has not finished.
        session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve) is not null
            ? (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault) is { IsSecondSideFinish: false } ? session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault) : null) :
        session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration) is not null
            ? (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault) is { IsSecondSideFinish: false } ? session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault) : null) :
        (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is { IsSecondSideFinish: false } ? session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) : null)
            ?? (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is { IsSecondSideFinish: false } ? session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) : null)
            ?? (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is { IsSecondSideFinish: false } ? session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) : null)
            ?? FirstSideRepeatAssault(session);
    internal static CampaignNativeRepeatAssaultRuntime? ActiveThirdStageAssault(ExerciseSession session) =>
        session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve) is not null ? session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault) : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault);

    internal static object QueryPostCombatPassSource(ExerciseSession session) =>
        // S3-5: once Stage 3's own assault runtime exists, never fall through to the stale Stage 2 sources.
        ActiveThirdStageAssault(session) is { } thirdStageSide
            ? thirdStageSide.TruckConvoyPass is { } thirdStageConvoy
                ? thirdStageSide.PostCombatPasses.Count > 0 ? thirdStageSide.PostCombatPasses[^1] : thirdStageConvoy
                : throw new InvalidOperationException("Post-combat pass requires the completed convoy phase.")
            : IsStageThreeCombatUnwired(session)
            ? throw new InvalidOperationException("Stage 3 Post-combat pass is not open.")
            : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is { TruckConvoyPass: { } stageEntrySecondConvoy } stageEntrySecondSide
            ? stageEntrySecondSide.PostCombatPasses.Count > 0 ? stageEntrySecondSide.PostCombatPasses[^1] : stageEntrySecondConvoy
            : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is { TruckConvoyPass: { } stageEntryConvoy } stageEntrySide
            ? stageEntrySide.PostCombatPasses.Count > 0 ? stageEntrySide.PostCombatPasses[^1] : stageEntryConvoy
            : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is { TruckConvoyPass: { } secondConvoy } secondSide
            ? secondSide.PostCombatPasses.Count > 0 ? secondSide.PostCombatPasses[^1] : secondConvoy
            : (object?)session.RetainedEvent<CampaignNativePostCombatPassV42>(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass) ?? session.RetainedEvent<CampaignNativeTruckConvoyPassV41>(CheckpointOccurrence.Legacy, CheckpointMechanic.TruckConvoyPass)
        ?? throw new InvalidOperationException("Post-combat pass requires the completed convoy phase.");

    internal static ExerciseStepResult SubmitPostCombatPass(ExerciseSession session,
        CampaignActionAudience audience, string actionId)
    {
        ArgumentNullException.ThrowIfNull(session);
        // S3-5: Stage 3's own Post Combat Passes are wired once its assault runtime exists;
        // before that the stale Stage 2 second-side Assault must not be advanced from here.
        if (IsStageThreeCombatUnwired(session) && ActiveThirdStageAssault(session) is null)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        try
        {
            var side = audience switch
            {
                CampaignActionAudience.Axis => LandSide.Axis,
                CampaignActionAudience.Commonwealth => LandSide.Commonwealth,
                _ => throw new InvalidOperationException("Post-combat pass requires an owner."),
            };
            var passed = CampaignNativePostCombatPassV42.Create(QueryPostCombatPassSource(session), side,
                CampaignGameTurn.CurrentGameTurn(session), session.CurrentContacts.AuthorityVersion);
            var contacts = session.CurrentContacts.AdvancePostCombatPass(passed);
            var next = ActiveThirdStageAssault(session) is not null
                ? WithRepeatAssaultEvent(session, passed, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntrySecondAssaultEvent(passed, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntryAssaultEvent(passed, contacts)
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null
                ? session.WithSecondAssaultEvent(passed, contacts)
                : session.WithLegacyTailEvent(passed, contacts);
            var bytes = passed.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(passed.CampaignId,
                passed.PriorStateVersion, passed.StateVersion, passed.NextPositionId, audience, actionId);
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
        }
        catch (Exception error) when (IsExpectedCampaignException(error))
        {
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    internal static (CampaignNativeReserveReleaseStateV27 Release, CampaignNativeCycleControlV28 Control)
        QueryTruckConvoyPassSource(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (ActiveThirdStageAssault(session) is { } thirdStageSide)
        {
            if (thirdStageSide.TruckConvoyPass is not null)
                throw new InvalidOperationException("Truck Convoy has already been passed.");
            if (thirdStageSide is not
                {
                    Release: { } thirdStageRelease,
                    Control.Choice: CampaignNativeCycleControlChoiceV28.Finish
                })
                throw new InvalidOperationException("Truck Convoy requires a finished cycle.");
            return (thirdStageRelease, thirdStageSide.Control);
        }
        if (IsStageThreeCombatUnwired(session))
            throw new InvalidOperationException("Stage 3 Truck Convoy is not open.");
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is { } stageEntrySecondSide)
        {
            if (stageEntrySecondSide.TruckConvoyPass is not null)
                throw new InvalidOperationException("Truck Convoy has already been passed.");
            if (stageEntrySecondSide is not
                {
                    Release: { } stageEntrySecondRelease,
                    Control.Choice: CampaignNativeCycleControlChoiceV28.Finish
                })
                throw new InvalidOperationException("Truck Convoy requires a finished cycle.");
            return (stageEntrySecondRelease, stageEntrySecondSide.Control);
        }
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is { } stageEntrySide)
        {
            if (stageEntrySide.TruckConvoyPass is not null)
                throw new InvalidOperationException("Truck Convoy has already been passed.");
            if (stageEntrySide is not
                {
                    Release: { } stageEntryRelease,
                    Control.Choice: CampaignNativeCycleControlChoiceV28.Finish
                })
                throw new InvalidOperationException("Truck Convoy requires a finished cycle.");
            return (stageEntryRelease, stageEntrySide.Control);
        }
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is { } secondSide)
        {
            if (secondSide.TruckConvoyPass is not null)
                throw new InvalidOperationException("Truck Convoy has already been passed.");
            if (secondSide is not
                {
                    Release: { } secondRelease,
                    Control.Choice: CampaignNativeCycleControlChoiceV28.Finish
                })
                throw new InvalidOperationException("Truck Convoy requires a finished cycle.");
            return (secondRelease, secondSide.Control);
        }
        if (session.RetainedEvent<CampaignNativeTruckConvoyPassV41>(CheckpointOccurrence.Legacy, CheckpointMechanic.TruckConvoyPass) is not null)
            throw new InvalidOperationException("Truck Convoy has already been passed.");
        var release = LegacyReleaseControlOracle.QueryNativeReserveReleaseState(session);
        var control = session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is { } stageEntrySideControl
            ? stageEntrySideControl.Control
            : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is { } secondSideControl
            ? secondSideControl.Control
            : CurrentRepeatAssault(session)?.Release is not null
            ? CurrentRepeatAssault(session)!.Control
            : session.CurrentPostRepeat is not null ? session.CurrentPostRepeat.Control : session.CurrentCycleControl;
        if (control is null || control.Choice != CampaignNativeCycleControlChoiceV28.Finish)
            throw new InvalidOperationException("Truck Convoy requires a finished cycle.");
        return (release, control);
    }

    internal static ExerciseStepResult SubmitTruckConvoyPass(ExerciseSession session,
        CampaignActionAudience audience, string actionId)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            var (release, control) = QueryTruckConvoyPassSource(session);
            var side = audience switch
            {
                CampaignActionAudience.Axis => LandSide.Axis,
                CampaignActionAudience.Commonwealth => LandSide.Commonwealth,
                _ => throw new InvalidOperationException("Truck Convoy pass requires an owner."),
            };
            var passed = CampaignNativeTruckConvoyPassV41.Create(release, control, side,
                session.CurrentContacts.AuthorityVersion);
            var contacts = session.CurrentContacts.AdvanceTruckConvoyPass(passed);
            var next = ActiveThirdStageAssault(session) is not null
                ? WithRepeatAssaultEvent(session, passed, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntrySecondAssaultEvent(passed, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntryAssaultEvent(passed, contacts)
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null
                ? session.WithSecondAssaultEvent(passed, contacts)
                : session.WithLegacyTailEvent(passed, contacts);
            var bytes = passed.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(passed.CampaignId,
                passed.PriorStateVersion, passed.StateVersion, passed.NextPositionId, audience, actionId);
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
        }
        catch (Exception error) when (IsExpectedCampaignException(error))
        {
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    internal static ExerciseSession WithRepeatAssaultEvent(ExerciseSession session, object campaignEvent,
        CampaignContactJournal contacts)
    {
        // MTS-TASK-006 (2026-11-23): this stage's own SECOND acting side's
        // assault runtime is chronologically latest, so it is checked
        // first -- same ordering discipline as every branch in this
        // dispatch.
        // Stage 3 resolves its current acting side before any retained earlier runtime.
        if (session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve) is not null)
            return session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault) is not null
                ? session.WithThirdStageSecondAssaultEvent(campaignEvent, contacts)
                : throw new InvalidOperationException("Stage 3 second-side assault runtime is not open.");
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault) is not null)
            return session.WithThirdStageAssaultEvent(campaignEvent, contacts);
        if (session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration) is not null)
            throw new InvalidOperationException("Stage 3 assault runtime is not open.");
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null)
            return session.WithStageEntrySecondAssaultEvent(campaignEvent, contacts);
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null)
            return session.WithStageEntryAssaultEvent(campaignEvent, contacts);
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null)
            return session.WithSecondAssaultEvent(campaignEvent, contacts);
        if (session.CurrentPostRepeat?.ActiveAssault is not null)
            return session.WithPostRepeatEvent(campaignEvent, contacts);
        // Perf seeding path (Phase 1 of #436): session.CurrentAmmunitionLedger is
        // carried forward unchanged (still the pre-spend value used to
        // build this engagement's CampaignNativeCombatAssaultResultV22)
        // through every repeat-assault step except the World settlement
        // that follows an accepted result -- the point this engagement's
        // ammunition spend becomes final. Folding exactly that one
        // session.CurrentRepeatAssault.Result event here, instead of only at the
        // next read, keeps the invariant that a non-null
        // session.CurrentAmmunitionLedger always reflects session.CurrentHistory as of
        // this session, so a second repeat-assault within the same Combat
        // round (ResolveRepeatedCombatAssault) can still seed from it
        // without rescanning the full history. The fold still goes
        // through CampaignCombatAmmunitionLedgerV1.FromAcceptedEvents, so
        // the result's ContentHash/SourceHash/PriorAmmunitionHash/
        // AfterAmmunitionHash are re-validated, not trusted blindly.
        // #446: with no carried seed (after a later repeat cycle), fold from
        // genesis; session.CurrentHistory already holds this engagement's result.
        var ammunitionLedger = campaignEvent is CampaignNativeCombatSettlementV24
            ? session.CurrentAmmunitionLedger is { } seed
                ? CampaignCombatAmmunitionLedgerV1.FromAcceptedEvents(
                    seed, new object[] { CurrentRepeatAssault(session)!.Result! })
                : CampaignCombatAmmunitionLedgerV1.FromAcceptedEvents(session.Context, session.CurrentHistory)
            : session.CurrentAmmunitionLedger;
        return new ExerciseSession(session.CurrentSnapshot, session.Context,
            session.CurrentHistory.Add(campaignEvent), contacts, session.CurrentCombatDecision,
            noAttackCompletion: session.CurrentNoAttackCompletion,
            combatBarrage: session.CurrentCombatBarrage,
            combatRetreatDecline: session.CurrentCombatRetreatDecline,
            combatRetreatMove: session.CurrentCombatRetreatMove,
            combatRetreatWorld: session.CurrentCombatRetreatWorld,
            combatRetreatPriorContacts: session.CurrentCombatRetreatPriorContacts,
            combatRetreatMoves: session.CurrentCombatRetreatMoves,
            combatForceSeals: session.CurrentCombatForceSeals,
            combatForceCompletion: session.CurrentCombatForceCompletion,
            combatForceCancellation: session.CurrentCombatForceCancellation,
            combatRbaCancellation: session.CurrentCombatRbaCancellation,
            combatAntiArmor: session.CurrentCombatAntiArmor,
            combatCancelledAssault: session.CurrentCombatCancelledAssault,
            combatAssaultResult: session.CurrentCombatAssaultResult,
            combatPaidWorld: session.CurrentCombatPaidWorld,
            combatPostResultRetreat: session.CurrentCombatPostResultRetreat,
            combatSettlement: session.CurrentCombatSettlement,
            combatSettledWorld: session.CurrentCombatSettledWorld,
            combatCustodyDisposition: session.CurrentCombatCustodyDisposition,
            combatCustodyWorld: session.CurrentCombatCustodyWorld,
            combatCustodyState: session.CurrentCombatCustodyState,
            combatSuccessor: session.CurrentCombatSuccessor,
            reserveReleaseEvents: session.CurrentReserveReleaseEvents,
            cycleControl: session.CurrentCycleControl,
            repeatMove: session.CurrentRepeatMove,
            repeatMoveWorld: session.CurrentRepeatMoveWorld,
            repeatBreakdown: session.CurrentRepeatBreakdown,
            repeatCombatSelection: session.CurrentRepeatCombatSelection,
            repeatAssaultBaseContacts: session.CurrentRepeatAssaultBaseContacts,
            repeatAssaultEvents: session.CurrentRepeatAssaultEvents.Append(campaignEvent),
            ammunitionLedger: ammunitionLedger);
    }
}
