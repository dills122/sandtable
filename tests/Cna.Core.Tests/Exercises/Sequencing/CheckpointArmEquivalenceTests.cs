using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises.Sequencing;

public sealed class CheckpointArmEquivalenceTests
{
    [Fact]
    public void NativeReactionOpeningUsesSameArmAsDerivedPending() =>
        AssertEquivalent(NativeReactionPendingTests.OpenWindowFixture(), "reaction-opening");

    internal static (ExerciseCheckpoint Checkpoint, CheckpointKey Key, ExerciseReconstructionResult? Replay) AssertEquivalent(ExerciseSession session, string label, string? captureAddress = null)
    {
        var oldCheckpoint = LegacyCheckpointOracle.QueryCheckpoint(session);
        var checkpoint = CampaignExercises.QueryCheckpoint(session, out var queryKey);
        var detail = $"{label}: position={checkpoint.PositionId} stateVersion={checkpoint.StateVersion} history={session.CurrentHistory.Count}";
        ReleaseControlEquivalenceAssertions.AssertEquivalent(session, detail);
        TailRoutingEquivalenceAssertions.AssertEquivalent(session, detail);
        Assert.Equal((oldCheckpoint.ContractVersion, oldCheckpoint.CampaignId, oldCheckpoint.StateVersion,
                oldCheckpoint.RulesetHash, oldCheckpoint.PositionId),
            (checkpoint.ContractVersion, checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.RulesetHash, checkpoint.PositionId));
        Assert.Equal(PendingFromCursor.DeriveKey(session), queryKey);
        var oldCandidates = LegacyOpenSeatCatalogOracle.CandidatesFor(session);
        var candidates = Cna.Core.Hosting.CampaignOpenSeatCatalog.CandidatesFor(session);
        // A1 deliberately exposes previously Core-only successor heads. Keep the frozen
        // oracle unchanged and continue exact parity for every other occurrence.
        // Remove this exception when the legacy oracle learns the successor family;
        // TurnSuccessorViewGoldens pins both seats' catalog and observation bytes meanwhile.
        if (queryKey == CheckpointKey.TurnSuccessor)
        {
            Assert.False(candidates.IsLegacyChain);
            var expectedStages = checkpoint.PositionId switch
            {
                "land.position.operation-1.first-player.reserve-designation" => new[] { "stage-entry-reserve" },
                "land.position.operation-1.first-player.movement-and-combat.movement" => new[] { "stage-entry-movement", "stage-entry-movement-completion" },
                _ => Array.Empty<string>(),
            };
            Assert.Equal(expectedStages, candidates.Stages);
        }
        else
        {
            Assert.Equal((oldCandidates.IsLegacyChain, oldCandidates.ExceptionReason),
                (candidates.IsLegacyChain, candidates.ExceptionReason));
            Assert.Equal(oldCandidates.Stages, candidates.Stages);
        }
        foreach (var audience in new[] { Cna.Core.Actions.CampaignActionAudience.Axis, Cna.Core.Actions.CampaignActionAudience.Commonwealth })
        {
            var expectedObservation = LegacyHostObservationOracle.Query(session, audience);
            var actualObservation = Cna.Core.Hosting.CampaignHostObservation.Query(session, audience);
            if (queryKey == CheckpointKey.TurnSuccessor)
            {
                Assert.Equal(expectedObservation.Position, actualObservation.Position);
                Assert.True(actualObservation.WorldAvailable);
            }
            else
                Assert.Equal(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(expectedObservation),
                    System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(actualObservation));
        }
        if (session.Pregame is not null) return (checkpoint, queryKey, null);
        var expected = LegacyCheckpointOracle.ReconstructOne(session);
        var actual = CampaignExercises.ReconstructOne(session, includeStreamHash: true, predecessorVerified: true, out var replayKey);
        Assert.True(queryKey == replayKey, $"{detail}: query={queryKey}, replay={replayKey}");
        Assert.True(expected.IsVerified, $"{detail}: legacy reconstruction refused: {expected.FailureReason}");
        Assert.Equal(expected.IsVerified, actual.IsVerified);
        Assert.Equal(expected.FailureReason, actual.FailureReason);
        Assert.Equal(expected.ContractVersion, actual.ContractVersion);
        Assert.Equal(expected.ExpectedSnapshotHash, actual.ExpectedSnapshotHash);
        Assert.Equal(expected.ReconstructedSnapshotHash, actual.ReconstructedSnapshotHash);
        Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
        Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
        var address = captureAddress ?? $"{label}/{checkpoint.CampaignId}/{actual.EventStreamHash}";
        // The exact persisted-prefix loop supplies an address for every live and
        // cold cut. Other HTTP predecessor walks still prove checkpoint parity,
        // but do not multiply the builder probes for those same cuts.
        if (captureAddress is not null || label is not ("live HTTP prefix" or "cold HTTP prefix"))
            HostBuilderEquivalenceAssertions.AssertEquivalent(session, detail, address);
        if (S7cPrefixCapture.Enabled)
            S7cPrefixCapture.Write("checkpoint", address, new
            {
                QueryKey = queryKey,
                ReplayKey = replayKey,
                checkpoint.ContractVersion,
                checkpoint.CampaignId,
                checkpoint.StateVersion,
                checkpoint.RulesetHash,
                checkpoint.PositionId,
                actual.FailureReason,
                actual.ExpectedSnapshotHash,
                actual.ReconstructedSnapshotHash,
                actual.ReconstructedSnapshotBytes,
                actual.EventStreamHash,
                Snapshot = CampaignCurrentSnapshotSerializer.Serialize(session.CurrentSnapshot, session.Context),
            });

        var oldSelection = LegacyCheckpointOracle.ReconstructionSelection(session);
        var oldPending = LegacyPendingOracle.Resolve(session)?.GetType().Name;
        // V44 opening: the old reconstruction selector ignored the query's Reaction cut.
        // Closed V60: the old replay selector retained Reaction ownership instead of resuming Move.
        // Both delegate the exact old event payload and are the explicit S4 ruling.
        if (session.CurrentHistory.LastOrDefault() is CampaignNativeSecondMoveV44 { ReactionWindow: not null })
        {
            Assert.Equal(CheckpointMechanic.NativeReaction, queryKey.Mechanic);
            Assert.Equal(queryKey.Occurrence == CheckpointOccurrence.TurnSuccessor
                ? CheckpointKey.TurnSuccessor : queryKey with { Mechanic = CheckpointMechanic.Move }, oldSelection.Key);
            Assert.Equal(nameof(NativeReactionPending), oldPending);
        }
        else if (session.CurrentHistory.LastOrDefault() is CampaignNativeReactionClosedV60 { WindowAfter: null })
        {
            Assert.Equal(queryKey.Occurrence == CheckpointOccurrence.TurnSuccessor
                ? CheckpointMechanic.TurnSuccessor : CheckpointMechanic.Move, queryKey.Mechanic);
            Assert.Equal(queryKey with { Mechanic = CheckpointMechanic.NativeReaction }, oldSelection.Key);
            Assert.Equal(queryKey.PendingName, oldPending);
        }
        else if (queryKey.Mechanic == CheckpointMechanic.NativeReaction)
        {
            Assert.Equal(queryKey, oldSelection.Key);
            Assert.Equal(nameof(NativeReactionPending), oldPending);
        }
        else
            Assert.True(oldSelection.Key == queryKey, $"{detail}: legacy={oldSelection.Arm}, derived={queryKey}");
        var pending = session.PendingCheckpoint;
        var reconstruction = session.ReconstructionCheckpoint;
        if (queryKey == CheckpointKey.Legacy)
        {
            Assert.Null(pending);
            Assert.Null(reconstruction);
        }
        else
        {
            Assert.NotNull(pending);
            Assert.Equal(queryKey, pending.Key);
            Assert.Same(LegacyPendingOracle.Resolve(session)?.Predecessor, pending.Predecessor);
            Assert.NotNull(reconstruction);
            Assert.Equal(queryKey, reconstruction.Key);
            var oldPredecessor = session.NativeReaction is { Last: CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60 } reaction
                ? reaction.OpenPredecessor : LegacyPendingOracle.Resolve(session, false)?.Predecessor;
            Assert.Same(oldPredecessor, reconstruction.Predecessor);
        }
        return (checkpoint, queryKey, actual);
    }

    [Theory]
    [InlineData("trigger")]
    [InlineData("move")]
    [InlineData("close")]
    public void ReconstructionBindingUsesOnlyTheHeadOccurrence(string headKind)
    {
        var original = NativeReactionPendingTests.ReactionHeadFixture(headKind);
        var binding = Assert.IsType<CheckpointBinding>(original.ReconstructionCheckpoint);
        var payloadKey = CheckpointDispatch.PayloadKey(original, binding.Key);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(payloadKey));
        Assert.Same(retained.Predecessor, binding.Predecessor);
        var unrelatedKey = payloadKey with { Occurrence = CheckpointOccurrence.ThirdStageSecond };
        Assert.NotEqual(payloadKey, unrelatedKey);
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(unrelatedKey, retained with { Predecessor = original }));
        Assert.Equal(binding, clone.ReconstructionCheckpoint);
        Assert.Equal(original.PendingCheckpoint, clone.PendingCheckpoint);
        Assert.True(CampaignExercises.Reconstruct(clone).IsVerified);

        // Even a correctly typed event with a predecessor from the wrong prefix cannot replay.
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(payloadKey, retained with { Predecessor = original }));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.Equal(ExerciseReconstructionFailureReason.InvalidHistory, CampaignExercises.Reconstruct(clone).FailureReason);
    }

    [Theory]
    [InlineData("trigger")]
    [InlineData("move")]
    [InlineData("close")]
    public void ReactionHeadTamperingRefusesBeforePayloadDispatch(string headKind)
    {
        var original = NativeReactionPendingTests.ReactionHeadFixture(headKind);
        AssertEquivalent(original, headKind);
        var history = original.CurrentHistory;
        var last = history[^1];
        object wrongStamp = last switch
        {
            CampaignNativeSecondMoveV44 value => value with { PriorStateVersion = value.PriorStateVersion + 1 },
            CampaignNativeReactionMoveV59 value => value with { GameTurn = value.GameTurn + 1 },
            CampaignNativeReactionClosedV60 value => value with { GameTurn = value.GameTurn + 1 },
            _ => throw new InvalidOperationException("Unexpected fixture head."),
        };
        object forged = last switch
        {
            CampaignNativeSecondMoveV44 value => value with { PriorEventHash = SequencingScenarios.Hash("forged-trigger") },
            CampaignNativeReactionMoveV59 value => value with { WindowId = new(SequencingScenarios.Hash("forged-window")) },
            CampaignNativeReactionClosedV60 value => value with { WindowId = new(SequencingScenarios.Hash("forged-window")) },
            _ => throw new InvalidOperationException("Unexpected fixture head."),
        };
        object forgedPayload = last switch
        {
            CampaignNativeSecondMoveV44 value => value with { DestinationLocationId = "forged" },
            CampaignNativeReactionMoveV59 value => value with { DestinationLocationId = "forged" },
            CampaignNativeReactionClosedV60 value => value with { ResultWorldHash = SequencingScenarios.Hash("forged-world") },
            _ => throw new InvalidOperationException("Unexpected fixture head."),
        };
        foreach (var altered in new[]
        {
            history.SetItem(history.Count - 1, forgedPayload),
            history.SetItem(history.Count - 1, wrongStamp),
            history.SetItem(history.Count - 1, forged),
            history.SetItem(history.Count - 2, last).SetItem(history.Count - 1, history[^2]),
        })
        {
            var broken = SessionTamper.Clone(original);
            SessionTamper.Set(broken, nameof(ExerciseSession.CurrentHistory), altered);
            Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(broken));
            Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(broken));
            Assert.Equal(ExerciseReconstructionFailureReason.InvalidHistory, CampaignExercises.Reconstruct(broken).FailureReason);
        }
    }

    [Theory]
    [InlineData("move")]
    [InlineData("close")]
    public void MatchingRetainedHeadWithWrongWindowCannotBindAReconstructionPredecessor(string headKind)
    {
        var original = NativeReactionPendingTests.ReactionHeadFixture(headKind);
        var binding = Assert.IsType<CheckpointBinding>(original.ReconstructionCheckpoint);
        var payloadKey = CheckpointDispatch.PayloadKey(original, binding.Key);
        var retained = Assert.IsType<RetainedOccurrenceEvent>(original.RetainedEvents.Find(payloadKey));
        var wrongId = new CampaignReactionWindowId(SequencingScenarios.Hash("wrong-retained-window"));
        object forged = original.CurrentHistory[^1] switch
        {
            CampaignNativeReactionMoveV59 moved => moved with { WindowId = wrongId },
            CampaignNativeReactionClosedV60 closed => closed with { WindowId = wrongId },
            _ => throw new InvalidOperationException("Unexpected fixture head."),
        };
        var clone = SessionTamper.Clone(original);
        SessionTamper.Set(clone, nameof(ExerciseSession.CurrentHistory),
            original.CurrentHistory.SetItem(original.CurrentHistory.Count - 1, forged));
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), original.RetainedEvents
            .Set(payloadKey, retained with { Event = forged }));
        var broken = Assert.IsType<CheckpointBinding>(clone.ReconstructionCheckpoint);
        Assert.Equal(binding.Key, broken.Key);
        Assert.Null(broken.Predecessor);
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(clone));
        Assert.Equal(ExerciseReconstructionFailureReason.InvalidHistory, CampaignExercises.Reconstruct(clone).FailureReason);
    }

    [Fact]
    public void ReactionMoveWithoutWindowCannotFallBackToLegacyCheckpoint()
    {
        var original = NativeReactionPendingTests.ReactionHeadFixture("move");
        var move = Assert.IsType<CampaignNativeReactionMoveV59>(original.CurrentHistory[^1]);
        var broken = SessionTamper.Clone(original);
        SessionTamper.Set(broken, nameof(ExerciseSession.CurrentHistory),
            original.CurrentHistory.SetItem(original.CurrentHistory.Count - 1, move with { WindowAfter = null! }));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(broken));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(broken));
        Assert.Equal(ExerciseReconstructionFailureReason.InvalidHistory, CampaignExercises.Reconstruct(broken).FailureReason);
    }

    [Fact]
    public void ForgedTriggerWindowRefusesEvenIfTheRetainedMoveAgreesWithHistory()
    {
        var original = NativeReactionPendingTests.OpenWindowFixture();
        var trigger = Assert.IsType<CampaignNativeSecondMoveV44>(original.CurrentHistory[^1]);
        var window = trigger.ReactionWindow!;
        var forged = trigger with
        {
            ReactionWindow = new CampaignReactionWindow(new(SequencingScenarios.Hash("forged-window")),
                window.TriggerCommittedStateVersion, window.PhasingSide, window.ReactingSide,
                window.ReactingPosition, window.TriggerAuthority, window.ApparentTrigger,
                window.FrozenOpportunities, window.ResolvedOpportunityIds, window.ActiveOpportunityId),
        };
        var broken = SessionTamper.Clone(original);
        SessionTamper.Set(broken, "CurrentSecondMove", forged);
        SessionTamper.Set(broken, nameof(ExerciseSession.CurrentHistory),
            original.CurrentHistory.SetItem(original.CurrentHistory.Count - 1, forged));
        Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(broken));
        Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(broken));
        Assert.Equal(ExerciseReconstructionFailureReason.InvalidHistory, CampaignExercises.Reconstruct(broken).FailureReason);
    }

    [Theory]
    [InlineData(nameof(SecondReservePending))]
    [InlineData(nameof(ThirdStageSecondReservePending))]
    [InlineData(nameof(TurnSuccessorPending))]
    public void StalePositionAndPriorVersionDoNotSelectAnotherOccurrence(string pendingName)
    {
        var original = PendingFixtures.All.Single(value => value.Key.Name == pendingName).Value();
        var history = original.CurrentHistory;
        var head = Assert.IsType<CampaignNativeSecondReserveV43>(history[^1]);
        var wrongPosition = head.PositionId.Contains("operation-2", StringComparison.Ordinal)
            ? "land.position.operation-1.second-player.reserve-designation"
            : "land.position.operation-2.first-player.reserve-designation";
        foreach (var altered in new[]
        {
            history.SetItem(history.Count - 1, head with { NextPositionId = wrongPosition }),
            history.SetItem(history.Count - 1, head with { PriorStateVersion = head.PriorStateVersion + 1 }),
            history.SetItem(history.Count - 2, head).SetItem(history.Count - 1, history[^2]),
        })
        {
            var broken = SessionTamper.Clone(original);
            SessionTamper.Set(broken, nameof(ExerciseSession.CurrentHistory), altered);
            Assert.Equal(CheckpointKey.Invalid, CheckpointDispatch.Resolve(broken));
            Assert.Throws<InvalidCampaignHistoryException>(() => CampaignExercises.QueryCheckpoint(broken));
            Assert.Equal(ExerciseReconstructionFailureReason.InvalidHistory, CampaignExercises.Reconstruct(broken).FailureReason);
        }
    }

}
