using System.Collections;
using System.Reflection;
using Cna.Core.Actions;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Legality;
using Cna.Core.Tests.Exercises.Sequencing;

namespace Cna.Core.Tests.Legality;

// Single-source legality, issue #726, slice L1: the decision table's own shape, and proof that each
// row's delegates do what the Host adapter methods the row names do. Parity with the Host's copies of
// the same facts is held by Cna.ArchitectureTests.OwnerDecisionTableParityTests.
public sealed class OwnerDecisionTableTests(ITestOutputHelper output)
{
    private static readonly CampaignActionAudience[] Seats = [CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth];

    [Fact]
    public void EveryStageAndKindAppearsExactlyOnce()
    {
        var rows = OwnerDecisionTable.Rows;
        Assert.Equal(rows.Count, rows.Select(row => row.OpeningStage).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(rows.Count, rows.Select(row => row.ActionStage).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(rows.Count, rows.Select(row => row.OpeningKindName).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(rows.Count, rows.Select(row => row.AcceptedStepKind).Distinct(StringComparer.Ordinal).Count());
        var keys = rows.Where(row => row.ElementKey is not null).Select(row => row.ElementKey!).ToArray();
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
        foreach (var row in rows)
        {
            Assert.Same(row, OwnerDecisionTable.FindByOpeningStage(row.OpeningStage));
            Assert.Same(row, OwnerDecisionTable.FindByActionStage(row.ActionStage));
        }
        Assert.Null(OwnerDecisionTable.FindByOpeningStage("no-such-stage"));
        Assert.Null(OwnerDecisionTable.FindByActionStage("no-such-stage"));
    }

    [Fact]
    public void TheOpenSeatCatalogNamesOnlyTableStages()
    {
        foreach (var stage in CampaignOpenSeatCatalog.ReferencedStageNames)
            Assert.True(OwnerDecisionTable.FindByOpeningStage(stage) is not null,
                $"CampaignOpenSeatCatalog names stage '{stage}', which has no OwnerDecisionTable row.");
    }

    [Fact]
    public void SlotFamilyMatchesTheStageNameConvention()
    {
        // The family is encoded in the stage name today; the column and the name must not disagree.
        foreach (var row in OwnerDecisionTable.Rows)
        {
            var expected = row.OpeningStage switch
            {
                var stage when stage.StartsWith("pregame-", StringComparison.Ordinal)
                    || stage.StartsWith("source-", StringComparison.Ordinal) => DecisionSlotFamily.Setup,
                var stage when stage.StartsWith("second-", StringComparison.Ordinal) => DecisionSlotFamily.InitialSecondSide,
                var stage when stage.StartsWith("stage-entry-", StringComparison.Ordinal) => DecisionSlotFamily.StageEntry,
                var stage when stage.StartsWith("repeat-", StringComparison.Ordinal) => DecisionSlotFamily.RepeatCycle,
                _ => row.Family is DecisionSlotFamily.InitialFirstSide or DecisionSlotFamily.AnyOccurrence
                    ? row.Family : DecisionSlotFamily.AnyOccurrence,
            };
            Assert.True(expected == row.Family, $"{row.OpeningStage}: family {row.Family}, name implies {expected}.");
            Assert.Equal(row.Family == DecisionSlotFamily.Setup, row.Kind == DecisionKind.Setup);
            Assert.Equal(row.Family == DecisionSlotFamily.RepeatCycle,
                row.Kind is DecisionKind.RepeatMovement or DecisionKind.RepeatCombatSelection);
        }
        // Each side-occurrence family offers the same three decisions under its own stage names.
        DecisionKind[] sideDecisions = [DecisionKind.Reserve, DecisionKind.Movement, DecisionKind.MovementCompletion];
        foreach (var family in new[] { DecisionSlotFamily.InitialFirstSide, DecisionSlotFamily.InitialSecondSide, DecisionSlotFamily.StageEntry })
            Assert.Subset(OwnerDecisionTable.Rows.Where(row => row.Family == family).Select(row => row.Kind).ToHashSet(),
                sideDecisions.ToHashSet());
    }

    [Fact]
    public void NamedAdapterMethodsExistWithTheExpectedShape()
    {
        foreach (var row in OwnerDecisionTable.Rows)
        {
            Assert.NotNull(DraftMethod(row));
            Assert.NotNull(SubmitMethod(row));
        }
    }

    [Fact]
    public void RowDelegatesBehaveLikeTheAdapterMethodsTheyName()
    {
        // Every recorded head of the sequencing scenarios, thinned to keep the row fast.
        var samples = SequencingScenarios.All.SelectMany(recorder => recorder.Samples).ToArray();
        var sessions = samples.Where((_, index) => index % Math.Max(1, samples.Length / 80) == 0)
            .Select(sample => sample.Session).ToArray();
        Assert.NotEmpty(sessions);
        var drafted = new Dictionary<string, int>(StringComparer.Ordinal);
        var submitted = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var session in sessions)
        {
            foreach (var seat in Seats)
            {
                var owned = CampaignOpenSeatCatalog.OwnedElementIds(session, seat);
                foreach (var row in OwnerDecisionTable.Rows)
                {
                    foreach (var element in row.ElementKey is { } key ? [key] : owned)
                    {
                        var expected = Capture(() => InvokeDraft(row, session, seat, element));
                        var actual = Capture(() => row.QueryDraft(session, seat, element));
                        Assert.True(expected.Error == actual.Error,
                            $"{row.OpeningStage}/{element}: table threw {actual.Error ?? "nothing"}, {row.DraftBuilderName} threw {expected.Error ?? "nothing"}.");
                        if (expected.Value is not { } named) continue;
                        var draft = actual.Value!;
                        Assert.Equal(named.VisibleBytes, draft.VisibleBytes);
                        Assert.Equal(named.AuthorityVersion, draft.AuthorityVersion);
                        Assert.Equal(named.ActionIds, draft.ActionIds);
                        drafted[row.OpeningStage] = drafted.GetValueOrDefault(row.OpeningStage) + 1;
                        var checkpoint = CampaignExercises.QueryCheckpoint(session);
                        foreach (var actionId in draft.ActionIds.Take(3).Append("act.not-offered"))
                        {
                            var submission = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion,
                                checkpoint.PositionId, seat, actionId);
                            var viaName = Capture(() => InvokeSubmit(row, session, submission, element));
                            var viaRow = Capture(() => row.Submit(session, submission, element));
                            Assert.True(viaName.Error == viaRow.Error,
                                $"{row.ActionStage}/{element}: table threw {viaRow.Error ?? "nothing"}, {row.SubmitMethodName} threw {viaName.Error ?? "nothing"}.");
                            if (viaName.Value is not { } namedResult) continue;
                            var rowResult = viaRow.Value!;
                            Assert.Equal(namedResult.IsAccepted, rowResult.IsAccepted);
                            Assert.Equal(namedResult.RejectionReason, rowResult.RejectionReason);
                            if (!namedResult.IsAccepted) continue;
                            var namedHead = CampaignExercises.QueryCheckpoint(namedResult.SuccessorSession!);
                            var rowHead = CampaignExercises.QueryCheckpoint(rowResult.SuccessorSession!);
                            Assert.Equal((namedHead.StateVersion, namedHead.PositionId), (rowHead.StateVersion, rowHead.PositionId));
                            Assert.Equal(namedResult.SuccessorSession!.CurrentHistory.Count, rowResult.SuccessorSession!.CurrentHistory.Count);
                            submitted[row.ActionStage] = submitted.GetValueOrDefault(row.ActionStage) + 1;
                        }
                    }
                }
            }
        }
        output.WriteLine($"{sessions.Length} heads. Drafted: {string.Join(", ", drafted.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}"))}");
        output.WriteLine($"Accepted: {string.Join(", ", submitted.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}"))}");
        // Non-vacuous: the sampled heads open and accept a spread of gameplay openings.
        Assert.True(drafted.Count >= 8, $"Only {drafted.Count} opening stages produced a draft.");
        Assert.True(submitted.Count >= 8, $"Only {submitted.Count} action stages accepted a submission.");
    }

    private static (T? Value, string? Error) Capture<T>(Func<T> call) where T : class
    {
        try { return (call(), null); }
        catch (TargetInvocationException error) { return (null, error.InnerException!.GetType().Name); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException) { return (null, error.GetType().Name); }
    }

    private static MethodInfo DraftMethod(OwnerDecisionRow row) =>
        AdapterMethod(row.DraftBuilderName, typeof(CampaignActionAudience), row.ElementKey is null);

    private static MethodInfo SubmitMethod(OwnerDecisionRow row)
    {
        var method = AdapterMethod(row.SubmitMethodName, typeof(CampaignActionSubmission), row.ElementKey is null);
        Assert.Equal(typeof(ExerciseStepResult), method.ReturnType);
        return method;
    }

    // A per-element opening's adapter methods take the acting element id; a singleton's do not.
    private static MethodInfo AdapterMethod(string name, Type second, bool perElement)
    {
        Type[] parameters = perElement ? [typeof(ExerciseSession), second, typeof(string)] : [typeof(ExerciseSession), second];
        return typeof(CampaignHostAdapter).GetMethod(name, BindingFlags.Public | BindingFlags.Static, parameters)
            ?? throw new InvalidOperationException(
                $"CampaignHostAdapter.{name}({string.Join(", ", parameters.Select(type => type.Name))}) was not found.");
    }

    private static OwnerDecisionDraft InvokeDraft(OwnerDecisionRow row, ExerciseSession session, CampaignActionAudience seat, string element)
    {
        var draft = DraftMethod(row).Invoke(null, row.ElementKey is null ? [session, seat, element] : [session, seat])!;
        var type = draft.GetType();
        var visible = (byte[])type.GetProperty("VisibleBytes")!.GetValue(draft)!;
        var version = (long)type.GetProperty("AuthorityVersion")!.GetValue(draft)!;
        // The Movement draft carries typed moves; the Host orders them by origin, then destination.
        if (type.GetProperty("PrivateMovementActions") is { } moves)
            return new OwnerDecisionDraft(visible, version, ((IEnumerable)moves.GetValue(draft)!).Cast<MoveElementAction>()
                .OrderBy(move => move.OriginLocationId, StringComparer.Ordinal)
                .ThenBy(move => move.DestinationLocationId, StringComparer.Ordinal).Select(move => move.ActionId).ToArray());
        var ids = Assert.Single(type.GetProperties(), property => property.Name.StartsWith("Private", StringComparison.Ordinal)
            && property.Name.EndsWith("ActionIds", StringComparison.Ordinal));
        return new OwnerDecisionDraft(visible, version, ((IEnumerable<string>)ids.GetValue(draft)!).ToArray());
    }

    private static ExerciseStepResult InvokeSubmit(OwnerDecisionRow row, ExerciseSession session,
        CampaignActionSubmission submission, string element) =>
        (ExerciseStepResult)SubmitMethod(row).Invoke(null, row.ElementKey is null ? [session, submission, element] : [session, submission])!;
}
