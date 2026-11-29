using Cna.Core.Campaigns;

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

    internal static bool ThirdStageSecondOpened(ExerciseSession session) =>
        session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve) is not null;

    internal static bool ThirdStageDeclared(ExerciseSession session) =>
        session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration) is not null;

    internal static OccurrenceAssaultOwner? Select(ExerciseSession session, OccurrenceAssaultSelection selection)
    {
        OccurrenceAssaultOwner? At(CheckpointOccurrence occurrence)
        {
            var key = new CheckpointKey(occurrence, CheckpointMechanic.Assault);
            return session.RetainedEvents.Find(key)?.State is CampaignNativeRepeatAssaultRuntime runtime
                ? new(key, runtime) : null;
        }

        var secondOpened = ThirdStageSecondOpened(session);
        var declared = ThirdStageDeclared(session);
        var third = At(secondOpened ? CheckpointOccurrence.ThirdStageSecond : CheckpointOccurrence.ThirdStage);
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
            if (At(occurrence) is not { } candidate)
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
        Select(session, OccurrenceAssaultSelection.UnfinishedRepeat)?.Runtime
        ?? (ThirdStageSecondOpened(session) || ThirdStageDeclared(session) ? null : LegacyRepeat(session));
}
