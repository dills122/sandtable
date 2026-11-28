using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises;

// The old reflection fixtures use field names as labels. Route those labels to their
// exact replacement slots; still mutate the same retained payload or predecessor.
internal static class RetainedSlotTestAccess
{
    internal enum Member { Event, Predecessor, World, State }

    internal static (CheckpointKey Key, Member Member)? RuntimeSlot(string name)
    {
        (CheckpointOccurrence Occurrence, CheckpointMechanic Mechanic, Member Member)? slot = name switch
        {
            "CurrentSecondReserve" => (CheckpointOccurrence.Second, CheckpointMechanic.Reserve, Member.Event),
            "SecondReservePredecessor" => (CheckpointOccurrence.Second, CheckpointMechanic.Reserve, Member.Predecessor),
            "CurrentSecondReserveWorld" => (CheckpointOccurrence.Second, CheckpointMechanic.Reserve, Member.World),
            "CurrentSecondMove" => (CheckpointOccurrence.Second, CheckpointMechanic.Move, Member.Event),
            "SecondMovePredecessor" => (CheckpointOccurrence.Second, CheckpointMechanic.Move, Member.Predecessor),
            "CurrentSecondMoveWorld" => (CheckpointOccurrence.Second, CheckpointMechanic.Move, Member.World),
            "CurrentSecondMovementCompletion" => (CheckpointOccurrence.Second, CheckpointMechanic.MovementCompletion, Member.Event),
            "SecondMovementCompletionPredecessor" => (CheckpointOccurrence.Second, CheckpointMechanic.MovementCompletion, Member.Predecessor),
            "CurrentSecondBreakdown" => (CheckpointOccurrence.Second, CheckpointMechanic.Breakdown, Member.Event),
            "SecondBreakdownPredecessor" => (CheckpointOccurrence.Second, CheckpointMechanic.Breakdown, Member.Predecessor),
            "CurrentSecondCombatDecision" => (CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection, Member.State),
            "SecondCombatSelectionPredecessor" => (CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection, Member.Predecessor),
            "CurrentSecondAssault" => (CheckpointOccurrence.Second, CheckpointMechanic.Assault, Member.State),
            "SecondAssaultPredecessor" => (CheckpointOccurrence.Second, CheckpointMechanic.Assault, Member.Predecessor),
            "CurrentSecondNoAttackCompletion" => (CheckpointOccurrence.Second, CheckpointMechanic.NoAttack, Member.Event),
            "SecondNoAttackPredecessor" => (CheckpointOccurrence.Second, CheckpointMechanic.NoAttack, Member.Predecessor),
            "CurrentStageEntryReserve" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve, Member.Event),
            "StageEntryReservePredecessor" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve, Member.Predecessor),
            "CurrentStageEntryReserveWorld" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve, Member.World),
            "CurrentStageEntryMove" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Move, Member.Event),
            "StageEntryMovePredecessor" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Move, Member.Predecessor),
            "CurrentStageEntryMoveWorld" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Move, Member.World),
            "CurrentStageEntryMovementCompletion" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.MovementCompletion, Member.Event),
            "StageEntryMovementCompletionPredecessor" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.MovementCompletion, Member.Predecessor),
            "CurrentStageEntryBreakdown" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown, Member.Event),
            "StageEntryBreakdownPredecessor" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown, Member.Predecessor),
            "CurrentStageEntryCombatDecision" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection, Member.State),
            "StageEntryCombatSelectionPredecessor" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection, Member.Predecessor),
            "CurrentStageEntryAssault" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault, Member.State),
            "StageEntryAssaultPredecessor" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault, Member.Predecessor),
            "CurrentStageEntryNoAttackCompletion" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack, Member.Event),
            "StageEntryNoAttackPredecessor" => (CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack, Member.Predecessor),
            "CurrentStageEntrySecondReserve" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve, Member.Event),
            "StageEntrySecondReservePredecessor" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve, Member.Predecessor),
            "CurrentStageEntrySecondReserveWorld" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve, Member.World),
            "CurrentStageEntrySecondMove" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move, Member.Event),
            "StageEntrySecondMovePredecessor" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move, Member.Predecessor),
            "CurrentStageEntrySecondMoveWorld" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move, Member.World),
            "CurrentStageEntrySecondMovementCompletion" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.MovementCompletion, Member.Event),
            "StageEntrySecondMovementCompletionPredecessor" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.MovementCompletion, Member.Predecessor),
            "CurrentStageEntrySecondBreakdown" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown, Member.Event),
            "StageEntrySecondBreakdownPredecessor" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown, Member.Predecessor),
            "CurrentStageEntrySecondCombatDecision" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection, Member.State),
            "StageEntrySecondCombatSelectionPredecessor" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection, Member.Predecessor),
            "CurrentStageEntrySecondAssault" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault, Member.State),
            "StageEntrySecondAssaultPredecessor" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault, Member.Predecessor),
            "CurrentStageEntrySecondNoAttackCompletion" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack, Member.Event),
            "StageEntrySecondNoAttackPredecessor" => (CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack, Member.Predecessor),
            _ => null,
        };
        return slot is { } value ? (new(value.Occurrence, value.Mechanic), value.Member) : null;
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
