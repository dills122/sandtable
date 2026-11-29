using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

public static partial class CampaignExercises
{
    private readonly record struct ReleaseControlOwner(CheckpointKey Key, CampaignNativeRepeatAssaultRuntime Runtime);

    // Release reads can see a retained completed runtime (even while its successor is
    // being opened). Control and writes instead select the newest existing runtime,
    // and stop selecting Stage 1 second once Stage 2 is declared. Stage 3 is exclusive:
    // the second-side Reserve opening supersedes the first side even if no runtime exists yet.
    private static ReleaseControlOwner? SelectReleaseControlOccurrence(ExerciseSession session, bool requireRelease)
    {
        ReleaseControlOwner? At(CheckpointOccurrence occurrence)
        {
            var key = new CheckpointKey(occurrence, CheckpointMechanic.Assault);
            return session.RetainedEvents.Find(key)?.State is CampaignNativeRepeatAssaultRuntime runtime
                ? new(key, runtime) : null;
        }

        var third = At(session.RetainedEvent<CampaignNativeSecondReserveV43>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve) is not null
            ? CheckpointOccurrence.ThirdStageSecond : CheckpointOccurrence.ThirdStage);
        if (third is not null || IsStageThreeCombatUnwired(session))
            return third;

        foreach (var occurrence in new[] { CheckpointOccurrence.StageEntrySecond, CheckpointOccurrence.StageEntry, CheckpointOccurrence.Second })
        {
            if (occurrence == CheckpointOccurrence.Second && !requireRelease
                && session.RetainedEvent<CampaignNativeInitiativeDeclarationV49>(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration) is not null)
                break;
            if (At(occurrence) is { } candidate && (!requireRelease || candidate.Runtime.Release is not null))
                return candidate;
        }
        return null;
    }

    private static CampaignNativeCycleControlV28? ReleaseControlFor(ExerciseSession session)
    {
        if (SelectReleaseControlOccurrence(session, requireRelease: false) is { } owner)
            return owner.Runtime.Control;
        // Legacy query precedence intentionally differs from the legacy writer.
        if (session.CurrentRepeatAssault is { Release: not null } repeat)
            return repeat.Control;
        return session.CurrentPostRepeat is { } later ? later.Control : session.CurrentCycleControl;
    }

    private static ExerciseSession WithReleaseControlEvent(ExerciseSession session, object campaignEvent,
        CampaignContactJournal contacts)
    {
        // Existing per-occurrence writers validate replay and contact agreement. Route
        // directly to the selected key rather than reselecting the active Repeat runtime.
        if (SelectReleaseControlOccurrence(session, requireRelease: false) is { } owner)
            return owner.Key.Occurrence switch
            {
                CheckpointOccurrence.ThirdStageSecond => session.WithThirdStageSecondAssaultEvent(campaignEvent, contacts),
                CheckpointOccurrence.ThirdStage => session.WithThirdStageAssaultEvent(campaignEvent, contacts),
                CheckpointOccurrence.StageEntrySecond => session.WithStageEntrySecondAssaultEvent(campaignEvent, contacts),
                CheckpointOccurrence.StageEntry => session.WithStageEntryAssaultEvent(campaignEvent, contacts),
                CheckpointOccurrence.Second => session.WithSecondAssaultEvent(campaignEvent, contacts),
                _ => throw new InvalidOperationException("Unsupported Reserve Release occurrence."),
            };
        // Keep first-side Repeat and constructor ownership distinct until S7b.
        if (session.CurrentPostRepeat is not null)
            return session.WithPostRepeatEvent(campaignEvent, contacts);
        if (session.CurrentRepeatAssault?.Release is not null)
            return session.WithRepeatAssaultEvent(campaignEvent, contacts);
        return campaignEvent switch
        {
            CampaignNativeCycleControlV28 control => session.WithCycleControlEvent(control, contacts),
            CampaignNativeReserveReleaseEventV27 release => session.WithReserveReleaseEvent(release, contacts),
            _ => throw new InvalidOperationException("Unsupported Reserve Release or cycle-control event."),
        };
    }
}
