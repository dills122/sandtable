using Cna.Core.Content;

namespace Cna.Core.Tests.Content;

public sealed class ContentValidationCacheTests
{
    [Fact]
    public void RepeatedValidationOfSameImmutableDefinitionReusesIdenticalResult()
    {
        var bytes = BreakdownContentFixture.Bytes();
        var definition = ContentPackV6Serializer.Deserialize(bytes).Definition!;
        var validation = ContentPackV6Validator.Validate(definition);
        Assert.True(validation.IsValid);
        Assert.Same(validation, ContentPackV6Validator.Validate(definition));
        Assert.Equal(bytes, ContentPackV6Artifact.Create(definition).GetCanonicalBytes());
    }

    [Fact]
    public async Task ConcurrentFirstValidationOfOneDefinitionPublishesOneResult()
    {
        var original = ContentPackV6Serializer.Deserialize(BreakdownContentFixture.Bytes()).Definition!;
        var fresh = new ContentPackV6Definition(original.LegacyDefinition,
            original.ElementCombatFacts, original.InitialPlacementCombatFacts, original.CapabilityProfileId);
        var validations = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() =>
            ContentPackV6Validator.Validate(fresh))));
        Assert.All(validations, result => Assert.Same(validations[0], result));
        Assert.True(validations[0].IsValid);
    }

    [Fact]
    public void DifferentDefinitionWithSamePackIdCannotReuseSuccessfulValidation()
    {
        var bytes = BreakdownContentFixture.Bytes();
        var definition = ContentPackV6Serializer.Deserialize(bytes).Definition!;
        Assert.True(ContentPackV6Validator.Validate(definition).IsValid);
        var changed = new ContentPackV6Definition(definition.LegacyDefinition,
            definition.ElementCombatFacts, definition.InitialPlacementCombatFacts, "unsupported.profile");
        Assert.Equal(definition.PackId, changed.PackId);
        var invalid = ContentPackV6Validator.Validate(changed);
        Assert.False(invalid.IsValid);
        Assert.Contains(invalid.Issues, issue => issue.Path == "/capabilityProfileId");
        Assert.Equal(invalid.Issues, ContentPackV6Validator.Validate(changed).Issues);
        Assert.Throws<InvalidContentPackException>(() => ContentPackV6Artifact.Create(changed));
    }
}
