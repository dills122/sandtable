using System.Security.Cryptography;
using System.Text;
using Cna.Core.Content;

namespace Cna.Core.Tests.Content;

public sealed class RaceToTheWellsContentTests
{
    [Fact]
    public void ScenarioPackIsValidCanonicalAndResolvedByPinnedIdentity()
    {
        const string packId = "rules-lab.content.race-to-the-wells.v1";
        const string hash = "sha256:c302d76fe7c024e9fe3c8b8bbf3c42fbf415a941af4df929b6f75cc392c3800e";
        var artifact = Cna1979SyntheticContentCatalog.ResolveV6(packId, hash).Artifact;
        Assert.NotNull(artifact);
        Assert.Equal(hash, artifact.Identity.Hash);
        Assert.True(ContentPackV6Validator.Validate(artifact.Definition).IsValid);
        Assert.Equal(artifact.GetCanonicalBytes(), ContentPackV6Serializer.SerializeCanonical(artifact.Definition));
        Assert.Equal(ContentCatalogRejectionReason.HashMismatch,
            Cna1979SyntheticContentCatalog.ResolveV6(packId, Cna1979SyntheticContentCatalog.ArtifactV6.Identity.Hash).RejectionReason);
        var definition = artifact.Definition.LegacyDefinition;
        Assert.Equal(180, definition.Locations.Count);
        Assert.Equal(487, definition.Edges.Count);
        Assert.Equal(84, definition.Locations.Count(location => location.TerrainId == "land.terrain.clear"));
        Assert.Equal(28, definition.Elements.Count);
        Assert.Equal(14, definition.Elements.Count(element => element.SideId == "axis"));
        Assert.Equal(14, definition.Elements.Count(element => element.SideId == "commonwealth"));
        Assert.All(definition.Elements, element =>
        {
            Assert.Equal("land.mobility.non-motorized", element.MobilityId);
            Assert.Equal(3, element.BaseCapabilityPointAllowance);
            Assert.Null(element.BreakdownVehicleCohort);
        });
        var scenario = Assert.Single(definition.Scenarios);
        Assert.Equal(1, scenario.Start.GameTurn);
        Assert.Equal(3, scenario.End.GameTurn);
        Assert.Equal(3, scenario.End.OperationStage);
        Assert.Equal(28, scenario.InitialPlacements.Select(placement => placement.LocationId).Distinct().Count());
        Assert.Equal(8, artifact.Definition.ElementCombatFacts.Count(fact => Assert.Single(fact.Components).DefensiveCloseAssaultRating == 2));
    }

    [Fact]
    public void ExistingV6ContentIdentitiesAndCanonicalBytesRemainFrozen()
    {
        var artifacts = new[] { Cna1979BreakdownContentCatalog.Artifact, Cna1979BreakdownContentCatalog.ReactionArtifact }
            .Concat(Cna1979BreakdownContentCatalog.RunnerArtifacts)
            .Concat(Cna1979BreakdownContentCatalog.TurnBoundaryArtifacts)
            .ToArray();
        Assert.Equal(20, artifacts.Length);
        var identities = artifacts.Select(artifact =>
        {
            var identity = artifact.Identity;
            var hash = $"sha256:{Convert.ToHexStringLower(SHA256.HashData(artifact.GetCanonicalBytes()))}";
            Assert.Equal(identity.Hash, hash);
            Assert.Same(artifact, Cna1979SyntheticContentCatalog.ResolveV6(identity.PackId, hash).Artifact);
            return $"{identity.PackId} {hash}";
        }).Order(StringComparer.Ordinal);
        // Hash of sorted pack-id and canonical-byte SHA256 rows from the pre-scenario catalog.
        Assert.Equal("1341b7b0f232fa4313197a7722be8c1608837aa2bcbb8c708ed8965209fc5b1b",
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', identities)))));
    }
}
