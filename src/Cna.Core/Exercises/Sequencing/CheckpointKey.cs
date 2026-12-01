namespace Cna.Core.Exercises.Sequencing;

// Occurrence families are the retained S3 slots, not the names of pending decision types.
// Boundary and successor-turn families retain separate chronological head bindings.
internal enum CheckpointOccurrence
{
    Legacy,
    Second,
    StageEntry,
    StageEntrySecond,
    ThirdStage,
    ThirdStageSecond,
    Stage2Preamble,
    Stage3Preamble,
    TurnBoundary,
    TurnSuccessor,
}

internal enum CheckpointMechanic
{
    Legacy,
    TurnBoundary,
    TurnSuccessor,
    NativeReaction,
    Reserve,
    Move,
    MovementCompletion,
    Breakdown,
    CombatSelection,
    Assault,
    NoAttack,
    TruckConvoyPass,
    PostCombatPass,
    InitiativeDeclaration,
    Weather,
    Organization,
    NavalConvoyArrival,
    FleetAssignment,
    FleetRepair,
    Invalid,
    Repeat,
}

internal readonly record struct CheckpointKey(CheckpointOccurrence Occurrence, CheckpointMechanic Mechanic)
{
    internal bool IsRetainedRole => Occurrence is CheckpointOccurrence.Second
        or CheckpointOccurrence.StageEntry or CheckpointOccurrence.StageEntrySecond
        or CheckpointOccurrence.ThirdStage or CheckpointOccurrence.ThirdStageSecond or CheckpointOccurrence.TurnSuccessor;

    internal bool IsSecondRole => Occurrence is CheckpointOccurrence.Second
        or CheckpointOccurrence.StageEntrySecond or CheckpointOccurrence.ThirdStageSecond;

    internal static CheckpointKey Legacy => new(CheckpointOccurrence.Legacy, CheckpointMechanic.Legacy);
    internal static CheckpointKey Invalid => new(CheckpointOccurrence.Legacy, CheckpointMechanic.Invalid);

    internal static CheckpointKey TurnBoundary => new(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary);
    internal static CheckpointKey TurnSuccessor => new(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.TurnSuccessor);
    internal static CheckpointKey TurnSuccessorRepeat => new(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.Repeat);
    internal static CheckpointKey TurnSuccessorSelection => new(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.CombatSelection);
    internal static CheckpointKey TurnSuccessorBreakdown => new(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.Breakdown);
    internal static CheckpointKey TurnSuccessorReaction => new(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.NativeReaction);

    // Compatibility projection for the remaining PendingDecision API (S6 removes it).
    internal string? PendingName => Mechanic == CheckpointMechanic.NativeReaction
        ? nameof(NativeReactionPending) : this switch
        {
            { Occurrence: CheckpointOccurrence.TurnBoundary, Mechanic: CheckpointMechanic.TurnBoundary } => nameof(TurnBoundaryPending),
            { Occurrence: CheckpointOccurrence.TurnSuccessor, Mechanic: CheckpointMechanic.TurnSuccessor or CheckpointMechanic.Breakdown or CheckpointMechanic.CombatSelection or CheckpointMechanic.Assault or CheckpointMechanic.NoAttack or CheckpointMechanic.Repeat } => nameof(TurnSuccessorPending),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Assault } => nameof(StageEntrySecondAssaultPending),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.NoAttack } => nameof(StageEntrySecondNoAttackPending),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.CombatSelection } => nameof(StageEntrySecondCombatSelectionPending),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Breakdown } => nameof(StageEntrySecondBreakdownPending),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.MovementCompletion } => nameof(StageEntrySecondMovementCompletionPending),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Move } => nameof(StageEntrySecondMovePending),
            { Occurrence: CheckpointOccurrence.StageEntrySecond, Mechanic: CheckpointMechanic.Reserve } => nameof(StageEntrySecondReservePending),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Assault } => nameof(StageEntryAssaultPending),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.NoAttack } => nameof(StageEntryNoAttackPending),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Assault } => nameof(SecondAssaultPending),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.NoAttack } => nameof(SecondNoAttackPending),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.CombatSelection } => nameof(SecondCombatSelectionPending),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Breakdown } => nameof(SecondBreakdownPending),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.MovementCompletion } => nameof(SecondMovementCompletionPending),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Move } => nameof(SecondMovePending),
            { Occurrence: CheckpointOccurrence.Second, Mechanic: CheckpointMechanic.Reserve } => nameof(SecondReservePending),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Breakdown } => nameof(ThirdStageSecondBreakdownPending),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.MovementCompletion } => nameof(ThirdStageSecondMovementCompletionPending),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Move } => nameof(ThirdStageSecondMovePending),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Reserve } => nameof(ThirdStageSecondReservePending),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.Assault } => nameof(ThirdStageSecondAssaultPending),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.NoAttack } => nameof(ThirdStageSecondNoAttackPending),
            { Occurrence: CheckpointOccurrence.ThirdStageSecond, Mechanic: CheckpointMechanic.CombatSelection } => nameof(ThirdStageSecondCombatSelectionPending),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Assault } => nameof(ThirdStageAssaultPending),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.NoAttack } => nameof(ThirdStageNoAttackPending),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.CombatSelection } => nameof(ThirdStageCombatSelectionPending),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Breakdown } => nameof(ThirdStageBreakdownPending),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.MovementCompletion } => nameof(ThirdStageMovementCompletionPending),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Move } => nameof(ThirdStageMovePending),
            { Occurrence: CheckpointOccurrence.ThirdStage, Mechanic: CheckpointMechanic.Reserve } => nameof(ThirdStageReservePending),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.FleetRepair } => nameof(ThirdStageNoObligationFleetRepairPending),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.FleetAssignment } => nameof(ThirdStageNoObligationFleetAssignmentPending),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.NavalConvoyArrival } => nameof(ThirdStageNoObligationNavalConvoyArrivalPending),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.Organization } => nameof(ThirdStageNoObligationOrganizationPending),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.Weather } => nameof(ThirdStageWeatherPending),
            { Occurrence: CheckpointOccurrence.Stage3Preamble, Mechanic: CheckpointMechanic.InitiativeDeclaration } => nameof(ThirdStageInitiativeDeclarationPending),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.FleetRepair } => nameof(NoObligationFleetRepairPending),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.FleetAssignment } => nameof(NoObligationFleetAssignmentPending),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.NavalConvoyArrival } => nameof(NoObligationNavalConvoyArrivalPending),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.Organization } => nameof(NoObligationOrganizationPending),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.Weather } => nameof(StageEntryWeatherPending),
            { Occurrence: CheckpointOccurrence.Stage2Preamble, Mechanic: CheckpointMechanic.InitiativeDeclaration } => nameof(InitiativeDeclarationPending),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.CombatSelection } => nameof(StageEntryCombatSelectionPending),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Breakdown } => nameof(StageEntryBreakdownPending),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.MovementCompletion } => nameof(StageEntryMovementCompletionPending),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Move } => nameof(StageEntryMovePending),
            { Occurrence: CheckpointOccurrence.StageEntry, Mechanic: CheckpointMechanic.Reserve } => nameof(StageEntryReservePending),
            { Occurrence: CheckpointOccurrence.Legacy, Mechanic: CheckpointMechanic.PostCombatPass } => nameof(PostCombatPassPending),
            { Occurrence: CheckpointOccurrence.Legacy, Mechanic: CheckpointMechanic.TruckConvoyPass } => nameof(TruckConvoyPassPending),
            { Mechanic: CheckpointMechanic.Legacy } => null,
            _ => throw new InvalidOperationException($"No pending projection for {this}."),
        };
}

// In-memory projection, not a wire contract or an alternative source of occurrence selection.
internal sealed record CheckpointBinding(CheckpointKey Key, ExerciseSession? Predecessor);
