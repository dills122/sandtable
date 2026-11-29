using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Xunit;

namespace Cna.Core.Tests.Exercises.Sequencing;

// S2: differential oracle. Old resolver = ExerciseSession.Pending (the cascade). New resolver =
// PendingFromCursor over Cna1979LandSequenceV4.CreateTurn. Fixture sets: every S0 scenario sample
// (real sessions, every accepted step) plus every PendingFixtures session (#581, one per subtype).
// When a Stage 3 slice adds a PendingDecision subtype without a derivation row, these fail naming it.
public sealed class PendingEquivalenceOracleTests
{
    // Subtypes no fixture drives today. Shrinks as slices land fixtures; a subtype missing from both the
    // observed set and this list fails the completeness test, and a listed subtype that IS observed
    // fails it too (so the list cannot rot).
    private static readonly string[] NotDriven = [];

    private sealed record Row(string Fixture, string Label, ExerciseSession Session, string? Actual, string PositionId,
        IReadOnlyList<string> NonNull);

    private static IEnumerable<Row> Rows()
    {
        foreach (var sample in SequencingScenarios.All.SelectMany(s => s.Samples))
            yield return new Row(sample.Scenario, sample.Label, sample.Session, LegacyPendingOracle.Resolve(sample.Session)?.GetType().Name, sample.PositionId, sample.NonNullCurrentFields);
        var reaction = NativeReactionPendingTests.OpenWindowFixture();
        yield return new Row("NativeReaction", "open", reaction, LegacyPendingOracle.Resolve(reaction)?.GetType().Name,
            CampaignExercises.QueryCheckpoint(reaction).PositionId, []);
        foreach (var pair in PendingFixtures.All.OrderBy(p => p.Key.Name, StringComparer.Ordinal))
        {
            var session = pair.Value();
            yield return new Row("PendingFixtures", pair.Key.Name, session, LegacyPendingOracle.Resolve(session)?.GetType().Name,
                CampaignExercises.QueryCheckpoint(session).PositionId, []);
        }
    }

    private static string Describe(Row row, string? derived) =>
        $"{row.Fixture}/{row.Label}: actual={row.Actual ?? "<null>"} derived={derived ?? "<null>"} "
        + $"position={row.PositionId} nonNull=[{string.Join(",", row.NonNull)}]";

    [Fact]
    public void DerivedPendingEqualsTheCascadeOverEveryFixtureSession()
    {
        foreach (var scenario in SequencingScenarios.All) AssertCompletePrefixes(scenario);
        var rows = Rows().ToList();
        var mismatches = rows.Select(row => (row, derived: PendingFromCursor.Derive(row.Session)))
            .Where(x => x.derived != x.row.Actual).Select(x => Describe(x.row, x.derived)).ToList();
        Assert.True(rows.Count > 150, $"too few oracle rows: {rows.Count}");
        if (Environment.GetEnvironmentVariable("SEQUENCING_DUMP") is { Length: > 0 } dump)
            File.WriteAllLines(dump + ".mismatch", mismatches.Append(
                $"rows={rows.Count} fixtures={rows.Select(r => r.Fixture).Distinct().Count()} distinctSubtypes={rows.Select(r => r.Actual).Where(x => x is not null).Distinct().Count()}"));
        Assert.Empty(mismatches);
        foreach (var row in rows)
        {
            Assert.Equal(LegacyPendingOracle.Resolve(row.Session), row.Session.Pending);
            Assert.Equal(LegacyPendingOracle.Resolve(row.Session, false), row.Session.StagePending);
            CheckpointArmEquivalenceTests.AssertEquivalent(row.Session, $"{row.Fixture}/{row.Label}");
            Assert.True(CampaignExercises.Reconstruct(row.Session).IsVerified, Describe(row, row.Actual));
        }
    }

    [Theory]
    [InlineData(nameof(StageEntryWeatherPending), "CurrentInitiativeDeclaration")]
    [InlineData(nameof(StageEntryMovePending), "CurrentStageEntryReserve")]
    public void EarlierFieldCannotChangeHistoryDerivedPending(string typeName, string field)
    {
        var session = PendingFixtures.All.Single(pair => pair.Key.Name == typeName).Value();
        var clone = SessionTamper.Clone(session);
        SessionTamper.Set(clone, field, null);
        Assert.NotEqual(LegacyPendingOracle.Resolve(session), LegacyPendingOracle.Resolve(clone));
        Assert.Equal(PendingFromCursor.Derive(session), PendingFromCursor.Derive(clone));
        Assert.Equal(session.Pending, clone.Pending);
    }

    [Fact]
    public void EarlierOperationStagePayloadCannotChangePending()
    {
        var session = PendingFixtures.All[typeof(ThirdStageSecondReservePending)]();
        Assert.NotNull(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault));
        var clone = SessionTamper.Clone(session);
        SessionTamper.Set(clone, "CurrentStageEntryAssault", null);
        Assert.Equal(session.Pending, clone.Pending);
        Assert.Equal(PendingFromCursor.Derive(session), PendingFromCursor.Derive(clone));
    }

    [Theory]
    [InlineData("op2.first")]
    [InlineData("op2.second")]
    [InlineData("op3.first")]
    [InlineData("op3.second")]
    public void NoAttackOccurrenceCannotAdmitRepeatOrChangePending(string label)
    {
        var session = SequencingScenarios.All[0].Samples.Single(s => s.Label == label + ".reserve-release").Session;
        var release = CampaignExercises.QueryPendingNativeCycleControl(session);
        Assert.False(release.HasRetainedCombatRandomCursor);
        Assert.False(CampaignExercises.SubmitNativeCycleControl(session,
            release.ActingSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth,
            CampaignNativeCycleControlChoiceV28.Repeat, SequencingScenarios.Hash("nonlegacy-repeat")).IsAccepted);
        AssertMatchesLegacy(session, label + ".repeat-refused");
    }

    [Theory]
    [InlineData(1, 2UL)]
    [InlineData(1, 3UL)]
    [InlineData(12, 12345UL)]
    public void EveryTurnBoundaryPrefixMatchesTheFrozenCascade(int initialTurn, ulong seed)
    {
        var recorder = SequencingScenarios.DriveTurnBoundary(initialTurn, seed);
        AssertCompletePrefixes(recorder);
        foreach (var sample in recorder.Samples)
        {
            AssertMatchesLegacy(sample.Session, $"{sample.Scenario}/{sample.Label}");
            Assert.True(CampaignExercises.Reconstruct(sample.Session).IsVerified, sample.Label);
        }
    }

    private static void AssertCompletePrefixes(SequencingRecorder recorder)
    {
        var counts = recorder.Samples.Select(sample => sample.Session.CurrentHistory.Count).ToArray();
        Assert.Equal(Enumerable.Range(counts[0], counts[^1] - counts[0] + 1), counts);
        if (Environment.GetEnvironmentVariable("SEQUENCING_DUMP") is { Length: > 0 } path)
            File.WriteAllText(path + "." + recorder.Samples[0].Scenario, $"{counts.Length} prefixes ({counts[0]}..{counts[^1]})");
    }

    internal static void AssertMatchesLegacy(ExerciseSession session, string label)
    {
        var expected = LegacyPendingOracle.Resolve(session);
        var actual = PendingFromCursor.Derive(session);
        Assert.True(expected?.GetType().Name == actual,
            $"{label}: position={CampaignExercises.QueryCheckpoint(session).PositionId}, "
            + $"history={session.CurrentHistory.Count}, legacy={expected?.GetType().Name ?? "<null>"}, derived={actual ?? "<null>"}");
        Assert.Equal(expected, session.Pending);
        Assert.Equal(LegacyPendingOracle.Resolve(session, false), session.StagePending);
        CheckpointArmEquivalenceTests.AssertEquivalent(session, label);
    }

    [Theory]
    [InlineData("land.position.operation-2.initiative-declaration", "stage-entry-initiative-declaration")]
    [InlineData("land.position.operation-2.first-player.reserve-designation", "stage-entry-reserve")]
    [InlineData("land.position.operation-2.second-player.reserve-designation", "stage-entry-reserve")]
    [InlineData("land.position.operation-3.initiative-declaration", "stage-entry-initiative-declaration")]
    [InlineData("land.position.operation-3.first-player.reserve-designation", "stage-entry-reserve")]
    [InlineData("land.position.operation-3.second-player.reserve-designation", "stage-entry-reserve")]
    public void DiscoveryUsesTheCursorAtStageBoundaries(string position, string stage)
    {
        var rows = Rows().Where(row => row.PositionId == position).ToArray();
        Assert.NotEmpty(rows);
        Assert.All(rows, row => Assert.Equal([stage], CampaignOpenSeatCatalog.CandidatesFor(row.Session).Stages));
    }

    [Fact]
    public void BoundaryDiscoveryUsesCursorRatherThanTheSharedPendingSubtype()
    {
        var rows = Rows().Where(row => row.Actual == nameof(TurnBoundaryPending)).ToArray();
        Assert.NotEmpty(rows);
        foreach (var row in rows)
        {
            var expected = row.PositionId switch
            {
                "land.position.operation-1.initiative-declaration" => new[] { "stage-entry-initiative-declaration" },
                "land.position.operation-1.first-player.reserve-designation" => new[] { "stage-entry-reserve" },
                _ => Array.Empty<string>(),
            };
            Assert.Equal(expected, CampaignOpenSeatCatalog.CandidatesFor(row.Session).Stages);
        }
    }

    [Fact]
    public void EverySubtypeIsDerivableOrExceptionListedAndObservedOrNamedNotDriven()
    {
        var subtypes = typeof(PendingDecision).Assembly.GetTypes()
            .Where(t => t.BaseType == typeof(PendingDecision)).Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();
        var turn = Cna1979LandSequenceV4.CreateTurn(1);
        var later = Cna1979LandSequenceV4.CreateTurn(2);
        var derivable = turn.SelectMany(p => Enum.GetValues<PendingLastEvent>()
                .Select(e => PendingFromCursor.Derive(turn, p.PositionId, e)))
            .Concat(later.Select(p => PendingFromCursor.Derive(later, p.PositionId, PendingLastEvent.CompletedPosition, false)))
            .Concat(Rows().Select(row => PendingFromCursor.Derive(row.Session)))
            .Where(x => x is not null).Select(x => x!).ToHashSet(StringComparer.Ordinal);
        var unmapped = subtypes.Where(t => !derivable.Contains(t) && !PendingExceptionTable.Unobservable.Contains(t)).ToArray();
        Assert.True(unmapped.Length == 0,
            "PendingDecision subtype(s) with no derivation row and no exception entry (add one row to the "
            + "Pending*Table files in src/Cna.Core/Exercises/Sequencing): " + string.Join(", ", unmapped));
        Assert.All(PendingExceptionTable.Unobservable, t => Assert.Contains(t, subtypes)); // stale exception entry

        var observed = Rows().Select(r => r.Actual).Where(x => x is not null).Select(x => x!).ToHashSet(StringComparer.Ordinal);
        var neverObserved = subtypes.Where(t => !observed.Contains(t) && !PendingExceptionTable.Unobservable.Contains(t)).ToArray();
        Assert.True(neverObserved.Order(StringComparer.Ordinal).SequenceEqual(NotDriven.Order(StringComparer.Ordinal)),
            "Subtypes with no driven fixture (add a fixture or list under NotDriven): "
            + string.Join(", ", neverObserved.Except(NotDriven)) + " | NotDriven but now observed: "
            + string.Join(", ", NotDriven.Where(observed.Contains)));
    }

    [Fact]
    public void EveryCatalogPositionTheFixturesVisitIsAccountedForAndTheUnvisitedSetIsPinned()
    {
        foreach (var firstTurn in new[] { true, false })
        {
            var visited = Rows().Where(row => (CampaignGameTurn.CurrentGameTurn(row.Session) == row.Session.CurrentSnapshot.Setup.InitialGameTurn) == firstTurn)
                .Select(r => r.PositionId).ToHashSet(StringComparer.Ordinal);
            var turn = Cna1979LandSequenceV4.CreateTurn(firstTurn ? 1 : 2);
            var catalog = turn.Select(p => p.PositionId).ToHashSet(StringComparer.Ordinal);
            Assert.All(visited, v => Assert.Contains(v, catalog));
            var unvisited = turn.Select(p => p.PositionId).Where(p => !visited.Contains(p)).ToList();
            var expected = firstTurn ? ExpectedUnvisited : ExpectedLaterTurnUnvisited;
            Assert.True(unvisited.Count == expected,
                $"unvisited catalog positions {unvisited.Count} (expected {expected}):\n" + string.Join("\n", unvisited));
        }
    }

    // S3-9 visits the eight second-side selection/tail positions, including the end-of-turn
    // frontier. The remaining 20 are the four unvisited actual-combat cuts in each non-legacy occurrence.
    private const int ExpectedUnvisited = 20;
    private const int ExpectedLaterTurnUnvisited = 101; // T3: successor-turn first-side Reserve is now visited
}
