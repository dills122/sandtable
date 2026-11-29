using System.Reflection;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Frozen merged S7b dispatch arms. Compare reference identity for retained
// owners and exact values for the public slot/choice selectors.
public sealed class LegacyHostSelectorOracleTests
{
    [Fact]
    public void HostAndCoreSelectorsMatchFrozenSubtypeReaders()
    {
        var sessions = SequencingScenarios.All.SelectMany(scenario => scenario.Samples.Select(sample => sample.Session))
            .Concat(PendingFixtures.All.Values.Select(create => create()))
            .Append(NativeReactionPendingTests.OpenWindowFixture());
        foreach (var session in sessions)
        {
            Assert.Same(CurrentOccurrenceAssault(session),
                Invoke(typeof(CampaignHostAdapter), nameof(CurrentOccurrenceAssault), session));
            Assert.Equal(CurrentFirstSideCombatChoice(session),
                (string?)Invoke(typeof(CampaignHostAdapter), nameof(CurrentFirstSideCombatChoice), session));
            Assert.Equal(CurrentSecondSideCombatChoice(session),
                (string?)Invoke(typeof(CampaignHostAdapter), nameof(CurrentSecondSideCombatChoice), session));
            Assert.Same(PendingSelectionBreakdown(session),
                Invoke(typeof(CampaignExercises), nameof(PendingSelectionBreakdown), session));
            Assert.Equal(QueryCombatSelectionSlot(session), CampaignHostAdapter.QueryCombatSelectionSlot(session));
            var oldStep = TryCompleteStageEntrySystemStep(session);
            var newStep = CampaignHostAdapter.TryCompleteStageEntrySystemStep(session);
            Assert.Equal(oldStep?.Kind, newStep?.Kind);
            if (oldStep is { } expected && newStep is { } actual)
            {
                Assert.Equal(expected.Result.IsAccepted, actual.Result.IsAccepted);
                Assert.Equal(expected.Result.RejectionReason, actual.Result.RejectionReason);
                Assert.Equal(expected.Result.Evidence?.EventRecords.Single(), actual.Result.Evidence?.EventRecords.Single());
                Assert.Equal(expected.Result.Evidence?.SnapshotCheckpoint, actual.Result.Evidence?.SnapshotCheckpoint);
                Assert.Equal(expected.Result.Evidence?.Receipt, actual.Result.Evidence?.Receipt);
            }
        }
    }

    private static object? Invoke(Type type, string name, ExerciseSession session) =>
        (type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException($"Missing selector {type.Name}.{name}.")).Invoke(null, [session]);

    private static CampaignNativeRepeatAssaultRuntime? CurrentOccurrenceAssault(ExerciseSession? session) =>
        (session is null ? null : LegacyPendingOracle.Resolve(session)) switch
        {
            SecondCombatSelectionPending or SecondAssaultPending => session!.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault),
            StageEntryCombatSelectionPending or StageEntryAssaultPending => session!.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault),
            StageEntrySecondCombatSelectionPending or StageEntrySecondAssaultPending => session!.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault),
            ThirdStageCombatSelectionPending or ThirdStageAssaultPending => session!.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault),
            ThirdStageSecondCombatSelectionPending or ThirdStageSecondAssaultPending => session!.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault),
            null => session?.CurrentRepeatAssault,
            _ => null,
        };

    private static string? CurrentFirstSideCombatChoice(ExerciseSession session) =>
        LegacyPendingOracle.Resolve(session) switch
        {
            StageEntryCombatSelectionPending => session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection)!.Decision.Choice,
            ThirdStageCombatSelectionPending => session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection)!.Decision.Choice,
            null when session.CurrentCombatDecision is { } selection
                && selection.StateVersion == session.CurrentContacts.AuthorityVersion => selection.Decision.Choice,
            _ => null,
        };

    private static string? CurrentSecondSideCombatChoice(ExerciseSession session) =>
        LegacyPendingOracle.Resolve(session) switch
        {
            SecondCombatSelectionPending => session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection)!.Decision.Choice,
            StageEntrySecondCombatSelectionPending => session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection)!.Decision.Choice,
            ThirdStageSecondCombatSelectionPending => session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection)!.Decision.Choice,
            _ => null,
        };

    private static CampaignNativeSecondBreakdownV46? PendingSelectionBreakdown(ExerciseSession session) =>
        LegacyPendingOracle.Resolve(session) switch
        {
            ThirdStageSecondBreakdownPending => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Breakdown),
            ThirdStageBreakdownPending => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Breakdown),
            StageEntrySecondBreakdownPending => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown),
            StageEntryBreakdownPending => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown),
            SecondBreakdownPending => session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.Second, CheckpointMechanic.Breakdown),
            _ => null,
        };

    private static CampaignCombatSelectionSlot? QueryCombatSelectionSlot(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return LegacyPendingOracle.Resolve(session) switch
        {
            SecondBreakdownPending or SecondCombatSelectionPending => CampaignCombatSelectionSlot.StageOneSecond,
            StageEntryBreakdownPending or StageEntryCombatSelectionPending => CampaignCombatSelectionSlot.StageTwoFirst,
            StageEntrySecondBreakdownPending or StageEntrySecondCombatSelectionPending => CampaignCombatSelectionSlot.StageTwoSecond,
            ThirdStageBreakdownPending or ThirdStageCombatSelectionPending => CampaignCombatSelectionSlot.StageThreeFirst,
            ThirdStageSecondBreakdownPending or ThirdStageSecondCombatSelectionPending => CampaignCombatSelectionSlot.StageThreeSecond,
            null when CampaignExercises.QueryCheckpoint(session).PositionId.StartsWith(
                "land.position.operation-1.", StringComparison.Ordinal) => CampaignCombatSelectionSlot.StageOneFirst,
            _ => null,
        };
    }
    private static (string Kind, ExerciseStepResult Result)? TryCompleteStageEntrySystemStep(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (LegacyPendingOracle.Resolve(session) is TurnBoundaryPending or ThirdStageSecondAssaultPending)
            return CampaignExercises.QueryCheckpoint(session).PositionId switch
            {
                "land.position.end-of-turn" => (CampaignHostAcceptedStep.NativeEndOfTurnKind, CampaignExercises.CompleteEndOfTurn(session)),
                "land.position.initiative-determination" => (CampaignHostAcceptedStep.NativeTurnInitiativeKind, CampaignExercises.CompleteTurnInitiative(session)),
                "land.position.naval-convoy.schedule" => (CampaignHostAcceptedStep.NativeNoObligationTurnPhaseKind, CampaignExercises.CompleteTurnConvoySchedule(session)),
                "land.position.naval-convoy.tactical-shipping" => (CampaignHostAcceptedStep.NativeNoObligationTurnPhaseKind, CampaignExercises.CompleteTurnTacticalShipping(session)),
                "land.position.operation-1.weather-determination" => (CampaignHostAcceptedStep.NativeTurnStartWeatherKind, CampaignExercises.CompleteTurnStartWeather(session)),
                "land.position.operation-1.organization" => (CampaignHostAcceptedStep.NativeTurnStartOrganizationKind, CampaignExercises.CompleteTurnStartOrganization(session)),
                "land.position.operation-1.naval-convoy-arrival" => (CampaignHostAcceptedStep.NativeTurnStartConvoyArrivalKind, CampaignExercises.CompleteTurnStartConvoyArrival(session)),
                "land.position.operation-1.commonwealth-fleet.assignment" => (CampaignHostAcceptedStep.NativeTurnStartFleetAssignmentKind, CampaignExercises.CompleteTurnStartFleetAssignment(session)),
                "land.position.operation-1.commonwealth-fleet.repair" => (CampaignHostAcceptedStep.NativeTurnStartFleetRepairKind, CampaignExercises.CompleteTurnStartFleetRepair(session)),
                _ => null,
            };
        return LegacyPendingOracle.Resolve(session) switch
        {
            InitiativeDeclarationPending => (CampaignHostAcceptedStep.NativeStageEntryWeatherKind, CampaignExercises.CompleteStageEntryWeather(session)),
            StageEntryWeatherPending => (CampaignHostAcceptedStep.NativeStageEntryOrganizationKind, CampaignStageEntryPreambleAuthority.CompleteStageEntryOrganization(session)),
            NoObligationOrganizationPending => (CampaignHostAcceptedStep.NativeStageEntryNavalConvoyArrivalKind, CampaignStageEntryPreambleAuthority.CompleteStageEntryNavalConvoyArrival(session)),
            NoObligationNavalConvoyArrivalPending => (CampaignHostAcceptedStep.NativeStageEntryFleetAssignmentKind, CampaignStageEntryPreambleAuthority.CompleteStageEntryFleetAssignment(session)),
            NoObligationFleetAssignmentPending => (CampaignHostAcceptedStep.NativeStageEntryFleetRepairKind, CampaignStageEntryPreambleAuthority.CompleteStageEntryFleetRepair(session)),
            StageEntryMovementCompletionPending => (CampaignHostAcceptedStep.NativeStageEntryBreakdownKind, CampaignExercises.CompleteStageEntryBreakdown(session)),
            StageEntrySecondMovementCompletionPending => (CampaignHostAcceptedStep.NativeStageEntrySecondBreakdownKind, CampaignExercises.CompleteStageEntrySecondBreakdown(session)),
            ThirdStageInitiativeDeclarationPending => (CampaignHostAcceptedStep.NativeStageThreeWeatherKind, CampaignExercises.CompleteStageEntryWeather(session)),
            ThirdStageWeatherPending => (CampaignHostAcceptedStep.NativeStageThreeOrganizationKind, CampaignStageThreePreambleAuthority.CompleteStageThreeOrganization(session)),
            ThirdStageNoObligationOrganizationPending => (CampaignHostAcceptedStep.NativeStageThreeNavalConvoyArrivalKind, CampaignStageThreePreambleAuthority.CompleteStageThreeNavalConvoyArrival(session)),
            ThirdStageNoObligationNavalConvoyArrivalPending => (CampaignHostAcceptedStep.NativeStageThreeFleetAssignmentKind, CampaignStageThreePreambleAuthority.CompleteStageThreeFleetAssignment(session)),
            ThirdStageNoObligationFleetAssignmentPending => (CampaignHostAcceptedStep.NativeStageThreeFleetRepairKind, CampaignStageThreePreambleAuthority.CompleteStageThreeFleetRepair(session)),
            ThirdStageMovementCompletionPending => (CampaignHostAcceptedStep.NativeStageThreeBreakdownKind, CampaignExercises.CompleteThirdStageBreakdown(session)),
            ThirdStageSecondMovementCompletionPending => (CampaignHostAcceptedStep.NativeStageThreeSecondBreakdownKind, CampaignExercises.CompleteThirdStageSecondBreakdown(session)),
            _ => null,
        };
    }

}
