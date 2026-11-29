using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Frozen merged S6b (4d966fb5) Host builders and shared bindings. The legacy
// Selection binding fallback and other unchanged Core APIs remain delegated.
// This code is test-only and must not be used for production command construction.
internal static class LegacyHostBuilderOracle
{
    private static CampaignNativeRepeatAssaultRuntime? CurrentOccurrenceAssault(ExerciseSession? session) =>
        session?.PendingCheckpoint?.Key switch
        {
            {
                Occurrence: CheckpointOccurrence.Second or CheckpointOccurrence.StageEntry
                    or CheckpointOccurrence.StageEntrySecond or CheckpointOccurrence.ThirdStage
                    or CheckpointOccurrence.ThirdStageSecond,
                Mechanic: CheckpointMechanic.CombatSelection or CheckpointMechanic.Assault
            } key =>
                session.RetainedState<CampaignNativeRepeatAssaultRuntime>(key.Occurrence, CheckpointMechanic.Assault),
            null => session is null ? null : LegacyTailRoutingOracle.CurrentRepeatAssault(session),
            _ => null,
        };

    public static (string DecisionActionId, string BarrageEventHash)
        QueryNativeCombatRbaRoundBinding(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var checkpoint = CampaignExercises.QueryCheckpoint(session);
        if (CurrentOccurrenceAssault(session) is
            { Barrage: { } repeatedBarrage, Decline: null, RbaCancellation: null } repeated
            && checkpoint.StateVersion == ((repeated.RetreatMoves.Count > 0 ? repeated.RetreatMoves[^1].StateVersion : (long?)null) ?? repeatedBarrage.StateVersion))
            return (repeated.Selection.Decision.ActionId,
                "sha256:" + Convert.ToHexStringLower(
                    System.Security.Cryptography.SHA256.HashData(repeatedBarrage.SerializeCanonical())));
        if (session.PendingCheckpoint is not null || CurrentOccurrenceAssault(session) is not null
            || session.CurrentCombatDecision is not { } selected
            || session.CurrentCombatBarrage is not { } barrage
            || session.CurrentCombatRetreatDecline is not null
            || session.CurrentCombatRbaCancellation is not null
            || checkpoint.StateVersion != (session.CurrentCombatRetreatMove?.StateVersion ?? barrage.StateVersion))
            throw new InvalidOperationException("No collecting RBA round is available.");
        return (selected.Decision.ActionId,
            "sha256:" + Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData(barrage.SerializeCanonical())));
    }

    public static (string DecisionActionId, string DeclineEventHash)
        QueryNativeCombatForceRoundBinding(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (CurrentOccurrenceAssault(session) is
            {
                Decline: { } repeatedDecline,
                ForceCompletion: null,
                ForceCancellation: null
            } repeated)
            return (repeated.Selection.Decision.ActionId,
                "sha256:" + Convert.ToHexStringLower(
                    System.Security.Cryptography.SHA256.HashData(
                        repeatedDecline.SerializeCanonical())));
        if (session.PendingCheckpoint is not null || CurrentOccurrenceAssault(session) is not null
            || session.CurrentCombatDecision is not { } selected
            || session.CurrentCombatRetreatDecline is not { } decline
            || session.CurrentCombatForceCompletion is not null
            || session.CurrentCombatForceCancellation is not null)
            throw new InvalidOperationException("No collecting Force round is available.");
        return (selected.Decision.ActionId,
            "sha256:" + Convert.ToHexStringLower(
                System.Security.Cryptography.SHA256.HashData(decline.SerializeCanonical())));
    }

    private static bool CurrentFirstSideNoAttackCompleted(ExerciseSession predecessor, ExerciseSession? successor) =>
        successor is not null && predecessor.PendingCheckpoint?.Key switch
        {
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.CombatSelection } => predecessor.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection) is not null
                && successor.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack) is not null,
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.CombatSelection } => predecessor.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection) is not null
                && successor.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.NoAttack) is not null,
            _ => predecessor.CurrentCombatDecision is not null && successor.CurrentNoAttackCompletion is not null,
        };

    private static bool CurrentSecondSideNoAttackCompleted(ExerciseSession predecessor, ExerciseSession? successor) =>
        successor is not null && predecessor.PendingCheckpoint?.Key switch
        {
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.CombatSelection } => predecessor.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection) is not null
                && successor.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack) is not null,
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.CombatSelection } => predecessor.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection) is not null
                && successor.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.NoAttack) is not null,
            _ => predecessor.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection) is not null
                && successor.RetainedEvent<CampaignNativeCombatNoAttackCompletionV13>(CheckpointOccurrence.Second, CheckpointMechanic.NoAttack) is not null,
        };

    public static CampaignActionSubmission NativeCombatNoAttackCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted || accepted.Evidence is null
            || !CurrentFirstSideNoAttackCompleted(predecessor, accepted.SuccessorSession))
            throw new ArgumentException("Accepted no-attack completion required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission SecondCombatNoAttackCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted || accepted.Evidence is null
            || !CurrentSecondSideNoAttackCompleted(predecessor, accepted.SuccessorSession))
            throw new ArgumentException("Accepted second-side no-attack completion required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeRepeatCombatNoAttackCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || (predecessor.CurrentPostRepeat?.Selection is null
                ? predecessor.CurrentRepeatCombatSelection is null
                    || accepted.SuccessorSession?.CurrentRepeatNoAttack is null
                : accepted.SuccessorSession?.CurrentPostRepeatEvents
                    is not [.., CampaignNativeRepeatCombatNoAttackV32]))
            throw new ArgumentException(
                "Accepted repeated no-attack completion required.",
                nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(
            CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion,
            checkpoint.PositionId, CampaignActionAudience.System,
            accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatBarrageCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || (CurrentOccurrenceAssault(predecessor) is { Barrage: null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.Barrage is null
                : predecessor.PendingCheckpoint is not null || predecessor.CurrentCombatDecision is null
                    || accepted.SuccessorSession?.CurrentCombatBarrage is null))
            throw new ArgumentException("Accepted Barrage completion required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatForceCompletionCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted ||
            (CurrentOccurrenceAssault(predecessor) is { Seals.Count: 2 }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.ForceCompletion is null
                : predecessor.PendingCheckpoint is not null || predecessor.CurrentCombatForceSeals.Count != 2
                    || accepted.SuccessorSession?.CurrentCombatForceCompletion is null))
            throw new ArgumentException("Accepted Force completion required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatForceCancellationCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || (CurrentOccurrenceAssault(predecessor) is { } repeated
                ? repeated.Seals.Count > 1
                    || CurrentOccurrenceAssault(accepted.SuccessorSession)?.ForceCancellation is null
                : predecessor.PendingCheckpoint is not null || predecessor.CurrentCombatForceSeals.Count > 1
                    || accepted.SuccessorSession?.CurrentCombatForceCancellation is null))
            throw new ArgumentException("Accepted Force cancellation required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatRbaCancellationCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted || accepted.Evidence is not { EventRecords.Count: 1 } evidence
            || (CurrentOccurrenceAssault(predecessor) is not null
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.RbaCancellation is null
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatRbaCancellation is null))
            throw new ArgumentException("Accepted RBA cancellation required.", nameof(accepted));
        var cancellation = CampaignNativeCombatRbaCancellationV33.Deserialize(evidence.EventRecords[0]);
        var binding = QueryNativeCombatRbaRoundBinding(predecessor);
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        if (cancellation.CampaignId != checkpoint.CampaignId
            || cancellation.PriorStateVersion != checkpoint.StateVersion
            || cancellation.PositionId != checkpoint.PositionId
            || cancellation.DecisionActionId != binding.DecisionActionId
            || cancellation.BarrageEventHash != binding.BarrageEventHash)
            throw new ArgumentException("RBA cancellation differs from predecessor.", nameof(accepted));
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, evidence.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatAntiArmorCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted ||
            (CurrentOccurrenceAssault(predecessor) is
        { ForceCompletion: not null } or { ForceCancellation: not null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.AntiArmor is null
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatAntiArmor is null))
            throw new ArgumentException("Accepted Anti Armor completion required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatCancelledAssaultCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || (CurrentOccurrenceAssault(predecessor) is { ForceCancellation: not null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.CancelledAssault is null
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatCancelledAssault is null))
            throw new ArgumentException("Accepted cancelled assault completion required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatAssaultResultCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted ||
            (CurrentOccurrenceAssault(predecessor) is { AntiArmor: not null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.Result is null
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatAssaultResult is null))
            throw new ArgumentException("Accepted native assault result required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatNoPostAssaultRetreatCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || (CurrentOccurrenceAssault(predecessor) is { Result: not null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.PostResultRetreat
                    is not { Disposition: "not-required" }
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatPostResultRetreat
                    is not { Disposition: "not-required" }))
            throw new ArgumentException("Accepted no-retreat completion required.",
                nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatSelectionTimeoutCommand(ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        ArgumentNullException.ThrowIfNull(accepted);
        if (!accepted.IsAccepted || accepted.Evidence is not { EventRecords.Count: 1 } evidence)
            throw new ArgumentException("Accepted selection timeout is required.", nameof(accepted));
        var timeout = CampaignSelectionTimeoutEvidenceV38.Deserialize(evidence.EventRecords[0]);
        var binding = QueryNativeCombatSelectionRoundBinding(predecessor,
            legacyInitiativeOwner: timeout.ContractVersion == 38);
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        if (timeout.CampaignId != checkpoint.CampaignId || timeout.PriorStateVersion != binding.StateVersion
            || timeout.EntryHash != binding.EntryHash || timeout.PositionId != checkpoint.PositionId
            || evidence.Receipt.Audience != CampaignActionAudience.System)
            throw new ArgumentException("Selection timeout differs from predecessor.", nameof(accepted));
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, evidence.Receipt.ActionId);
    }

    public static (string ResultHash, long StateVersion) QueryNativeCombatRetreatRoundBinding(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var cut = CampaignExercises.QueryContactPostResultRetreatCut(session);
        var result = CurrentOccurrenceAssault(session) is { Result: not null, PostResultRetreat: null } repeat
            ? repeat.Result : session.PendingCheckpoint is null && session.CurrentCombatAssaultResult is { } legacy
                ? legacy : throw new InvalidOperationException("No collecting Retreat round is available.");
        return ($"sha256:{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(result.SerializeCanonical()))}", result.StateVersion);
    }

    public static CampaignActionSubmission NativeCombatRetreatTimeoutCommand(ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        ArgumentNullException.ThrowIfNull(accepted);
        if (!accepted.IsAccepted || accepted.Evidence is not { EventRecords.Count: 1 } evidence)
            throw new ArgumentException("Accepted retreat timeout is required.", nameof(accepted));
        var timeout = CampaignNativeCombatRetreatTimeoutV37.Deserialize(evidence.EventRecords[0]);
        var binding = QueryNativeCombatRetreatRoundBinding(predecessor);
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        if (timeout.CampaignId != checkpoint.CampaignId || timeout.PriorStateVersion != binding.StateVersion
            || timeout.ResultHash != binding.ResultHash || timeout.PositionId != checkpoint.PositionId
            || evidence.Receipt.Audience != CampaignActionAudience.System)
            throw new ArgumentException("Retreat timeout differs from predecessor.", nameof(accepted));
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, evidence.Receipt.ActionId);
    }

    public static (string SettlementHash, long StateVersion) QueryNativeCombatCustodyRoundBinding(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var cut = CampaignExercises.QueryNativeCombatCustodyCut(session)
            ?? throw new InvalidOperationException("No pending custody decision.");
        if (!cut.Choices.Any(value => value.Kind == "leave-unguarded"))
            throw new InvalidOperationException("Custody fallback is outside supported source scope.");
        return (cut.SettlementHash, cut.AuthorityVersion);
    }

    public static CampaignActionSubmission NativeCombatCustodyTimeoutCommand(ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        ArgumentNullException.ThrowIfNull(accepted);
        if (!accepted.IsAccepted || accepted.Evidence is not { EventRecords.Count: 1 } evidence)
            throw new ArgumentException("Accepted custody timeout is required.", nameof(accepted));
        var timeout = CampaignNativeCombatCustodyTimeoutV36.Deserialize(evidence.EventRecords[0]);
        var binding = QueryNativeCombatCustodyRoundBinding(predecessor);
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        if (timeout.CampaignId != checkpoint.CampaignId || timeout.PriorStateVersion != binding.StateVersion
            || timeout.SettlementHash != binding.SettlementHash || timeout.PositionId != checkpoint.PositionId
            || evidence.Receipt.Audience != CampaignActionAudience.System)
            throw new ArgumentException("Custody timeout differs from predecessor.", nameof(accepted));
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, evidence.Receipt.ActionId);
    }

    public static (string ReleaseEventHash, long StateVersion, int CycleOrdinal)
        QueryNativeReserveReleaseRoundBinding(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var release = CampaignExercises.QueryPendingNativeReserveRelease(session);
        return (release.ReleaseEventHash, release.StateVersion, release.CycleOrdinal);
    }

    public static CampaignActionSubmission NativeReserveReleaseTimeoutCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        ArgumentNullException.ThrowIfNull(accepted);
        if (!accepted.IsAccepted || accepted.Evidence is not { EventRecords.Count: 1 } evidence)
            throw new ArgumentException("Accepted Reserve Release timeout is required.", nameof(accepted));
        var timeout = CampaignNativeReserveReleaseTimeoutV35.Deserialize(evidence.EventRecords[0]);
        var binding = QueryNativeReserveReleaseRoundBinding(predecessor);
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        if (timeout.CampaignId != checkpoint.CampaignId
            || timeout.PriorStateVersion != binding.StateVersion
            || timeout.ReleaseEventHash != binding.ReleaseEventHash
            || timeout.PriorEventHash != CampaignExercises.QueryPendingNativeReserveRelease(predecessor).HeadEventHash
            || timeout.CycleOrdinal != binding.CycleOrdinal
            || evidence.Receipt.Audience != CampaignActionAudience.System)
            throw new ArgumentException("Reserve Release timeout differs from predecessor.", nameof(accepted));
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, evidence.Receipt.ActionId);
    }

    public static (string ReleaseEventHash, long StateVersion, int CycleOrdinal)
        QueryNativeCycleControlRoundBinding(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var release = CampaignExercises.QueryPendingNativeCycleControl(session);
        return (release.HeadEventHash, release.StateVersion, release.CycleOrdinal);
    }

    public static CampaignActionSubmission NativeCycleControlTimeoutCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        ArgumentNullException.ThrowIfNull(accepted);
        if (!accepted.IsAccepted || accepted.Evidence is not { EventRecords.Count: 1 } evidence)
            throw new ArgumentException("Accepted cycle timeout is required.", nameof(accepted));
        var timeout = CampaignNativeCycleControlTimeoutV34.Deserialize(evidence.EventRecords[0]);
        var binding = QueryNativeCycleControlRoundBinding(predecessor);
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        if (timeout.CampaignId != checkpoint.CampaignId
            || timeout.PriorStateVersion != binding.StateVersion
            || timeout.PriorEventHash != binding.ReleaseEventHash
            || timeout.PriorCycleOrdinal != binding.CycleOrdinal
            || evidence.Receipt.Audience != CampaignActionAudience.System)
            throw new ArgumentException("Cycle timeout differs from predecessor.", nameof(accepted));
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, evidence.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeReserveReleaseCompletionCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || accepted.SuccessorSession?.CurrentReserveRelease is not { Completed: true })
            throw new ArgumentException("Accepted Reserve Release completion required.",
                nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeRepeatBreakdownCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || accepted.SuccessorSession?.CurrentRepeatBreakdown is null)
            throw new ArgumentException("Accepted repeated Breakdown required.",
                nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatSuccessorCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || (CurrentOccurrenceAssault(predecessor) is { Custody: not null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.Successor is null
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatSuccessor is null))
            throw new ArgumentException("Accepted Combat successor required.",
                nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatSettlementCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted ||
            (CurrentOccurrenceAssault(predecessor) is { PostResultRetreat: not null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.Settlement is null
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatSettlement is null))
            throw new ArgumentException("Accepted native settlement required.", nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    public static CampaignActionSubmission NativeCombatNoCustodyCommand(
        ExerciseSession predecessor, ExerciseStepResult accepted)
    {
        ArgumentNullException.ThrowIfNull(predecessor);
        if (!accepted.IsAccepted
            || (CurrentOccurrenceAssault(predecessor) is { Settlement: not null }
                ? CurrentOccurrenceAssault(accepted.SuccessorSession)?.Custody
                    is not { ChoiceKind: "not-required" }
                : predecessor.PendingCheckpoint is not null || accepted.SuccessorSession?.CurrentCombatCustodyDisposition
                    is not { ChoiceKind: "not-required" }))
            throw new ArgumentException("Accepted no-custody completion required.",
                nameof(accepted));
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        return new CampaignActionSubmission(CampaignActionSubmission.CurrentContractVersion,
            checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId,
            CampaignActionAudience.System, accepted.Evidence!.Receipt.ActionId);
    }

    internal static (string EntryHash, long StateVersion) QueryNativeCombatSelectionRoundBinding(ExerciseSession session,
        bool legacyInitiativeOwner = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (PendingSelectionBreakdown(session) is { } breakdown)
        {
            if (breakdown.StateVersion != session.CurrentContacts.AuthorityVersion)
                throw new InvalidOperationException("Combat selection Breakdown does not match current authority.");
            return (CampaignSelectionTimeoutEvidenceV38.Digest(breakdown.SerializeCanonical()), breakdown.StateVersion);
        }
        if (session.PendingCheckpoint is not null)
            throw new InvalidOperationException("No pending Combat selection.");
        return CampaignExercises.QueryNativeCombatSelectionRoundBinding(session, legacyInitiativeOwner);
    }

    private static CampaignNativeSecondBreakdownV46? PendingSelectionBreakdown(ExerciseSession session) =>
        session.PendingCheckpoint?.Key switch
        {
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Breakdown } => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Breakdown),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Breakdown } => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Breakdown),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Breakdown } => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Breakdown } => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Breakdown } => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.Second, CheckpointMechanic.Breakdown),
            _ => null,
        };
}
