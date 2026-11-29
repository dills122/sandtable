using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Exercises.Sequencing;

public sealed class TailRoutingOccurrenceTests
{
    [Theory]
    [InlineData("op1.second", "Second")]
    [InlineData("op2.first", "StageEntry")]
    [InlineData("op2.second", "StageEntrySecond")]
    [InlineData("op3.first", "ThirdStage")]
    [InlineData("op3.second", "ThirdStageSecond")]
    public void FinishedRuntimeOwnsTailButNotGenericRepeat(string label, string occurrence)
    {
        var session = Sample(label + ".cycle-control-finish");
        var key = new CheckpointKey(Enum.Parse<CheckpointOccurrence>(occurrence), CheckpointMechanic.Assault);
        var runtime = Assert.IsType<CampaignNativeRepeatAssaultRuntime>(session.RetainedEvents.Find(key)?.State);
        Assert.True(runtime.IsSecondSideFinish);
        Assert.NotSame(runtime, session.CurrentRepeatAssault);
        Assert.Same(runtime, OccurrenceAssaultOwnership.Select(session, OccurrenceAssaultSelection.TruckConvoyRead)?.Runtime);
        var (release, control) = CampaignExercises.QueryTruckConvoyPassSource(session);
        Assert.Same(runtime.Release, release);
        Assert.Same(runtime.Control, control);
        var audience = release.ActingSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var convoy = CampaignExercises.SubmitTruckConvoyPass(session, audience, SequencingScenarios.Hash("convoy"));
        Assert.True(convoy.IsAccepted);
        var next = convoy.SuccessorSession!;
        Assert.Same(session, next.RetainedEvents.Find(key)?.Predecessor);
        var retainedConvoy = Assert.IsType<CampaignNativeRepeatAssaultRuntime>(next.RetainedEvents.Find(key)?.State).TruckConvoyPass;
        Assert.Same(retainedConvoy, CampaignExercises.QueryPostCombatPassSource(next));
        Assert.Equal(next.CurrentHistory[^1], retainedConvoy);
        var pass = CampaignExercises.SubmitPostCombatPass(next, audience, SequencingScenarios.Hash("pass"));
        Assert.True(pass.IsAccepted);
        Assert.Same(next, pass.SuccessorSession!.RetainedEvents.Find(key)?.Predecessor);
        Assert.Same(runtime, session.RetainedEvents.Find(key)?.State);
        TailRoutingEquivalenceAssertions.AssertEquivalent(session, label);
        TailRoutingEquivalenceAssertions.AssertEquivalent(next, label + "/convoy");
    }

    [Theory]
    [InlineData("op3.first", "ThirdStage", "ThirdStageSecond", "Stage 3 assault runtime is not open.")]
    [InlineData("op3.second", "ThirdStageSecond", "ThirdStage", "Stage 3 second-side assault runtime is not open.")]
    public void WrongStageThreeOccurrenceCannotSupplyTailOrRepeat(string label, string correct, string wrong, string writerError)
    {
        var session = Sample(label + ".truck-convoy-pass");
        var key = new CheckpointKey(Enum.Parse<CheckpointOccurrence>(correct), CheckpointMechanic.Assault);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedEvents.Find(key));
        var clone = SessionTamper.Clone(session);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), session.RetainedEvents
            .Set(key with { Occurrence = Enum.Parse<CheckpointOccurrence>(wrong) }, retained).Set(key, retained with { State = null }));
        Assert.Null(clone.CurrentRepeatAssault);
        Assert.Null(clone.ActiveThirdStageAssault);
        Assert.Equal("Stage 3 Post-combat pass is not open.", Assert.Throws<InvalidOperationException>(
            () => CampaignExercises.QueryPostCombatPassSource(clone)).Message);
        Assert.Equal("Stage 3 Truck Convoy is not open.", Assert.Throws<InvalidOperationException>(
            () => CampaignExercises.QueryTruckConvoyPassSource(clone)).Message);
        Assert.Equal(writerError, Assert.Throws<InvalidOperationException>(
            () => clone.WithRepeatAssaultEvent(new object(), clone.CurrentContacts)).Message);
        AssertRefuses(clone);
    }

    [Theory]
    [InlineData("op2.initiative-declaration")]
    [InlineData("op2.first.reserve")]
    [InlineData("op3.initiative-declaration")]
    [InlineData("op3.second.reserve")]
    public void StaleRetainedTailCannotAdvanceNewOccurrence(string label)
    {
        var session = Sample(label);
        AssertRefuses(session);
        TailRoutingEquivalenceAssertions.AssertEquivalent(session, label);
    }

    private static ExerciseSession Sample(string label) => SequencingScenarios.All[0].Samples.Single(sample => sample.Label == label).Session;

    private static void AssertRefuses(ExerciseSession session)
    {
        foreach (var audience in Enum.GetValues<CampaignActionAudience>())
        {
            Assert.False(CampaignExercises.SubmitPostCombatPass(session, audience, SequencingScenarios.Hash("post")).IsAccepted);
            Assert.False(CampaignExercises.SubmitTruckConvoyPass(session, audience, SequencingScenarios.Hash("convoy")).IsAccepted);
        }
    }
}
