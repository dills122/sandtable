using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises.Sequencing;

public sealed class OccurrenceEventStoreTests
{
    [Fact]
    public void SecondOccurrenceCannotBeSuppliedByAnotherOccurrence()
    {
        var original = PendingFixtures.All[typeof(SecondReservePending)]();
        var key = new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Reserve);
        var otherKey = key with { Occurrence = CheckpointOccurrence.StageEntry };
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(key));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(otherKey, retained).Set(key, retained with { Event = null }));
        Assert.Equal(key, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Fact]
    public void ReplacingSecondOccurrenceCannotChangeLaterOccurrence()
    {
        var original = PendingFixtures.All[typeof(StageEntryReservePending)]();
        var earlierKey = new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Reserve);
        var laterKey = new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(earlierKey));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(earlierKey, retained with { Event = null, Predecessor = null }));
        Assert.Equal(laterKey, CheckpointDispatch.Resolve(clone));
        var expected = CampaignExercises.ReconstructOne(original, true, true, out var expectedKey);
        var actual = CampaignExercises.ReconstructOne(clone, true, true, out var actualKey);
        Assert.Equal(expectedKey, actualKey);
        Assert.True(actual.IsVerified);
        Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
        Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
        Assert.Equal(CampaignExercises.QueryCheckpoint(original).PositionId, CampaignExercises.QueryCheckpoint(clone).PositionId);
    }

    [Fact]
    public void LaterWorldDoesNotReplaceTheOpeningEntry()
    {
        var session = NativeReactionPendingTests.ReactionHeadFixture("move");
        var openingKey = new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Move);
        var laterKey = openingKey with { Mechanic = CheckpointMechanic.NativeReaction };
        var opening = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(openingKey));
        var later = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(laterKey));
        Assert.Same(later.Predecessor!.RetainedEvents.Find(openingKey), opening);
        Assert.NotNull(opening.World);
        Assert.NotNull(later.World);
        Assert.Same(later.World, session.RetainedWorld(openingKey.Occurrence, openingKey.Mechanic));
    }

    [Fact]
    public void EarlierOccurrenceReplacementCannotChangeLaterCheckpointOrReplay()
    {
        var original = PendingFixtures.All[typeof(ThirdStageWeatherPending)]();
        var earlierKey = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather);
        var laterKey = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather);
        var earlier = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(earlierKey));
        var later = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(laterKey));
        var changed = original.RetainedEvents.Set(earlierKey, earlier with { Event = null });
        Assert.Same(earlier, original.RetainedEvents.Find(earlierKey));
        Assert.Same(later, changed.Find(laterKey));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), changed);
        Assert.Equal(laterKey, CheckpointDispatch.Resolve(clone));
        var expectedCheckpoint = CampaignExercises.QueryCheckpoint(original);
        var actualCheckpoint = CampaignExercises.QueryCheckpoint(clone);
        Assert.Equal(expectedCheckpoint.PositionId, actualCheckpoint.PositionId);
        Assert.Equal(expectedCheckpoint.StateVersion, actualCheckpoint.StateVersion);
        var expected = CampaignExercises.ReconstructOne(original, true, true, out var expectedKey);
        var actual = CampaignExercises.ReconstructOne(clone, true, true, out var actualKey);
        Assert.Equal(expectedKey, actualKey);
        Assert.True(actual.IsVerified);
        Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
        Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
    }

    [Fact]
    public void MatchingPayloadUnderWrongOccurrenceCannotSupplyCheckpoint()
    {
        var original = PendingFixtures.All[typeof(ThirdStageWeatherPending)]();
        var earlierKey = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather);
        var laterKey = new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather);
        var later = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(laterKey));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(earlierKey, later).Set(laterKey, later with { Event = null }));
        Assert.Equal(laterKey, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Fact]
    public void MatchingTurnSuccessorUnderWrongTurnCannotSupplyCheckpoint()
    {
        var original = PendingFixtures.All[typeof(TurnSuccessorPending)]();
        var key = CheckpointKey.TurnSuccessor;
        var address = OccurrenceEventAddress.ForTurn(key, original.CurrentHistory[^1], CampaignGameTurn.CurrentGameTurn(original));
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(address));
        var otherTurn = address with { GameTurn = address.GameTurn + 1 };
        Assert.Null(original.RetainedEvents.Find(otherTurn));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(otherTurn, retained).Set(address, retained with { Event = null }));
        Assert.Equal(key, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Fact]
    public void MatchingReactionTriggerUnderWrongOccurrenceCannotSupplyCheckpoint()
    {
        var original = NativeReactionPendingTests.OpenWindowFixture();
        var derived = PendingFromCursor.DeriveKey(original);
        var triggerKey = derived with { Mechanic = CheckpointMechanic.Move };
        var wrongKey = triggerKey with { Occurrence = CheckpointOccurrence.ThirdStageSecond };
        Assert.NotEqual(triggerKey, wrongKey);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(triggerKey));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(wrongKey, retained).Set(triggerKey, retained with { Event = null }));
        Assert.Equal(derived, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }
}
