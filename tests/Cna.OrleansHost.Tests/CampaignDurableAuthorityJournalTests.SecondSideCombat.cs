using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Tests.Exercises.Sequencing;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

// Second-side Combat resolution through the real durable Host: the second
// acting side's own assault pick enters Barrage, the first side's defender
// takes the RBA decision, and Force Assignment follows, all reusing the
// V14-V26 stage events, each step persisted, retried and cold-replay-verified.
public sealed partial class CampaignDurableAuthorityJournalTests
{
    private const string SecondCombatPrefix =
        "land.position.operation-1.second-player.movement-and-combat.";

    private static (CampaignCreationRequest Request, CampaignSeatCredential Axis,
        CampaignSeatCredential Commonwealth) SecondSideAssaultThroughRba(JournalFixture fixture,
            ManualClock clock, CampaignCreationRequest? payable = null, string? secondReserveElementId = null)
    {
        var journal = fixture.Create(clock);
        var (request, axis, commonwealth) = AdvanceToSecondCombatSelectionWithAdjacentEnemy(journal, payable,
            secondReserveElementId);
        var opening = journal.QueryCombatOwnerOpening(commonwealth, "commonwealth-infantry");
        using (var visible = JsonDocument.Parse(opening.VisibleBytes))
        {
            var offers = visible.RootElement.GetProperty("assaultOffers");
            var north = Enumerable.Range(0, offers.GetArrayLength()).Single(index =>
                offers[index].GetProperty("apparentLocationId").GetString() == "north");
            Assert.True(journal.SubmitOwnerCombatSelection(commonwealth, "commonwealth-infantry",
                opening.Revision, opening.PublicActionRefs[north]).IsAccepted);
        }

        // Barrage completes automatically and opens the first side's RBA round.
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.Equal(14, CampaignExercises.QueryCheckpoint(cold).ContractVersion);
        Assert.Equal(SecondCombatPrefix + "combat.retreat-before-assault",
            CampaignExercises.QueryCheckpoint(cold).PositionId);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "native-combat-barrage"));

        var defenderId = CampaignHostAdapter.QueryContactRbaDefenderId(cold, CampaignActionAudience.Axis);
        Assert.Equal("axis-infantry", defenderId);
        var rba = fixture.Open(clock).QueryRbaOwnerOpening(axis, defenderId);
        var declined = fixture.Open(clock).SubmitOwnerRbaDecline(axis, defenderId, rba.Revision,
            rba.PublicActionRefs[^1]);
        Assert.True(declined.IsAccepted);
        var retried = fixture.Open(clock).SubmitOwnerRbaDecline(axis, defenderId, rba.Revision,
            rba.PublicActionRefs[^1]);
        Assert.True(retried.IsAccepted);
        Assert.Equal(declined.CanonicalReceipt, retried.CanonicalReceipt);
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "contact-rba-decline"));
        return (request, axis, commonwealth);
    }

    // The non-payable fixture: Core's own Force pre-check finds no legal role
    // pair, so the source-backed V19 force-unavailable cancellation runs and
    // the second side reaches its own Reserve Release.
    [Fact]
    public async Task SecondSideUnpayableAssaultCancelsIntoItsOwnReserveRelease()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var (request, _, _) = SecondSideAssaultThroughRba(fixture, clock);
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "native-combat-force-cancellation"));
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "native-combat-cancelled-assault"));
        var checkpoint = CampaignExercises.QueryCheckpoint(cold);
        Assert.Equal(27, checkpoint.ContractVersion);
        Assert.Equal(SecondCombatPrefix + "reserve-release", checkpoint.PositionId);
        await fixture.AssertEveryPersistedPendingPrefix(request, cold, "s7c-second-unpayable", buildersOnly: true);
    }

    [Fact]
    public async Task SecondSidePayableAssaultSealsForceAndColdReplays()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var (request, axis, commonwealth) = SecondSideAssaultThroughRba(fixture, clock,
            PositiveCombatRequest());
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.True(15 == CampaignExercises.QueryCheckpoint(cold).ContractVersion,
            fixture.StepKinds(request.CampaignId));
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);

        // Force Assignment: the second side attacks, the first side defends.
        var attackerForce = fixture.Open(clock).QueryForceOwnerOpening(commonwealth, "commonwealth-infantry");
        var defenderForce = fixture.Open(clock).QueryForceOwnerOpening(axis, "axis-infantry");
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(commonwealth, "commonwealth-infantry",
            attackerForce.Revision, attackerForce.PublicActionRefs[0]).IsAccepted);
        cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.Equal(17, CampaignExercises.QueryCheckpoint(cold).ContractVersion);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(axis, "axis-infantry",
            defenderForce.Revision, defenderForce.PublicActionRefs[0]).IsAccepted);

        cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "native-combat-force-completion"));
        // The full V18-V26 chain runs to the second side's own Reserve Release.
        foreach (var kind in new[] { "native-combat-anti-armor", "native-combat-assault-result",
                     "native-combat-world-settlement", "native-combat-successor" })
            Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, kind));
        // One Reserve Release completion per side.
        Assert.Equal(2, fixture.CountAcceptedStep(request.CampaignId, "native-reserve-release-completion"));
        var checkpoint = CampaignExercises.QueryCheckpoint(cold);
        Assert.Equal(27, checkpoint.ContractVersion);
        Assert.Equal(SecondCombatPrefix + "reserve-release", checkpoint.PositionId);
        FinishSecondSideOperationStage(fixture, clock, request, commonwealth);
        await fixture.AssertEveryPersistedPendingPrefix(request, fixture.Open(clock).ReadVerified(request.CampaignId), "s7c-second-payable", buildersOnly: true);
    }

    // Item 5's own gap (per the handoff report): SecondSidePayableAssaultSealsForceAndColdReplays
    // above uses the default seed, whose result needs neither a real defender
    // retreat decision nor a real custody choice -- both resolve without an
    // owner opening. This is the second-side analog of the first side's own
    // PostResultDefenderRetreatUsesSeatOpeningAndColdReplay (seed 6 there):
    // same seed drives the *second* side's own assault to a result that
    // genuinely requires the defender's (here, Axis's) real post-assault
    // retreat decision through its own seat-scoped opening -- proving the
    // shared CampaignNativeRepeatAssaultRuntime.Apply retreat/custody stages
    // (which carry no IsSecondSide branch at all, unlike the three Reserve
    // Release/Truck-Convoy forks that do) are genuinely side-agnostic, not
    // just reachable because nothing exercised them yet.
    [Fact]
    public async Task SecondSideDefenderRetreatAfterAssaultUsesSeatOpeningAndColdReplay()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var (request, axis, commonwealth) = SecondSideAssaultThroughRba(fixture, clock,
            PositiveCombatRequest(6));
        var attackerForce = fixture.Open(clock).QueryForceOwnerOpening(commonwealth, "commonwealth-infantry");
        var defenderForce = fixture.Open(clock).QueryForceOwnerOpening(axis, "axis-infantry");
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(commonwealth, "commonwealth-infantry",
            attackerForce.Revision, attackerForce.PublicActionRefs[0]).IsAccepted);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(axis, "axis-infantry",
            defenderForce.Revision, defenderForce.PublicActionRefs[0]).IsAccepted);

        // The result needs the defender's (Axis's) own real retreat decision --
        // unlike the default-seed path above, this does not auto-resolve.
        var afterResult = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.Equal(22, CampaignExercises.QueryCheckpoint(afterResult).ContractVersion);
        Assert.True(CampaignExercises.Reconstruct(afterResult).IsVerified);
        Assert.Throws<InvalidOperationException>(() =>
            fixture.Open(clock).QueryPostAssaultRetreatOwnerOpening(commonwealth, "axis-infantry"));
        var retreat = fixture.Open(clock).QueryPostAssaultRetreatOwnerOpening(axis, "axis-infantry");
        Assert.NotEmpty(retreat.PublicActionRefs);
        var accepted = fixture.Open(clock).SubmitOwnerPostAssaultRetreat(axis, "axis-infantry",
            retreat.Revision, retreat.PublicActionRefs[0]);
        Assert.True(accepted.IsAccepted);
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "contact-post-assault-retreat"));
        var retry = fixture.Open(clock).SubmitOwnerPostAssaultRetreat(axis, "axis-infantry",
            retreat.Revision, retreat.PublicActionRefs[0]);
        Assert.True(retry.IsAccepted);
        Assert.Equal(accepted.CanonicalReceipt, retry.CanonicalReceipt);

        // Whatever happens next (custody pending or not) must still reach the
        // second side's own Reserve Release and finish Operation Stage 1.
        if (CampaignHostAdapter.IsNativeCombatCustodyPending(
                fixture.Open(clock).ReadVerified(request.CampaignId)))
            ResolveSecondSideCustody(fixture, clock, request, axis, commonwealth);
        var released = fixture.Open(clock).ReadVerified(request.CampaignId);
        var checkpoint = CampaignExercises.QueryCheckpoint(released);
        Assert.Equal(27, checkpoint.ContractVersion);
        Assert.Equal(SecondCombatPrefix + "reserve-release", checkpoint.PositionId);
        FinishSecondSideOperationStage(fixture, clock, request, commonwealth);
        await fixture.AssertEveryPersistedPendingPrefix(request, fixture.Open(clock).ReadVerified(request.CampaignId), "s7c-second-retreat", buildersOnly: true);
    }

    // Second-side analog of the first side's own CaptorCustodyUsesSideSafeOpeningAndColdReceipt
    // (seed 5 there): drives the second side's own assault to a result that
    // genuinely requires a real captor custody disposition, with no preceding
    // retreat decision (unlike the test above).
    [Fact]
    public async Task SecondSideCaptorCustodyUsesSideSafeOpeningAndColdReceipt()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var (request, axis, commonwealth) = SecondSideAssaultThroughRba(fixture, clock,
            PositiveCombatRequest(5));
        var attackerForce = fixture.Open(clock).QueryForceOwnerOpening(commonwealth, "commonwealth-infantry");
        var defenderForce = fixture.Open(clock).QueryForceOwnerOpening(axis, "axis-infantry");
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(commonwealth, "commonwealth-infantry",
            attackerForce.Revision, attackerForce.PublicActionRefs[0]).IsAccepted);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(axis, "axis-infantry",
            defenderForce.Revision, defenderForce.PublicActionRefs[0]).IsAccepted);

        var afterResult = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.True(CampaignExercises.Reconstruct(afterResult).IsVerified);
        Assert.True(CampaignHostAdapter.IsNativeCombatCustodyPending(afterResult),
            fixture.StepKinds(request.CampaignId));
        ResolveSecondSideCustody(fixture, clock, request, axis, commonwealth);
        var released = fixture.Open(clock).ReadVerified(request.CampaignId);
        var checkpoint = CampaignExercises.QueryCheckpoint(released);
        Assert.Equal(27, checkpoint.ContractVersion);
        Assert.Equal(SecondCombatPrefix + "reserve-release", checkpoint.PositionId);
        FinishSecondSideOperationStage(fixture, clock, request, commonwealth);
        await fixture.AssertEveryPersistedPendingPrefix(request, fixture.Open(clock).ReadVerified(request.CampaignId), "s7c-second-custody", buildersOnly: true);
    }

    // Shared custody-resolution step: whichever side the captor opening
    // actually belongs to (side-safe -- the other side's query must throw,
    // same invariant CaptorCustodyUsesSideSafeOpeningAndColdReceipt checks
    // for the first side), submit its one legal disposition and cold-replay.
    private static void ResolveSecondSideCustody(JournalFixture fixture, ManualClock clock,
        CampaignCreationRequest request, CampaignSeatCredential axis, CampaignSeatCredential commonwealth)
    {
        CampaignSeatCredential captor;
        string captorId;
        CampaignOwnerOpening opening;
        try
        {
            opening = fixture.Open(clock).QueryCustodyOwnerOpening(commonwealth, "commonwealth-infantry");
            captor = commonwealth;
            captorId = "commonwealth-infantry";
            Assert.Throws<InvalidOperationException>(() =>
                fixture.Open(clock).QueryCustodyOwnerOpening(axis, captorId));
        }
        catch (InvalidOperationException)
        {
            opening = fixture.Open(clock).QueryCustodyOwnerOpening(axis, "axis-infantry");
            captor = axis;
            captorId = "axis-infantry";
            Assert.Throws<InvalidOperationException>(() =>
                fixture.Open(clock).QueryCustodyOwnerOpening(commonwealth, captorId));
        }
        Assert.NotEmpty(opening.PublicActionRefs);
        var accepted = fixture.Open(clock).SubmitOwnerCustody(captor, captorId,
            opening.Revision, opening.PublicActionRefs[0]);
        Assert.True(accepted.IsAccepted);
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "contact-combat-custody"));
        var retry = fixture.Open(clock).SubmitOwnerCustody(captor, captorId,
            opening.Revision, opening.PublicActionRefs[0]);
        Assert.True(retry.IsAccepted);
        Assert.Equal(accepted.CanonicalReceipt, retry.CanonicalReceipt);
    }

    [Fact]
    public void SecondSideVoluntaryFinishCompletesOperationStageOne()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var (request, _, commonwealth) = AdvanceToSecondCombatSelectionWithAdjacentEnemy(journal);
        var opening = journal.QueryCombatOwnerOpening(commonwealth, "commonwealth-infantry");
        Assert.True(journal.SubmitOwnerCombatSelection(commonwealth, "commonwealth-infantry",
            opening.Revision, opening.PublicActionRefs[^1]).IsAccepted);
        FinishSecondSideOperationStage(fixture, clock, request, commonwealth);
    }

    // Second-side Cycle Control Finish, its own Truck Convoy pass and its
    // four rail/repair/patrol passes end Operation Stage 1. The successor
    // position (Operation Stage 2's initiative declaration) has no authority
    // this release, so no further owner opening exists.
    private static void FinishSecondSideOperationStage(JournalFixture fixture, ManualClock clock,
        CampaignCreationRequest request, CampaignSeatCredential owner)
    {
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        // A Cycle Control timeout may already have taken the Finish edge.
        if (CampaignExercises.QueryCheckpoint(cold).PositionId != "land.position.operation-1.second-player.truck-convoy-movement")
        {
            var control = fixture.Open(clock).QueryCycleControlOwnerOpening(owner);
            var visible = System.Text.Encoding.UTF8.GetString(control.VisibleBytes);
            Assert.Contains("Finish", visible, StringComparison.Ordinal);
            Assert.True(fixture.Open(clock).SubmitOwnerCycleControl(owner, control.Revision,
                control.PublicActionRefs[^1]).IsAccepted);
            cold = fixture.Open(clock).ReadVerified(request.CampaignId);
            Assert.Equal(28, CampaignExercises.QueryCheckpoint(cold).ContractVersion);
        }
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        Assert.Equal("land.position.operation-1.second-player.truck-convoy-movement",
            CampaignExercises.QueryCheckpoint(cold).PositionId);

        var convoy = fixture.Open(clock).QueryTruckConvoyPassOwnerOpening(owner);
        Assert.True(fixture.Open(clock).SubmitOwnerTruckConvoyPass(owner, convoy.Revision,
            convoy.PublicActionRefs[0]).IsAccepted);
        for (var index = 0; index < 4; index++)
        {
            var phase = fixture.Open(clock).QueryPostCombatPassOwnerOpening(owner);
            var passed = fixture.Open(clock).SubmitOwnerPostCombatPass(owner, phase.Revision,
                Assert.Single(phase.PublicActionRefs));
            Assert.True(passed.IsAccepted);
            Assert.Equal(passed.CanonicalReceipt, fixture.Open(clock).SubmitOwnerPostCombatPass(owner,
                phase.Revision, Assert.Single(phase.PublicActionRefs)).CanonicalReceipt);
        }
        cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        var end = CampaignExercises.QueryCheckpoint(cold);
        Assert.Equal(42, end.ContractVersion);
        Assert.Equal("land.position.operation-2.initiative-declaration", end.PositionId);
        Assert.Equal(8, fixture.CountAcceptedStep(request.CampaignId, "contact-post-combat-pass"));
        Assert.Throws<InvalidOperationException>(() => fixture.Open(clock).QueryPostCombatPassOwnerOpening(owner));
        Assert.Throws<InvalidOperationException>(() => fixture.Open(clock).QueryCycleControlOwnerOpening(owner));
    }

    // Initial-turn second-side Cycle Control offers Finish. A direct Repeat submission
    // must retain the explicit FID-002 refusal even with a combat witness.
    [Fact]
    public async Task SecondSideCycleControlOffersOnlyFinishAndAcceptsItThroughHttp()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var (request, axis, commonwealth) = SecondSideAssaultThroughRba(fixture, clock,
            PositiveTripleContactRequest(12345), "commonwealth-infantry-far-north-west");
        var attackerForce = fixture.Open(clock).QueryForceOwnerOpening(commonwealth, "commonwealth-infantry");
        var defenderForce = fixture.Open(clock).QueryForceOwnerOpening(axis, "axis-infantry");
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(commonwealth, "commonwealth-infantry",
            attackerForce.Revision, attackerForce.PublicActionRefs[0]).IsAccepted);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(fixture.Open(clock).SubmitOwnerForceSeal(axis, "axis-infantry",
            defenderForce.Revision, defenderForce.PublicActionRefs[0]).IsAccepted);
        var release = fixture.Open(clock).QueryReserveReleaseOwnerOpening(commonwealth,
            "commonwealth-infantry-far-north-west");
        Assert.True(fixture.Open(clock).SubmitOwnerReserveRelease(commonwealth,
            "commonwealth-infantry-far-north-west", release.Revision, release.PublicActionRefs[0]).IsAccepted,
            fixture.StepKinds(request.CampaignId));

        var journal = fixture.Open(clock);
        var control = journal.QueryCycleControlOwnerOpening(commonwealth);
        using (var visible = JsonDocument.Parse(control.VisibleBytes))
        {
            var choices = visible.RootElement.GetProperty("choices").EnumerateArray()
                .Select(value => value.GetString()).ToArray();
            Assert.Equal(["Finish"], choices);
        }
        var finish = Assert.Single(control.PublicActionRefs);
        await using (var outward = await OwnerHttpHarness.Start(journal, request.CampaignId))
        {
            var opening = await QueryOpeningForOpenSeatTest(outward, commonwealth, control.ActingElementId, "cycle-control");
            await AssertUnsupportedRepeatRefusal(fixture, outward, journal.ReadVerified(request.CampaignId),
                commonwealth, control.ActingElementId, opening);
            var accepted = await outward.SubmitResponse(commonwealth, control.ActingElementId, "cycle-control",
                control.Revision, finish);
            Assert.Equal(System.Net.HttpStatusCode.OK, accepted.Status);
        }
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.Equal(28, CampaignExercises.QueryCheckpoint(cold).ContractVersion);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);
        var acceptedCount = fixture.CountAcceptedStep(request.CampaignId, "contact-cycle-control");
        Assert.True(fixture.Open(clock).SubmitOwnerCycleControl(commonwealth, control.Revision, finish).IsAccepted);
        Assert.Equal(acceptedCount, fixture.CountAcceptedStep(request.CampaignId, "contact-cycle-control"));
        FinishSecondSideOperationStage(fixture, clock, request, commonwealth);
    }

    private static async Task AssertUnsupportedRepeatRefusal(JournalFixture fixture, OwnerHttpHarness outward, ExerciseSession head,
        CampaignSeatCredential seat, string element, (long Revision, string[] Refs, JsonElement Visible) opening)
    {
        Assert.Equal(["Finish"], opening.Visible.GetProperty("choices").EnumerateArray().Select(value => value.GetString()));
        var count = (await fixture.ReadCanonicalCheckpointEvents(seat.CampaignId)).Length;
        PendingOracleAssertions.AssertUnsupportedRepeatRefused(head, seat.Audience);

        // Repeat has no public ref. A well-formed ref outside this opening must also fail at the HTTP boundary.
        var finish = Assert.Single(opening.Refs);
        var unknown = finish[..^1] + (finish[^1] == '0' ? '1' : '0');
        var rejected = await outward.SubmitResponse(seat, element, "cycle-control", opening.Revision, unknown);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, rejected.Status);
        Assert.Contains("unknown-action-reference", rejected.Body, StringComparison.Ordinal);
        Assert.Equal(count, (await fixture.ReadCanonicalCheckpointEvents(seat.CampaignId)).Length);
    }

    // Item 1' (owner release bar): from campaign creation, the first side
    // assaults and resolves, finishes and passes its post-Combat phases; the
    // second side then takes its own Reserve, Movement, Breakdown and Combat
    // and finishes its block. Operation Stage 1 ends at the next stage's
    // initiative declaration, with every step cold-replay verified.
    [Fact]
    public void BothSidesPlayACompleteOperationStageOne()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var (request, axis, commonwealth, defenderId, attackerForce, defenderForce) =
            PrepareInfantryForceRound(journal, positive: true);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(journal.SubmitOwnerForceSeal(axis, "axis-infantry",
            attackerForce.Revision, attackerForce.PublicActionRefs[0]).IsAccepted);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.True(journal.SubmitOwnerForceSeal(commonwealth, defenderId,
            defenderForce.Revision, defenderForce.PublicActionRefs[0]).IsAccepted);
        Assert.Equal(1, fixture.CountAcceptedStep(request.CampaignId, "native-combat-assault-result"));

        var control = fixture.Open(clock).QueryCycleControlOwnerOpening(axis);
        Assert.True(fixture.Open(clock).SubmitOwnerCycleControl(axis, control.Revision,
            control.PublicActionRefs[^1]).IsAccepted);
        var convoy = fixture.Open(clock).QueryTruckConvoyPassOwnerOpening(axis);
        Assert.True(fixture.Open(clock).SubmitOwnerTruckConvoyPass(axis, convoy.Revision,
            convoy.PublicActionRefs[0]).IsAccepted);
        for (var index = 0; index < 4; index++)
        {
            var phase = fixture.Open(clock).QueryPostCombatPassOwnerOpening(axis);
            Assert.True(fixture.Open(clock).SubmitOwnerPostCombatPass(axis, phase.Revision,
                Assert.Single(phase.PublicActionRefs)).IsAccepted);
        }
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.Equal("land.position.operation-1.second-player.reserve-designation",
            CampaignExercises.QueryCheckpoint(cold).PositionId);
        Assert.True(CampaignExercises.Reconstruct(cold).IsVerified);

        var secondReserve = fixture.Open(clock).QuerySecondReserveOwnerOpening(commonwealth);
        Assert.True(fixture.Open(clock).SubmitOwnerSecondReserve(commonwealth, secondReserve.Revision,
            secondReserve.PublicActionRefs[^1]).IsAccepted);
        var movementCompletion = fixture.Open(clock).QuerySecondMovementCompletionOwnerOpening(commonwealth);
        Assert.True(fixture.Open(clock).SubmitOwnerSecondMovementCompletion(commonwealth,
            movementCompletion.Revision, Assert.Single(movementCompletion.PublicActionRefs)).IsAccepted);
        var selection = fixture.Open(clock).QueryCombatOwnerOpening(commonwealth, defenderId);
        Assert.True(fixture.Open(clock).SubmitOwnerCombatSelection(commonwealth, defenderId,
            selection.Revision, selection.PublicActionRefs[^1]).IsAccepted);
        FinishSecondSideOperationStage(fixture, clock, request, commonwealth);
        Assert.Equal(2, fixture.CountAcceptedStep(request.CampaignId, "contact-truck-convoy-pass"));
    }

    private static string StepKinds(string path, string campaignId)
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path}");
        connection.Open();
        using var query = connection.CreateCommand();
        query.CommandText = "SELECT action_kind FROM accepted_steps WHERE campaign_id=$id ORDER BY sequence";
        query.Parameters.AddWithValue("$id", campaignId);
        using var reader = query.ExecuteReader();
        var kinds = new List<string>();
        while (reader.Read()) kinds.Add(reader.GetString(0));
        return string.Join(",", kinds.TakeLast(12));
    }
}
