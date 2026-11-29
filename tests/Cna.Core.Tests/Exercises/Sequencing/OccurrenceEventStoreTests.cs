using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises.Sequencing;

public sealed class OccurrenceEventStoreTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyTailRequiresExactOccurrenceAndPredecessor(bool postCombat)
    {
        var original = PendingFixtures.All[postCombat ? typeof(PostCombatPassPending) : typeof(TruckConvoyPassPending)]();
        var key = new CheckpointKey(CheckpointOccurrence.Legacy,
            postCombat ? CheckpointMechanic.PostCombatPass : CheckpointMechanic.TruckConvoyPass);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(key));
        Assert.Same(original.CurrentHistory[^1], retained.Event);
        Assert.NotNull(retained.Predecessor);
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(key with { Occurrence = CheckpointOccurrence.Second }, retained)
            .Set(key, retained with { Predecessor = null }));
        Assert.Equal(key, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Fact]
    public void LegacyPostCombatPassRetainsPreviousSessionAndConvoyEntry()
    {
        var session = SequencingScenarios.All.SelectMany(scenario => scenario.Samples)
            .First(sample => sample.Label == "op1.first.post-combat-pass-1").Session;
        var postKey = new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass);
        var convoyKey = postKey with { Mechanic = CheckpointMechanic.TruckConvoyPass };
        var latest = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(postKey));
        var prior = Assert.IsType<ExerciseSession>(latest.Predecessor);
        var previous = Assert.IsType<RetainedOccurrenceEvent>(prior.RetainedEvents.Find(postKey));
        Assert.Same(session.CurrentHistory[^1], latest.Event);
        Assert.Same(prior.CurrentHistory[^1], previous.Event);
        Assert.NotSame(previous, latest);
        Assert.Same(prior.RetainedEvents.Find(convoyKey), session.RetainedEvents.Find(convoyKey));
    }

    [Fact]
    public void LegacyTailReplacementCannotChangeLaterOccurrence()
    {
        var original = PendingFixtures.All[typeof(SecondReservePending)]();
        var postKey = new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(postKey));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(postKey, retained with { Event = null, Predecessor = null }));
        var expected = CampaignExercises.ReconstructOne(original, true, true, out var expectedKey);
        var actual = CampaignExercises.ReconstructOne(clone, true, true, out var actualKey);
        Assert.Equal(expectedKey, actualKey);
        Assert.Equal(new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Reserve), actualKey);
        Assert.True(actual.IsVerified);
        Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
        Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StageThreeReserveCannotBeSuppliedByAnotherOccurrence(bool second)
    {
        var original = PendingFixtures.All[second ? typeof(ThirdStageSecondReservePending) : typeof(ThirdStageReservePending)]();
        var key = new CheckpointKey(second ? CheckpointOccurrence.ThirdStageSecond : CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve);
        var wrongKey = key with { Occurrence = second ? CheckpointOccurrence.ThirdStage : CheckpointOccurrence.ThirdStageSecond };
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(key));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(wrongKey, retained).Set(key, retained with { Event = null }));
        Assert.Equal(key, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Fact]
    public void StageThreeFirstOccurrenceReplacementCannotChangeSecondOccurrence()
    {
        var original = PendingFixtures.All[typeof(ThirdStageSecondReservePending)]();
        var first = new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve);
        var second = first with { Occurrence = CheckpointOccurrence.ThirdStageSecond };
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(first));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(first, retained with { Event = null, Predecessor = null }));
        Assert.Equal(second, CheckpointDispatch.Resolve(clone));
        var expected = CampaignExercises.ReconstructOne(original, true, true, out var expectedKey);
        var actual = CampaignExercises.ReconstructOne(clone, true, true, out var actualKey);
        Assert.Equal(expectedKey, actualKey);
        Assert.True(actual.IsVerified);
        Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
        Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
        var expectedCheckpoint = CampaignExercises.QueryCheckpoint(original);
        var actualCheckpoint = CampaignExercises.QueryCheckpoint(clone);
        Assert.Equal((expectedCheckpoint.ContractVersion, expectedCheckpoint.CampaignId, expectedCheckpoint.StateVersion,
                expectedCheckpoint.RulesetHash, expectedCheckpoint.PositionId),
            (actualCheckpoint.ContractVersion, actualCheckpoint.CampaignId, actualCheckpoint.StateVersion,
                actualCheckpoint.RulesetHash, actualCheckpoint.PositionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StageThreeSelectionStateMustAgreeWithRetainedEvent(bool second)
    {
        var original = PendingFixtures.All[second ? typeof(ThirdStageSecondCombatSelectionPending) : typeof(ThirdStageCombatSelectionPending)]();
        var key = new CheckpointKey(second ? CheckpointOccurrence.ThirdStageSecond : CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(key));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents.Set(key, retained with { State = null }));
        Assert.Equal(key, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StageThreeLaterWorldDoesNotReplaceOpeningEntry(bool second)
    {
        var session = NativeReactionPendingTests.ReactionHeadFixture("move", 3, second);
        var openingKey = new CheckpointKey(second ? CheckpointOccurrence.ThirdStageSecond : CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move);
        var laterKey = openingKey with { Mechanic = CheckpointMechanic.NativeReaction };
        var opening = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(openingKey));
        var later = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(laterKey));
        Assert.Same(later.Predecessor!.RetainedEvents.Find(openingKey), opening);
        Assert.NotNull(opening.World);
        Assert.NotNull(later.World);
        Assert.Same(later.World, session.RetainedWorld(openingKey.Occurrence, openingKey.Mechanic));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StageTwoReserveCannotBeSuppliedByAnotherOccurrence(bool second)
    {
        var original = PendingFixtures.All[second ? typeof(StageEntrySecondReservePending) : typeof(StageEntryReservePending)]();
        var key = new CheckpointKey(second ? CheckpointOccurrence.StageEntrySecond : CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve);
        var wrongKey = key with { Occurrence = second ? CheckpointOccurrence.StageEntry : CheckpointOccurrence.StageEntrySecond };
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(key));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(wrongKey, retained).Set(key, retained with { Event = null }));
        Assert.Equal(key, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Fact]
    public void StageTwoFirstOccurrenceReplacementCannotChangeSecondOccurrence()
    {
        var original = PendingFixtures.All[typeof(StageEntrySecondReservePending)]();
        var first = new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve);
        var second = first with { Occurrence = CheckpointOccurrence.StageEntrySecond };
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(first));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(first, retained with { Event = null, Predecessor = null }));
        Assert.Equal(second, CheckpointDispatch.Resolve(clone));
        var expected = CampaignExercises.ReconstructOne(original, true, true, out var expectedKey);
        var actual = CampaignExercises.ReconstructOne(clone, true, true, out var actualKey);
        Assert.Equal(expectedKey, actualKey);
        Assert.True(actual.IsVerified);
        Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
        Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
        var expectedCheckpoint = CampaignExercises.QueryCheckpoint(original);
        var actualCheckpoint = CampaignExercises.QueryCheckpoint(clone);
        Assert.Equal((expectedCheckpoint.ContractVersion, expectedCheckpoint.CampaignId, expectedCheckpoint.StateVersion,
                expectedCheckpoint.RulesetHash, expectedCheckpoint.PositionId),
            (actualCheckpoint.ContractVersion, actualCheckpoint.CampaignId, actualCheckpoint.StateVersion,
                actualCheckpoint.RulesetHash, actualCheckpoint.PositionId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StageTwoSelectionStateMustAgreeWithRetainedEvent(bool second)
    {
        var original = PendingFixtures.All[second ? typeof(StageEntrySecondCombatSelectionPending) : typeof(StageEntryCombatSelectionPending)]();
        var key = new CheckpointKey(second ? CheckpointOccurrence.StageEntrySecond : CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(key));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents.Set(key, retained with { State = null }));
        Assert.Equal(key, PendingFromCursor.DeriveKey(clone));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(clone));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.False(CampaignExercises.ReconstructOne(clone, true, true, out _).IsVerified);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StageTwoLaterWorldDoesNotReplaceOpeningEntry(bool second)
    {
        var session = NativeReactionPendingTests.ReactionHeadFixture("move", 2, second);
        var openingKey = new CheckpointKey(second ? CheckpointOccurrence.StageEntrySecond : CheckpointOccurrence.StageEntry, CheckpointMechanic.Move);
        var laterKey = openingKey with { Mechanic = CheckpointMechanic.NativeReaction };
        var opening = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(openingKey));
        var later = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(laterKey));
        Assert.Same(later.Predecessor!.RetainedEvents.Find(openingKey), opening);
        Assert.NotNull(opening.World);
        Assert.NotNull(later.World);
        Assert.Same(later.World, session.RetainedWorld(openingKey.Occurrence, openingKey.Mechanic));
    }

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
    public void EarlierRetainedPredecessorCannotChangeLaterBinding()
    {
        var original = PendingFixtures.All[typeof(ThirdStageWeatherPending)]();
        var earlierKey = new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather);
        var earlier = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(earlierKey));
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(earlierKey, earlier with { Predecessor = original }));
        Assert.Equal(original.PendingCheckpoint, clone.PendingCheckpoint);
        Assert.Equal(original.ReconstructionCheckpoint, clone.ReconstructionCheckpoint);
        var expected = CampaignExercises.Reconstruct(original);
        var actual = CampaignExercises.Reconstruct(clone);
        Assert.True(actual.IsVerified);
        Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
        Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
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
