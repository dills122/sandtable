using Cna.Core.Rules;

namespace Cna.Core.Content;

/// <summary>Validation-local index of unsupported locations for each exact mobility ID.</summary>
internal sealed class ContentTerrainMobilityIndex(IReadOnlyList<ContentHex> locations)
{
    private readonly string[] terrainIds = locations.Select(location => location.TerrainId)
        .Distinct(StringComparer.Ordinal).ToArray();
    private readonly Dictionary<string, IReadOnlyList<ContentHex>> unsupportedByMobility = new(StringComparer.Ordinal);

    public IReadOnlyList<ContentHex> UnsupportedLocations(string mobilityId)
    {
        if (unsupportedByMobility.TryGetValue(mobilityId, out var cached)) return cached;
        var unsupportedTerrains = terrainIds.Where(terrain =>
            !Cna1979Movement.LookupTerrain(terrain, mobilityId).IsSupported).ToHashSet(StringComparer.Ordinal);
        // Preserve location order, including duplicates in rejected definitions. The caller still
        // emits its original per-element diagnostics and the result still sorts/deduplicates them.
        IReadOnlyList<ContentHex> result = unsupportedTerrains.Count == 0 ? [] : locations
            .Where(location => unsupportedTerrains.Contains(location.TerrainId)).ToArray();
        unsupportedByMobility.Add(mobilityId, result);
        return result;
    }
}
