using Cna.Core.Campaigns;
using Cna.Core.Rules;

namespace Cna.OrleansHost.Embedded;

internal sealed record EmbeddedDemoFixture(CampaignCreationRequest Campaign, string SaveFolder)
{
    private const string CampaignId = "technical-preview";
    internal const int BudgetMs = 3_600_000;

    internal static EmbeddedDemoFixture Select(string? scenario) => scenario switch
    {
        null or "wells-v2" => new(new CampaignCreationRequest(1, CampaignId, Cna1979Ruleset.Manifest.Hash, 100,
            "tp.race-to-the-wells.v2", "sha256:57ca00e4c329fcea5ed1c5efdb1073d2847eb01adbe2f5ee7c30f00dd035dc8e",
            "rules-lab.content.race-to-the-wells.v2", "sha256:d8acd7cc8f5ea1dcacdc3166a8caf1981b79ce40e23acba5f8b47df7a886e360",
            "race-to-the-wells-v2"), "Race to the Wells v2"),
        "combat-gt1" => new(Request(CampaignId), "Technical Preview"),
        _ => throw new InvalidOperationException("SANDTABLE_PREVIEW_SCENARIO must be wells-v2 or combat-gt1."),
    };

    internal static CampaignCreationRequest Request(string id) =>
        new(1, id, Cna1979Ruleset.Manifest.Hash, 12345, "rules-lab.breakdown.turn-boundary.combat.gt1.v1",
            "sha256:f5e5b4a48ca9da4f7bbfa48e56183a9ca3f22b1acb735a8500a78a0b241083d4",
            "rules-lab.content.breakdown-turn-boundary.combat.gt1.v1",
            "sha256:37724a4ae5e69acdd71e30e458029a9d74bb93df90caca7d922c259014cdde04",
            "breakdown-turn-boundary-combat-gt1");

    internal static CampaignDecisionTimingConfigurationV1 Timing(CampaignCreationRequest request) =>
        new("rules-lab.campaign-timing.1", request.RulesetHash,
            request.ContentHash, [new("custody", BudgetMs, "leave-unguarded"),
                new("cycle-control", BudgetMs, "finish-phase"),
                new("force-assignment", BudgetMs, "cancel-incomplete-voluntary-round"),
                new("rba", BudgetMs, "cancel-without-decline"),
                new("reserve-release", BudgetMs, "convert-unresolved-i-retain-ii"),
                new("retreat", BudgetMs, "refuse-retreat"), new("selection", BudgetMs, "no-selection")]);
}
