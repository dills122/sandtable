using Cna.Core.Rules;

namespace Cna.Core.Exercises.Sequencing;

/// <summary>
/// Preamble (Initiative Declaration through Fleet Repair) keys, keyed by the completed
/// catalog position's (operation stage, phase, segment).
/// </summary>
internal static class PendingPreambleTable
{
    private static readonly Dictionary<(bool IsFirstTurn, int Stage, string Phase, string? Segment), CheckpointKey> Rows = new()
    {
        [(false, 0, LandPhaseIds.EndOfTurn, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 0, LandPhaseIds.InitiativeDetermination, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 0, LandPhaseIds.NavalConvoySchedule, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 0, LandPhaseIds.TacticalShipping, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 1, LandPhaseIds.InitiativeDeclaration, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 1, LandPhaseIds.WeatherDetermination, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 1, LandPhaseIds.Organization, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 1, LandPhaseIds.NavalConvoyArrival, null)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 1, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetAssignment)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(false, 1, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetRepair)] = new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary),
        [(true, 2, LandPhaseIds.InitiativeDeclaration, null)] = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration),
        [(true, 2, LandPhaseIds.WeatherDetermination, null)] = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather),
        [(true, 2, LandPhaseIds.Organization, null)] = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization),
        [(true, 2, LandPhaseIds.NavalConvoyArrival, null)] = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival),
        [(true, 2, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetAssignment)] = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment),
        [(true, 2, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetRepair)] = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair),
        [(true, 3, LandPhaseIds.InitiativeDeclaration, null)] = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration),
        [(true, 3, LandPhaseIds.WeatherDetermination, null)] = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather),
        [(true, 3, LandPhaseIds.Organization, null)] = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization),
        [(true, 3, LandPhaseIds.NavalConvoyArrival, null)] = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival),
        [(true, 3, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetAssignment)] = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment),
        [(true, 3, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetRepair)] = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair),
    };

    internal static CheckpointKey Find(int operationStage, string phaseId, string? segmentId, bool isFirstTurn) =>
        Rows.GetValueOrDefault((isFirstTurn, operationStage, phaseId, segmentId));
}
