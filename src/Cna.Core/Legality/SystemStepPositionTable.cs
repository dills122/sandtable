using System.Collections.Frozen;
using Cna.Core.Hosting;
using Cna.Core.Rules;

namespace Cna.Core.Legality;

/// <summary>
/// One later-turn System step addressed by its catalog position. <paramref name="OperationStage"/>
/// (zero for a position outside the three Operations Stages),
/// <paramref name="PhaseId"/> and <paramref name="SegmentId"/> are the typed address of
/// <paramref name="PositionId"/> in the land sequence; <paramref name="AcceptedStepKind"/> is the
/// persisted accepted-step kind string the Host records for the step.
/// </summary>
public sealed record SystemStepPositionRow(
    string PositionId,
    int OperationStage,
    string PhaseId,
    string? SegmentId,
    string AcceptedStepKind);

/// <summary>
/// The position-keyed System steps of the turn boundary and the later-turn stage preambles
/// (single-source legality, issue #726, slice L1). The Host adapter selects these with a switch over
/// literal position strings; this table carries the same rows as data with their typed address, and
/// parity tests hold the two equal. No production code reads it yet.
/// </summary>
public static class SystemStepPositionTable
{
    public static IReadOnlyList<SystemStepPositionRow> Rows { get; } =
    [
        new("land.position.end-of-turn", 0, LandPhaseIds.EndOfTurn, null, CampaignHostAcceptedStep.NativeEndOfTurnKind),
        new("land.position.initiative-determination", 0, LandPhaseIds.InitiativeDetermination, null, CampaignHostAcceptedStep.NativeTurnInitiativeKind),
        new("land.position.naval-convoy.schedule", 0, LandPhaseIds.NavalConvoySchedule, null, CampaignHostAcceptedStep.NativeNoObligationTurnPhaseKind),
        new("land.position.naval-convoy.tactical-shipping", 0, LandPhaseIds.TacticalShipping, null, CampaignHostAcceptedStep.NativeNoObligationTurnPhaseKind),
        new("land.position.operation-1.weather-determination", 1, LandPhaseIds.WeatherDetermination, null, CampaignHostAcceptedStep.NativeTurnStartWeatherKind),
        new("land.position.operation-1.organization", 1, LandPhaseIds.Organization, null, CampaignHostAcceptedStep.NativeTurnStartOrganizationKind),
        new("land.position.operation-1.naval-convoy-arrival", 1, LandPhaseIds.NavalConvoyArrival, null, CampaignHostAcceptedStep.NativeTurnStartConvoyArrivalKind),
        new("land.position.operation-1.commonwealth-fleet.assignment", 1, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetAssignment, CampaignHostAcceptedStep.NativeTurnStartFleetAssignmentKind),
        new("land.position.operation-1.commonwealth-fleet.repair", 1, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetRepair, CampaignHostAcceptedStep.NativeTurnStartFleetRepairKind),
        new("land.position.operation-2.weather-determination", 2, LandPhaseIds.WeatherDetermination, null, CampaignHostAcceptedStep.NativeStageEntryWeatherKind),
        new("land.position.operation-2.organization", 2, LandPhaseIds.Organization, null, CampaignHostAcceptedStep.NativeStageEntryOrganizationKind),
        new("land.position.operation-2.naval-convoy-arrival", 2, LandPhaseIds.NavalConvoyArrival, null, CampaignHostAcceptedStep.NativeStageEntryNavalConvoyArrivalKind),
        new("land.position.operation-2.commonwealth-fleet.assignment", 2, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetAssignment, CampaignHostAcceptedStep.NativeStageEntryFleetAssignmentKind),
        new("land.position.operation-2.commonwealth-fleet.repair", 2, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetRepair, CampaignHostAcceptedStep.NativeStageEntryFleetRepairKind),
        new("land.position.operation-3.weather-determination", 3, LandPhaseIds.WeatherDetermination, null, CampaignHostAcceptedStep.NativeStageThreeWeatherKind),
        new("land.position.operation-3.organization", 3, LandPhaseIds.Organization, null, CampaignHostAcceptedStep.NativeStageThreeOrganizationKind),
        new("land.position.operation-3.naval-convoy-arrival", 3, LandPhaseIds.NavalConvoyArrival, null, CampaignHostAcceptedStep.NativeStageThreeNavalConvoyArrivalKind),
        new("land.position.operation-3.commonwealth-fleet.assignment", 3, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetAssignment, CampaignHostAcceptedStep.NativeStageThreeFleetAssignmentKind),
        new("land.position.operation-3.commonwealth-fleet.repair", 3, LandPhaseIds.CommonwealthFleet, LandSegmentIds.FleetRepair, CampaignHostAcceptedStep.NativeStageThreeFleetRepairKind),
    ];

    private static readonly FrozenDictionary<string, SystemStepPositionRow> ByPositionId =
        Rows.ToFrozenDictionary(row => row.PositionId, StringComparer.Ordinal);

    /// <summary>The row for a catalog position, or null when no position-keyed System step exists there.</summary>
    public static SystemStepPositionRow? Find(string positionId) => ByPositionId.GetValueOrDefault(positionId);
}
