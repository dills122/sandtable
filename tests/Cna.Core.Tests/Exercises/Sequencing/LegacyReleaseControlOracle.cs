using System.Security.Cryptography;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Frozen from merged S6a (3c5b453d). Keep the old routing independent of S7a.
internal static class LegacyReleaseControlOracle
{
    private static bool IsExpectedCampaignException(Exception exception) =>
        exception is ArgumentException or ArithmeticException or InvalidCampaignHistoryException
            or InvalidOperationException or JsonException;

    private static string Hash(ReadOnlySpan<byte> value) =>
        $"sha256:{Convert.ToHexStringLower(SHA256.HashData(value))}";

    private static bool IsStageThreeCombatUnwired(ExerciseSession session) =>
        session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration) is not null;

    internal static CampaignNativeReserveReleaseStateV27 QueryNativeReserveReleaseState(
        ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is { } thirdStageAssault)
            return thirdStageAssault.Release
                ?? throw new InvalidOperationException("Stage 3 Reserve Release is not open.");
        if (IsStageThreeCombatUnwired(session))
            throw new InvalidOperationException("Stage 3 Reserve Release is not open.");
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault)?.Release is { } stageEntrySecondSide)
            return stageEntrySecondSide;
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault)?.Release is { } stageEntrySide)
            return stageEntrySide;
        if (session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault)?.Release is { } secondSide)
            return secondSide;
        if (session.CurrentPostRepeat is { } later)
            return later.Release;
        if (LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is { } repeated)
            return repeated;
        if (session.CurrentCombatDecision is { } initial)
        {
            if (session.CurrentNoAttackCompletion is { } noAttack)
                return session.CurrentReserveRelease
                    ?? CampaignNativeReserveReleaseStateV27
                        .InitializeAfterInitialNoAttack(initial, noAttack,
                            session.Context);
            if (session.CurrentCombatRbaCancellation is { } cancelledRba)
                return session.CurrentReserveRelease
                    ?? CampaignNativeReserveReleaseStateV27.InitializeAfterInitialRbaCancellation(
                        initial, cancelledRba, session.CurrentCombatRetreatWorld ?? initial.PriorSnapshot.World,
                        session.Context);
            if (session.CurrentCombatCancelledAssault is { } cancelled)
                return session.CurrentReserveRelease
                    ?? CampaignNativeReserveReleaseStateV27
                        .InitializeAfterInitialCancellation(initial, cancelled,
                            session.CurrentCombatRetreatWorld
                                ?? initial.PriorSnapshot.World, session.Context);
        }
        if (session.CurrentCombatSuccessor is not { } successor
            || session.CurrentCombatDecision is not { } selected
            || session.CurrentCombatAssaultResult is not { } result
            || session.CurrentCombatSettlement is not { } settlement
            || session.CurrentCombatCustodyDisposition is not { } custody
            || session.CurrentCombatCustodyWorld is not { } world)
            throw new InvalidOperationException("Reserve Release requires accepted Combat successor.");
        var projected = CampaignNativeCombatSuccessorV26.Project(selected, result,
            settlement, custody, world, session.CurrentCombatCustodyState,
            session.Context);
        return session.CurrentReserveRelease
            ?? CampaignNativeReserveReleaseStateV27.Initialize(successor, projected,
                session.Context);
    }

    internal static ExerciseStepResult SubmitNativeReserveReleaseChoice(
        ExerciseSession session, CampaignActionAudience audience,
        string elementId, CampaignReserveReleaseChoice choice, string actionId)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            var state = QueryNativeReserveReleaseState(session);
            var expectedAudience = state.ActingSide == LandSide.Axis
                ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
            if (audience != expectedAudience || state.Completed
                || state.StateVersion != session.CurrentContacts.AuthorityVersion)
                return ExerciseStepResult.Rejected(
                    CampaignActionSubmissionRejectionReason.InvalidAuthority);
            var (nextState, emitted) = state.Choose(session.Context, elementId, choice);
            var contacts = session.CurrentContacts.AdvanceNativeReserveRelease(emitted);
            var next = LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is not null
                ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, emitted, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntrySecondAssaultEvent(emitted, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntryAssaultEvent(emitted, contacts)
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null
                ? session.WithSecondAssaultEvent(emitted, contacts)
                : session.CurrentPostRepeat is not null
                ? session.WithPostRepeatEvent(emitted, contacts)
                : LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is not null
                    ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, emitted, contacts)
                    : session.WithReserveReleaseEvent(emitted, contacts);
            var bytes = emitted.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(state.CampaignId,
                state.StateVersion, nextState.StateVersion,
                nextState.Position.PositionId, audience, actionId);
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(
                receipt, bytes, nextState.SerializeCanonical()));
        }
        catch (Exception exception) when (IsExpectedCampaignException(exception))
        {
            return ExerciseStepResult.Rejected(
                CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    internal static ExerciseStepResult CompleteNativeReserveRelease(
        ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            var state = QueryNativeReserveReleaseState(session);
            if (state.StateVersion != session.CurrentContacts.AuthorityVersion)
                return ExerciseStepResult.Rejected(
                    CampaignActionSubmissionRejectionReason.InvalidAuthority);
            var (nextState, emitted) = state.Complete(session.Context);
            var contacts = session.CurrentContacts.AdvanceNativeReserveRelease(emitted);
            var next = LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is not null
                ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, emitted, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntrySecondAssaultEvent(emitted, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntryAssaultEvent(emitted, contacts)
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null
                ? session.WithSecondAssaultEvent(emitted, contacts)
                : session.CurrentPostRepeat is not null
                ? session.WithPostRepeatEvent(emitted, contacts)
                : LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is not null
                    ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, emitted, contacts)
                    : session.WithReserveReleaseEvent(emitted, contacts);
            var bytes = emitted.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(state.CampaignId,
                state.StateVersion, nextState.StateVersion,
                nextState.Position.PositionId, CampaignActionAudience.System,
                Hash(bytes));
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(
                receipt, bytes, nextState.SerializeCanonical()));
        }
        catch (Exception exception) when (IsExpectedCampaignException(exception))
        {
            return ExerciseStepResult.Rejected(
                CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    internal static CampaignNativeReserveReleaseStateV27 QueryPendingNativeCycleControl(ExerciseSession session)
    {
        var release = QueryNativeReserveReleaseState(session);
        if ((LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is { } thirdStageControl
                ? thirdStageControl.Control
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is { } stageEntrySecondControl
                ? stageEntrySecondControl.Control
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is { } stageEntryControl
                ? stageEntryControl.Control
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is { } secondSideControl
                ? secondSideControl.Control
                : LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is not null
                ? LegacyTailRoutingOracle.CurrentRepeatAssault(session)!.Control
                : session.CurrentPostRepeat is not null
                    ? session.CurrentPostRepeat.Control
                    : session.CurrentCycleControl) is not null
            || !release.Completed || release.StateVersion != session.CurrentContacts.AuthorityVersion)
            throw new InvalidOperationException("No pending cycle-control decision is available.");
        return release;
    }

    internal static CampaignNativeReserveReleaseStateV27 QueryPendingNativeReserveRelease(ExerciseSession session)
    {
        var release = QueryNativeReserveReleaseState(session);
        if (release.Completed || release.Pending(session.Context).Count == 0
            || release.StateVersion != session.CurrentContacts.AuthorityVersion)
            throw new InvalidOperationException("No pending Reserve Release decision is available.");
        return release;
    }

    internal static ExerciseStepResult TimeoutNativeReserveRelease(ExerciseSession session,
        CampaignDecisionTimingConfigurationV1? configuration, long openedAtUnixMilliseconds,
        long deadlineUnixMilliseconds, long highWaterUnixMilliseconds,
        long? cancelledAtUnixMilliseconds, string reason)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            var release = QueryPendingNativeReserveRelease(session);
            if ((configuration is not null
                    && (configuration.RulesetHash != session.CurrentSnapshot.RulesetHash
                        || configuration.ContentHash != session.Context.ArtifactV6!.Identity.Hash))
                || (configuration is null && reason != "reserve-release-unavailable")
                || (reason != "reserve-release-unavailable" && (configuration is null
                    || checked(deadlineUnixMilliseconds - openedAtUnixMilliseconds)
                        != configuration.Budget("reserve-release"))))
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
            var (nextState, control) = release.Timeout(session.Context,
                configuration?.Hash ?? CampaignNativeReserveReleaseTimeoutV35.NoTimingConfigurationHash,
                openedAtUnixMilliseconds, deadlineUnixMilliseconds, highWaterUnixMilliseconds,
                cancelledAtUnixMilliseconds, reason);
            var contacts = session.CurrentContacts.AdvanceNativeReserveRelease(control);
            var next = LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is not null
                ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, control, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntrySecondAssaultEvent(control, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntryAssaultEvent(control, contacts)
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null
                ? session.WithSecondAssaultEvent(control, contacts)
                : session.CurrentPostRepeat is not null
                ? session.WithPostRepeatEvent(control, contacts)
                : LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is not null
                    ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, control, contacts)
                    : session.WithReserveReleaseEvent(control, contacts);
            var bytes = control.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(release.CampaignId,
                release.StateVersion, control.StateVersion, control.NextPositionId,
                CampaignActionAudience.System, "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)));
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, nextState.SerializeCanonical()));
        }
        catch (Exception exception) when (IsExpectedCampaignException(exception))
        {
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    internal static ExerciseStepResult TimeoutNativeCycleControl(ExerciseSession session,
        CampaignDecisionTimingConfigurationV1? configuration, long openedAtUnixMilliseconds,
        long deadlineUnixMilliseconds, long highWaterUnixMilliseconds,
        long? cancelledAtUnixMilliseconds, string reason)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            var release = QueryPendingNativeCycleControl(session);
            if ((configuration is not null
                    && (configuration.RulesetHash != session.CurrentSnapshot.RulesetHash
                        || configuration.ContentHash != session.Context.ArtifactV6!.Identity.Hash))
                || (configuration is null && reason != "cycle-control-unavailable")
                || (reason != "cycle-control-unavailable" && (configuration is null
                    || checked(deadlineUnixMilliseconds - openedAtUnixMilliseconds)
                        != configuration.Budget("cycle-control"))))
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
            var control = CampaignNativeCycleControlTimeoutV34.Create(release,
                session.Context, session.CurrentContacts,
                configuration?.Hash ?? CampaignNativeCycleControlTimeoutV34.NoTimingConfigurationHash,
                openedAtUnixMilliseconds, deadlineUnixMilliseconds, highWaterUnixMilliseconds,
                cancelledAtUnixMilliseconds, reason);
            var contacts = session.CurrentContacts.AdvanceNativeCycleControl(control);
            var next = LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is not null
                ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, control, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntrySecondAssaultEvent(control, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntryAssaultEvent(control, contacts)
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null
                ? session.WithSecondAssaultEvent(control, contacts)
                : session.CurrentPostRepeat is not null
                ? session.WithPostRepeatEvent(control, contacts)
                : LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is not null
                    ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, control, contacts)
                    : session.WithCycleControlEvent(control, contacts);
            var bytes = control.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(release.CampaignId,
                release.StateVersion, control.StateVersion, control.NextPositionId,
                CampaignActionAudience.System, "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)));
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
        }
        catch (Exception exception) when (IsExpectedCampaignException(exception))
        {
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    internal static ExerciseStepResult SubmitNativeCycleControl(
        ExerciseSession session, CampaignActionAudience audience,
        CampaignNativeCycleControlChoiceV28 choice, string actionId)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            var release = QueryNativeReserveReleaseState(session);
            var expectedAudience = release.ActingSide == LandSide.Axis
                ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
            if ((LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is { } thirdStageSideControl
                    ? thirdStageSideControl.Control
                    : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is { } stageEntrySecondSideControl
                    ? stageEntrySecondSideControl.Control
                    : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is { } stageEntrySideControl
                    ? stageEntrySideControl.Control
                    : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is { } secondSideControl
                    ? secondSideControl.Control
                    : LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is not null
                    ? LegacyTailRoutingOracle.CurrentRepeatAssault(session)!.Control
                    : session.CurrentPostRepeat is not null
                        ? session.CurrentPostRepeat.Control
                        : session.CurrentCycleControl) is not null
                || !release.Completed
                || audience != expectedAudience
                || release.StateVersion != session.CurrentContacts.AuthorityVersion)
                return ExerciseStepResult.Rejected(
                    CampaignActionSubmissionRejectionReason.InvalidAuthority);
            CampaignNativeCycleControlV28 control;
            try
            {
                control = CampaignNativeCycleControlV28.Create(release,
                    session.Context, session.CurrentContacts, choice);
            }
            catch (CampaignRuleNotImplementedException)
            {
                return ExerciseStepResult.Rejected(
                    CampaignActionSubmissionRejectionReason.RuleNotImplemented);
            }
            var contacts = session.CurrentContacts.AdvanceNativeCycleControl(control);
            var next = LegacyTailRoutingOracle.ActiveThirdStageAssault(session) is not null
                ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, control, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntrySecondAssaultEvent(control, contacts)
                : session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault) is not null
                ? session.WithStageEntryAssaultEvent(control, contacts)
                : session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is null && session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault) is not null
                ? session.WithSecondAssaultEvent(control, contacts)
                : session.CurrentPostRepeat is not null
                ? session.WithPostRepeatEvent(control, contacts)
                : LegacyTailRoutingOracle.CurrentRepeatAssault(session)?.Release is not null
                    ? LegacyTailRoutingOracle.WithRepeatAssaultEvent(session, control, contacts)
                    : session.WithCycleControlEvent(control, contacts);
            var bytes = control.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(release.CampaignId,
                release.StateVersion, control.StateVersion,
                control.NextPositionId, audience, actionId);
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(
                receipt, bytes, bytes));
        }
        catch (Exception exception) when (IsExpectedCampaignException(exception))
        {
            return ExerciseStepResult.Rejected(
                CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }
}
