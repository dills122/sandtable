using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Content;

public sealed class RaceToTheWellsSetupTests
{
    [Fact]
    public void ContactLabUsesSameBoardWithDistinctPinnedIdentity()
    {
        Assert.True(Cna1979BreakdownSetupCatalog.TryGet("tp.race-to-the-wells.contact-lab.v1", out var setup));
        var original = Cna1979SyntheticContentCatalog.RaceToTheWellsArtifactV6;
        var artifact = Assert.IsType<ContentPackV6Artifact>(Cna1979SyntheticContentCatalog.ResolveV6(
            setup.Content.Pack.PackId, setup.Content.Pack.Hash).Artifact);
        Assert.NotEqual(original.Identity, artifact.Identity);
        Assert.Equal("sha256:634e276e7671f40ecd4e49bc306ab99bbc53b02df5f5a738a2c5ae1a88c36960", artifact.Identity.Hash);
        Assert.Equal("sha256:9957cbe804082fe1286c62febe53f95ae08d803238a9d29ec9540b7753b2961d", setup.Hash);
        Assert.Equivalent(original.Definition.LegacyDefinition.Locations, artifact.Definition.LegacyDefinition.Locations, strict: true);
        Assert.Equivalent(original.Definition.LegacyDefinition.Edges, artifact.Definition.LegacyDefinition.Edges, strict: true);
        Assert.Equivalent(original.Definition.LegacyDefinition.Elements, artifact.Definition.LegacyDefinition.Elements, strict: true);
        var placements = Assert.Single(artifact.Definition.LegacyDefinition.Scenarios).InitialPlacements;
        Assert.Equal(28, placements.Count);
        Assert.Equal(28, placements.Select(value => value.LocationId).Distinct().Count());
        var originalPlacements = Assert.Single(original.Definition.LegacyDefinition.Scenarios).InitialPlacements;
        Assert.Equal(6, originalPlacements.Zip(placements).Count(pair => pair.First.LocationId != pair.Second.LocationId));
        Assert.Equal(originalPlacements.Select(value => value.ElementId), placements.Select(value => value.ElementId));
        Assert.Equal(artifact.GetCanonicalBytes(), ContentPackV6Serializer.SerializeCanonical(artifact.Definition));
        Assert.True(Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(setup.Snapshot));
        Assert.Equal("sha256:6db7c0fa6c5b685b05ce7e6486d39afdecf9674d8f2c13dbc9aaf30c3df39918", Assert.IsType<ContentCombatSourceV1>(ContentCombatSourceV1.Resolve(artifact)).Hash);
        Assert.Equal("sha256:b61c5e8d9d3e6934f507dcc8ef48e57173c209133769e73cc90d4ab134e7da3c", Assert.IsType<ContentCombatRetreatSourceV1>(ContentCombatRetreatSourceV1.Resolve(artifact)).Hash);
        Assert.Equal(setup.Snapshot, CampaignSetupV6Codec.Deserialize(CampaignSetupV6Codec.Serialize(setup.Snapshot)));
        var request = new CampaignCreationRequest(1, "contact-lab", Cna1979Ruleset.Manifest.Hash,
            12345, setup.SetupId, setup.Hash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId);
        Assert.True(CampaignCreationExecution.Execute(request).IsCreated);
    }

    [Fact]
    public void SetupUsesFrozenContentAndTurnBoundaryPolicies()
    {
        var setup = Assert.Single(Cna1979BreakdownSetupCatalog.Definitions,
            definition => definition.SetupId == "tp.race-to-the-wells.v1");
        Assert.Equal("Race to the Wells", setup.DisplayName);
        Assert.IsType<ContestedInitiative>(setup.InitialInitiative);
        Assert.Equal(Cna1979SetupCatalog.WeatherPolicy, setup.Weather);
        Assert.True(Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(setup.Snapshot));
        var artifact = Assert.IsType<ContentPackV6Artifact>(Cna1979SyntheticContentCatalog.ResolveV6(
            setup.Content.Pack.PackId, setup.Content.Pack.Hash).Artifact);
        Assert.Equal("sha256:c302d76fe7c024e9fe3c8b8bbf3c42fbf415a941af4df929b6f75cc392c3800e", artifact.Identity.Hash);
        Assert.Equal(artifact.Identity, setup.Content.Pack);
        Assert.Equal(new ContentScenarioBoundary(3, 3), Assert.Single(artifact.Definition.LegacyDefinition.Scenarios).End);
        Assert.Equal(setup.Snapshot, CampaignSetupV6Codec.Deserialize(CampaignSetupV6Codec.Serialize(setup.Snapshot)));
        var combat = Assert.IsType<ContentCombatSourceV1>(ContentCombatSourceV1.Resolve(artifact));
        var retreat = Assert.IsType<ContentCombatRetreatSourceV1>(ContentCombatRetreatSourceV1.Resolve(artifact));
        Assert.Equal(artifact.Identity.Hash, combat.ContentHash);
        Assert.Equal(artifact.Identity.Hash, retreat.ContentHash);
        Assert.Equal("c06-r01", retreat.Anchor("axis"));
        Assert.Equal("c06-r15", retreat.Anchor("commonwealth"));
        Assert.All(artifact.Definition.LegacyDefinition.Elements, element =>
        {
            Assert.Equal(0, combat.BasicMorale(element.ParentFormationId));
            Assert.Equal(10, combat.InitialAmmunition(element.ElementId));
        });
        Assert.All(artifact.Definition.ElementCombatFacts, element =>
        {
            var component = Assert.Single(element.Components);
            Assert.Equal(component.DefensiveCloseAssaultRating, combat.OffensiveRating(component.ComponentId));
        });
        Assert.Equal("sha256:d61102e6537885077a8a6a6914a2f08af13cec4b2b0b5ef69e5f68149834f518", setup.Hash);
        Assert.Equal("sha256:e637cf77781601d8736a963e3c72ba0e0488ce064d7924d979b5fa33080455f6", combat.Hash);
        Assert.Equal("sha256:03bb157b3a24d95ae5b3f1123c2620090be0409dfddc661999d72a2c2cbf15f7", retreat.Hash);
    }

    [Fact]
    public void CreationUsesTheExactRegisteredIdentity()
    {
        Assert.True(Cna1979BreakdownSetupCatalog.TryGet("tp.race-to-the-wells.v1", out var setup));
        var request = new CampaignCreationRequest(1, "campaign-race-to-the-wells", Cna1979Ruleset.Manifest.Hash,
            12345, setup.SetupId, setup.Hash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId);
        var created = CampaignCreationExecution.Execute(request);
        Assert.True(created.IsCreated, created.RejectionReason.ToString());
        Assert.NotNull(created.Context);
        Assert.Equal(setup.Content.Pack, created.Context.ArtifactV6!.Identity);
        Assert.Equal(28, created.CurrentSnapshot!.World.Elements.Count);
    }
}
