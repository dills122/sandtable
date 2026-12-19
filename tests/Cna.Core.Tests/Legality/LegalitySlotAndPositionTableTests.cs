using Cna.Core.Hosting;
using Cna.Core.Legality;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Legality;

// Single-source legality, issue #726, slice L1: the two small routing tables carry a typed address
// beside the value the Host switches on. These tests hold the typed address true. Parity of the values
// with the Host's copies is held by Cna.ArchitectureTests.OwnerDecisionTableParityTests.
public sealed class LegalitySlotAndPositionTableTests
{
    [Fact]
    public void SlotTableCoversTheSlotEnumInOrder() =>
        Assert.Equal(Enum.GetValues<CampaignCombatSelectionSlot>(), CombatSelectionSlotTable.Rows.Select(row => row.Slot));

    [Fact]
    public void SlotAddressMatchesTheSlotName()
    {
        foreach (var row in CombatSelectionSlotTable.Rows)
        {
            Assert.Same(row, CombatSelectionSlotTable.Find(row.Slot));
            var name = row.Slot.ToString();
            Assert.Equal(!name.StartsWith("Successor", StringComparison.Ordinal), row.IsInitialTurn);
            Assert.Equal(name.EndsWith("Second", StringComparison.Ordinal) ? LandActorRole.SecondActingSide : LandActorRole.FirstActingSide,
                row.Role);
            int? stage = name.Contains("StageOne", StringComparison.Ordinal) ? 1
                : name.Contains("StageTwo", StringComparison.Ordinal) ? 2
                : name.Contains("StageThree", StringComparison.Ordinal) ? 3 : null;
            Assert.Equal(stage, row.OperationStage);
            Assert.Equal(stage is null, name.Contains("Later", StringComparison.Ordinal));
        }
        // One slot per (turn class, stage, role): no two rows share an address.
        Assert.Equal(CombatSelectionSlotTable.Rows.Count, CombatSelectionSlotTable.Rows
            .Select(row => (row.IsInitialTurn, row.OperationStage, row.Role)).Distinct().Count());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void PositionAddressMatchesTheLandSequence(int gameTurn)
    {
        var turn = Cna1979LandSequence.CreateTurn(gameTurn);
        Assert.Equal(SystemStepPositionTable.Rows.Count,
            SystemStepPositionTable.Rows.Select(row => row.PositionId).Distinct(StringComparer.Ordinal).Count());
        foreach (var row in SystemStepPositionTable.Rows)
        {
            Assert.Same(row, SystemStepPositionTable.Find(row.PositionId));
            var position = Assert.Single(turn, value => value.PositionId == row.PositionId);
            Assert.True((position.OperationStage, position.PhaseId, position.SegmentId) == (row.OperationStage, row.PhaseId, row.SegmentId),
                $"{row.PositionId}: table ({row.OperationStage}, {row.PhaseId}, {row.SegmentId}), "
                + $"sequence ({position.OperationStage}, {position.PhaseId}, {position.SegmentId}).");
            // The typed address identifies the position: no other catalog position shares it.
            Assert.Single(turn, value => (value.OperationStage, value.PhaseId, value.SegmentId)
                == (row.OperationStage, row.PhaseId, row.SegmentId));
            // System steps: neither acting side decides at these positions.
            Assert.False(position.ActorRole is LandActorRole.FirstActingSide or LandActorRole.SecondActingSide,
                $"{row.PositionId} belongs to {position.ActorRole}.");
        }
        Assert.Null(SystemStepPositionTable.Find("land.position.no-such-position"));
    }
}
