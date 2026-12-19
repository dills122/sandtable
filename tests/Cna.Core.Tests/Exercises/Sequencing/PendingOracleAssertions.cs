using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Test-only bridge for the HTTP proof suite. Keep all access to Core internals in
// Cna.Core.Tests, the sole permitted friend assembly (AuthorityBoundaryTests).
public static class PendingOracleAssertions
{
    public static object? ReadRetainedMember(ExerciseSession session, string member) => SessionTamper.Get(session, member);

    public static void SetRetainedMember(ExerciseSession session, string member, object? value) => SessionTamper.Set(session, member, value);

    public static void AssertPendingPair(ExerciseSession live, ExerciseSession cold, string? captureAddress = null)
    {
        var position = CampaignExercises.QueryCheckpoint(live).PositionId;
        var expected = LegacyPendingOracle.Resolve(live);
        var coldExpected = LegacyPendingOracle.Resolve(cold);
        Assert.True(expected == live.Pending,
            $"live {position}/{live.CurrentHistory.Count}: legacy={expected?.GetType().Name}, derived={live.Pending?.GetType().Name}");
        Assert.True(coldExpected == cold.Pending,
            $"cold {position}/{cold.CurrentHistory.Count}: legacy={coldExpected?.GetType().Name}, derived={cold.Pending?.GetType().Name}");
        Assert.Equal(live.Pending?.GetType(), cold.Pending?.GetType());
        Assert.Equal(LegacyPendingOracle.Resolve(live, false), live.StagePending);
        Assert.Equal(LegacyPendingOracle.Resolve(cold, false), cold.StagePending);
        Assert.Equal(live.CurrentHistory.Count, cold.CurrentHistory.Count);
        Assert.Equal(position, CampaignExercises.QueryCheckpoint(cold).PositionId);
        var (liveCheckpoint, liveKey, liveReplay) = CheckpointArmEquivalenceTests.AssertEquivalent(live, "live HTTP prefix", captureAddress is null ? null : $"{captureAddress}/live");
        var (coldCheckpoint, coldKey, coldReplay) = CheckpointArmEquivalenceTests.AssertEquivalent(cold, "cold HTTP prefix", captureAddress is null ? null : $"{captureAddress}/cold");
        Assert.Equal(liveKey, coldKey);
        Assert.Equal((liveCheckpoint.ContractVersion, liveCheckpoint.CampaignId, liveCheckpoint.StateVersion,
                liveCheckpoint.RulesetHash, liveCheckpoint.PositionId),
            (coldCheckpoint.ContractVersion, coldCheckpoint.CampaignId, coldCheckpoint.StateVersion,
                coldCheckpoint.RulesetHash, coldCheckpoint.PositionId));
        Assert.Equal(liveReplay is null, coldReplay is null);
        if (liveReplay is not null && coldReplay is not null)
        {
            Assert.Equal(liveReplay.FailureReason, coldReplay.FailureReason);
            Assert.Equal(liveReplay.ExpectedSnapshotHash, coldReplay.ExpectedSnapshotHash);
            Assert.Equal(liveReplay.ReconstructedSnapshotHash, coldReplay.ReconstructedSnapshotHash);
            Assert.Equal(liveReplay.ReconstructedSnapshotBytes, coldReplay.ReconstructedSnapshotBytes);
            Assert.Equal(liveReplay.EventStreamHash, coldReplay.EventStreamHash);
            Assert.Equal(CampaignCurrentEventSerializer.Serialize(live.CurrentHistory[^1], live.Context),
                CampaignCurrentEventSerializer.Serialize(cold.CurrentHistory[^1], cold.Context));
            Assert.Equal(CampaignCurrentSnapshotSerializer.Serialize(live.CurrentSnapshot, live.Context),
                CampaignCurrentSnapshotSerializer.Serialize(cold.CurrentSnapshot, cold.Context));
        }
    }

    public static void AssertRepeatTailGuards(ExerciseSession session)
    {
        var state = Assert.IsType<SuccessorRepeatState>(session.SuccessorRepeat);
        var events = state.Runtime.Events.ToArray();
        var convoy = Array.FindIndex(events, item => item is CampaignNativeTruckConvoyPassV41);
        Assert.True(convoy > 0);
        var pass = Assert.IsType<CampaignNativePostCombatPassV42>(events[convoy + 1]);
        var finished = events.Take(convoy).ToArray();
        Replay(finished, false);
        foreach (var tail in new[] { events[convoy], pass })
        {
            var error = Assert.Throws<InvalidCampaignHistoryException>(() => Replay(finished.Append(tail), false));
            Assert.Contains("Finished later cycle", error.Message);
        }

        var altered = pass with { WorldHash = "sha256:" + new string('0', 64) };
        var tampered = Assert.Throws<InvalidCampaignHistoryException>(() =>
            Replay(events.Take(convoy + 1).Append(altered), true));
        Assert.Contains("post-combat pass differs", tampered.Message);

        void Replay(IEnumerable<object> history, bool retainTail) =>
            CampaignNativePostRepeatRuntime.ReplayAfterSecondAssault(session.CurrentSnapshot, session.Context,
                state.AnchorRandom, state.AnchorRelease, state.AnchorControl, state.AnchorContacts, state.AnchorHistory,
                history, retainTail);
    }

    // The A2-1 seed-2 capture fixes the trigger, ten updates and closure independently
    // of the production cursor, retained-address selection and legacy compatibility oracle.
    public static void AssertArchivedReactionCut(ExerciseSession session, int prefix)
    {
        var checkpoint = CampaignExercises.QueryCheckpoint(session, out var queryKey);
        var replay = CampaignExercises.ReconstructOne(session, true, true, out var replayKey);
        var expected = prefix == 131 ? CheckpointKey.TurnSuccessor : CheckpointKey.TurnSuccessorReaction;
        Assert.Equal(prefix == 120 ? 44 : prefix == 131 ? 60 : 59, checkpoint.ContractVersion);
        Assert.Equal(expected, queryKey);
        Assert.Equal(expected, replayKey);
        Assert.True(replay.IsVerified);
        var pending = prefix == 131
            ? (PendingDecision)Assert.IsType<TurnSuccessorPending>(session.Pending)
            : Assert.IsType<NativeReactionPending>(session.Pending);
        Assert.Equal(prefix == 131 ? 120 : prefix, pending.Predecessor!.CurrentHistory.Count);
        Assert.Equal(120, Assert.IsType<TurnSuccessorPending>(session.StagePending).Predecessor!.CurrentHistory.Count);
        Assert.Equal(prefix, session.ReconstructionCheckpoint!.Predecessor!.CurrentHistory.Count);
    }

    // A2-2 introduces retained histories beyond the frozen A1 frontier. Those histories
    // have no legacy oracle; compare their independently imported canonical cuts instead.
    public static ExerciseSession SuccessorMovementFrontier(ExerciseSession session) =>
        session.CurrentHistory is { Count: > 0 } history && history[^1] is CampaignNativeSecondBreakdownV46
            && history.Any(value => value is CampaignNativeEndOfTurnV55)
            ? session.ReconstructionCheckpoint?.Predecessor
                ?? throw new InvalidOperationException("Successor completion predecessor is missing.")
            : session;

    public static bool IsNewSuccessorTail(ExerciseSession session) => session.CurrentHistory is { Count: > 0 } history
        && history.Any(value => value is CampaignNativeEndOfTurnV55)
        // S7b reads only the initial turn's settled World at a turn boundary.
        // After the second rollover the entire prelude belongs to the new tail.
        && (history.OfType<CampaignNativeEndOfTurnV55>().Skip(1).Any()
            || history.Reverse().TakeWhile(value => value is not CampaignNativeEndOfTurnV55)
                .Any(value => value is CampaignNativeSecondBreakdownV46));

    private static readonly System.Text.Json.JsonSerializerOptions ArchivedOptions = new() { IncludeFields = true };

    public static void AssertNewSuccessorTailPair(ExerciseSession live, ExerciseSession cold, string address,
        List<byte>? archived = null)
    {
        Assert.True(IsNewSuccessorTail(live));
        Assert.True(IsNewSuccessorTail(cold));
        var liveCheckpoint = CampaignExercises.QueryCheckpoint(live, out var liveKey);
        var coldCheckpoint = CampaignExercises.QueryCheckpoint(cold, out var coldKey);
        // Expected ownership follows the accepted event family. V29 is the first
        // event retained by Repeat. Its V28 anchor still belongs to the first cycle.
        var mechanic = live.CurrentHistory[^1] switch
        {
            CampaignNativeEndOfTurnV55 or CampaignNativeTurnInitiativeV56 or CampaignNativeNoObligationTurnPhaseV57
                or CampaignNativeInitiativeDeclarationV49 or CampaignNativeWeatherDeterminationV50
                or CampaignNativeNoObligationOrganizationV51 or CampaignNativeNoObligationNavalConvoyArrivalV52
                or CampaignNativeNoObligationFleetAssignmentV53 or CampaignNativeNoObligationFleetRepairV54 => CheckpointMechanic.TurnBoundary,
            CampaignNativeSecondMoveV44 { ReactionWindow: not null } or CampaignNativeReactionMoveV59
                or CampaignNativeReactionClosedV60 { WindowAfter: not null } => CheckpointMechanic.NativeReaction,
            CampaignNativeSecondReserveV43 or CampaignNativeSecondMoveV44 or CampaignNativeSecondMovementCompletedV45
                or CampaignNativeReactionClosedV60 => CheckpointMechanic.TurnSuccessor,
            CampaignNativeSecondBreakdownV46 => CheckpointMechanic.Breakdown,
            CampaignNativeSecondCombatDecisionV47 => CheckpointMechanic.CombatSelection,
            _ when live.CurrentHistory.Reverse().TakeWhile(e => e is not (CampaignNativeEndOfTurnV55 or CampaignNativeSecondReserveV43))
                .Any(e => e is CampaignNativeRepeatMovementV29) => CheckpointMechanic.Repeat,
            _ => CheckpointMechanic.Assault,
        };
        var expectedKey = mechanic == CheckpointMechanic.TurnBoundary ? CheckpointKey.TurnBoundary
            : new CheckpointKey(CheckpointOccurrence.TurnSuccessor, mechanic);
        Assert.Equal(expectedKey, liveKey);
        Assert.Equal(expectedKey, coldKey);
        foreach (var session in new[] { live, cold })
        {
            if (mechanic == CheckpointMechanic.TurnBoundary)
            {
                var entry = session.RetainedTurnEvent(CheckpointKey.TurnBoundary);
                Assert.NotNull(entry?.World);
                Assert.Same(session.CurrentHistory[^1], entry.Event);
                Assert.Equal(CampaignGameTurn.BoundaryInfo(session.CurrentHistory[^1]).WorldHash, CampaignNativeCombatPaidWorldV22.Hash(entry.World));
                Assert.True(CampaignHostObservation.Query(session, CampaignActionAudience.Axis).WorldAvailable);
                Assert.True(CampaignHostObservation.Query(session, CampaignActionAudience.Commonwealth).WorldAvailable);
            }
            PendingDecision pending = mechanic switch
            {
                CheckpointMechanic.TurnBoundary => Assert.IsType<TurnBoundaryPending>(session.Pending),
                CheckpointMechanic.NativeReaction => Assert.IsType<NativeReactionPending>(session.Pending),
                _ => Assert.IsType<TurnSuccessorPending>(session.Pending),
            };
            var previous = session.CurrentHistory.Count - 1;
            if (session.CurrentHistory[^1] is CampaignNativeReactionClosedV60 { WindowAfter: null } closed)
            {
                var trigger = session.CurrentHistory.FindLastIndex(value => value is CampaignNativeSecondMoveV44 move
                    && move.ReactionWindow?.WindowId == closed.WindowId);
                Assert.InRange(trigger, 0, previous - 1);
                Assert.Equal(trigger, pending.Predecessor!.CurrentHistory.Count);
            }
            else
                Assert.Equal(previous, pending.Predecessor!.CurrentHistory.Count);
            Assert.Equal(previous, session.ReconstructionCheckpoint!.Predecessor!.CurrentHistory.Count);
        }
        Assert.Equal((liveCheckpoint.ContractVersion, liveCheckpoint.CampaignId, liveCheckpoint.StateVersion,
                liveCheckpoint.RulesetHash, liveCheckpoint.PositionId),
            (coldCheckpoint.ContractVersion, coldCheckpoint.CampaignId, coldCheckpoint.StateVersion,
                coldCheckpoint.RulesetHash, coldCheckpoint.PositionId));
        Assert.Equal(live.CurrentHistory.Count, cold.CurrentHistory.Count);
        var liveReplay = CampaignExercises.ReconstructOne(live, includeStreamHash: true, predecessorVerified: true, out var liveReplayKey);
        var coldReplay = CampaignExercises.ReconstructOne(cold, includeStreamHash: true, predecessorVerified: true, out var coldReplayKey);
        Assert.Equal(liveKey, liveReplayKey);
        Assert.Equal(coldKey, coldReplayKey);
        Assert.True(liveReplay.IsVerified, liveReplay.FailureReason.ToString());
        Assert.True(coldReplay.IsVerified, coldReplay.FailureReason.ToString());
        Assert.Equal(liveReplay.EventStreamHash, coldReplay.EventStreamHash);
        Assert.Equal(liveReplay.ReconstructedSnapshotBytes, coldReplay.ReconstructedSnapshotBytes);
        Assert.Equal(liveReplay.ExpectedSnapshotHash, coldReplay.ExpectedSnapshotHash);
        Assert.Equal(liveReplay.ReconstructedSnapshotHash, coldReplay.ReconstructedSnapshotHash);
        Assert.Equal(CampaignCurrentEventSerializer.Serialize(live.CurrentHistory[^1], live.Context),
            CampaignCurrentEventSerializer.Serialize(cold.CurrentHistory[^1], cold.Context));
        Assert.Equal(CampaignCurrentSnapshotSerializer.Serialize(live.CurrentSnapshot, live.Context),
            CampaignCurrentSnapshotSerializer.Serialize(cold.CurrentSnapshot, cold.Context));
        Capture(live, liveCheckpoint, liveKey, liveReplay, "live");
        Capture(cold, coldCheckpoint, coldKey, coldReplay, "cold");

        void Capture(ExerciseSession session, ExerciseCheckpoint checkpoint, CheckpointKey key, ExerciseReconstructionResult replay, string side)
        {
            var value = new
            {
                QueryKey = key,
                ReplayKey = key,
                checkpoint.ContractVersion,
                checkpoint.CampaignId,
                checkpoint.StateVersion,
                checkpoint.RulesetHash,
                checkpoint.PositionId,
                replay.FailureReason,
                replay.ExpectedSnapshotHash,
                replay.ReconstructedSnapshotHash,
                replay.ReconstructedSnapshotBytes,
                replay.EventStreamHash,
                Snapshot = CampaignCurrentSnapshotSerializer.Serialize(session.CurrentSnapshot, session.Context),
            };
            var location = $"{address}/{side}";
            S7cPrefixCapture.Write("checkpoint", location, value);
            if (archived is not null)
            {
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { Address = location, Value = value }, ArchivedOptions);
                archived.AddRange(System.Security.Cryptography.SHA256.HashData(bytes));
            }
        }
    }

    public static void AssertPendingPrefixParity(ExerciseSession live, ExerciseSession cold)
    {
        for (ExerciseSession? left = live, right = cold; left is not null && right is not null;)
        {
            AssertPendingPair(left, right);
            left = left.ReconstructionCheckpoint?.Predecessor;
            right = right.ReconstructionCheckpoint?.Predecessor;
            Assert.Equal(left is null, right is null);
        }
    }

    // Additional targeted histories need only the builder proof, not another
    // full archived checkpoint/discovery/observation differential pass.
    public static void AssertHostBuilderPrefix(ExerciseSession live, ExerciseSession cold, string address)
    {
        var liveCheckpoint = CampaignExercises.QueryCheckpoint(live, out var liveKey);
        var coldCheckpoint = CampaignExercises.QueryCheckpoint(cold, out var coldKey);
        Assert.Equal((liveCheckpoint.ContractVersion, liveCheckpoint.CampaignId, liveCheckpoint.StateVersion, liveCheckpoint.RulesetHash, liveCheckpoint.PositionId),
            (coldCheckpoint.ContractVersion, coldCheckpoint.CampaignId, coldCheckpoint.StateVersion, coldCheckpoint.RulesetHash, coldCheckpoint.PositionId));
        Assert.Equal(liveKey, coldKey);
        foreach (var (mode, session) in new[] { ("live", live), ("cold", cold) })
        {
            var checkpoint = CampaignExercises.QueryCheckpoint(session, out var key);
            var prefixAddress = $"{address}/{mode}";
            HostBuilderEquivalenceAssertions.AssertEquivalent(session, prefixAddress, prefixAddress);
            S7cPrefixCapture.Write("targeted-checkpoint", prefixAddress, new { QueryKey = key, checkpoint.StateVersion, checkpoint.PositionId });
        }
    }

    public static void AssertPersistedBuilder(ExerciseSession predecessor, ExerciseSession successor,
        CampaignHostAcceptedStep step, string address) =>
        HostBuilderEquivalenceAssertions.AssertPersistedStep(predecessor, successor, step, address);

    public static void AssertHostBuilderHistoryGolden(string address) => HostBuilderRoleGoldens.AssertHistory(address);

    public static int HistoryCount(ExerciseSession session) => session.CurrentHistory.Count;

    public static CampaignHostImportResult ResumeOne(ExerciseSession session, CampaignHostAcceptedStep step,
        IReadOnlyList<byte[]> contacts, CampaignDecisionTimingConfigurationV1? timing) =>
        CampaignHostAdapter.ImportResumed(session, [step], session.CurrentContacts.Records, [contacts], timing);

    public static CampaignCreationRequest DoubleFreshRequest(ulong seed)
    {
        var setup = CampaignSetupSnapshotV6.FromDefinition(Cna1979BreakdownSetupCatalog.Definitions.Single(value =>
            value.SetupId == "rules-lab.breakdown.reaction.combat-double-fresh.v1"));
        return new CampaignCreationRequest(1, "campaign-s3-nonlegacy-repeat", Cna1979Ruleset.Manifest.Hash,
            seed, setup.SetupId, setup.SetupHash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId);
    }

    // A legal continuation move exists, so the role predicate alone withholds Repeat.
    public static void AssertRepeatWitnessExists(ExerciseSession head) =>
        Assert.NotNull(CampaignNativeCycleControlV28.RepeatWitness(CampaignExercises.QueryPendingNativeCycleControl(head),
            head.Context, head.CurrentContacts));

    public static void AssertUnsupportedRepeatRefused(ExerciseSession head, CampaignActionAudience audience)
    {
        var release = CampaignExercises.QueryPendingNativeCycleControl(head);
        Assert.True(release.HasRetainedCombatRandomCursor);
        AssertRepeatOfferMatchesSubmission(head, audience, -1);
    }

    public static void AssertRepeatOfferMatchesSubmission(ExerciseSession head, CampaignActionAudience audience, int repeatIndex)
    {
        var before = head.CurrentHistory;
        var offered = repeatIndex >= 0;
        var actionId = offered ? CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(head, audience).PrivateActionIds[repeatIndex]
            : "sha256:" + new string('0', 64);
        var trial = CampaignExercises.SubmitNativeCycleControl(head, audience, CampaignNativeCycleControlChoiceV28.Repeat, actionId);
        Assert.Equal(offered, trial.IsAccepted);
        Assert.Same(before, head.CurrentHistory);
        if (offered)
        {
            AssertAcceptedRepeat(trial.SuccessorSession!);
            Assert.Single(trial.Evidence!.EventRecords);
            return;
        }
        var position = CampaignExercises.QueryPendingNativeCycleControl(head).Position;
        // #779: the initial turn has no repeated cycle for the first side of Stages 2 and 3 either.
        if (position.ActorRole == LandActorRole.SecondActingSide
            && (position.OperationStage != 1 || !before.Any(value => value is CampaignNativeEndOfTurnV55))
            || position is { ActorRole: LandActorRole.FirstActingSide, OperationStage: 2 or 3 }
            && !before.Any(value => value is CampaignNativeEndOfTurnV55))
            Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented, trial.RejectionReason);
        Assert.Null(trial.SuccessorSession);
        Assert.Null(trial.Evidence);
    }

    public static void AssertAcceptedRepeat(ExerciseSession session)
    {
        var record = Assert.IsType<CampaignNativeCycleControlV28>(session.CurrentHistory[^1]);
        Assert.Equal(CampaignNativeCycleControlChoiceV28.Repeat, record.Choice);
    }
}
