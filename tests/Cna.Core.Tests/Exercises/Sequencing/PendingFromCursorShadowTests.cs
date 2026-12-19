using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Xunit;
using Spike = Cna.Core.Tests.Exercises.PendingFromCursorSpikeTests;

namespace Cna.Core.Tests.Exercises.Sequencing;

// S1: the promoted src derivation (Cna.Core.Exercises.Sequencing.PendingFromCursor) is checked against the
// spike's test-local reference over the whole catalog, and its table coverage is pinned by reflection.
// Real-session equivalence with ExerciseSession.Pending is the S2 oracle's job.
public sealed class PendingFromCursorShadowTests
{
    private static string[] Subtypes() => typeof(PendingDecision).Assembly.GetTypes()
        .Where(t => t.BaseType == typeof(PendingDecision)).Select(t => t.Name).Order(StringComparer.Ordinal).ToArray();

    private static readonly string[] SuccessorOwnerStages =
    [
        "combat-selection", "custody", "cycle-control", "force-assignment", "post-assault-retreat",
        "post-combat-pass", "reserve-release", "retreat-before-assault", "stage-entry-initiative-declaration",
        "stage-entry-movement", "stage-entry-movement-completion", "stage-entry-reserve", "truck-convoy-pass",
    ];

    [Fact]
    public void ShadowDerivationEqualsTheSpikeReferenceAtEveryCatalogPositionForBothSpikeLastEvents()
    {
        foreach (var gameTurn in new[] { 1, 2 })
        {
            var turn = Cna1979LandSequenceV4.CreateTurn(gameTurn);
            foreach (var position in turn)
            {
                Assert.Equal(
                    Spike.PendingFromCursor.Derive(turn, position.PositionId, Spike.LastEvent.CompletedPosition, gameTurn == 1),
                    PendingFromCursor.Derive(turn, position.PositionId, PendingLastEvent.CompletedPosition, gameTurn == 1));
                Assert.Equal(
                    Spike.PendingFromCursor.Derive(turn, position.PositionId, Spike.LastEvent.MoveWithinPosition, gameTurn == 1),
                    PendingFromCursor.Derive(turn, position.PositionId, PendingLastEvent.MoveWithinPosition, gameTurn == 1));
            }
        }
    }

    [Fact]
    public void BothLaterStageOccurrencesUseTheSameHostStagesAtMatchingPositions()
    {
        var turn = Cna1979LandSequenceV4.CreateTurn(1);
        foreach (var first in turn.Where(p => p.OperationStage is 2 or 3 && p.ActorRole == LandActorRole.FirstActingSide))
        {
            var second = turn.Single(p => p.OperationStage == first.OperationStage && p.ActorRole == LandActorRole.SecondActingSide
                && p.PhaseId == first.PhaseId && p.SegmentId == first.SegmentId && p.StepId == first.StepId);
            Assert.Equal(CampaignOpenSeatCatalog.StagesAt(first, true), CampaignOpenSeatCatalog.StagesAt(second, true));
        }
    }

    [Fact]
    public void LaterTurnRoleOpeningsRequireTheirAcceptedHeadAfterThePrelude()
    {
        var turn = Cna1979LandSequenceV4.CreateTurn(2);
        var openings = turn.Where(position => CampaignOpenSeatCatalog.StagesAt(position, false)!.Count > 0).ToArray();
        var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["land.position.operation-1.initiative-declaration"] = ["stage-entry-initiative-declaration"],
            ["land.position.operation-2.initiative-declaration"] = ["stage-entry-initiative-declaration"],
            ["land.position.operation-3.initiative-declaration"] = ["stage-entry-initiative-declaration"],
        };
        foreach (var stage in new[] { 1, 2, 3 })
        {
            foreach (var role in new[] { "first-player", "second-player" })
            {
                var prefix = $"land.position.operation-{stage}.{role}.";
                expected.Add(prefix + "reserve-designation", ["stage-entry-reserve"]);
                expected.Add(prefix + "movement-and-combat.movement", ["stage-entry-movement", "stage-entry-movement-completion"]);
                expected.Add(prefix + "movement-and-combat.combat.position-determination", ["combat-selection"]);
                expected.Add(prefix + "movement-and-combat.combat.retreat-before-assault", ["retreat-before-assault"]);
                expected.Add(prefix + "movement-and-combat.combat.force-assignment", ["force-assignment"]);
                expected.Add(prefix + "movement-and-combat.combat.close-assault", ["post-assault-retreat", "custody"]);
                expected.Add(prefix + "movement-and-combat.reserve-release", ["reserve-release", "cycle-control"]);
                expected.Add(prefix + "truck-convoy-movement", ["truck-convoy-pass"]);
                expected.Add(prefix + "commonwealth-rail-movement", ["post-combat-pass"]);
                expected.Add(prefix + "repair.towing", ["post-combat-pass"]);
                expected.Add(prefix + "repair.maintenance", ["post-combat-pass"]);
                expected.Add(prefix + "patrol", ["post-combat-pass"]);
            }
        }
        Assert.Equal(expected.Keys.Order(StringComparer.Ordinal), openings.Select(p => p.PositionId).Order(StringComparer.Ordinal));
        foreach (var position in openings)
        {
            Assert.Equal(expected[position.PositionId], CampaignOpenSeatCatalog.StagesAt(position, false));
            var pending = PendingFromCursor.Derive(turn, position.PositionId, PendingLastEvent.CompletedPosition, false);
            var followsTurnPrelude = position.PositionId is "land.position.operation-1.initiative-declaration"
                or "land.position.operation-1.first-player.reserve-designation";
            Assert.Equal(followsTurnPrelude ? nameof(TurnBoundaryPending) : null, pending);
        }
        Assert.Equal(SuccessorOwnerStages,
            openings.SelectMany(position => CampaignOpenSeatCatalog.StagesAt(position, false)!).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EverySubtypeIsDerivableOrOnTheNamedExceptionListAndNothingIsInvented()
    {
        var turn = Cna1979LandSequenceV4.CreateTurn(1);
        var later = Cna1979LandSequenceV4.CreateTurn(2);
        var derived = turn.SelectMany(p => Enum.GetValues<PendingLastEvent>()
                .Select(e => PendingFromCursor.Derive(turn, p.PositionId, e)))
            .Concat(later.Select(p => PendingFromCursor.Derive(later, p.PositionId, PendingLastEvent.CompletedPosition, false)))
            .Where(x => x is not null).Select(x => x!).ToHashSet(StringComparer.Ordinal);
        var subtypes = Subtypes();
        Assert.Empty(derived.Except(subtypes));
        // These two overlays are history-derived, not functions of a bare catalog position.
        Assert.Equal(nameof(NativeReactionPending), PendingFromCursor.Derive(NativeReactionPendingTests.OpenWindowFixture()));
        Assert.Equal(nameof(TurnSuccessorPending), PendingFromCursor.Derive(PendingFixtures.All[typeof(TurnSuccessorPending)]()));
        derived.Add(nameof(NativeReactionPending));
        derived.Add(nameof(TurnSuccessorPending));
        var underived = subtypes.Except(derived).Order(StringComparer.Ordinal).ToArray();
        Assert.True(underived.SequenceEqual(PendingExceptionTable.Unobservable.Order(StringComparer.Ordinal)),
            "Subtype(s) with no derivation row and no exception entry: " + string.Join(", ",
                underived.Except(PendingExceptionTable.Unobservable)));
    }

    [Fact]
    public void CycleRepeatReturnsTheOccurrenceAssaultArmOrNullForTheLegacyOccurrence()
    {
        var turn = Cna1979LandSequenceV4.CreateTurn(1);
        string At(string suffix) => turn.Single(p => p.PositionId.EndsWith(suffix, StringComparison.Ordinal)).PositionId;
        Assert.Null(PendingFromCursor.Derive(turn, At("operation-1.first-player.movement-and-combat.movement"), PendingLastEvent.CycleRepeat));
        Assert.Equal("SecondAssaultPending",
            PendingFromCursor.Derive(turn, At("operation-1.second-player.movement-and-combat.movement"), PendingLastEvent.CycleRepeat));
        Assert.Equal("StageEntryAssaultPending",
            PendingFromCursor.Derive(turn, At("operation-2.first-player.movement-and-combat.movement"), PendingLastEvent.CycleRepeat));
    }

    [Fact]
    public void ReserveEventStaysOnReserveDesignationOnlyWhileDesignatingAndAdvancesOnCompletion()
    {
        var turn = Cna1979LandSequenceV4.CreateTurn(1);
        var reserve = turn.Single(p => p.PositionId.EndsWith("operation-2.second-player.reserve-designation", StringComparison.Ordinal));
        Assert.Equal("StageEntrySecondReservePending",
            PendingFromCursor.Derive(turn, reserve.PositionId, PendingLastEvent.ReserveWithinPosition));
        // Completion advanced the cursor to the next position: generic completed-position path.
        var next = turn[turn.ToList().IndexOf(reserve) + 1];
        Assert.Equal(PendingFromCursor.Derive(turn, next.PositionId, PendingLastEvent.CompletedPosition),
            PendingFromCursor.Derive(turn, next.PositionId, PendingLastEvent.ReserveWithinPosition));
    }

    [Fact]
    public void UnknownPositionIsRejected()
    {
        var turn = Cna1979LandSequenceV4.CreateTurn(1);
        Assert.Throws<ArgumentException>(() => PendingFromCursor.Derive(turn, "no.such.position", PendingLastEvent.CompletedPosition));
    }
}
