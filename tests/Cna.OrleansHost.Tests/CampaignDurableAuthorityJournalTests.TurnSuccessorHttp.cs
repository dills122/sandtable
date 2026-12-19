using System.Net;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Tests.Exercises.Sequencing;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Theory]
    [InlineData(1, 2UL, false)]
    [InlineData(1, 3UL, false)]
    [InlineData(12, 12345UL, false)]
    [InlineData(1, 106UL, true)]
    public Task FreshHttpCampaignCompletesSuccessorFirstMovement(int initialTurn, ulong seed, bool raceToTheWells) =>
        RunSuccessorFirstMovementHttp(initialTurn, seed, raceToTheWells, false);

    [Fact]
    public Task FreshHttpCampaignResumesSuccessorNativeReaction() =>
        RunSuccessorFirstMovementHttp(1, 2UL, false, true);

    [Fact]
    public Task FreshWellsV2HttpCampaignCompletesSuccessorFirstMovement() =>
        RunSuccessorFirstMovementHttp(1, 106UL, true, false, true);

    [Theory]
    [InlineData(1, 2UL)]
    [InlineData(1, 3UL)]
    [InlineData(12, 12345UL)]
    public Task FreshHttpCampaignCompletesSuccessorFirstSideNoAttack(int initialTurn, ulong seed) =>
        RunSuccessorFirstMovementHttp(initialTurn, seed, false, false, completeFirstSide: true);

    [Fact]
    public Task FreshWellsV2HttpCampaignCompletesSuccessorFirstSide() =>
        RunSuccessorFirstMovementHttp(1, 106UL, true, false, true, completeFirstSide: true);

    [Fact]
    public Task FreshContactLabHttpCampaignExercisesSuccessorRuntimeChain() =>
        RunSuccessorFirstMovementHttp(1, 100UL, false, false, completeFirstSide: true, exerciseRuntimeBranch: true);

    [Fact]
    public Task FreshCombatFixtureHttpCampaignExercisesSuccessorRuntimeChain() =>
        RunSuccessorFirstMovementHttp(1, 66UL, false, false, completeFirstSide: true, exerciseRuntimeBranch: true, combatFixture: true);

    private static async Task RunSuccessorFirstMovementHttp(int initialTurn, ulong seed, bool raceToTheWells,
        bool exerciseSuccessorReaction, bool wellsV2 = false, bool completeFirstSide = false, bool exerciseRuntimeBranch = false,
        bool combatFixture = false, bool completeStageTwoPreamble = false, OptionSample optionSample = OptionSample.None,
        LaterSuccessorJourney? laterStages = null, TerminalLeg leg = TerminalLeg.Whole)
    {
        var laterStageContact = laterStages?.CombatBlock;
        var setup = laterStages?.Audit is LaterAudit.FromEntry or LaterAudit.FromStageTwo;
        var resultOnly = laterStages?.Terminal?.Audit == TerminalAudit.ResultOnly;
        (CampaignSeatCredential Seat, string Element, string Action, long Revision, string Reference)? lastSetup = null;
        string? spareDeclarationRef = null;
        var handoff = resultOnly ? int.MaxValue : laterStages?.Terminal?.Audit == TerminalAudit.StageThree ? 8
            : laterStages?.Audit == LaterAudit.FromStageTwo ? 7 : 6;
        var runners = laterStages?.Terminal?.Runners is { Count: > 0 } walkers ? walkers : null;
        CampaignSeatCredential? lastOwner = null;
        var sampleOptions = optionSample != OptionSample.None;
        var partitionedContactOptions = optionSample is OptionSample.Even or OptionSample.Odd;
        var auditJourney = laterStages is null && !partitionedContactOptions;
        var optionOrdinal = 0;
        using var fixture = new JournalFixture(forceSqlite: sampleOptions);
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var template = combatFixture ? CombatTurnBoundaryRequest(seed)
            : exerciseRuntimeBranch || laterStages is { ContactLab: true } ? new CampaignCreationRequest(1, "campaign-turn-successor-contact-lab",
            Cna.Core.Rules.Cna1979Ruleset.Manifest.Hash, seed, "tp.race-to-the-wells.contact-lab.v1",
            "sha256:45949317b83635769298a708370530a085c0aba56628cb7fa0de8b79cab65e17",
            "rules-lab.content.race-to-the-wells.contact-lab.v1",
            "sha256:b0fa34eed06568260c862e4f4bc7b147e07f0c5f3e5f675d98e478709517cb56",
            "race-to-the-wells-contact-lab") : wellsV2 ? new CampaignCreationRequest(1, "campaign-turn-successor-wells-v2",
            Cna.Core.Rules.Cna1979Ruleset.Manifest.Hash, seed, "tp.race-to-the-wells.v2",
            "sha256:57ca00e4c329fcea5ed1c5efdb1073d2847eb01adbe2f5ee7c30f00dd035dc8e",
            "rules-lab.content.race-to-the-wells.v2",
            "sha256:d8acd7cc8f5ea1dcacdc3166a8caf1981b79ce40e23acba5f8b47df7a886e360",
            "race-to-the-wells-v2") : raceToTheWells ? new CampaignCreationRequest(1, "campaign-turn-successor-wells",
            Cna.Core.Rules.Cna1979Ruleset.Manifest.Hash, seed, "tp.race-to-the-wells.v1",
            "sha256:d61102e6537885077a8a6a6914a2f08af13cec4b2b0b5ef69e5f68149834f518",
            "rules-lab.content.race-to-the-wells.v1",
            "sha256:c302d76fe7c024e9fe3c8b8bbf3c42fbf415a941af4df929b6f75cc392c3800e",
            "race-to-the-wells") : TurnBoundaryRequest(initialTurn);
        var campaignId = laterStages is not null ? template.CampaignId + "-a4" : completeStageTwoPreamble ? template.CampaignId + "-a3-preamble" : completeFirstSide ? template.CampaignId + (exerciseRuntimeBranch ? "-a2-runtime" : "-a2-first-side")
            : exerciseSuccessorReaction ? template.CampaignId + "-reaction" : template.CampaignId;
        var request = new CampaignCreationRequest(template.ContractVersion, campaignId, template.RulesetHash,
            seed, template.SetupId, template.SetupHash, template.ContentPackId, template.ContentHash, template.ScenarioId);
        await using var outward = await OwnerHttpHarness.Start(journal, request.CampaignId);
        await outward.CreateCampaign(request, Timing(request), OperatorSecret);
        CampaignSeatCredential[] seats =
        [
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Axis, OperatorSecret),
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Commonwealth, OperatorSecret),
        ];
        // Wells v2 only: both seats' scenario cuts are checked at the first declaration of each turn,
        // before any move of that turn, and at every later cut where both seats are read.
        var wells = request.SetupId == "tp.race-to-the-wells.v2" ? new WellsScenarioAudit() : null;
        var firstSideSamples = new HashSet<string>(StringComparer.Ordinal);
        var secondSideSamples = new HashSet<string>(StringComparer.Ordinal);
        var secondSide = false;
        // Both seed-104 result rows resume after the Turn 3 Stage 2 declaration.
        const int splitDeclaration = 8;
        var declarations = 0;
        var firstStep = 0;
        if (leg == TerminalLeg.Result)
        {
            var cut = ReadTerminalCheckpoint(campaignId);
            await RestoreTerminalCheckpoint(fixture, campaignId, cut);
            journal.ReadVerified(campaignId);
            if (wells is not null) await wells.ResumeDrawCheckpoint(outward, seats);
            declarations = splitDeclaration;
            firstStep = cut.OwnerSteps;
            lastOwner = seats.Single(seat => seat.Audience == CampaignActionAudience.Commonwealth);
        }
        CampaignActionAudience? successorInitiativeHolder = null;
        var moved = false;
        var selectedRuntimeBranch = false;
        var selectedRepeatBranch = false;
        var requireRepeat = exerciseRuntimeBranch && !combatFixture;
        var designated = false;
        var livePreamble = new Dictionary<int, ExerciseSession>();
        var priorTurnMoves = new HashSet<(int Declaration, CampaignActionAudience Audience)>();
        for (var step = firstStep; step < (resultOnly ? 380 : handoff >= 7 ? 300 : exerciseSuccessorReaction || completeFirstSide ? 220 : 120); step++)
        {
            var seatViews = new List<(string Discovery, string Observation, string[] Elements)>();
            var advertised = new List<(CampaignSeatCredential Seat, string Stage, string ActionStage, string Key)>();
            var candidates = new List<(CampaignSeatCredential Seat, string Stage, string ActionStage, string Key)>();
            var runnerMoves = new List<(CampaignSeatCredential Seat, string Stage, string Action, string Element)>();
            var ended = 0;
            // The setup walk repeats a prefix its paired rows audit with both seats. It asks the
            // last owner first and stops at the first seat with a decision. It never selects Combat.
            foreach (var seat in seats.OrderBy(value => setup && value == lastOwner ? 0 : 1))
            {
                if (setup && candidates.Count + runnerMoves.Count > 0) break;
                var (status, body) = await outward.OpenForSeatResponse(seat);
                if (status != HttpStatusCode.OK)
                    Assert.Fail($"Discovery {status} at {CampaignExercises.QueryCheckpoint(journal.ReadVerified(request.CampaignId)).PositionId}: {body}");
                if (body.Contains("\"terminal\"", StringComparison.Ordinal)) ended++;
                if (!setup && completeStageTwoPreamble && secondSide)
                {
                    var observation = await ReadObservation(outward, seat);
                    Assert.Equal(HttpStatusCode.OK, observation.Status);
                    using var view = JsonDocument.Parse(observation.Body);
                    Assert.True(view.RootElement.GetProperty("worldAvailable").GetBoolean());
                    var own = view.RootElement.GetProperty("ownElements").EnumerateArray()
                        .Select(element => element.GetProperty("elementId").GetString()!).ToArray();
                    Assert.NotEmpty(own);
                    seatViews.Add((body, observation.Body, own));
                }
                foreach (var entry in ParseOpen(body))
                {
                    Assert.False(entry.RuleNotImplemented);
                    if (sampleOptions && declarations == 4 && (secondSide || !exerciseRuntimeBranch))
                        foreach (var key in entry.Elements)
                            advertised.Add((seat, entry.OpeningStage, entry.ActionStage, key));
                    if (entry.OpeningStage is "movement" or "second-movement" or "stage-entry-movement")
                    {
                        if (runners is not null)
                            foreach (var element in entry.Elements.Where(runners.ContainsKey))
                                runnerMoves.Add((seat, entry.OpeningStage, entry.ActionStage, element));
                        if (declarations == 4 && !moved && entry.OpeningStage == "stage-entry-movement"
                            || exerciseSuccessorReaction && declarations < 4 && entry.OpeningStage is "second-movement" or "stage-entry-movement")
                        {
                            foreach (var element in entry.Elements)
                                candidates.Add((seat, entry.OpeningStage, entry.ActionStage, element));
                        }
                        continue;
                    }
                    foreach (var key in entry.Elements)
                        candidates.Add((seat, entry.OpeningStage, entry.ActionStage, key));
                }
            }
            if (seatViews.Count > 0)
            {
                Assert.Equal(2, seatViews.Count);
                for (var index = 0; index < seatViews.Count; index++)
                    foreach (var enemy in seatViews[1 - index].Elements)
                    {
                        var identifier = JsonSerializer.Serialize(enemy);
                        Assert.DoesNotContain(identifier, seatViews[index].Observation, StringComparison.Ordinal);
                        Assert.DoesNotContain(identifier, seatViews[index].Discovery, StringComparison.Ordinal);
                    }
            }
            if (runners is not null && await AdvanceRunner(outward, runnerMoves, runners))
                continue;
            if (resultOnly && ended == seats.Length && candidates.Count == 0)
            {
                Assert.NotNull(lastSetup);
                Assert.NotNull(spareDeclarationRef);
                await AssertResultAfterSetup(outward, seats, journal, fixture, clock, request, laterStages!.Terminal!,
                    lastSetup.Value, spareDeclarationRef);
                return;
            }
            Assert.Equal(0, ended);
            Assert.NotEmpty(candidates);
            var sampledStages = secondSide ? secondSideSamples : firstSideSamples;
            if (sampleOptions && advertised.Any(value => !sampledStages.Contains(value.Stage)))
                optionOrdinal = await AssertSampledHttpOptions(outward, fixture, clock, request, sampledStages, advertised, optionSample, optionOrdinal);
            if (!exerciseRuntimeBranch) Assert.Single(candidates.Select(candidate => candidate.Seat.Audience).Distinct());
            var selected = candidates.Where(value => value.Stage is not ("stage-entry-movement" or "second-movement"))
                .OrderBy(value => value.Key, StringComparer.Ordinal).Last();
            lastOwner = selected.Seat;
            if (selected.Stage is "initiative-order" or "stage-entry-initiative-declaration")
            {
                if (wells is not null && declarations % 3 == 0)
                {
                    await wells.Observe(outward, seats);
                    Assert.Equal(declarations / 3, wells.CompletedTurns);
                }
                // The paired rows audit the same HTTP prefix. Hand off before submitting the
                // second successor's first declaration, or its Stage 2 declaration.
                if (setup && declarations == handoff)
                {
                    Assert.NotNull(laterStages);
                    await AssertLaterSuccessorStages(outward, seats, journal, fixture, clock, request, initialTurn, laterStages, wells);
                    return;
                }
                declarations++;
                if (declarations == 4) successorInitiativeHolder = selected.Seat.Audience;
                if (declarations == 5) Assert.Equal(successorInitiativeHolder, selected.Seat.Audience);
            }
            if (exerciseSuccessorReaction && declarations < 4
                && selected.Stage is "second-movement-completion" or "stage-entry-movement-completion"
                && priorTurnMoves.Add((declarations, selected.Seat.Audience)))
            {
                var move = candidates.FirstOrDefault(value => value.Stage is "second-movement" or "stage-entry-movement");
                if (move.Seat is not null)
                {
                    var opening = await QueryOpeningForOpenSeatTest(outward, move.Seat, move.Key, move.Stage);
                    Assert.Equal(HttpStatusCode.OK, (await outward.SubmitResponse(move.Seat, move.Key, move.ActionStage,
                        opening.Revision, opening.Refs[0])).Status);
                    VerifyReplay();
                    continue;
                }
            }
            if (declarations == 4 && selected.Stage == "stage-entry-movement-completion" && !moved && !exerciseRuntimeBranch && laterStageContact is null
                && (!exerciseSuccessorReaction || !completeStageTwoPreamble || secondSide))
            {
                var reactionSource = completeStageTwoPreamble && exerciseSuccessorReaction && secondSide
                    ? journal.ReadVerified(request.CampaignId) : null;
                foreach (var candidate in candidates.Where(value => value.Stage == "stage-entry-movement"))
                {
                    Assert.Equal(selected.Seat, candidate.Seat);
                    var opening = await QueryOpeningForOpenSeatTest(outward, candidate.Seat, candidate.Key, candidate.Stage);
                    Assert.NotEmpty(opening.Refs);
                    for (var index = 0; index < opening.Refs.Length; index++)
                    {
                        if (reactionSource is not null && !OpensPlayerReaction(reactionSource, candidate.Seat.Audience, candidate.Key, index))
                            continue;
                        var result = await outward.SubmitResponse(candidate.Seat, candidate.Key, candidate.ActionStage, opening.Revision, opening.Refs[index]);
                        Assert.Equal(HttpStatusCode.OK, result.Status);
                        moved = true;
                        VerifyReplay();
                        break;
                    }
                    if (moved) break;
                }
                if (completeStageTwoPreamble && exerciseSuccessorReaction && secondSide)
                    Assert.True(moved, "No second-side Move opened an eligible player Reaction.");
                if (moved) continue;
            }
            if (exerciseSuccessorReaction && declarations == 4 && selected.Stage == "reaction" && (!completeStageTwoPreamble || secondSide))
                await AssertSuccessorReactionFog(outward, seats, completeStageTwoPreamble ? selected.Seat.Audience : CampaignActionAudience.Axis);
            var cut = await QueryOpeningForOpenSeatTest(outward, selected.Seat, selected.Key, selected.Stage);
            var action = cut.Refs[^1];
            if (!setup && completeStageTwoPreamble && selected.Stage == "cycle-control")
                PendingOracleAssertions.AssertRepeatOfferMatchesSubmission(journal.ReadVerified(request.CampaignId), selected.Seat.Audience,
                    Array.FindIndex(cut.Visible.GetProperty("choices").EnumerateArray().ToArray(), value => value.GetString() == "Repeat"));
            if (completeStageTwoPreamble && exerciseSuccessorReaction && secondSide && selected.Stage == "reaction")
            {
                var choices = cut.Visible.GetProperty("choices").EnumerateArray().ToArray();
                var move = Array.FindIndex(choices, choice => choice.GetProperty("kind").GetString() == "move");
                if (move >= 0) action = cut.Refs[move];
            }
            var targetRuntime = exerciseRuntimeBranch && declarations == 4 && (!completeStageTwoPreamble || secondSide);
            if ((exerciseRuntimeBranch && completeStageTwoPreamble && declarations == 4 || laterStageContact is not null && declarations == 5)
                && selected.Stage == "stage-entry-initiative-declaration")
            {
                var choices = cut.Visible.GetProperty("choices").EnumerateArray().ToArray();
                action = cut.Refs[Array.FindIndex(choices, value => value.GetProperty("kind").GetString() == "act-first")];
            }
            if (targetRuntime && selected.Stage is "force-assignment" or "post-assault-retreat" or "custody")
                action = cut.Refs[0];
            if (targetRuntime && selected.Stage == "combat-selection")
            {
                foreach (var candidate in candidates.Where(value => value.Stage == "combat-selection"))
                {
                    var offered = await QueryOpeningForOpenSeatTest(outward, candidate.Seat, candidate.Key, candidate.Stage);
                    if (offered.Refs.Length <= 1) continue;
                    selected = candidate;
                    cut = offered;
                    action = offered.Refs[0];
                    selectedRuntimeBranch = true;
                    break;
                }
            }
            if (targetRuntime && selected.Stage == "cycle-control" && !selectedRepeatBranch)
            {
                var choices = cut.Visible.GetProperty("choices").EnumerateArray().Select(value => value.GetString()).ToArray();
                var repeatIndex = Array.IndexOf(choices, "Repeat");
                if (repeatIndex >= 0)
                {
                    action = cut.Refs[repeatIndex];
                    selectedRepeatBranch = true;
                }
            }
            if (exerciseSuccessorReaction && selected.Stage is "initiative-order" or "stage-entry-initiative-declaration")
            {
                var choices = cut.Visible.GetProperty("choices").EnumerateArray()
                    .Select(choice => choice.ValueKind == JsonValueKind.String ? choice.GetString() : choice.GetProperty("kind").GetString()).ToArray();
                action = cut.Refs[Array.IndexOf(choices, declarations == 4 && !completeStageTwoPreamble ? "act-last" : "act-first")];
            }
            if (selected.Stage is "reserve-designation" or "second-reserve" or "stage-entry-reserve")
            {
                var choices = cut.Visible.GetProperty("choices").EnumerateArray().ToArray();
                var complete = Array.FindIndex(choices, choice => choice.GetProperty("kind").GetString() == "complete");
                Assert.True(complete >= 0);
                action = cut.Refs[complete];
                // Give each sampled role an actual release decision. Completing designation
                // with no reserve drains that position without an owner choice.
                var sampleRelease = sampleOptions && !exerciseRuntimeBranch && declarations == 4;
                if (!designated && (sampleRelease || requireRepeat && targetRuntime))
                {
                    var designation = Array.FindLastIndex(choices, choice => choice.GetProperty("kind").GetString() == "designate");
                    Assert.True(designation >= 0, "Expected a successor reserve designation offer.");
                    action = cut.Refs[designation];
                    designated = true;
                }
            }
            if (requireRepeat && targetRuntime && selected.Stage == "reserve-release")
            {
                var choices = cut.Visible.GetProperty("choices").EnumerateArray().Select(choice => choice.GetString()).ToArray();
                var release = Array.FindIndex(choices, choice => choice is "ReleaseI" or "ReleaseII");
                Assert.True(release >= 0, "Expected a release offer for the designated reserve.");
                action = cut.Refs[release];
            }
            var successorOwnerStep = !setup && (declarations == 4 || completeStageTwoPreamble && declarations == 5) && (completeFirstSide
                || selected.Stage is "stage-entry-reserve" or "stage-entry-movement-completion" or "reaction");
            if (successorOwnerStep)
            {
                var other = Assert.Single(seats, seat => seat.Audience != selected.Seat.Audience);
                if (!candidates.Any(value => value.Seat.Audience == other.Audience && value.Key == selected.Key && value.Stage == selected.Stage))
                    Assert.Equal(HttpStatusCode.Conflict, (await outward.OpeningResponse(other, selected.Key, selected.Stage)).Status);
                Assert.Equal(HttpStatusCode.Conflict, (await outward.SubmitResponse(other, selected.Key, selected.ActionStage, cut.Revision, action)).Status);
                Assert.Equal(HttpStatusCode.Conflict, (await outward.SubmitResponse(selected.Seat, selected.Key, selected.ActionStage, cut.Revision + 1, action)).Status);
            }
            if (completeStageTwoPreamble && requireRepeat && declarations == 5 && !partitionedContactOptions)
                livePreamble = SuccessorOwnershipAssertions.BuildPreambleAfterRepeat(journal.ReadVerified(request.CampaignId),
                    selected.Seat.Audience, Array.IndexOf(cut.Refs, action));
            if (selected.Stage == "stage-entry-initiative-declaration")
                spareDeclarationRef = cut.Refs.FirstOrDefault(reference => reference != action) ?? spareDeclarationRef;
            var (accepted, response) = await outward.SubmitResponse(selected.Seat, selected.Key, selected.ActionStage, cut.Revision, action);
            Assert.True(accepted == HttpStatusCode.OK, $"{selected.Stage}: {accepted} {response}");
            lastSetup = (selected.Seat, selected.Key, selected.ActionStage, cut.Revision, action);
            if (successorOwnerStep)
                Assert.Equal((accepted, response), await outward.SubmitResponse(selected.Seat, selected.Key, selected.ActionStage, cut.Revision, action));
            if (leg == TerminalLeg.Prefix && declarations == splitDeclaration
                && selected.Stage == "stage-entry-initiative-declaration")
            {
                var prefix = ReadTerminalCheckpoint(campaignId);
                Assert.Equal(prefix.OwnerSteps, step + 1);
                var events = await fixture.ReadCanonicalCheckpointEvents(campaignId);
                Assert.Equal(prefix.CanonicalEvents, events.Skip(1)); // Exclude genesis.
                wells?.AssertDrawCheckpoint();
                return;
            }
            if (setup && declarations >= 5) continue;
            if (completeFirstSide || declarations == 4)
            {
                // These drivers need the cursor when looking for the second side or the Stage 2 preamble.
                if (!auditJourney && completeStageTwoPreamble && (declarations < 4 || declarations == 4 && secondSide))
                    continue;
                var session = auditJourney ? VerifyReplay() : journal.ReadVerified(request.CampaignId);
                if (completeFirstSide)
                {
                    if (completeStageTwoPreamble && declarations == 4 && !secondSide
                        && CampaignExercises.QueryCheckpoint(session).PositionId == "land.position.operation-1.second-player.reserve-designation")
                    {
                        secondSide = true;
                        moved = false;
                        designated = false;
                        selectedRuntimeBranch = false;
                        selectedRepeatBranch = false;
                    }
                    if (completeStageTwoPreamble && declarations == 5)
                    {
                        Assert.Equal("land.position.operation-2.first-player.reserve-designation",
                            CampaignExercises.QueryCheckpoint(session).PositionId);
                        if (laterStages is not null)
                        {
                            await AssertLaterSuccessorStages(outward, seats, journal, fixture, clock, request, initialTurn, laterStages, wells);
                            return;
                        }
                        if (exerciseRuntimeBranch)
                        {
                            Assert.True(selectedRuntimeBranch, "Expected a second-side contact assault.");
                            Assert.True(selectedRepeatBranch, "Expected a second-side Repeat.");
                        }
                        if (sampleOptions)
                        {
                            Assert.True(optionOrdinal >= 2);
                            foreach (var samples in exerciseRuntimeBranch ? new[] { secondSideSamples } : new[] { firstSideSamples, secondSideSamples })
                            {
                                Assert.Contains("stage-entry-reserve", samples);
                                Assert.Contains("stage-entry-movement-completion", samples);
                                Assert.Contains("combat-selection", samples);
                                Assert.Contains("reserve-release", samples);
                                Assert.Contains("cycle-control", samples);
                            }
                            Assert.Contains("stage-entry-initiative-declaration", secondSideSamples);
                            if (exerciseRuntimeBranch)
                            {
                                Assert.Contains("retreat-before-assault", secondSideSamples);
                                Assert.Contains("force-assignment", secondSideSamples);
                                Assert.Contains("repeat-movement", secondSideSamples);
                                Assert.Contains("repeat-combat-selection", secondSideSamples);
                            }
                        }
                        var records = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
                        AssertSecondSideHistory(records, initialTurn, exerciseRuntimeBranch, exerciseSuccessorReaction);
                        AssertCheckpointTamper(session, records[^1]);
                        if (!partitionedContactOptions)
                        {
                            await fixture.AssertEveryPersistedPendingPrefix(request, session, "a3-preamble", allowNewSuccessorTail: true,
                                prefixCheck: (_, forward, cold) =>
                                {
                                    SuccessorOwnershipAssertions.AssertPrefix(forward);
                                    SuccessorOwnershipAssertions.AssertPrefix(cold);
                                    if (livePreamble.Remove(PendingOracleAssertions.HistoryCount(cold), out var built))
                                    {
                                        var expected = CampaignExercises.Reconstruct(built);
                                        var replay = CampaignExercises.Reconstruct(cold);
                                        Assert.True(expected.IsVerified && replay.IsVerified);
                                        Assert.Equal(expected.EventStreamHash, replay.EventStreamHash);
                                        Assert.Equal(expected.ReconstructedSnapshotBytes, replay.ReconstructedSnapshotBytes);
                                    }
                                });
                            Assert.Empty(livePreamble);
                        }
                        await AssertHistoricalReserveAccepted(outward, fixture, clock, request, session, seats, 54, optionSample);
                        VerifyReplay();
                        return;
                    }
                    if (!completeStageTwoPreamble && declarations == 4 && CampaignExercises.QueryCheckpoint(session).PositionId == "land.position.operation-1.second-player.reserve-designation")
                    {
                        Assert.True(!exerciseRuntimeBranch || selectedRuntimeBranch, "No successor runtime-branch offer was accepted.");
                        Assert.True(!requireRepeat || selectedRepeatBranch, "Expected an accepted successor Repeat.");
                        var terminalRecords = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
                        if (exerciseRuntimeBranch)
                        {
                            var versions = terminalRecords.Select(record =>
                            {
                                using var json = JsonDocument.Parse(record);
                                return json.RootElement.GetProperty("contractVersion").GetInt32();
                            }).ToArray();
                            var successorVersions = versions.Skip(Array.LastIndexOf(versions, 56)).ToArray();
                            Assert.Contains(14, successorVersions);
                            Assert.Contains(18, successorVersions);
                            Assert.Contains(22, successorVersions);
                            Assert.Contains(23, successorVersions);
                            Assert.Contains(24, successorVersions);
                            Assert.Contains(25, successorVersions);
                            if (selectedRepeatBranch)
                            {
                                Assert.Contains(29, successorVersions);
                                Assert.Contains(30, successorVersions);
                                Assert.Contains(31, successorVersions);
                                Assert.Contains(32, successorVersions);
                                PendingOracleAssertions.AssertRepeatTailGuards(session);
                            }
                        }
                        AssertCheckpointTamper(session, terminalRecords[^1]);
                        await fixture.AssertEveryPersistedPendingPrefix(request, session, "a2-first-side", allowNewSuccessorTail: true);
                        await AssertHistoricalReserveAccepted(outward, fixture, clock, request, session, seats, 42);
                        VerifyReplay();
                        return;
                    }
                    continue;
                }
                if (selected.Stage == "stage-entry-movement-completion")
                {
                    Assert.True(moved, "Expected a real successor Move before completion.");
                    Assert.Equal("land.position.operation-1.first-player.movement-and-combat.breakdown-determination",
                        CampaignExercises.QueryCheckpoint(session).PositionId);
                    var records = (await fixture.ReadCanonicalCheckpointEvents(request.CampaignId))
                        .Take(PendingOracleAssertions.HistoryCount(session)).ToArray();
                    if (exerciseSuccessorReaction)
                        Assert.Contains(records, record =>
                        {
                            using var json = JsonDocument.Parse(record);
                            return json.RootElement.TryGetProperty("eventType", out var type)
                                && type.GetString() == "native-reaction-closed"
                                && json.RootElement.GetProperty("gameTurn").GetInt32() == initialTurn + 1;
                        });
                    AssertCheckpointTamper(session, records[^1]);
                    var pinnedPrefixes = new HashSet<int>();
                    if (exerciseSuccessorReaction)
                    {
                        await fixture.AssertEveryPersistedPendingPrefix(request, session,
                            prefixCheck: (prefix, live, cold) => TurnSuccessorViewGoldens.AssertReactionPrefix(prefix, live, cold, pinnedPrefixes),
                            truncateToTerminal: true);
                        Assert.Equal(Enumerable.Range(120, 12), pinnedPrefixes.Order());
                    }
                    else
                    {
                        await fixture.AssertEveryPersistedPendingPrefix(request, session,
                            prefixCheck: (prefix, live, cold) => TurnSuccessorViewGoldens.AssertPrefix(seed, prefix, live, cold, pinnedPrefixes),
                            truncateToTerminal: true);
                        TurnSuccessorViewGoldens.AssertComplete(seed, pinnedPrefixes);
                    }
                    await AssertCompletionSelectionAccepted(session, selected.Seat);
                    TestContext.Current.TestOutputHelper?.WriteLine($"GT{initialTurn}, seed {seed}: movement accepted={moved}");
                    return;
                }
            }
        }
        throw new InvalidOperationException("Successor movement completion not reached.");

        async Task AssertCompletionSelectionAccepted(ExerciseSession frontier, CampaignSeatCredential owner)
        {
            var expected = TurnSuccessorViewGoldens.AssertDiscoveryDelta(frontier, request, owner.Audience, 45);
            var (status, discovery) = await outward.OpenForSeatResponse(owner);
            Assert.Equal(HttpStatusCode.OK, status);
            var offer = Assert.Single(ParseOpen(discovery));
            Assert.Equal("combat-selection", offer.OpeningStage);
            Assert.Equal(expected.ActionStage, offer.ActionStage);
            Assert.Equal(expected.ActingElementIds, offer.Elements);
            Assert.False(offer.RuleNotImplemented);

            var actor = offer.Elements[0];
            var opening = await QueryOpeningForOpenSeatTest(outward, owner, actor, offer.OpeningStage);
            var submitted = await outward.SubmitResponse(owner, actor, offer.ActionStage, opening.Revision, opening.Refs[^1]);
            Assert.True(submitted.Status == HttpStatusCode.OK, submitted.ToString());

            // The V45 preview drains V46 before accepting the owner's V47 choice.
            var records = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
            var next = PendingOracleAssertions.HistoryCount(frontier);
            using var breakdown = JsonDocument.Parse(records[next]);
            using var selection = JsonDocument.Parse(records[next + 1]);
            Assert.Equal(46, breakdown.RootElement.GetProperty("contractVersion").GetInt32());
            Assert.Equal(47, selection.RootElement.GetProperty("contractVersion").GetInt32());
            Assert.Equal(actor, selection.RootElement.GetProperty("actingElementId").GetString());
            var live = CampaignExercises.Reconstruct(journal.ReadVerified(request.CampaignId));
            var cold = CampaignExercises.Reconstruct(fixture.Open(clock).ReadVerified(request.CampaignId));
            Assert.True(live.IsVerified);
            Assert.True(cold.IsVerified);
            Assert.Equal(live.EventStreamHash, cold.EventStreamHash);
            Assert.Equal(live.ReconstructedSnapshotBytes, cold.ReconstructedSnapshotBytes);
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"{request.CampaignId} seed={seed} V45 prefix={next - 1} owner={owner.Audience}: " +
                $"HTTP 200 for {actor}, V46 and V47 verified, cold event stream {cold.EventStreamHash}");
        }

        ExerciseSession VerifyReplay()
        {
            var live = journal.ReadVerified(request.CampaignId);
            var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
            if (!completeFirstSide)
            {
                live = PendingOracleAssertions.SuccessorMovementFrontier(live);
                cold = PendingOracleAssertions.SuccessorMovementFrontier(cold);
                AssertPendingPrefixParity(live, cold);
            }
            else
            {
                foreach (var seat in seats)
                    Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(CampaignHostObservation.Query(live, seat.Audience)),
                        JsonSerializer.SerializeToUtf8Bytes(CampaignHostObservation.Query(cold, seat.Audience)));
                Assert.Equal(CampaignOpenSeatCatalog.CandidatesFor(live).Stages, CampaignOpenSeatCatalog.CandidatesFor(cold).Stages);
            }
            var expected = CampaignExercises.Reconstruct(live);
            var actual = CampaignExercises.Reconstruct(cold);
            Assert.True(expected.IsVerified, expected.FailureReason.ToString());
            Assert.True(actual.IsVerified, actual.FailureReason.ToString());
            Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
            Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
            return cold;
        }
    }
    private static async Task AssertSuccessorReactionFog(OwnerHttpHarness outward, CampaignSeatCredential[] seats,
        CampaignActionAudience reactingAudience)
    {
        foreach (var seat in seats)
        {
            var reacting = seat.Audience == reactingAudience;
            var (openStatus, discovery) = await outward.OpenForSeatResponse(seat);
            Assert.Equal(HttpStatusCode.OK, openStatus);
            var entries = ParseOpen(discovery);
            if (reacting)
            {
                var entry = Assert.Single(entries);
                Assert.Equal("reaction", entry.OpeningStage);
                Assert.Equal("land.reaction", Assert.Single(entry.Elements));
                Assert.False(entry.RuleNotImplemented);
            }
            else Assert.Empty(entries);
            var (status, observation) = await ReadObservation(outward, seat);
            Assert.Equal(HttpStatusCode.OK, status);
            using var view = JsonDocument.Parse(observation);
            string[] own = seat.Audience == CampaignActionAudience.Axis ? ["axis-infantry", "axis-truck"] : ["commonwealth-infantry", "commonwealth-truck"];
            string[] hidden = seat.Audience == CampaignActionAudience.Axis ? ["commonwealth-infantry", "commonwealth-truck"] : ["axis-infantry", "axis-truck"];
            Assert.Equal(own, view.RootElement.GetProperty("ownElements").EnumerateArray()
                .Select(element => element.GetProperty("elementId").GetString()).Order(StringComparer.Ordinal));
            foreach (var opponent in hidden)
            {
                Assert.DoesNotContain(opponent, discovery, StringComparison.Ordinal);
                Assert.DoesNotContain(opponent, observation, StringComparison.Ordinal);
            }
        }
    }

}
