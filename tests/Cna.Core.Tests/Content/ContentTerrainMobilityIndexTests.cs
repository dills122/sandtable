using Cna.Core.Content;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Content;

public sealed class ContentTerrainMobilityIndexTests
{
    [Fact]
    public void RepeatedSupportedTerrainAndMobilityDoNotAllocatePerPair()
    {
        var seed = ContentTestData.CreateMinimalPack();
        var pack = ContentTestData.Copy(seed,
            locations: Enumerable.Range(0, 1000).Select(index => new ContentHex(
                $"hex-{index:D4}", index % 2 == 0 ? "land.terrain.clear" : "land.terrain.desert",
                null, seed.Locations[0].Origin)),
            elements: Enumerable.Range(0, 100).Select(index => Element(seed, index,
                Cna1979Movement.NonMotorizedMobilityId)));
        Assert.True(Cna1979ContentCompatibilityValidator.Validate(pack).IsValid);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = Cna1979ContentCompatibilityValidator.Validate(pack);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(result.IsValid);
        // Orders of magnitude above the indexed path, well below 100,000 repeated rule lookups.
        Assert.True(allocated < 2_000_000, $"Validation allocated {allocated:N0} bytes.");
    }

    [Fact]
    public void UnsupportedTerrainPreservesEveryPerElementDiagnosticAndOrdering()
    {
        var seed = ContentTestData.CreateMinimalPack();
        var pack = ContentTestData.Copy(seed,
            locations: new[] { new ContentHex("bad-a", "land.terrain.unsupported", null, seed.Locations[0].Origin),
                new ContentHex("bad-b", "land.terrain.unsupported", null, seed.Locations[0].Origin) },
            elements: new[] { Element(seed, 0, Cna1979Movement.NonMotorizedMobilityId),
                Element(seed, 1, Cna1979Movement.NonMotorizedMobilityId),
                Element(seed, 2, Cna1979Movement.MotorizedMobilityId) });
        var expected = pack.Locations.SelectMany(location => pack.Elements.Select(element =>
            new ContentValidationIssue("content.terrain-mobility-unsupported", $"/locations/{location.LocationId}",
                $"Terrain '{location.TerrainId}' has no Movement rule for element '{element.ElementId}' mobility '{element.MobilityId}'.")))
            .OrderBy(value => value.Path, StringComparer.Ordinal).ThenBy(value => value.Message, StringComparer.Ordinal).ToArray();
        var actual = Cna1979ContentCompatibilityValidator.Validate(pack).Issues
            .Where(issue => issue.Code == "content.terrain-mobility-unsupported").ToArray();
        Assert.Equal(expected, actual);
    }

    private static ContentCombatElement Element(ContentPackDefinition seed, int index, string mobility) =>
        new($"element-{index:D4}", "axis", seed.Formations[0].FormationId,
            "land.organization.battalion", mobility, 8, ContentPlacementMode.Independent, seed.Elements[0].Origin);
}
