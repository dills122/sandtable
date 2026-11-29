using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Exercises.Sequencing;

public sealed class ReleaseControlOccurrenceTests
{
    [Theory]
    [InlineData("op1.second", "Second")]
    [InlineData("op2.first", "StageEntry")]
    [InlineData("op2.second", "StageEntrySecond")]
    [InlineData("op3.first", "ThirdStage")]
    [InlineData("op3.second", "ThirdStageSecond")]
    public void FinishedRuntimeStillOwnsReleaseAndControl(string label, string occurrence)
    {
        var session = Sample(label + ".reserve-release");
        var key = new CheckpointKey(Enum.Parse<CheckpointOccurrence>(occurrence), CheckpointMechanic.Assault);
        var runtime = Assert.IsType<CampaignNativeRepeatAssaultRuntime>(session.RetainedEvents.Find(key)?.State);
        Assert.True(runtime.IsSecondSideFinish);
        Assert.Same(runtime.Release, CampaignExercises.QueryNativeReserveReleaseState(session));
        Assert.Same(runtime.Release, CampaignExercises.QueryPendingNativeCycleControl(session));
        ReleaseControlEquivalenceAssertions.AssertEquivalent(session, label);
        var audience = runtime.Release!.ActingSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var result = CampaignExercises.SubmitNativeCycleControl(session, audience, CampaignNativeCycleControlChoiceV28.Finish, SequencingScenarios.Hash("finish"));
        Assert.True(result.IsAccepted);
        Assert.Same(session, result.SuccessorSession!.RetainedEvents.Find(key)?.Predecessor);
        Assert.Same(runtime, session.RetainedEvents.Find(key)?.State);
    }

    [Theory]
    [InlineData("op3.first", "ThirdStage", "ThirdStageSecond")]
    [InlineData("op3.second", "ThirdStageSecond", "ThirdStage")]
    public void WrongStageThreeOccurrenceCannotSupplyRelease(string label, string correct, string wrong)
    {
        var session = Sample(label + ".reserve-release");
        var key = new CheckpointKey(Enum.Parse<CheckpointOccurrence>(correct), CheckpointMechanic.Assault);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(key));
        var clone = SessionTamper.Clone(session);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), session.RetainedEvents
            .Set(key with { Occurrence = Enum.Parse<CheckpointOccurrence>(wrong) }, retained).Set(key, retained with { State = null }));
        Assert.Equal("Stage 3 Reserve Release is not open.", Assert.Throws<InvalidOperationException>(
            () => CampaignExercises.QueryNativeReserveReleaseState(clone)).Message);
        AssertRefuses(clone);
        ReleaseControlEquivalenceAssertions.AssertEquivalent(clone, label + "/wrong occurrence");
    }

    [Theory]
    [InlineData("op2.initiative-declaration")]
    [InlineData("op2.first.reserve")]
    [InlineData("op3.initiative-declaration")]
    [InlineData("op3.second.reserve")]
    public void StaleRetainedRuntimeCannotAuthorizeNewOccurrence(string label)
    {
        var session = Sample(label);
        AssertRefuses(session);
        ReleaseControlEquivalenceAssertions.AssertEquivalent(session, label);
    }

    private static ExerciseSession Sample(string label) => SequencingScenarios.All[0].Samples.Single(sample => sample.Label == label).Session;

    private static void AssertRefuses(ExerciseSession session)
    {
        Assert.Throws<InvalidOperationException>(() => CampaignExercises.QueryPendingNativeCycleControl(session));
        Assert.False(CampaignExercises.CompleteNativeReserveRelease(session).IsAccepted);
        Assert.False(CampaignExercises.TimeoutNativeReserveRelease(session, null, -1, -1, -1, null, "reserve-release-unavailable").IsAccepted);
        Assert.False(CampaignExercises.TimeoutNativeCycleControl(session, null, -1, -1, -1, null, "cycle-control-unavailable").IsAccepted);
        foreach (var audience in new[] { CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth })
        {
            Assert.False(CampaignExercises.SubmitNativeReserveReleaseChoice(session, audience,
                "unknown-element", CampaignReserveReleaseChoice.ReleaseI, SequencingScenarios.Hash("choice")).IsAccepted);
            Assert.False(CampaignExercises.SubmitNativeCycleControl(session, audience, CampaignNativeCycleControlChoiceV28.Finish,
                SequencingScenarios.Hash("finish")).IsAccepted);
        }
    }
}
