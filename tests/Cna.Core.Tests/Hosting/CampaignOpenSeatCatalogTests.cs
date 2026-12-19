using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Tests.Exercises.Sequencing;

namespace Cna.Core.Tests.Hosting;

public sealed class CampaignOpenSeatCatalogTests
{
    private static Type[] PendingSubtypes() => typeof(PendingDecision).Assembly.GetTypes()
        .Where(type => !type.IsAbstract && typeof(PendingDecision).IsAssignableFrom(type))
        .OrderBy(type => type.FullName, StringComparer.Ordinal).ToArray();

    [Fact]
    public void EveryPendingDecisionSubtypeHasExactlyOneCatalogRow()
    {
        var subtypes = PendingSubtypes();
        var oldRows = LegacyOpenSeatCatalogOracle.Rows;
        Assert.Equal(52, subtypes.Length);
        Assert.Equal(subtypes.OrderBy(type => type.Name), oldRows.Keys.OrderBy(type => type.Name));
        Assert.Equal(52, CampaignOpenSeatCatalog.Rows.Count);
        Assert.Equal(47, CampaignOpenSeatCatalog.Rows.Keys.Count(key => key.Mechanic != CheckpointMechanic.NoAttack));
        Assert.Equal(5, CampaignOpenSeatCatalog.Rows.Keys.Count(key => key.Mechanic == CheckpointMechanic.NoAttack));
        var names = CampaignOpenSeatCatalog.Rows.Keys.Select(key => key.PendingName).ToArray();
        Assert.Equal(subtypes.Select(type => type.Name).Order(StringComparer.Ordinal),
            names.Order(StringComparer.Ordinal));
        foreach (var (key, row) in CampaignOpenSeatCatalog.Rows)
        {
            var oldRow = oldRows.Single(pair => pair.Key.Name == key.PendingName).Value;
            if (key == CheckpointKey.TurnSuccessor)
            {
                // Remove this exception when the legacy oracle learns the successor family.
                // TurnSuccessorViewGoldens pins the actual successor catalog and both seats' output.
                Assert.Empty(oldRow.StageNames);
                Assert.Equal(["stage-entry-reserve", "stage-entry-movement", "stage-entry-movement-completion"], row.StageNames);
                Assert.Null(row.ExceptionReason);
                continue;
            }
            Assert.Equal(oldRow.StageNames, row.StageNames);
            Assert.Equal(oldRow.ExceptionReason, row.ExceptionReason);
        }
    }

    [Fact]
    public void WrongOccurrenceCannotFallBackToAnotherCatalogRow()
    {
        var valid = new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Move);
        var second = CampaignOpenSeatCatalog.RowFor(valid);
        var stageEntry = CampaignOpenSeatCatalog.RowFor(valid with { Occurrence = CheckpointOccurrence.StageEntry });
        Assert.Equal(["second-movement", "second-movement-completion", "reaction"], second.StageNames);
        Assert.Equal(["stage-entry-movement", "stage-entry-movement-completion", "reaction"], stageEntry.StageNames);
        Assert.NotSame(second, stageEntry);
        Assert.Throws<InvalidOperationException>(() =>
            CampaignOpenSeatCatalog.RowFor(valid with { Occurrence = CheckpointOccurrence.Stage2Preamble }));
        Assert.Throws<InvalidOperationException>(() =>
            CampaignOpenSeatCatalog.RowFor(new(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NativeReaction)));
    }

    [Fact]
    public void TamperedRetainedHistoryCannotSelectAnOpenSeatRow()
    {
        var original = Cna.Core.Tests.Exercises.PendingFixtures.All[typeof(StageEntryReservePending)]();
        var history = original.CurrentHistory;
        var head = Assert.IsType<Cna.Core.Campaigns.CampaignNativeSecondReserveV43>(history[^1]);
        var broken = Cna.Core.Tests.Exercises.SessionTamper.Clone(original);
        Cna.Core.Tests.Exercises.SessionTamper.Set(broken, nameof(ExerciseSession.CurrentHistory),
            history.SetItem(history.Count - 1, head with { PriorStateVersion = head.PriorStateVersion + 1 }));
        Assert.Throws<Cna.Core.Campaigns.InvalidCampaignHistoryException>(() =>
            CampaignOpenSeatCatalog.CandidatesFor(broken));
        Assert.Throws<Cna.Core.Campaigns.InvalidCampaignHistoryException>(() =>
            CampaignHostObservation.Query(broken, Cna.Core.Actions.CampaignActionAudience.Axis));
    }

    [Fact]
    public void CatalogIsIndexedByFullCheckpointKey()
    {
        Assert.IsAssignableFrom<IReadOnlyDictionary<CheckpointKey, CampaignOpenSeatRow>>(
            (object)CampaignOpenSeatCatalog.Rows);
    }

    [Fact]
    public void EveryCursorStageIsRegisteredAndStageThreeMatchesStageTwo()
    {
        foreach (var position in Cna1979LandSequence.CreateTurn(1))
        {
            var stages = CampaignOpenSeatCatalog.StagesAt(position, true);
            if (stages is null) continue;
            Assert.All(stages, stage => Assert.Contains(stage, CampaignOpenSeatCatalog.ReferencedStageNames));
            if (position.OperationStage == 3)
            {
                var stageTwo = Cna1979LandSequence.CreateTurn(1).Single(p => p.OperationStage == 2
                    && p.ActorRole == position.ActorRole && p.PhaseId == position.PhaseId
                    && p.SegmentId == position.SegmentId && p.StepId == position.StepId);
                Assert.Equal(CampaignOpenSeatCatalog.StagesAt(stageTwo, true), stages);
            }
        }
    }

    [Theory]
    [InlineData(2, LandActorRole.FirstActingSide)]
    [InlineData(2, LandActorRole.SecondActingSide)]
    [InlineData(3, LandActorRole.FirstActingSide)]
    [InlineData(3, LandActorRole.SecondActingSide)]
    public void LaterStageCombatOwnerStagesAreResolvedFromExactPosition(int stage, LandActorRole role)
    {
        var positions = Cna1979LandSequence.CreateTurn(1).Where(position =>
            position.OperationStage == stage && position.ActorRole == role && position.SegmentId == LandSegmentIds.Combat);
        Assert.Equal(["combat-selection"], At(LandStepIds.PositionDetermination));
        Assert.Equal(["retreat-before-assault"], At(LandStepIds.RetreatBeforeAssault));
        Assert.Equal(["force-assignment"], At(LandStepIds.ForceAssignment));
        Assert.Equal(["post-assault-retreat", "custody"], At(LandStepIds.CloseAssault));
        Assert.Empty(At(LandStepIds.Barrage));
        Assert.Empty(At(LandStepIds.AntiArmor));

        IReadOnlyList<string> At(string step) => CampaignOpenSeatCatalog.StagesAt(
            positions.Single(position => position.StepId == step), true)!;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(13)]
    public void LaterTurnCatalogExposesOnlyTheSupportedOwnerPositions(int gameTurn)
    {
        const string first = "land.position.operation-1.first-player.";
        foreach (var position in Cna1979LandSequence.CreateTurn(gameTurn))
        {
            var expected = position.PositionId.Replace(".second-player.", ".first-player.", StringComparison.Ordinal)
                .Replace("operation-2.", "operation-1.", StringComparison.Ordinal)
                .Replace("operation-3.", "operation-1.", StringComparison.Ordinal) switch
            {
                "land.position.operation-1.initiative-declaration" => new[] { "stage-entry-initiative-declaration" },
                first + "reserve-designation" => new[] { "stage-entry-reserve" },
                first + "movement-and-combat.movement" => new[] { "stage-entry-movement", "stage-entry-movement-completion" },
                first + "movement-and-combat.combat.position-determination" => new[] { "combat-selection" },
                first + "movement-and-combat.combat.retreat-before-assault" => new[] { "retreat-before-assault" },
                first + "movement-and-combat.combat.force-assignment" => new[] { "force-assignment" },
                first + "movement-and-combat.combat.close-assault" => new[] { "post-assault-retreat", "custody" },
                first + "movement-and-combat.reserve-release" => new[] { "reserve-release", "cycle-control" },
                first + "truck-convoy-movement" => new[] { "truck-convoy-pass" },
                first + "commonwealth-rail-movement" or first + "repair.towing" or first + "repair.maintenance" or first + "patrol"
                    => new[] { "post-combat-pass" },
                _ => Array.Empty<string>(),
            };
            Assert.Equal(expected, CampaignOpenSeatCatalog.StagesAt(position, false));
            Assert.All(expected, stage => Assert.Contains(stage, CampaignOpenSeatCatalog.ReferencedStageNames));
        }
    }

    [Fact]
    public void NativeReactionPendingHasOnlyTheReactionRoute()
    {
        var overlay = CampaignOpenSeatCatalog.Rows[new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.NativeReaction)];
        Assert.Equal(["reaction"], overlay.StageNames);
        foreach (var occurrence in new[] { CheckpointOccurrence.Second, CheckpointOccurrence.StageEntry,
            CheckpointOccurrence.StageEntrySecond, CheckpointOccurrence.ThirdStage, CheckpointOccurrence.ThirdStageSecond, CheckpointOccurrence.TurnSuccessor })
            Assert.Same(overlay, CampaignOpenSeatCatalog.RowFor(new(occurrence, CheckpointMechanic.NativeReaction)));
        Assert.Equal(["second-movement", "second-movement-completion", "reaction"],
            CampaignOpenSeatCatalog.Rows[new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Move)].StageNames);
        Assert.Equal(["stage-entry-movement", "stage-entry-movement-completion", "reaction"],
            CampaignOpenSeatCatalog.Rows[new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Move)].StageNames);
        Assert.Equal(["stage-entry-movement", "stage-entry-movement-completion", "reaction"],
            CampaignOpenSeatCatalog.Rows[new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move)].StageNames);
        Assert.Equal(["stage-entry-movement", "stage-entry-movement-completion", "reaction"],
            CampaignOpenSeatCatalog.Rows[new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move)].StageNames);
        Assert.Equal(["stage-entry-movement", "stage-entry-movement-completion", "reaction"],
            CampaignOpenSeatCatalog.Rows[new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Move)].StageNames);
    }

    [Fact]
    public void NativeReactionAcceptedStepUsesNewContractWithoutChangingLegacyKind()
    {
        Assert.Equal("contact-reaction", CampaignHostAcceptedStep.ContactReactionKind);
        Assert.Equal(50, CampaignHostAcceptedStep.ContactReactionContractVersion);
        Assert.Equal("native-reaction", CampaignHostAcceptedStep.NativeReactionKind);
        Assert.Equal(150, CampaignHostAcceptedStep.NativeReactionContractVersion);
    }

    [Fact]
    public void EveryRowNamesStagesOrAnExceptionReasonNeverBothNeverNeither()
    {
        foreach (var (key, row) in CampaignOpenSeatCatalog.Rows)
        {
            var hasStages = row.StageNames.Count > 0;
            var hasReason = !string.IsNullOrWhiteSpace(row.ExceptionReason);
            Assert.True(hasStages ^ hasReason, $"{key} must name stages XOR give an exception reason.");
            Assert.Equal(row.StageNames.Count, row.StageNames.Distinct(StringComparer.Ordinal).Count());
        }
    }
}
