using System.IO.Compression;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Setups;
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
            && Record.Exception(() => CampaignNativeReactionMoveV59.Create(native.Last, native.World, session.Context,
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
            Assert.Throws<CampaignRuleNotImplementedException>(() => CampaignNativeReactionMoveV59.Create(
                trigger, constrained, session.Context, position.GameTurn, ruleset, weather, native.WindowId,
                opportunity.OpportunityId, option.DestinationLocationId));
        Assert.IsType<DeclineReactionWindowAction>(Assert.Single(CampaignNativeReactionActions.Derive(cut, CampaignActionAudience.Axis)));
        var close = CampaignNativeReactionClosedV60.Create(trigger, constrained, session.Context, position.GameTurn,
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
        // Compare to the pre-filter order and identity, retaining only moves the existing factory accepts.
        var expected = new List<CampaignActionCandidate>();
        var anySourceMoves = false;
        foreach (var opportunity in window.FrozenOpportunities)
        {
            foreach (var option in cut.MoveOptions(opportunity))
            {
                anySourceMoves = true;
                try
                {
                    CampaignNativeReactionMoveV59.Create(native.Last, native.World, session.Context,
                        position.GameTurn, ruleset, weather, native.WindowId, opportunity.OpportunityId, option.DestinationLocationId);
                }
                catch (CampaignRuleNotImplementedException)
                {
                    reportRefusal?.Invoke($"{option.OriginLocationId} -> {option.DestinationLocationId}");
                    continue;
                }
                expected.Add(new MoveReactingElementAction(native.WindowId.Value, opportunity.OpportunityId.Value,
                    option.OriginLocationId, option.DestinationLocationId, option.CostBreakdown));
            }
        }
        if (window.ActiveOpportunityId is { } active)
            expected.Add(new CompleteReactionParticipantAction(native.WindowId.Value, active.Value));
        else if (anySourceMoves)
            expected.Add(new DeclineReactionWindowAction(native.WindowId.Value));
        if (query.ActionSet!.Candidates.Count == 0)
        {
            Assert.Empty(expected); // System-only closure, no owner choices.
            return;
        }
        var draft = CampaignHostAdapter.QueryReactionOwnerDraft(session, audience);
        AssertAccepted(session, audience, draft, CampaignHostAdapter.SubmitReaction);
        Assert.Equal(expected.Select(action => action.ActionId),
            CampaignNativeReactionActions.Derive(cut, audience).Select(action => action.ActionId));
        Assert.Equal(expected.OrderBy(action => action.Kind, StringComparer.Ordinal)
            .ThenBy(action => action.ActionId, StringComparer.Ordinal).Select(action => action.ActionId), draft.PrivateActionIds);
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
                try
                {
                    var draft = CampaignHostAdapter.QueryReactionOwnerDraft(cursor, audience);
                    AssertAccepted(cursor, audience, draft, CampaignHostAdapter.SubmitReaction);
                }
                catch (CampaignHostAdapter.CampaignReactionWindowRuleNotImplementedException)
                {
                    // Retained explicit unsupported-opening marker, not an advertised action.
                }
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
        var retry = CampaignHostAdapter.ImportResumed(imported.Session!, [steps[^1]], timing: timing);
        Assert.True(retry.IsVerified, $"Seed {seed} accepted retry: {retry.RejectionReason}");
        return imported.Session!;
    }
}
