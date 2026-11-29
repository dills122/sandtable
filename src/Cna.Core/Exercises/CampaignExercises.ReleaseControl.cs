using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

public static partial class CampaignExercises
{
    private static CampaignNativeCycleControlV28? ReleaseControlFor(ExerciseSession session)
    {
        if (OccurrenceAssaultOwnership.Select(session, OccurrenceAssaultSelection.GuardedWrite) is { } owner)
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
        if (OccurrenceAssaultOwnership.Select(session, OccurrenceAssaultSelection.GuardedWrite) is { } owner)
            return session.WithOccurrenceAssaultEvent(owner.Key, campaignEvent, contacts);
        // Keep first-side Repeat and constructor ownership distinct until their own migration.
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
