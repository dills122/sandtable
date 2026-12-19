using System.IO.Compression;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Setups;
using Cna.Core.Tests.Campaigns;
using Cna.Core.Tests.Exercises;
using Cna.Core.Tests.Exercises.Sequencing;

namespace Cna.Core.Tests.Observations;

public sealed class CampaignOfferAcceptanceTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(132, 2, 1, LandActorRole.SecondActingSide, "c10-r06")]
    [InlineData(110, 0, 2, LandActorRole.FirstActingSide, "c07-r07")]
    public void ContactLabReactionOffersAreAccepted(int seed, int ordinal, int stage, LandActorRole role,
        string refusedDestination)
    {
        var session = ContactLabCut(seed, ordinal);
        var native = Assert.IsType<NativeReactionCut>(session.NativeReaction);
        var window = Assert.IsType<CampaignReactionWindow>(native.Window);
        var position = window.ReactingPosition.SuspendedMovementPosition;
        Assert.Equal(stage, position.OperationStage);
        Assert.Equal(role, position.ActorRole);
        Assert.Equal(LandSide.Axis, window.ReactingSide);
        var weather = CampaignExercises.NativeReactionWeather(session, position.GameTurn, stage);
        var cut = CampaignNativeReactionCut.Bind(native.Last, native.World, session.Context,
            position.GameTurn, session.CurrentSnapshot.RulesetHash, weather, native.WindowId);
        var refused = window.FrozenOpportunities.Where(opportunity =>
            cut.MoveOptions(opportunity).Any(option => option.DestinationLocationId == refusedDestination)
            && Record.Exception(() => NativeReactionTestEvents.Move(native.Last, native.World, session.Context,
                position.GameTurn, session.CurrentSnapshot.RulesetHash, weather, native.WindowId,
                opportunity.OpportunityId, refusedDestination)) is CampaignRuleNotImplementedException).ToArray();
        Assert.NotEmpty(refused);
        AssertReactionOffers(session, change => output.WriteLine($"Seed {seed}: removed {change}"));
        Assert.DoesNotContain(CampaignExercises.QueryNativeReaction(session, CampaignActionAudience.Axis)
            .ActionSet!.Candidates.OfType<MoveReactingElementAction>(), offer =>
                offer.DestinationLocationId == refusedDestination && refused.Any(value => value.OpportunityId.Value == offer.OpportunityId));
        AssertHistoryOffers(session);
    }

    [Fact]
    public void AllUnsupportedUnstartedReactionMovesStillAllowDecline()
    {
        var session = ContactLabCut(132, 2);
        var native = Assert.IsType<NativeReactionCut>(session.NativeReaction);
        var trigger = Assert.IsType<CampaignNativeSecondMoveV44>(native.Last);
        var window = native.Window!;
        Assert.Null(window.ActiveOpportunityId);
        var position = window.ReactingPosition.SuspendedMovementPosition;
        var ruleset = session.CurrentSnapshot.RulesetHash;
        var weather = CampaignExercises.NativeReactionWeather(session, position.GameTurn, position.OperationStage);
        var cut = CampaignNativeReactionCut.Bind(trigger, native.World, session.Context,
            position.GameTurn, ruleset, weather, native.WindowId);
        var target = Assert.Single(window.FrozenOpportunities, opportunity =>
            cut.MoveOptions(opportunity).Any(option => option.DestinationLocationId == "c10-r06"));
        var reactors = window.FrozenOpportunities.SelectMany(opportunity => opportunity.ReactingRepresentation.BoundElementIds)
            .ToHashSet(StringComparer.Ordinal);
        var targetId = target.ReactingRepresentation.BoundElementIds.Single();
        // Leave only one CP for the reactor whose one-CP move is refused by D6.
        var constrained = new CampaignWorldSnapshotV6(native.World.ContractVersion, native.World.Elements.Select(element =>
        {
            if (!reactors.Contains(element.ElementId)) return element;
            var allowance = cut.Artifact.Definition.LegacyDefinition.Elements.Single(value => value.ElementId == element.ElementId)
                .BaseCapabilityPointAllowance;
            var state = element.OperationalState;
            return new CampaignElementStateV5(element.ElementId, element.CurrentLocationId, element.ReserveStatus,
                new CampaignElementOperationalStateV5(state.LedgerGameTurn, state.LedgerOperationStage,
                    new CapabilityPointAmount(allowance - (element.ElementId == targetId ? 1 : 0), 1),
                    state.CohesionLevel, state.VehicleBreakdownState, state.MovementEnded), element.Components);
        }), native.World.Representations, native.World.BrokenVehicleLots);
        trigger = trigger with { ResultWorldHash = CampaignNativeCombatPaidWorldV22.Hash(constrained) };
        cut = CampaignNativeReactionCut.Bind(trigger, constrained, session.Context, position.GameTurn, ruleset, weather, native.WindowId);
        var options = window.FrozenOpportunities.SelectMany(opportunity => cut.MoveOptions(opportunity)
            .Select(option => (opportunity, option))).ToArray();
        Assert.NotEmpty(options);
        foreach (var (opportunity, option) in options)
            Assert.Throws<CampaignRuleNotImplementedException>(() => NativeReactionTestEvents.Move(
                trigger, constrained, session.Context, position.GameTurn, ruleset, weather, native.WindowId,
                opportunity.OpportunityId, option.DestinationLocationId));
        Assert.IsType<DeclineReactionWindowAction>(Assert.Single(CampaignNativeReactionActions.Derive(cut, CampaignActionAudience.Axis)));
        var close = NativeReactionTestEvents.Close(trigger, constrained, session.Context, position.GameTurn,
            ruleset, weather, native.WindowId, CampaignNativeReactionCloseKind.PlayerDecline);
        Assert.Null(close.WindowAfter);
        Assert.Same(constrained, close.Replay(trigger, constrained, session.Context, position.GameTurn, ruleset, weather));
    }

    [Theory]
    [InlineData(130, 0)]
    [InlineData(131, 1)]
    public void ContactLabSecondSideCycleControlOffersAreAccepted(int seed, int ordinal)
    {
        var session = ContactLabCut(seed, ordinal);
        var release = CampaignExercises.QueryPendingNativeCycleControl(session);
        Assert.Equal(LandActorRole.SecondActingSide, release.Position.ActorRole);
        Assert.Equal(LandSide.Axis, release.ActingSide);
        Assert.NotNull(CampaignCycleContinuationMovementWitnessV28.Find(release, session.Context, session.CurrentContacts));
        Assert.Throws<CampaignRuleNotImplementedException>(() => CampaignNativeCycleControlV28.Create(
            release, session.Context, session.CurrentContacts, CampaignNativeCycleControlChoiceV28.Repeat));
        AssertCycleControlOffers(session);
        var cut = CampaignCycleControlOwnerCutV28.Project(release, session.Context, session.CurrentContacts, release.ActingSide);
        Assert.Equal([CampaignNativeCycleControlChoiceV28.Finish], cut.Choices);
        AssertHistoryOffers(session);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    public void SyntheticReactionOffersAreAcceptedAcrossSlots(int stage, bool second)
    {
        foreach (var head in new[] { "trigger", "move", "close" })
        {
            var session = NativeReactionPendingTests.ReactionHeadFixture(head, stage, second);
            if (session.NativeReaction is { IsOpen: true }) AssertReactionOffers(session);
        }
    }

    [Theory]
    [InlineData(Cna1979BreakdownSetupCatalog.TruckSetupId, 12345)]
    [InlineData(Cna1979BreakdownSetupCatalog.ReactionSetupId, 12345)]
    [InlineData(Cna1979BreakdownSetupCatalog.RaceToTheWellsSetupId, 101)]
    [InlineData(Cna1979BreakdownSetupCatalog.RaceToTheWellsContactLabSetupId, 110)]
    public void SampledCycleControlOffersAreAccepted(string setupId, int seed)
    {
        var samples = SequencingScenarios.DriveMovementInvariantSamples(setupId, (ulong)seed).Samples;
        var cuts = samples.Where(sample => sample.Session.CurrentHistory[^1] is
            CampaignNativeReserveReleaseEventV27 { Kind: "completed" }).ToArray();
        Assert.NotEmpty(cuts);
        foreach (var sample in cuts) AssertCycleControlOffers(sample.Session);
    }

    [Theory]
    [InlineData(Cna1979BreakdownSetupCatalog.TruckSetupId, 12345)]
    [InlineData(Cna1979BreakdownSetupCatalog.ReactionSetupId, 12345)]
    [InlineData(Cna1979BreakdownSetupCatalog.RaceToTheWellsSetupId, 101)]
    [InlineData(Cna1979BreakdownSetupCatalog.RaceToTheWellsContactLabSetupId, 110)]
    public void SampledReactionSuccessorsUseTheSameMovePredicate(string setupId, int seed)
    {
        var samples = SequencingScenarios.DriveMovementInvariantSamples(setupId, (ulong)seed).Samples;
        var reactionCuts = 0;
        foreach (var sample in samples.Where(sample => sample.Label.EndsWith(".reserve", StringComparison.Ordinal)
            && sample.Session.CurrentHistory[^1] is CampaignNativeSecondReserveV43))
        {
            var session = sample.Session;
            var side = Assert.IsType<CampaignNativeSecondReserveV43>(session.CurrentHistory[^1]).Side;
            var audience = Audience(side);
            var checkpoint = CampaignExercises.QueryCheckpoint(session);
            var second = sample.Label == "op1.second.reserve";
            var elements = session.Context.ArtifactV6!.Definition.LegacyDefinition.Elements.Where(element =>
                element.SideId == CampaignSnapshotSerializer.FormatSide(side) && element.BreakdownVehicleCohort is null);
            foreach (var element in elements)
            {
                var draft = second
                    ? CampaignHostAdapter.QuerySecondMovementOwnerDraft(session, audience, element.ElementId)
                    : CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, audience, element.ElementId);
                foreach (var action in draft.PrivateActionIds)
                {
                    var command = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion,
                        checkpoint.PositionId, audience, action);
                    var result = second
                        ? CampaignHostAdapter.SubmitSecondMovement(session, command, element.ElementId)
                        : CampaignHostAdapter.SubmitStageEntryMovement(session, command, element.ElementId);
                    if (result.SuccessorSession is { NativeReaction.IsOpen: true } opened)
                    {
                        AssertReactionOffers(opened);
                        reactionCuts++;
                    }
                }
            }
        }
        output.WriteLine($"{setupId}: {reactionCuts} native Reaction successor cuts checked.");
        if (setupId is Cna1979BreakdownSetupCatalog.ReactionSetupId or Cna1979BreakdownSetupCatalog.RaceToTheWellsContactLabSetupId)
            Assert.True(reactionCuts > 0, $"{setupId}: expected non-vacuous Reaction coverage.");
    }

    [Fact]
    public void OriginalWellsContentUsesTheSameMovePredicateAtAValidatedContactCut()
    {
        // The original setup's completion-only samples have no contact. Use the sampled
        // contact locations with original Wells' own components, representations and ledgers.
        // This is a cut-level property test, rather than a claim about an original-setup replay.
        var session = ContactLabCut(132, 2);
        var native = Assert.IsType<NativeReactionCut>(session.NativeReaction);
        var trigger = Assert.IsType<CampaignNativeSecondMoveV44>(native.Last);
        var setup = CampaignSetupSnapshotV6.FromDefinition(Cna1979BreakdownSetupCatalog.Definitions.Single(
            value => value.SetupId == Cna1979BreakdownSetupCatalog.RaceToTheWellsSetupId));
        var artifact = Cna1979SyntheticContentCatalog.RaceToTheWellsArtifactV6;
        var context = CampaignContentContext.Create(artifact, setup.Content.ScenarioId);
        var initial = CampaignWorldV6Factory.CreateInitial(artifact, context.Scenario);
        var locations = native.World.Elements.ToDictionary(value => value.ElementId, value => value.CurrentLocationId, StringComparer.Ordinal);
        var world = new CampaignWorldSnapshotV6(initial.ContractVersion, initial.Elements.Select(value =>
            new CampaignElementStateV5(value.ElementId, locations[value.ElementId], value.ReserveStatus, value.OperationalState, value.Components)),
            initial.Representations.Select(value => new CampaignMapRepresentationState(value.RepresentationId,
                locations[value.BoundElementIds.Single()], value.BindingKind, value.BoundElementIds)), initial.BrokenVehicleLots);
        Assert.True(CampaignWorldV6Validator.IsValid(world, artifact, context.Scenario));
        var position = native.Window!.ReactingPosition.SuspendedMovementPosition;
        var ruleset = session.CurrentSnapshot.RulesetHash;
        var weather = CampaignExercises.NativeReactionWeather(session, position.GameTurn, position.OperationStage);
        var input = new ElementMovedV3ReplayInput(trigger.CampaignId, trigger.PriorStateVersion, position.PositionId,
            trigger.Side, trigger.ElementId, trigger.OriginLocationId, trigger.DestinationLocationId);
        var representation = world.Representations.Single(value => value.BoundElementIds.Contains(trigger.ElementId));
        var window = CampaignElementMovedV3Factory.CreateWindowForMovement(trigger.CampaignId, ruleset,
            trigger.PriorStateVersion, position, artifact, context.Scenario, input, representation, world,
            native.Window.ReactingSide, CampaignNativeSecondMoveV44.CurrentContractVersion);
        Assert.NotNull(window);
        trigger = trigger with
        {
            ReactionWindow = window,
            RepresentationId = representation.RepresentationId,
            ResultWorldHash = CampaignNativeCombatPaidWorldV22.Hash(world),
        };
        var cut = CampaignNativeReactionCut.Bind(trigger, world, context, position.GameTurn, ruleset, weather, window.WindowId);
        Assert.NotEmpty(window.FrozenOpportunities.SelectMany(opportunity => cut.MoveOptions(opportunity)));
        var refused = new List<string>();
        var expected = AssertProjectionMatchesFactory(cut, trigger, context, ruleset, refused.Add);
        Assert.NotEmpty(refused);
        Assert.NotEmpty(expected.OfType<MoveReactingElementAction>());
        output.WriteLine($"Original Wells validated contact cut: {refused.Count} D6-refused and {expected.OfType<MoveReactingElementAction>().Count()} accepted moves checked.");
    }

    private static void AssertReactionOffers(ExerciseSession session, Action<string>? reportRefusal = null)
    {
        var native = session.NativeReaction!;
        var window = native.Window!;
        var audience = Audience(window.ReactingSide);
        var query = CampaignExercises.QueryNativeReaction(session, audience);
        Assert.True(query.IsSuccessful);
        var position = window.ReactingPosition.SuspendedMovementPosition;
        var ruleset = session.CurrentSnapshot.RulesetHash;
        var weather = CampaignExercises.NativeReactionWeather(session, position.GameTurn, position.OperationStage);
        var cut = CampaignNativeReactionCut.Bind(native.Last, native.World, session.Context,
            position.GameTurn, ruleset, weather, native.WindowId);
        var expected = AssertProjectionMatchesFactory(cut, native.Last, session.Context, ruleset, reportRefusal);
        if (query.ActionSet!.Candidates.Count == 0)
        {
            Assert.Empty(expected); // System-only closure, no owner choices.
            var unavailable = Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryReactionOwnerDraft(session, audience));
            Assert.Equal("Reaction is unavailable for this audience.", unavailable.Message);
            return;
        }
        var draft = CampaignHostAdapter.QueryReactionOwnerDraft(session, audience);
        AssertAccepted(session, audience, draft, CampaignHostAdapter.SubmitReaction);
        var sortedIds = expected.OrderBy(action => action.Kind, StringComparer.Ordinal)
            .ThenBy(action => action.ActionId, StringComparer.Ordinal).Select(action => action.ActionId).ToArray();
        Assert.Equal(sortedIds, query.ActionSet.Candidates.Select(action => action.ActionId));
        Assert.Equal(sortedIds, draft.PrivateActionIds);
    }

    private static List<CampaignActionCandidate> AssertProjectionMatchesFactory(CampaignNativeReactionCut cut, object predecessor,
        CampaignContentContext context, string ruleset, Action<string>? reportRefusal = null)
    {
        var window = cut.Window;
        var position = window.ReactingPosition.SuspendedMovementPosition;
        // Compare to the pre-filter order and identity, retaining only moves the existing factory accepts.
        var expected = new List<CampaignActionCandidate>();
        var anySourceMoves = false;
        foreach (var opportunity in window.FrozenOpportunities)
        {
            foreach (var option in cut.MoveOptions(opportunity))
            {
                anySourceMoves = true;
                var projection = cut.ProjectMove(opportunity, option);
                var description = $"{position.PositionId}, {opportunity.OpportunityId.Value}, {option.OriginLocationId} -> {option.DestinationLocationId}";
                try
                {
                    var transition = NativeReactionTestEvents.Move(predecessor, cut.World, context,
                        position.GameTurn, ruleset, cut.Weather, window.WindowId, opportunity.OpportunityId, option.DestinationLocationId);
                    Assert.False(projection.WouldOpenWindow, $"{description}: projected D6 refusal but factory accepted.");
                    Assert.Equal(projection.World, transition.World);
                    Assert.Equal(projection.Cost, transition.Event.Cost);
                }
                catch (CampaignRuleNotImplementedException error)
                {
                    Assert.True(projection.WouldOpenWindow, $"{description}: factory refused without projected D6 match.");
                    Assert.Equal("A Reaction move cannot open another Reaction window yet.", error.Message);
                    reportRefusal?.Invoke($"{option.OriginLocationId} -> {option.DestinationLocationId}");
                    continue;
                }
                catch (Exception error) when (error is InvalidOperationException or ArgumentException or ArithmeticException)
                {
                    Assert.Fail($"{description}: unexpected factory rejection ({error.GetType().Name}): {error.Message}");
                }
                expected.Add(new MoveReactingElementAction(window.WindowId.Value, opportunity.OpportunityId.Value,
                    option.OriginLocationId, option.DestinationLocationId, option.CostBreakdown));
            }
        }
        if (window.ActiveOpportunityId is { } active)
            expected.Add(new CompleteReactionParticipantAction(window.WindowId.Value, active.Value));
        else if (anySourceMoves)
            expected.Add(new DeclineReactionWindowAction(window.WindowId.Value));
        Assert.Equal(expected.Select(action => action.ActionId),
            CampaignNativeReactionActions.Derive(cut, Audience(window.ReactingSide)).Select(action => action.ActionId));
        return expected;
    }

    private static void AssertHistoryOffers(ExerciseSession session)
    {
        for (var cursor = session.ReconstructionCheckpoint?.Predecessor; cursor is not null;
            cursor = cursor.ReconstructionCheckpoint?.Predecessor)
        {
            if (cursor.NativeReaction is { IsOpen: true }) AssertReactionOffers(cursor);
            else if (cursor.CurrentSnapshot.ReactionWindow is { } legacy
                && CampaignOpenSeatCatalog.CandidatesFor(cursor).IsLegacyChain)
            {
                var audience = Audience(legacy.ReactingSide);
                // These captured legacy cuts were supported at baseline. An unsupported marker
                // here is a regression; do not silently allow one to replace an existing opening.
                var draft = CampaignHostAdapter.QueryReactionOwnerDraft(cursor, audience);
                AssertAccepted(cursor, audience, draft, CampaignHostAdapter.SubmitReaction);
            }
            if (cursor.CurrentHistory[^1] is CampaignNativeReserveReleaseEventV27 { Kind: "completed" })
                AssertCycleControlOffers(cursor);
        }
    }

    private static void AssertCycleControlOffers(ExerciseSession session)
    {
        var release = CampaignExercises.QueryPendingNativeCycleControl(session);
        var audience = Audience(release.ActingSide);
        AssertAccepted(session, audience, CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(session, audience),
            CampaignHostAdapter.SubmitNativeCycleControl);
    }

    private static void AssertAccepted(ExerciseSession session, CampaignActionAudience audience,
        CampaignHostCycleControlOwnerDraft draft, Func<ExerciseSession, CampaignActionSubmission, ExerciseStepResult> submit)
    {
        var checkpoint = CampaignExercises.QueryCheckpoint(session);
        using var visible = JsonDocument.Parse(draft.VisibleBytes);
        var choices = visible.RootElement.GetProperty("choices").EnumerateArray().ToArray();
        Assert.NotEmpty(choices);
        Assert.Equal(choices.Length, draft.PrivateActionIds.Count);
        for (var index = 0; index < choices.Length; index++)
        {
            var result = submit(session, new CampaignActionSubmission(1, checkpoint.CampaignId,
                checkpoint.StateVersion, checkpoint.PositionId, audience, draft.PrivateActionIds[index]));
            Assert.True(result.IsAccepted,
                $"{checkpoint.PositionId}: {choices[index].GetRawText()} returned {result.RejectionReason}");
        }
    }

    private static CampaignActionAudience Audience(LandSide side) =>
        side == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;

    // Private canonical accepted prefixes captured at 37ef6443 (#713), steps 55/130/46/66
    // of engine seeds 130/131/132/110, respectively, using the issue's random-legal-full policy.
    // Each row is [kind, actingElementId, command, event, receipt, checkpoint]; bytes are base64.
    // No rejected commands, public refs or seat credentials are retained. Import re-adjudicates
    // and checks every byte; the last row is the original accepted retry (not part of the cut).
    // Replaying that row separately pins the surviving action ID, event, receipt and checkpoint.
    private static ExerciseSession ContactLabCut(int seed, int ordinal)
    {
        var setup = CampaignSetupSnapshotV6.FromDefinition(Cna1979BreakdownSetupCatalog.Definitions.Single(
            value => value.SetupId == Cna1979BreakdownSetupCatalog.RaceToTheWellsContactLabSetupId));
        var started = CampaignHostAdapter.Create(new CampaignCreationRequest(1, $"load-campaign-{ordinal}",
            Cna1979Ruleset.Manifest.Hash, (ulong)seed, setup.SetupId, setup.SetupHash,
            setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId));
        Assert.True(started.IsStarted);
        Assert.NotNull(started.CreationEventBytes);
        // InProcessDriver's pinned timing configuration is required by the force-unavailable
        // cancellation in seed 110's prefix, even though no wall-clock timeout is involved.
        const int budgetMs = 3_600_000;
        var timing = new CampaignDecisionTimingConfigurationV1("rules-lab.campaign-timing.1",
            Cna1979Ruleset.Manifest.Hash, setup.Content.Pack.Hash,
            [new("custody", budgetMs, "leave-unguarded"), new("cycle-control", budgetMs, "finish-phase"),
                new("force-assignment", budgetMs, "cancel-incomplete-voluntary-round"),
                new("rba", budgetMs, "cancel-without-decline"), new("reserve-release", budgetMs, "convert-unresolved-i-retain-ii"),
                new("retreat", budgetMs, "refuse-retreat"), new("selection", budgetMs, "no-selection")]);
        using var fixture = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Observations", "Fixtures",
            $"contact-lab-offer-cut-{seed}.json.gz"));
        using var gzip = new GZipStream(fixture, CompressionMode.Decompress);
        var rows = JsonSerializer.Deserialize<string?[][]>(gzip)!;
        var steps = rows.Select(row => new CampaignHostAcceptedStep(Convert.FromBase64String(row[2]!),
            [Convert.FromBase64String(row[3]!)], Convert.FromBase64String(row[4]!), Convert.FromBase64String(row[5]!),
            row[0]!, row[1])).ToArray();
        var imported = CampaignHostAdapter.ImportResumed(started.Session!, steps[..^1], timing: timing);
        if (!imported.IsVerified)
        {
            var cursor = started.Session!;
            for (var index = 0; index < steps.Length - 1; index++)
            {
                var next = CampaignHostAdapter.ImportResumed(cursor, [steps[index]], timing: timing);
                Assert.True(next.IsVerified, $"Seed {seed}, row {index} ({steps[index].Kind}): {next.RejectionReason}");
                cursor = next.Session!;
            }
        }
        Assert.True(imported.IsVerified, $"Seed {seed}: {imported.RejectionReason}");
        AssertCanonicalHistory(imported.Session!, started.CreationEventBytes, steps[..^1]);
        var retry = CampaignHostAdapter.ImportResumed(imported.Session!, [steps[^1]], timing: timing);
        Assert.True(retry.IsVerified, $"Seed {seed} accepted retry: {retry.RejectionReason}");
        AssertCanonicalHistory(retry.Session!, started.CreationEventBytes, steps);
        return imported.Session!;
    }

    private static void AssertCanonicalHistory(ExerciseSession session, byte[] creationEvent, IReadOnlyList<CampaignHostAcceptedStep> steps)
    {
        var expected = new[] { creationEvent }.Concat(steps.SelectMany(step => step.EventRecords)).ToArray();
        Assert.Equal(expected.Length, session.CurrentHistory.Count);
        for (var index = 0; index < expected.Length; index++)
            Assert.Equal(expected[index], CampaignCurrentEventSerializer.Serialize(session.CurrentHistory[index], session.Context));
        var receipt = CampaignActionAcceptanceReceiptSerializer.DeserializeCanonical(steps[^1].CanonicalReceipt);
        Assert.Equal(receipt.CommittedStateVersion, CampaignExercises.QueryCheckpoint(session).StateVersion);
        Assert.True(CampaignExercises.Reconstruct(session).IsVerified);
    }
}
