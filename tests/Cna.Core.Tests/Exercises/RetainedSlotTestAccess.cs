using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises;

// The old reflection fixtures use field names as labels. Route those labels to their
// exact replacement slots; still mutate the same retained payload or predecessor.
internal static class RetainedSlotTestAccess
{
    internal enum Member { Event, Predecessor, World, State }

    internal static (CheckpointKey Key, Member Member)? SecondSlot(string name)
    {
        (CheckpointMechanic Mechanic, Member Member)? slot = name switch
        {
            "CurrentSecondReserve" => (CheckpointMechanic.Reserve, Member.Event),
            "SecondReservePredecessor" => (CheckpointMechanic.Reserve, Member.Predecessor),
            "CurrentSecondReserveWorld" => (CheckpointMechanic.Reserve, Member.World),
            "CurrentSecondMove" => (CheckpointMechanic.Move, Member.Event),
            "SecondMovePredecessor" => (CheckpointMechanic.Move, Member.Predecessor),
            "CurrentSecondMoveWorld" => (CheckpointMechanic.Move, Member.World),
            "CurrentSecondMovementCompletion" => (CheckpointMechanic.MovementCompletion, Member.Event),
            "SecondMovementCompletionPredecessor" => (CheckpointMechanic.MovementCompletion, Member.Predecessor),
            "CurrentSecondBreakdown" => (CheckpointMechanic.Breakdown, Member.Event),
            "SecondBreakdownPredecessor" => (CheckpointMechanic.Breakdown, Member.Predecessor),
            "CurrentSecondCombatDecision" => (CheckpointMechanic.CombatSelection, Member.State),
            "SecondCombatSelectionPredecessor" => (CheckpointMechanic.CombatSelection, Member.Predecessor),
            "CurrentSecondAssault" => (CheckpointMechanic.Assault, Member.State),
            "SecondAssaultPredecessor" => (CheckpointMechanic.Assault, Member.Predecessor),
            "CurrentSecondNoAttackCompletion" => (CheckpointMechanic.NoAttack, Member.Event),
            "SecondNoAttackPredecessor" => (CheckpointMechanic.NoAttack, Member.Predecessor),
            _ => null,
        };
        return slot is { } value ? (new(CheckpointOccurrence.Second, value.Mechanic), value.Member) : null;
    }

    internal static (CheckpointKey Key, bool Predecessor)? PreambleSlot(string name) => name switch
    {
        "CurrentInitiativeDeclaration" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration), false),
        "InitiativeDeclarationPredecessor" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration), true),
        "CurrentStageEntryWeather" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather), false),
        "StageEntryWeatherPredecessor" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather), true),
        "CurrentNoObligationOrganization" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization), false),
        "NoObligationOrganizationPredecessor" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization), true),
        "CurrentNoObligationNavalConvoyArrival" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival), false),
        "NoObligationNavalConvoyArrivalPredecessor" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival), true),
        "CurrentNoObligationFleetAssignment" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment), false),
        "NoObligationFleetAssignmentPredecessor" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment), true),
        "CurrentNoObligationFleetRepair" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair), false),
        "NoObligationFleetRepairPredecessor" => (new(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair), true),
        "CurrentThirdStageInitiativeDeclaration" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration), false),
        "ThirdStageInitiativeDeclarationPredecessor" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration), true),
        "CurrentThirdStageWeather" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather), false),
        "ThirdStageWeatherPredecessor" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather), true),
        "CurrentThirdStageNoObligationOrganization" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization), false),
        "ThirdStageNoObligationOrganizationPredecessor" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization), true),
        "CurrentThirdStageNoObligationNavalConvoyArrival" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival), false),
        "ThirdStageNoObligationNavalConvoyArrivalPredecessor" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival), true),
        "CurrentThirdStageNoObligationFleetAssignment" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment), false),
        "ThirdStageNoObligationFleetAssignmentPredecessor" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment), true),
        "CurrentThirdStageNoObligationFleetRepair" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair), false),
        "ThirdStageNoObligationFleetRepairPredecessor" => (new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair), true),
        _ => null,
    };
}
