using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cna.Core.Hosting;

namespace Cna.OrleansHost.Api;

internal static partial class CampaignDurableOutwardApi
{
    private static void MapObservation(RouteGroupBuilder api) =>
        api.MapPost("/{campaignId}/observation", async (HttpContext context,
            CampaignDurableAuthorityJournalStore journal, string campaignId) =>
            await Execute(context, async () =>
            {
                using var document = await ReadBody(context);
                var root = document.RootElement;
                RequireShape(root, "contractVersion", "credential");
                RequireVersion(root);
                var credential = Credential(root.GetProperty("credential"), campaignId);
                var (audience, view, deadline) = await journal.QueryObservationAsync(credential,
                    context.RequestAborted);
                // Hash the entire published cut (including audience and deadline), not
                // the private authority version, which changes for hidden-only events.
                var side = Side(audience);
                var scenario = view.Scenario;
                var layout = scenario?.Layout;
                var payload = new CampaignObservationResponse(2, campaignId, side, view.Position,
                    deadline, view.WorldAvailable, view.VisibleLocations, view.VisibleEdges,
                    [.. view.OwnElements.Select(element => new OwnElement(element.ElementId, element.ParentFormationId,
                        element.CurrentLocationId, element.DisplayLabel)
                    {
                        Strength = scenario is not null && scenario.OwnStrength.TryGetValue(element.ElementId, out var strength)
                            ? strength : null,
                    })],
                    view.ApparentContacts, null)
                {
                    Terminal = view.Terminal,
                    LayoutVersion = layout is null ? null : 1,
                    LayoutHash = layout?.LayoutHash,
                    Layout = layout is null ? null : new(1, campaignId, side, null, layout.LayoutHash,
                        layout.GridOrientation, layout.Hexes, layout.Hexsides, layout.Markers),
                    Tally = layout is null || scenario?.Tally is not { } tally ? null
                        : new(1, campaignId, side, null, tally.Wells, tally.Current, tally.History, tally.EndSummary),
                    TurnCard = layout is null || scenario?.TurnCard is not { } card ? null
                        : new(1, campaignId, side, null, card.Turn, card.TotalTurns, card.Initiative, card.Weather),
                };
                // The nested envelopes repeat the revision, so the preimage carries them with a null
                // revision. The revision still covers every published scenario fact.
                var revision = Convert.ToHexStringLower(SHA256.HashData(
                    JsonSerializer.SerializeToUtf8Bytes(payload)));
                return Results.Json(payload with
                {
                    ObservationRevision = revision,
                    Layout = payload.Layout is null ? null : payload.Layout with { ObservationRevision = revision },
                    Tally = payload.Tally is null ? null : payload.Tally with { ObservationRevision = revision },
                    TurnCard = payload.TurnCard is null ? null : payload.TurnCard with { ObservationRevision = revision },
                });
            }));

    private sealed record CampaignObservationResponse(int ContractVersion, string CampaignId, string Audience,
        CampaignHostObservationPosition? Position, long? Deadline, bool WorldAvailable,
        IReadOnlyList<CampaignHostObservationLocation> VisibleLocations,
        IReadOnlyList<CampaignHostObservationEdge> VisibleEdges,
        IReadOnlyList<OwnElement> OwnElements,
        IReadOnlyList<CampaignHostObservationContact> ApparentContacts, string? ObservationRevision)
    {
        // Omitted until the game is over, so every earlier observation keeps its bytes and revision.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public CampaignHostTerminal? Terminal { get; init; }

        // Race to the Wells v2 only (#748). Each is omitted when null, so every other campaign's
        // observation keeps its bytes and revision.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? LayoutVersion { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? LayoutHash { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public LayoutEnvelope? Layout { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TallyEnvelope? Tally { get; init; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public TurnCardEnvelope? TurnCard { get; init; }
    }

    // Same four properties, in the same order, as the Core element row. Strength is the owner's
    // own current TOE strength and is omitted when the Host does not publish it.
    private sealed record OwnElement(string ElementId, string ParentFormationId, string CurrentLocationId,
        string DisplayLabel)
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public long? Strength { get; init; }
    }

    // Each envelope names the exact observation it belongs to.
    private sealed record LayoutEnvelope(int Version, string CampaignId, string Audience, string? ObservationRevision,
        string LayoutHash, string GridOrientation, IReadOnlyList<CampaignHostLayoutHex> Hexes,
        IReadOnlyList<CampaignHostLayoutHexside> Hexsides, IReadOnlyList<CampaignHostLayoutMarker> Markers);

    private sealed record TallyEnvelope(int Version, string CampaignId, string Audience, string? ObservationRevision,
        IReadOnlyList<CampaignHostWell> Wells, CampaignHostTallyRow Current,
        IReadOnlyList<CampaignHostTallyRow> History, string? EndSummary);

    private sealed record TurnCardEnvelope(int Version, string CampaignId, string Audience, string? ObservationRevision,
        int Turn, int TotalTurns, string Initiative, string Weather);
}
