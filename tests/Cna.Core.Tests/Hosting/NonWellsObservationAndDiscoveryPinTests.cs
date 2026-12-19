using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Hosting;

// Turn 3 A5b architecture follow-up A13: byte and revision pins for a campaign that is not Race to
// the Wells and is not over.
//
// #784 added a terminal result to the seat observation and to open-for-seat discovery. Both are
// written only when the game is over, so every earlier response must keep its bytes and its
// observation revision. This pins one non-terminal head of the rules-lab combat fixture
// (rules-lab.breakdown.reaction.combat-double-fresh.v1, seed 66, the initial turn's Stage 2 first-side
// Cycle Control): the observation of both seats, serialized and hashed the way the Host does, and the
// discovery payload.
//
// These are Core-level pins. The response records below mirror the Host's private response shapes
// (CampaignDurableOutwardApi.Observation.cs and .OpenForSeat.cs) field for field; the deadline, which
// only the Host's round clock supplies, is null here. A Host-level pin over HTTP would need an Orleans
// test row.
public sealed class NonWellsObservationAndDiscoveryPinTests
{
    // Mirrors CampaignDurableOutwardApi.CampaignObservationResponse.
    private sealed record ObservationResponse(int ContractVersion, string CampaignId, string Audience,
        CampaignHostObservationPosition? Position, long? Deadline, bool WorldAvailable,
        IReadOnlyList<CampaignHostObservationLocation> VisibleLocations,
        IReadOnlyList<CampaignHostObservationEdge> VisibleEdges,
        IReadOnlyList<CampaignHostObservationElement> OwnElements,
        IReadOnlyList<CampaignHostObservationContact> ApparentContacts, string? ObservationRevision)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CampaignHostTerminal? Terminal { get; init; }
    }

    // The same response as it was before #784 added the terminal result: no Terminal member at all.
    private sealed record ObservationResponseBeforeTerminal(int ContractVersion, string CampaignId, string Audience,
        CampaignHostObservationPosition? Position, long? Deadline, bool WorldAvailable,
        IReadOnlyList<CampaignHostObservationLocation> VisibleLocations,
        IReadOnlyList<CampaignHostObservationEdge> VisibleEdges,
        IReadOnlyList<CampaignHostObservationElement> OwnElements,
        IReadOnlyList<CampaignHostObservationContact> ApparentContacts, string? ObservationRevision);

    private const string AxisRevision = "40df2223435b4cbb803ce407fc8f7fa33cfe73724f70240fdc2411e41d084c82";
    private const string CommonwealthRevision = "21dde8dc376bb005b477f79839e1a0264560ce1c4d6f27e8a0ad61c1b8c9dcc5";
    // The Cycle Control opening at this head offers Finish only since #784 (issue #779).
    private const string CycleControlVisibleDigest = "20c6781383b459bfdfb3128cca0de2558566c9885e772f0321f7d2a8060510eb";

    [Theory]
    [InlineData(CampaignActionAudience.Axis, "axis")]
    [InlineData(CampaignActionAudience.Commonwealth, "commonwealth")]
    public void NonTerminalObservationKeepsItsBytesAndRevision(CampaignActionAudience audience, string side)
    {
        var expectedRevision = audience == CampaignActionAudience.Axis ? AxisRevision : CommonwealthRevision;
        var head = CycleControlHead();
        var view = CampaignHostObservation.Query(head, audience);
        Assert.Null(view.Terminal);
        Assert.Null(CampaignHostAdapter.QueryTerminal(head));
        var payload = new ObservationResponse(2, CampaignId, side, view.Position, null, view.WorldAvailable,
            view.VisibleLocations, view.VisibleEdges, view.OwnElements, view.ApparentContacts, null)
        { Terminal = view.Terminal };
        // The Host hashes the default serialization of the payload, before the revision is set.
        var bytes = JsonSerializer.SerializeToUtf8Bytes(payload);
        Assert.DoesNotContain("terminal", Encoding.UTF8.GetString(bytes), StringComparison.OrdinalIgnoreCase);
        // Byte for byte what the response serialized to before the Terminal member existed.
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(new ObservationResponseBeforeTerminal(2, CampaignId, side, view.Position,
            null, view.WorldAvailable, view.VisibleLocations, view.VisibleEdges, view.OwnElements, view.ApparentContacts, null)), bytes);
        var revision = Convert.ToHexStringLower(SHA256.HashData(bytes));
        Assert.True(expectedRevision == revision, $"{side} observation revision is {revision}, pinned {expectedRevision}.");
        Assert.NotEmpty(view.OwnElements);
        // The Core view record itself also omits the field while the game is not over.
        Assert.DoesNotContain("terminal", JsonSerializer.Serialize(view), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NonTerminalDiscoveryKeepsItsBytes()
    {
        var head = CycleControlHead();
        Assert.Null(CampaignHostAdapter.QueryTerminal(head));
        var candidates = CampaignOpenSeatCatalog.CandidatesFor(head);
        Assert.False(candidates.IsLegacyChain);
        Assert.Equal(["reserve-release", "cycle-control"], candidates.Stages);
        // What the Host's probe finds at this head: Cycle Control for the acting seat, nothing else.
        var draft = CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(head, CampaignActionAudience.Axis);
        Assert.Single(draft.PrivateActionIds);
        var digest = Convert.ToHexStringLower(SHA256.HashData(draft.VisibleBytes));
        Assert.True(CycleControlVisibleDigest == digest, $"Cycle Control visible digest is {digest}, pinned {CycleControlVisibleDigest}.");
        Assert.Throws<InvalidOperationException>(() =>
            CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(head, CampaignActionAudience.Commonwealth));
        foreach (var audience in new[] { CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth })
            foreach (var element in CampaignOpenSeatCatalog.OwnedElementIds(head, audience))
                Assert.Throws<InvalidOperationException>(() =>
                    CampaignHostAdapter.QueryNativeReserveReleaseOwnerDraft(head, audience, element));

        // Mirrors the non-terminal branch of CampaignDurableOutwardApi.MapOpenForSeat.
        static string Payload(string side, object[] open) => JsonSerializer.Serialize(
            new { contractVersion = 2, CampaignId, audience = side, open }, WebJson);
        var acting = Payload("axis",
        [
            new { OpeningStage = "cycle-control", ActionStage = "cycle-control", ActingElementIds = CycleControlElement, RuleNotImplemented = false },
        ]);
        Assert.Equal("""{"contractVersion":2,"campaignId":"campaign-s3-nonlegacy-repeat","audience":"axis","open":[{"openingStage":"cycle-control","actionStage":"cycle-control","actingElementIds":["land.cycle-control"],"ruleNotImplemented":false}]}""", acting);
        Assert.Equal("""{"contractVersion":2,"campaignId":"campaign-s3-nonlegacy-repeat","audience":"commonwealth","open":[]}""",
            Payload("commonwealth", []));
    }

    private const string CampaignId = "campaign-s3-nonlegacy-repeat";
    private static readonly string[] CycleControlElement = ["land.cycle-control"];
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    // The retained history of RetainedInitialTurnRepeatReplayTests, replayed to its Cycle Control head.
    private static ExerciseSession CycleControlHead()
    {
        var setup = CampaignSetupSnapshotV6.FromDefinition(Cna1979BreakdownSetupCatalog.Definitions.Single(
            value => value.SetupId == "rules-lab.breakdown.reaction.combat-double-fresh.v1"));
        var started = CampaignHostAdapter.Create(new CampaignCreationRequest(1, CampaignId, Cna1979Ruleset.Manifest.Hash, 66,
            setup.SetupId, setup.SetupHash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId));
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Campaigns", "Fixtures",
            "retained-initial-turn-repeat-stage2-seed66.json.gz"));
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var json = JsonDocument.Parse(gzip);
        var steps = json.RootElement.GetProperty("rows").Deserialize<string?[][]>()!.Select(row => new CampaignHostAcceptedStep(
            Convert.FromBase64String(row[2]!), [Convert.FromBase64String(row[3]!)], Convert.FromBase64String(row[4]!),
            Convert.FromBase64String(row[5]!), row[0]!, row[1])).ToArray();
        var timing = new CampaignDecisionTimingConfigurationV1("rules-lab.campaign-timing.1", Cna1979Ruleset.Manifest.Hash,
            setup.Content.Pack.Hash,
            [new("custody", 30_000, "leave-unguarded"), new("cycle-control", 30_000, "finish-phase"),
                new("force-assignment", 30_000, "cancel-incomplete-voluntary-round"),
                new("rba", 30_000, "cancel-without-decline"), new("reserve-release", 30_000, "convert-unresolved-i-retain-ii"),
                new("retreat", 30_000, "refuse-retreat"), new("selection", 30_000, "no-selection")]);
        var imported = CampaignHostAdapter.ImportResumed(started.Session!, steps[..^1], timing: timing);
        Assert.True(imported.IsVerified, imported.RejectionReason.ToString());
        return imported.Session!;
    }
}
