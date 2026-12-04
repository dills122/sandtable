using Cna.Core.Campaigns;
using Cna.Core.Rules;

namespace Cna.Core.Exercises.Sequencing;

internal enum OccurrenceAssaultSelection
{
    ReleaseRead,
    GuardedWrite,
    PostCombatRead,
    TruckConvoyRead,
    RepeatWrite,
    UnfinishedRepeat,
    ThirdStageRole,
}

internal readonly record struct OccurrenceAssaultOwner(CheckpointKey Key, CampaignNativeRepeatAssaultRuntime Runtime);

// Selection policies differ deliberately: source reads may need a finished runtime,
// guarded writes exclude Stage 1's second role after Stage 2 declaration, and
// generic Repeat stops selecting a role once its finish is retained.
internal static class OccurrenceAssaultOwnership
{
    private static readonly CheckpointOccurrence[] EarlierOccurrences =
        [CheckpointOccurrence.StageEntrySecond, CheckpointOccurrence.StageEntry, CheckpointOccurrence.Second];

    internal static LandSequencePosition? SuccessorReservePosition(ExerciseSession session, CheckpointKey key)
    {
        var address = OccurrenceEventAddress.ForKey(session, key);
        return Cna1979LandSequence.CreateTurn(address.GameTurn)
            .SingleOrDefault(position => position.PositionId == address.PositionId && position.PhaseId == LandPhaseIds.ReserveDesignation);
    }

    internal static bool ThirdStageSecondOpened(ExerciseSession session) =>
        session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve) is not null;

    internal static bool ThirdStageDeclared(ExerciseSession session) =>
        session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration) is not null;

    private static OccurrenceAssaultOwner? At(ExerciseSession session, CheckpointOccurrence occurrence)
    {
        var key = new CheckpointKey(occurrence, CheckpointMechanic.Assault);
        return session.RetainedRoleEntry(key)?.State is CampaignNativeRepeatAssaultRuntime runtime
            ? new(key, runtime) : null;
    }

    // Host reads are scoped to the accepted stage key, including finished retained
    // runtimes. A non-role pending key is never a license to select an earlier role.
    internal static OccurrenceAssaultOwner? SelectCurrent(ExerciseSession? session)
    {
        if (session is null)
            return null;
        if (session.PendingCheckpoint?.Key == CheckpointKey.TurnSuccessorRepeat)
            return SelectSuccessorRepeat(session)?.ActiveAssault is { } active
                ? new(CheckpointKey.TurnSuccessorRepeat, active) : null;
        if (session.PendingCheckpoint?.Key is { } key)
            return key.IsRetainedRole && key.Mechanic is CheckpointMechanic.CombatSelection or CheckpointMechanic.Assault
                ? At(session, key.Occurrence) : null;

        return SelectUnfinishedRepeat(session);
    }

    private static OccurrenceAssaultOwner? SelectUnfinishedRepeat(ExerciseSession session)
    {
        if (Select(session, OccurrenceAssaultSelection.UnfinishedRepeat) is { } owner)
            return owner;
        // Legacy Repeat is constructor-owned, not a retained map entry. Its key
        // identifies ownership for Host comparisons only, never a map write.
        return ThirdStageSecondOpened(session) || ThirdStageDeclared(session)
            || LegacyRepeat(session) is not { } legacy
            ? null : new(new(CheckpointOccurrence.Legacy, CheckpointMechanic.Assault), legacy);
    }

    internal static CampaignNativePostRepeatRuntime? SelectSuccessorRepeat(ExerciseSession session) =>
        session.SuccessorRepeat?.Runtime;

    internal static bool CanQueryRepeat(ExerciseSession session) =>
        session.PendingCheckpoint is null || SelectSuccessorRepeat(session) is not null;

    // A successor Repeat owns its entire tail, including the passes after its inner assault.
    internal static OccurrenceAssaultOwner? Select(ExerciseSession session, OccurrenceAssaultSelection selection,
        out CampaignNativePostRepeatRuntime? repeat)
    {
        repeat = SelectSuccessorRepeat(session);
        return repeat is null ? Select(session, selection) : null;
    }

    internal static OccurrenceAssaultOwner? Select(ExerciseSession session, OccurrenceAssaultSelection selection)
    {
        if (session.PendingCheckpoint?.Key is
            {
                Occurrence: CheckpointOccurrence.TurnSuccessor,
                Mechanic: CheckpointMechanic.Breakdown or CheckpointMechanic.CombatSelection or CheckpointMechanic.Assault or CheckpointMechanic.NoAttack or CheckpointMechanic.Repeat
            } key)
        {
            var owner = key == CheckpointKey.TurnSuccessorRepeat
                ? SelectCurrent(session) : At(session, CheckpointOccurrence.TurnSuccessor);
            if (selection == OccurrenceAssaultSelection.ThirdStageRole || owner is not { } current)
                return null;
            return selection switch
            {
                OccurrenceAssaultSelection.ReleaseRead when current.Runtime.Release is null => null,
                OccurrenceAssaultSelection.PostCombatRead when current.Runtime.TruckConvoyPass is null => null,
                OccurrenceAssaultSelection.UnfinishedRepeat when current.Runtime.IsSecondSideFinish => null,
                _ => current,
            };
        }
        var secondOpened = ThirdStageSecondOpened(session);
        var declared = ThirdStageDeclared(session);
        var third = At(session, secondOpened ? CheckpointOccurrence.ThirdStageSecond : CheckpointOccurrence.ThirdStage);
        if (selection == OccurrenceAssaultSelection.ThirdStageRole)
            return third;
        if (selection == OccurrenceAssaultSelection.UnfinishedRepeat)
        {
            if (secondOpened || declared)
                return third is { Runtime.IsSecondSideFinish: false } ? third : null;
        }
        else if (third is not null || declared || (secondOpened && selection == OccurrenceAssaultSelection.RepeatWrite))
            return third;

        foreach (var occurrence in EarlierOccurrences)
        {
            if (occurrence == CheckpointOccurrence.Second && selection == OccurrenceAssaultSelection.GuardedWrite
                && session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is not null)
                break;
            if (At(session, occurrence) is not { } candidate)
                continue;
            if (selection switch
            {
                OccurrenceAssaultSelection.ReleaseRead => candidate.Runtime.Release is not null,
                OccurrenceAssaultSelection.PostCombatRead => candidate.Runtime.TruckConvoyPass is not null,
                OccurrenceAssaultSelection.UnfinishedRepeat => !candidate.Runtime.IsSecondSideFinish,
                _ => true,
            })
                return candidate;
        }
        return null;
    }

    // Constructor-owned first-side Repeat state is not a retained occurrence slot.
    // An existing later cycle with no active runtime supersedes the first repeat.
    internal static CampaignNativeRepeatAssaultRuntime? LegacyRepeat(ExerciseSession session) =>
        session.CurrentPostRepeat is { } later ? later.ActiveAssault : session.CurrentFirstRepeatAssault;

    internal static CampaignNativeRepeatAssaultRuntime? CurrentRepeat(ExerciseSession session) =>
        SelectUnfinishedRepeat(session)?.Runtime;
}
