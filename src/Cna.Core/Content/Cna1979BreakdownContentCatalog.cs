namespace Cna.Core.Content;

internal static class Cna1979BreakdownContentCatalog
{
    public static ContentPackV6Artifact Artifact { get; } = CreateArtifact("rules-lab.content.breakdown-truck.v1.json");

    public static ContentPackV6Artifact ReactionArtifact { get; } = CreateArtifact("rules-lab.content.breakdown-reaction.v1.json");

    public static IReadOnlyList<ContentPackV6Artifact> RunnerArtifacts { get; } = Array.AsReadOnly(
        new[] { "reaction.adjacent", "reaction.combat-infantry", "reaction.combat-assault", "reaction.combat-double", "reaction.combat-double-fresh", "reaction.combat-triple", "reaction.low-defense", "reaction.headquarters", "reaction.noncombat",
            "reaction.recurrence", "reaction.last-cp", "reaction.truck-mover", "truck-cost", "truck-one-point", "battalion-matrix" }
            .Select(variant => CreateArtifact($"rules-lab.content.breakdown-{variant}.v1.json")).ToArray());

    internal static IReadOnlyList<ContentPackV6Artifact> TurnBoundaryArtifacts { get; } = Array.AsReadOnly(
        new[] { "gt1", "gt12", "combat.gt1" }.Select(variant => CreateArtifact($"rules-lab.content.breakdown-turn-boundary.{variant}.v1.json")).ToArray());

    internal const string RaceToTheWellsPackId = "rules-lab.content.race-to-the-wells.v1";

    private static readonly Lazy<ContentPackV6Artifact> RaceToTheWells = new(() => CreateArtifact($"{RaceToTheWellsPackId}.json"));

    internal static ContentPackV6Artifact RaceToTheWellsArtifact => RaceToTheWells.Value;

    internal const string RaceToTheWellsContactLabPackId = "rules-lab.content.race-to-the-wells.contact-lab.v1";

    private static readonly Lazy<ContentPackV6Artifact> RaceToTheWellsContactLab = new(() => CreateArtifact($"{RaceToTheWellsContactLabPackId}.json"));

    internal static ContentPackV6Artifact RaceToTheWellsContactLabArtifact => RaceToTheWellsContactLab.Value;

    internal const string RaceToTheWellsV2PackId = "rules-lab.content.race-to-the-wells.v2";

    private static readonly Lazy<ContentPackV6Artifact> RaceToTheWellsV2 = new(() => CreateArtifact($"{RaceToTheWellsV2PackId}.json"));

    internal static ContentPackV6Artifact RaceToTheWellsV2Artifact => RaceToTheWellsV2.Value;

    private static ContentPackV6Artifact CreateArtifact(string resourceName)
    {
        using var source = typeof(Cna1979BreakdownContentCatalog).Assembly.GetManifestResourceStream(
            $"Cna.Core.Content.Fixtures.{resourceName}")
            ?? throw new InvalidOperationException("Certified Breakdown content resource is missing.");
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        var parsed = ContentPackV6Serializer.Deserialize(buffer.ToArray());
        if (!parsed.IsSuccess)
            throw new InvalidOperationException($"Certified Breakdown content is invalid: {parsed.ErrorCode}: {parsed.Message}");
        return ContentPackV6Artifact.Create(parsed.Definition!);
    }
}
