namespace Cna.Core.Legality;

/// <summary>
/// The rules decision an owner opening asks for, independent of which side occurrence asks it.
/// Several Host opening kinds share one decision kind: for example the initial, second-side and
/// stage-entry Movement openings are all <see cref="Movement"/>.
/// </summary>
public enum DecisionKind
{
    Reserve,
    Movement,
    MovementCompletion,
    Reaction,
    CombatSelection,
    RetreatBeforeAssault,
    ForceAssignment,
    PostAssaultRetreat,
    Custody,
    ReserveRelease,
    CycleControl,
    RepeatMovement,
    RepeatCombatSelection,
    TruckConvoyPass,
    PostCombatPass,
    InitiativeDeclaration,

    /// <summary>Pregame and source-setup placements. They precede the turn sequence.</summary>
    Setup,
}

/// <summary>
/// Which family of side occurrences a Host opening stage serves. Today this is encoded only in the
/// stage name prefix (<c>second-</c>, <c>stage-entry-</c>, <c>repeat-</c>); the column makes it data.
/// </summary>
public enum DecisionSlotFamily
{
    /// <summary>The initial turn's Stage 1 first acting side (the pre-#394 chain).</summary>
    InitialFirstSide,

    /// <summary>The initial turn's Stage 1 second acting side.</summary>
    InitialSecondSide,

    /// <summary>Stages 2 and 3 of the initial turn and every occurrence of a later turn.</summary>
    StageEntry,

    /// <summary>A repeated cycle opened by a Cycle Control Repeat choice.</summary>
    RepeatCycle,

    /// <summary>One opening stage serves every side occurrence.</summary>
    AnyOccurrence,

    /// <summary>Pregame and source setup.</summary>
    Setup,
}
