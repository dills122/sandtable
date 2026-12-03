using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Randomness;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

// In-memory anchor for the existing post-repeat replay runtime. The chronological
// role address owns both the anchor and latest runtime; neither is a wire event.
internal sealed record SuccessorRepeatState(
    CampaignNativeReserveReleaseStateV27 AnchorRelease,
    CampaignNativeCycleControlV28 AnchorControl,
    CampaignContactJournal AnchorContacts,
    RandomStreamState AnchorRandom,
    IReadOnlyList<object> AnchorHistory,
    CampaignNativePostRepeatRuntime Runtime)
{
    internal SuccessorRepeatState Advance(ExerciseSession session, object campaignEvent) => this with
    {
        Runtime = CampaignNativePostRepeatRuntime.ReplayAfterSecondAssault(session.CurrentSnapshot,
            session.Context, AnchorRandom, AnchorRelease, AnchorControl, AnchorContacts,
            AnchorHistory, Runtime.Events.Append(campaignEvent), retainTail: true),
    };
}

public sealed partial class ExerciseSession
{
    // Valid at the V28 anchor and descendants retained under its Repeat key.
    private OccurrenceEventAddress? successorRepeatAddress;
    internal SuccessorRepeatState? SuccessorRepeat => successorRepeatAddress is { } address
        ? RetainedEvents.Find(address)?.State as SuccessorRepeatState : null;

    private void InitializeSuccessorRepeat(CampaignNativeReserveReleaseStateV27 release,
        CampaignNativeCycleControlV28 control)
    {
        var random = LatestCursor(CurrentSnapshot.RandomState, CurrentHistory);
        var runtime = CampaignNativePostRepeatRuntime.ReplayAfterSecondAssault(CurrentSnapshot, Context, random,
            release, control, CurrentContacts, CurrentHistory, [], retainTail: true);
        var state = new SuccessorRepeatState(release, control, CurrentContacts, random, CurrentHistory, runtime);
        var address = OccurrenceEventAddress.ForKey(this, CheckpointKey.TurnSuccessorRepeat);
        successorRepeatAddress = address;
        RetainedEvents = RetainedEvents.Set(address,
            new(null, null, State: state));
    }

    private ExerciseSession WithSuccessorRepeatEvent(object campaignEvent, CampaignContactJournal contacts)
    {
        var state = SuccessorRepeat ?? throw new InvalidOperationException("Successor Repeat anchor is missing.");
        var next = state.Advance(this, campaignEvent);
        if (next.Runtime.Contacts.AuthorityVersion != contacts.AuthorityVersion
            || next.Runtime.Contacts.Records.Count != contacts.Records.Count
            || next.Runtime.Contacts.Records.Zip(contacts.Records).Any(pair => !pair.First.AsSpan().SequenceEqual(pair.Second)))
            throw new InvalidOperationException("Successor Repeat event differs from retained replay.");
        var successor = WithRetainedEvent(CheckpointKey.TurnSuccessorRepeat, campaignEvent, contacts,
            next.Runtime.World, next);
        if (campaignEvent is CampaignNativeCombatSettlementV24 && next.Runtime.ActiveAssault?.Result is { } result)
            successor.CurrentAmmunitionLedger = CurrentAmmunitionLedger is { } seed
                ? CampaignCombatAmmunitionLedgerV1.FromAcceptedEvents(seed, new object[] { result })
                : CampaignCombatAmmunitionLedgerV1.FromAcceptedEvents(Context, CurrentHistory);
        return successor;
    }
}
