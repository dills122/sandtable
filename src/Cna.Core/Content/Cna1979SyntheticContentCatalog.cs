using Cna.Core.Rules;

namespace Cna.Core.Content;

public enum ContentCatalogRejectionReason
{
    None,
    UnknownPackId,
    HashMismatch,
}

public sealed class ContentCatalogResolution
{
    private ContentCatalogResolution(
        ContentPackArtifact? artifact,
        ContentCatalogRejectionReason rejectionReason)
    {
        Artifact = artifact;
        RejectionReason = rejectionReason;
    }

    public bool IsResolved => Artifact is not null;

    public ContentPackArtifact? Artifact { get; }

    public ContentCatalogRejectionReason RejectionReason { get; }

    public static ContentCatalogResolution Resolved(ContentPackArtifact artifact) =>
        new(artifact, ContentCatalogRejectionReason.None);

    public static ContentCatalogResolution Rejected(ContentCatalogRejectionReason reason)
    {
        if (reason == ContentCatalogRejectionReason.None)
        {
            throw new ArgumentOutOfRangeException(nameof(reason));
        }

        return new ContentCatalogResolution(null, reason);
    }
}

public sealed class ContentPackV5CatalogResolution
{
    private ContentPackV5CatalogResolution(
        ContentPackV5Artifact? artifact,
        ContentCatalogRejectionReason rejectionReason)
    {
        Artifact = artifact;
        RejectionReason = rejectionReason;
    }

    public bool IsResolved => Artifact is not null;

    public ContentPackV5Artifact? Artifact { get; }

    public ContentCatalogRejectionReason RejectionReason { get; }

    public static ContentPackV5CatalogResolution Resolved(ContentPackV5Artifact artifact) =>
        new(
            artifact ?? throw new ArgumentNullException(nameof(artifact)),
            ContentCatalogRejectionReason.None);

    public static ContentPackV5CatalogResolution Rejected(ContentCatalogRejectionReason reason)
    {
        if (reason == ContentCatalogRejectionReason.None)
        {
            throw new ArgumentOutOfRangeException(nameof(reason));
        }

        return new ContentPackV5CatalogResolution(null, reason);
    }
}

public static class Cna1979SyntheticContentCatalog
{
    public const string PackId = "rules-lab.content.movement-contact.v1";

    private const string SourceId = "sandtable-rules-lab";
    private const string LocatorRoot = "content.movement-contact.v1";

    public static ContentPackArtifact Artifact { get; } = CreateArtifact();

    public static ContentPackV5Artifact ArtifactV5 { get; } = CreateArtifactV5();

    public static ContentPackV6Artifact ArtifactV6 => Cna1979BreakdownContentCatalog.Artifact;

    public static ContentPackV6Artifact ArtifactBreakdownReactionV6 =>
        Cna1979BreakdownContentCatalog.ReactionArtifact;

    public static IReadOnlyList<ContentPackV6Artifact> BreakdownRunnerArtifactsV6 =>
        Cna1979BreakdownContentCatalog.RunnerArtifacts;

    public static ContentPackV6Artifact RaceToTheWellsArtifactV6 => Cna1979BreakdownContentCatalog.RaceToTheWellsArtifact;

    public static ContentPackV6CatalogResolution ResolveV6(string packId, string expectedHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedHash);
#if CAPACITY_PROBE
        foreach (var size in CapacityProbeCatalog.Sizes)
            if (packId == CapacityProbeCatalog.PackId(size))
            {
                var probe = CapacityProbeCatalog.Get(size);
                return expectedHash == probe.Identity.Hash
                    ? ContentPackV6CatalogResolution.Resolved(probe)
                    : ContentPackV6CatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
            }
#endif
        if (string.Equals(packId, Cna1979BreakdownContentCatalog.RaceToTheWellsPackId, StringComparison.Ordinal))
            return string.Equals(expectedHash, RaceToTheWellsArtifactV6.Identity.Hash, StringComparison.Ordinal)
                ? ContentPackV6CatalogResolution.Resolved(RaceToTheWellsArtifactV6)
                : ContentPackV6CatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
        if (string.Equals(packId, Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabPackId, StringComparison.Ordinal))
            return string.Equals(expectedHash, Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabArtifact.Identity.Hash, StringComparison.Ordinal)
                ? ContentPackV6CatalogResolution.Resolved(Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabArtifact)
                : ContentPackV6CatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
        if (string.Equals(packId, Cna1979BreakdownContentCatalog.RaceToTheWellsV2PackId, StringComparison.Ordinal))
            return string.Equals(expectedHash, Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact.Identity.Hash, StringComparison.Ordinal)
                ? ContentPackV6CatalogResolution.Resolved(Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact)
                : ContentPackV6CatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
        var artifact = string.Equals(packId, ArtifactV6.Identity.PackId, StringComparison.Ordinal)
            ? ArtifactV6
            : string.Equals(packId, ArtifactBreakdownReactionV6.Identity.PackId, StringComparison.Ordinal)
                ? ArtifactBreakdownReactionV6 : BreakdownRunnerArtifactsV6.Concat(Cna1979BreakdownContentCatalog.TurnBoundaryArtifacts).SingleOrDefault(value =>
                    string.Equals(value.Identity.PackId, packId, StringComparison.Ordinal));
        if (artifact is null)
            return ContentPackV6CatalogResolution.Rejected(ContentCatalogRejectionReason.UnknownPackId);
        return string.Equals(expectedHash, artifact.Identity.Hash, StringComparison.Ordinal)
            ? ContentPackV6CatalogResolution.Resolved(artifact)
            : ContentPackV6CatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
    }

    public static ContentPresentationCatalog Presentation { get; } = CreatePresentation();

    public static ContentCatalogResolution Resolve(string packId, string expectedHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedHash);

        var reaction = Cna1979ReactionContentCatalog.Artifacts.SingleOrDefault(value =>
            string.Equals(value.Identity.PackId, packId, StringComparison.Ordinal));
        if (reaction is not null)
        {
            var predecessor = ContentPackArtifact.Create(reaction.Definition.LegacyDefinition);
            return string.Equals(expectedHash, predecessor.Identity.Hash, StringComparison.Ordinal)
                ? ContentCatalogResolution.Resolved(predecessor)
                : ContentCatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
        }

        if (!string.Equals(packId, Artifact.Identity.PackId, StringComparison.Ordinal))
        {
            return ContentCatalogResolution.Rejected(
                ContentCatalogRejectionReason.UnknownPackId);
        }

        return string.Equals(expectedHash, Artifact.Identity.Hash, StringComparison.Ordinal)
            ? ContentCatalogResolution.Resolved(Artifact)
            : ContentCatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
    }

    public static ContentPackV5CatalogResolution ResolveV5(
        string packId,
        string expectedHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedHash);
        var reaction = Cna1979ReactionContentCatalog.Artifacts.SingleOrDefault(value =>
            string.Equals(value.Identity.PackId, packId, StringComparison.Ordinal));
        if (reaction is not null)
            return string.Equals(expectedHash, reaction.Identity.Hash, StringComparison.Ordinal)
                ? ContentPackV5CatalogResolution.Resolved(reaction)
                : ContentPackV5CatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
        if (!string.Equals(packId, ArtifactV5.Identity.PackId, StringComparison.Ordinal))
        {
            return ContentPackV5CatalogResolution.Rejected(
                ContentCatalogRejectionReason.UnknownPackId);
        }

        return string.Equals(expectedHash, ArtifactV5.Identity.Hash, StringComparison.Ordinal)
            ? ContentPackV5CatalogResolution.Resolved(ArtifactV5)
            : ContentPackV5CatalogResolution.Rejected(ContentCatalogRejectionReason.HashMismatch);
    }

    private static ContentPackV5Artifact CreateArtifactV5()
    {
        var elements = Artifact.Definition.Elements;
        var elementFacts = elements.Select(element => new ContentElementCombatFacts(
            element.ElementId,
            Cna1979Combat.CombatUnitClassificationId,
            [new ContentCombatComponent(
                $"{element.ElementId}.toe.infantry",
                Cna1979Combat.InfantryComponentClassId,
                5,
                1,
                Origin($"combat-component.{element.ElementId}.infantry"))],
            Origin($"combat.{element.ElementId}"))).ToArray();
        var placementFacts = Artifact.Definition.Scenarios
            .SelectMany(scenario => scenario.InitialPlacements.Select(placement =>
                new ContentInitialPlacementCombatFacts(
                    scenario.ScenarioId,
                    placement.ElementId,
                    [new ContentInitialComponentToe(
                        $"{placement.ElementId}.toe.infantry",
                        5,
                        Origin($"initial-toe.{scenario.ScenarioId}.{placement.ElementId}"))])))
            .ToArray();
        return ContentPackV5Artifact.Create(new ContentPackV5Definition(
            Artifact.Definition,
            elementFacts,
            placementFacts));
    }

    private static ContentPackArtifact CreateArtifact()
    {
        var locations = CreateLocations();
        var formations = CreateFormations();
        var elements = CreateElements();
        var definition = new ContentPackDefinition(
            ContentPackDefinition.CurrentSchemaVersion,
            ContentPackDefinition.CanonicalFormatId,
            PackId,
            Cna1979Ruleset.RulesetId,
            [
                "land.hex-topology",
                "land.formations",
                "land.element-mobility",
                "land.breakdown-cohorts",
                "land.initial-deployment",
                "land.weather-areas",
            ],
            [new ContentSourceIndexEntry(SourceId, ContentSourceKind.RepositorySynthetic)],
            locations,
            CreateWeatherAreas(),
            CreateEdges(),
            formations,
            elements,
            [
                CreateScenario(elements, "movement-contact-lab", 1),
                CreateScenario(elements, "initiative-contested-lab", 43),
            ]);

        return ContentPackArtifact.Create(definition);
    }

    private static IReadOnlyList<ContentHex> CreateLocations() =>
    [
        Location("north-west", "land.terrain.clear"),
        Location("north", "land.terrain.clear"),
        Location("north-east", "land.terrain.clear"),
        Location("west", "land.terrain.clear"),
        Location("center", "land.terrain.desert"),
        Location("east", "land.terrain.clear"),
        Location("south-west", "land.terrain.clear"),
        Location("south", "land.terrain.clear"),
        Location("south-east", "land.terrain.clear"),
    ];

    private static IReadOnlyList<ContentHexEdge> CreateEdges() =>
    [
        Edge("center", "east", "land.edge.ridge", null, "center-east"),
        Edge("center", "west", "land.edge.slope", "west", "center-west"),
        Edge("east", "north-east", "land.edge.road", null, "east-north-east"),
        Edge("east", "south-east", "land.edge.track", null, "east-south-east"),
        Edge("north", "north-east", "land.edge.road", null, "north-north-east"),
        Edge("north", "north-west", "land.edge.road", null, "north-north-west"),
        Edge("north-west", "west", "land.edge.road", null, "north-west-west"),
        Edge("south", "south-east", "land.edge.track", null, "south-south-east"),
        Edge("south", "south-west", "land.edge.track", null, "south-south-west"),
        Edge("south-west", "west", "land.edge.track", null, "south-west-west"),
    ];

    private static IReadOnlyList<ContentWeatherAreaAssignment> CreateWeatherAreas() =>
    [
        WeatherArea("center", ContentWeatherArea.A),
        WeatherArea("east", ContentWeatherArea.B),
        WeatherArea("north", ContentWeatherArea.C),
        WeatherArea("north-east", ContentWeatherArea.D),
        WeatherArea("north-west", ContentWeatherArea.E),
        WeatherArea("south", ContentWeatherArea.A),
        WeatherArea("south-east", ContentWeatherArea.B),
        WeatherArea("south-west", ContentWeatherArea.C),
        WeatherArea("west", ContentWeatherArea.D),
    ];

    private static ContentWeatherAreaAssignment WeatherArea(
        string locationId,
        ContentWeatherArea area) => new(
            locationId,
            area,
            new ContentOrigin(
                ContentOriginKind.Synthetic,
                [new RuleReference(SourceId, $"weather-areas.v1:{locationId}")]));

    private static IReadOnlyList<ContentFormation> CreateFormations() =>
    [
        new(
            "axis-lab-formation",
            "axis",
            null,
            "land.organization.regiment",
            Origin("formation.axis-lab-formation")),
        new(
            "commonwealth-lab-formation",
            "commonwealth",
            null,
            "land.organization.regiment",
            Origin("formation.commonwealth-lab-formation")),
    ];

    private static IReadOnlyList<ContentCombatElement> CreateElements() =>
    [
        Element(
            "axis-element-a",
            "axis",
            "axis-lab-formation",
            Cna1979Movement.MotorizedMobilityId,
            20,
            hasTruckCohort: true),
        Element(
            "axis-element-b",
            "axis",
            "axis-lab-formation",
            Cna1979Movement.NonMotorizedMobilityId,
            10),
        Element(
            "commonwealth-element-a",
            "commonwealth",
            "commonwealth-lab-formation",
            Cna1979Movement.MotorizedMobilityId,
            20,
            hasTruckCohort: true),
        Element(
            "commonwealth-element-b",
            "commonwealth",
            "commonwealth-lab-formation",
            Cna1979Movement.NonMotorizedMobilityId,
            10),
    ];

    private static ContentScenario CreateScenario(
        IReadOnlyList<ContentCombatElement> elements,
        string scenarioId,
        int gameTurn) => new(
            scenarioId,
            new ContentScenarioBoundary(gameTurn, 1),
            new ContentScenarioBoundary(gameTurn, 3),
            [
                Placement(elements, scenarioId, "axis-element-a", "west"),
                Placement(elements, scenarioId, "axis-element-b", "north-west"),
                Placement(elements, scenarioId, "commonwealth-element-a", "east"),
                Placement(elements, scenarioId, "commonwealth-element-b", "south-east"),
            ],
            Origin($"scenario.{scenarioId}"));

    private static ContentHex Location(string locationId, string terrainId) => new(
        locationId,
        terrainId,
        null,
        Origin($"location.{locationId}"));

    private static ContentHexEdge Edge(
        string firstLocationId,
        string secondLocationId,
        string featureId,
        string? directionFromLocationId,
        string locatorId) => new(
            firstLocationId,
            secondLocationId,
            [new ContentEdgeFeature(
                featureId,
                directionFromLocationId,
                Origin($"edge-feature.{locatorId}.{FeatureLocator(featureId)}"))],
            Origin($"edge.{locatorId}"));

    private static ContentCombatElement Element(
        string elementId,
        string sideId,
        string parentFormationId,
        string mobilityId,
        int baseCapabilityPointAllowance,
        bool hasTruckCohort = false) => new(
            elementId,
            sideId,
            parentFormationId,
            "land.organization.battalion",
            mobilityId,
            baseCapabilityPointAllowance,
            ContentPlacementMode.Independent,
            Origin($"element.{elementId}"),
            hasTruckCohort
                ? new ContentBreakdownVehicleCohort(
                    $"{elementId}.vehicle-cohort.trucks",
                    Cna1979Breakdown.VehicleTypeTruckId,
                    1,
                    Cna1979Breakdown.ProfileTruckId,
                    Origin($"element.{elementId}.breakdown-cohort.trucks"))
                : null);

    private static ContentInitialPlacement Placement(
        IReadOnlyList<ContentCombatElement> elements,
        string scenarioId,
        string elementId,
        string locationId)
    {
        _ = elements.Single(element => element.ElementId == elementId);
        return new ContentInitialPlacement(
            elementId,
            locationId,
            Origin($"placement.{scenarioId}.{elementId}.{locationId}"));
    }

    private static ContentOrigin Origin(string locator) => new(
        ContentOriginKind.Synthetic,
        [new RuleReference(SourceId, $"{LocatorRoot}.{locator}")]);

    private static string FeatureLocator(string featureId) => featureId switch
    {
        "land.edge.road" => "road",
        "land.edge.track" => "track",
        "land.edge.slope" => "slope",
        "land.edge.ridge" => "ridge",
        _ => throw new ArgumentOutOfRangeException(nameof(featureId)),
    };

    private static ContentPresentationCatalog CreatePresentation()
    {
        var presentation = new ContentPresentationCatalog(
            PackId,
            "Amber Wadi Exercise",
            "Original synthetic rules laboratory; nonhistorical and not a CNA scenario.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["north-west"] = "Copper Northern Approach",
                ["north"] = "Northern Passage",
                ["north-east"] = "Azure Northern Approach",
                ["west"] = "Copper Approach",
                ["center"] = "Amber Wadi",
                ["east"] = "Azure Approach",
                ["south-west"] = "Copper Southern Approach",
                ["south"] = "Southern Passage",
                ["south-east"] = "Azure Southern Approach",
                ["axis-lab-formation"] = "Copper Group",
                ["axis-element-a"] = "Copper One",
                ["axis-element-b"] = "Copper Two",
                ["commonwealth-lab-formation"] = "Azure Group",
                ["commonwealth-element-a"] = "Azure One",
                ["commonwealth-element-b"] = "Azure Two",
                ["movement-contact-lab"] = "Amber Wadi Movement and Contact Lab",
                ["initiative-contested-lab"] = "Amber Wadi Initiative Contest Lab",
            });
        var knownIds = Artifact.Definition.Locations.Select(value => value.LocationId)
            .Concat(Artifact.Definition.Formations.Select(value => value.FormationId))
            .Concat(Artifact.Definition.Elements.Select(value => value.ElementId))
            .Concat(Artifact.Definition.Scenarios.Select(value => value.ScenarioId))
            .ToHashSet(StringComparer.Ordinal);

        if (presentation.Labels.Keys.Any(key => !knownIds.Contains(key)))
        {
            throw new InvalidOperationException(
                "Synthetic presentation contains a label for an unknown content ID.");
        }

        return presentation;
    }
}
