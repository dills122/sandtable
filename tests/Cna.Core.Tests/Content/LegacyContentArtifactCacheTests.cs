using Cna.Core.Content;

namespace Cna.Core.Tests.Content;

public sealed class LegacyContentArtifactCacheTests
{
    [Fact]
    public void RepeatedCreateReusesImmutableCanonicalArtifactAndDefendsByteArray()
    {
        var definition = ContentTestData.CreateMinimalPack();
        var expected = ContentPackSerializer.SerializeCanonical(definition);
        var artifact = ContentPackArtifact.Create(definition);
        var copy = artifact.GetCanonicalBytes();
        copy[0] ^= 0xff;
        Assert.Same(artifact, ContentPackArtifact.Create(definition));
        Assert.Equal(expected, artifact.GetCanonicalBytes());
        Assert.Equal(expected, ContentPackArtifact.Create(definition).GetCanonicalBytes());
    }

    [Fact]
    public async Task ConcurrentFirstCreatePublishesOneCanonicalArtifact()
    {
        var definition = ContentTestData.CreateMinimalPack();
        var artifacts = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() =>
            ContentPackArtifact.Create(definition))));
        Assert.All(artifacts, artifact => Assert.Same(artifacts[0], artifact));
        Assert.Equal(ContentPackSerializer.SerializeCanonical(definition), artifacts[0].GetCanonicalBytes());
    }

    [Fact]
    public void DifferentContentWithSamePackIdNeverReusesCanonicalArtifact()
    {
        var definition = ContentTestData.CreateMinimalPack();
        var changed = ContentTestData.Copy(definition, locations: definition.Locations.Select(location =>
            location.LocationId == "east" ? new ContentHex(location.LocationId, "land.terrain.desert",
                location.SourceCoordinate, location.Origin) : location));
        Assert.Equal(definition.PackId, changed.PackId);
        var baseline = ContentPackArtifact.Create(definition);
        var mutated = ContentPackArtifact.Create(changed);
        Assert.NotEqual(baseline.Identity.Hash, mutated.Identity.Hash);
        Assert.Equal(ContentPackSerializer.SerializeCanonical(changed), mutated.GetCanonicalBytes());
        Assert.Same(baseline, ContentPackArtifact.Create(definition));
    }
}
