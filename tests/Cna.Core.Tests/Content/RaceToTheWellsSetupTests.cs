using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Content;

public sealed class RaceToTheWellsSetupTests
{
    [Fact]
    public void V2UsesSeparatePinnedContentAndCertifiedRoleFacts()
    {
        Assert.True(Cna1979BreakdownSetupCatalog.TryGet("tp.race-to-the-wells.v2", out var setup));
        var artifact = Assert.IsType<ContentPackV6Artifact>(Cna1979SyntheticContentCatalog.ResolveV6(
            setup.Content.Pack.PackId, setup.Content.Pack.Hash).Artifact);
        Assert.Equal("rules-lab.content.race-to-the-wells.v2", artifact.Identity.PackId);
        Assert.Equal("sha256:57ca00e4c329fcea5ed1c5efdb1073d2847eb01adbe2f5ee7c30f00dd035dc8e", setup.Hash);
        Assert.Equal("sha256:d8acd7cc8f5ea1dcacdc3166a8caf1981b79ce40e23acba5f8b47df7a886e360", artifact.Identity.Hash);
        Assert.Equal(ContentCatalogRejectionReason.HashMismatch, Cna1979SyntheticContentCatalog.ResolveV6(
            artifact.Identity.PackId, Cna1979SyntheticContentCatalog.RaceToTheWellsArtifactV6.Identity.Hash).RejectionReason);
        Assert.Equal(artifact.GetCanonicalBytes(), ContentPackV6Serializer.SerializeCanonical(artifact.Definition));
        Assert.True(Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(setup.Snapshot));
        Assert.Equal(setup.Snapshot, CampaignSetupV6Codec.Deserialize(CampaignSetupV6Codec.Serialize(setup.Snapshot)));
        var source = Assert.IsType<ContentCombatSourceV1>(ContentCombatSourceV1.Resolve(artifact));
        Assert.Equal("sha256:2bcbcf17af2e4ebded35136ca32f49e07a8d3aa370c3fa617cd9f233e7e8e741", source.Hash);
        Assert.Equal("sha256:146de56d382f61ef95734b440319d757501afdad873058627c9a192dd5334e63", Assert.IsType<ContentCombatRetreatSourceV1>(ContentCombatRetreatSourceV1.Resolve(artifact)).Hash);
        var costs = Cna1979CombatAdjudication.Definition.Costs;
        var scenario = Assert.Single(artifact.Definition.LegacyDefinition.Scenarios);
        Assert.Equal(new ContentScenarioBoundary(3, 3), scenario.End);
        Assert.Equal(28, scenario.InitialPlacements.Select(placement => placement.LocationId).Distinct().Count());
        Assert.Equal(28, artifact.Definition.LegacyDefinition.Elements.Count);
        Assert.Equal(14, artifact.Definition.LegacyDefinition.Elements.Count(element => element.SideId == "axis"));
        Assert.Equal(14, artifact.Definition.LegacyDefinition.Elements.Count(element => element.SideId == "commonwealth"));
        Assert.All(artifact.Definition.LegacyDefinition.Elements, element =>
        {
            Assert.Equal(costs.BaseCapabilityPointAllowance, element.BaseCapabilityPointAllowance);
            Assert.Equal(costs.BasicMoralePerRole, source.BasicMorale(element.ParentFormationId));
            Assert.Equal("land.mobility.non-motorized", element.MobilityId);
            var component = Assert.Single(artifact.Definition.ElementCombatFacts.Single(fact => fact.ElementId == element.ElementId).Components);
            Assert.Equal(Cna1979Combat.InfantryComponentClassId, component.ComponentClassId);
            Assert.Equal(costs.CommittedToePerRole, component.MaximumToe);
            Assert.Equal(costs.RatingPerRole, component.DefensiveCloseAssaultRating);
            Assert.Equal(costs.RatingPerRole, source.OffensiveRating(component.ComponentId));
            Assert.Equal(costs.CommittedToePerRole * costs.AmmunitionPointsPerToe, source.InitialAmmunition(element.ElementId));
        });
        var request = new CampaignCreationRequest(1, "wells-v2", Cna1979Ruleset.Manifest.Hash,
            12345, setup.SetupId, setup.Hash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId);
        var created = CampaignCreationExecution.Execute(request);
        Assert.True(created.IsCreated);
        Assert.All(created.CurrentSnapshot!.World.Elements, element =>
            Assert.Equal(costs.CommittedToePerRole, Assert.Single(element.Components).CurrentToe));
    }

    [Fact]
    public void ContactLabUsesSameBoardWithDistinctPinnedIdentity()
    {
        Assert.True(Cna1979BreakdownSetupCatalog.TryGet("tp.race-to-the-wells.contact-lab.v1", out var setup));
        var original = Cna1979SyntheticContentCatalog.RaceToTheWellsArtifactV6;
        var artifact = Assert.IsType<ContentPackV6Artifact>(Cna1979SyntheticContentCatalog.ResolveV6(
            setup.Content.Pack.PackId, setup.Content.Pack.Hash).Artifact);
        Assert.NotEqual(original.Identity, artifact.Identity);
        Assert.Equal("sha256:b0fa34eed06568260c862e4f4bc7b147e07f0c5f3e5f675d98e478709517cb56", artifact.Identity.Hash);
        Assert.Equal("sha256:45949317b83635769298a708370530a085c0aba56628cb7fa0de8b79cab65e17", setup.Hash);
        Assert.Equivalent(original.Definition.LegacyDefinition.Locations, artifact.Definition.LegacyDefinition.Locations, strict: true);
        Assert.Equivalent(original.Definition.LegacyDefinition.Edges, artifact.Definition.LegacyDefinition.Edges, strict: true);
        var placements = Assert.Single(artifact.Definition.LegacyDefinition.Scenarios).InitialPlacements;
        Assert.Equal(28, placements.Count);
        Assert.Equal(28, placements.Select(value => value.LocationId).Distinct().Count());
        var originalPlacements = Assert.Single(original.Definition.LegacyDefinition.Scenarios).InitialPlacements;
        var moved = originalPlacements.Zip(placements).Where(pair => pair.First.LocationId != pair.Second.LocationId)
            .Select(pair => pair.Second.ElementId).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(6, moved.Count);
        var costs = Cna1979CombatAdjudication.Definition.Costs;
        var unchanged = original.Definition.LegacyDefinition.Elements.Where(element => !moved.Contains(element.ElementId));
        Assert.Equivalent(unchanged, artifact.Definition.LegacyDefinition.Elements.Where(element => !moved.Contains(element.ElementId)), strict: true);
        Assert.All(artifact.Definition.LegacyDefinition.Elements.Where(element => moved.Contains(element.ElementId)), element =>
        {
            Assert.Equal(costs.BaseCapabilityPointAllowance, element.BaseCapabilityPointAllowance);
            Assert.Equal(costs.RatingPerRole, Assert.Single(artifact.Definition.ElementCombatFacts.Single(fact => fact.ElementId == element.ElementId).Components).DefensiveCloseAssaultRating);
        });
        Assert.Equal(originalPlacements.Select(value => value.ElementId), placements.Select(value => value.ElementId));
        Assert.Equal(artifact.GetCanonicalBytes(), ContentPackV6Serializer.SerializeCanonical(artifact.Definition));
        Assert.True(Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(setup.Snapshot));
        Assert.Equal("sha256:05c69f9c519ed0a0a4521821eccb1fa2d470148d5c4d5bcd43a3ae9bab40017a", Assert.IsType<ContentCombatSourceV1>(ContentCombatSourceV1.Resolve(artifact)).Hash);
        Assert.Equal("sha256:5403b540ba231f28dfd1ed7a0d0aa0b569cfd20fbe7c27bd03098ec647767a11", Assert.IsType<ContentCombatRetreatSourceV1>(ContentCombatRetreatSourceV1.Resolve(artifact)).Hash);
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
