using Cna.Core.Rules;

namespace Cna.Core.Exercises.Sequencing;

/// <summary>Who owns the tail (Truck Convoy, Post-Combat passes) of a side occurrence.</summary>
internal enum PendingTailOwner
{
    /// <summary>The legacy first side: the passes are their own decisions.</summary>
    Standalone,

    /// <summary>Every other side: the passes accrete inside the Assault runtime, so the Assault arm shadows them.</summary>
    InsideAssault,
}

/// <summary>
/// One row per (initial/later turn, operation stage, acting role) occurrence.
/// <paramref name="Slot"/> identifies the occurrence; Legacy means the pre-#394 chain,
/// which has no PendingDecision for Reserve/Move/Breakdown/Combat.
/// <paramref name="CombatArms"/> says whether the occurrence owns CombatSelection and Assault
/// (including the tail). When false, positions after Breakdown derive to the legacy fallback.
/// </summary>
internal sealed record PendingOccurrence(CheckpointOccurrence Slot, PendingTailOwner Tail, bool CombatArms);

/// <summary>
/// DATA, not branches. To cover a new occurrence, add one row. Later-turn play heads are handled
/// by the history resolver; the full later-turn occurrence rows are not yet admitted.
/// </summary>
internal static class PendingOccurrenceTable
{
    private static readonly Dictionary<(bool IsFirstTurn, int Stage, LandActorRole Role), PendingOccurrence> Rows = new()
    {
        [(true, 1, LandActorRole.FirstActingSide)] = new(CheckpointOccurrence.Legacy, PendingTailOwner.Standalone, true),
        [(true, 1, LandActorRole.SecondActingSide)] = new(CheckpointOccurrence.Second, PendingTailOwner.InsideAssault, true),
        [(true, 2, LandActorRole.FirstActingSide)] = new(CheckpointOccurrence.StageEntry, PendingTailOwner.InsideAssault, true),
        [(true, 2, LandActorRole.SecondActingSide)] = new(CheckpointOccurrence.StageEntrySecond, PendingTailOwner.InsideAssault, true),
        // S3-1..S3-5: Reserve/Move/MovementCompletion/Breakdown/CombatSelection/Assault/NoAttack (CombatArms flipped by S3-5).
        [(true, 3, LandActorRole.FirstActingSide)] = new(CheckpointOccurrence.ThirdStage, PendingTailOwner.InsideAssault, true),
        // S3-6..S3-9: second-side Reserve through Combat and its tail.
        [(true, 3, LandActorRole.SecondActingSide)] = new(CheckpointOccurrence.ThirdStageSecond, PendingTailOwner.InsideAssault, true),
        // Reaction stamp validation and V47 runtime ownership use this row. Generic cursor lookup
        // excludes it because successor movement/closure require the accepted chronological head.
        [(false, 1, LandActorRole.FirstActingSide)] = new(CheckpointOccurrence.TurnSuccessor, PendingTailOwner.InsideAssault, true),
        [(false, 1, LandActorRole.SecondActingSide)] = new(CheckpointOccurrence.TurnSuccessor, PendingTailOwner.InsideAssault, true),
        [(false, 2, LandActorRole.FirstActingSide)] = new(CheckpointOccurrence.TurnSuccessor, PendingTailOwner.InsideAssault, true),
        [(false, 2, LandActorRole.SecondActingSide)] = new(CheckpointOccurrence.TurnSuccessor, PendingTailOwner.InsideAssault, true),
        [(false, 3, LandActorRole.FirstActingSide)] = new(CheckpointOccurrence.TurnSuccessor, PendingTailOwner.InsideAssault, true),
        [(false, 3, LandActorRole.SecondActingSide)] = new(CheckpointOccurrence.TurnSuccessor, PendingTailOwner.InsideAssault, true),
    };

    internal static PendingOccurrence? Find(int operationStage, LandActorRole role, bool isFirstTurn) =>
        Rows.GetValueOrDefault((isFirstTurn, operationStage, role));
}
