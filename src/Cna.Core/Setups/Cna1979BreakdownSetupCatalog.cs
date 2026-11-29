using System.Diagnostics.CodeAnalysis;
using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Rules;

namespace Cna.Core.Setups;

internal static class Cna1979BreakdownSetupCatalog
{
    public const int SchemaVersion = 6;
    public const string TruckSetupId = "rules-lab.breakdown.truck.v1";
    public const string ReactionSetupId = "rules-lab.breakdown.reaction.v1";
    internal const string RaceToTheWellsSetupId = "tp.race-to-the-wells.v1";
    internal const string RaceToTheWellsContactLabSetupId = "tp.race-to-the-wells.contact-lab.v1";
    internal const string RaceToTheWellsV2SetupId = "tp.race-to-the-wells.v2";

    internal static CampaignOpeningPreamblePolicy TurnBoundaryPreamblePolicy { get; } = new(
        CampaignOpeningPreamblePolicy.LaterTurnContractVersion,
        CampaignOpeningPreambleKind.NoOpeningOrLaterTurnNavalConvoyObligations,
        [new RuleReference("sandtable-breakdown-lab", "turn-boundary.no-naval-convoy-obligations.v2")]);

    internal static bool IsAdmittedOpeningPreamble(CampaignSetupSnapshotV6 setup) =>
        setup.OpeningPreamble == Cna1979SetupCatalog.OpeningPreamblePolicy
        || AdmitsLaterTurnPasses(setup);

    internal static bool AdmitsLaterTurnPasses(CampaignSetupSnapshotV6 setup) =>
        setup.IsSynthetic && setup.OpeningPreamble == TurnBoundaryPreamblePolicy
        && (Cna1979BreakdownContentCatalog.TurnBoundaryArtifacts.Any(artifact => MatchesTurnBoundaryArtifact(setup, artifact))
            || (setup.Content.Pack.PackId == Cna1979BreakdownContentCatalog.RaceToTheWellsPackId
                && MatchesTurnBoundaryArtifact(setup, Cna1979BreakdownContentCatalog.RaceToTheWellsArtifact))
            || (setup.Content.Pack.PackId == Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabPackId
                && MatchesTurnBoundaryArtifact(setup, Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabArtifact))
            || (setup.Content.Pack.PackId == Cna1979BreakdownContentCatalog.RaceToTheWellsV2PackId
                && MatchesTurnBoundaryArtifact(setup, Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact)));

    private static bool MatchesTurnBoundaryArtifact(CampaignSetupSnapshotV6 setup, ContentPackV6Artifact artifact) =>
        artifact.Identity == setup.Content.Pack && artifact.Definition.LegacyDefinition.Scenarios.Any(scenario =>
            scenario.ScenarioId == setup.Content.ScenarioId && scenario.Start.GameTurn == setup.InitialGameTurn);

    public static IReadOnlyList<CampaignSetupDefinitionV6> Definitions { get; } =
        Array.AsReadOnly<CampaignSetupDefinitionV6>([
            CreateSetup(TruckSetupId, "Rules Lab: Certified Truck Breakdown", Cna1979SyntheticContentCatalog.ArtifactV6,
                "breakdown.truck-setup.v1"),
            CreateSetup(ReactionSetupId, "Rules Lab: Certified Breakdown Reaction", Cna1979SyntheticContentCatalog.ArtifactBreakdownReactionV6,
                "breakdown.reaction-setup.v1"),
            .. Cna1979SyntheticContentCatalog.BreakdownRunnerArtifactsV6.SelectMany(artifact =>
                artifact.Definition.LegacyDefinition.Scenarios.Select(scenario => CreateRunnerSetup(artifact, scenario))),
            .. Cna1979BreakdownContentCatalog.TurnBoundaryArtifacts.Select(CreateTurnBoundarySetup),
            CreateSetup(RaceToTheWellsSetupId, "Race to the Wells", Cna1979BreakdownContentCatalog.RaceToTheWellsArtifact,
                "race-to-the-wells.v1", initiative: new ContestedInitiative(new AxisInitiativeSourceFacts(
                    AxisInitiativeLocation.OffMapOrUnavailable, [AxisInitiativeLocation.QualifyingGameMap])),
                openingPreamble: TurnBoundaryPreamblePolicy),
            CreateSetup(RaceToTheWellsContactLabSetupId, "Race to the Wells: Contact Lab", Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabArtifact,
                "race-to-the-wells.contact-lab.v1", initiative: new ContestedInitiative(new AxisInitiativeSourceFacts(
                    AxisInitiativeLocation.OffMapOrUnavailable, [AxisInitiativeLocation.QualifyingGameMap])),
                openingPreamble: TurnBoundaryPreamblePolicy),
            CreateSetup(RaceToTheWellsV2SetupId, "Race to the Wells (v2)", Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact,
                "race-to-the-wells.v2", initiative: new ContestedInitiative(new AxisInitiativeSourceFacts(
                    AxisInitiativeLocation.OffMapOrUnavailable, [AxisInitiativeLocation.QualifyingGameMap])),
                openingPreamble: TurnBoundaryPreamblePolicy),
        ]);

    public static bool TryGet(string? setupId,
        [NotNullWhen(true)] out CampaignSetupDefinitionV6? definition)
    {
#if CAPACITY_PROBE
        foreach (var size in CapacityProbeCatalog.Sizes)
            if (setupId == CapacityProbeCatalog.SetupId(size))
            {
                definition = CreateSetup(setupId, "Capacity probe", CapacityProbeCatalog.Get(size), "capacity-probe");
                return true;
            }
#endif
        definition = Definitions.SingleOrDefault(value => value.SetupId == setupId);
        return definition is not null;
    }

    private static CampaignSetupDefinitionV6 CreateSetup(string setupId, string displayName,
        ContentPackV6Artifact artifact, string sourceLocator, ContentScenario? selectedScenario = null,
        InitiativePolicy? initiative = null, CampaignOpeningPreamblePolicy? openingPreamble = null)
    {
        var scenario = selectedScenario ?? artifact.Definition.LegacyDefinition.Scenarios.Single();
        return new CampaignSetupDefinitionV6(
            SchemaVersion,
            setupId,
            displayName,
            true,
            ContentPackV6Definition.SupportedCapabilityProfileId,
            scenario.Start.GameTurn,
            initiative ?? new PredeterminedInitiative(LandSide.Axis),
            openingPreamble ?? Cna1979SetupCatalog.OpeningPreamblePolicy,
            Cna1979SetupCatalog.WeatherPolicy,
            new CampaignStageEntryPolicy(
                CampaignStageEntryPolicy.CurrentContractVersion, scenario.Start.GameTurn, 1,
                StageEntryObligationKind.ExplicitNone,
                StageEntryObligationKind.ExplicitNone,
                StageEntryObligationKind.ExplicitNone,
                StageEntryObligationKind.ExplicitNone,
                [CampaignStageEntryPolicy.SourceReference]),
            new CampaignContentV6Selection(artifact.Identity,
                scenario.ScenarioId),
            [new RuleReference("sandtable-breakdown-lab", sourceLocator)]);
    }

    private static CampaignSetupDefinitionV6 CreateTurnBoundarySetup(ContentPackV6Artifact artifact)
    {
        var turn = artifact.Definition.LegacyDefinition.Scenarios.Single().Start.GameTurn;
        var variant = artifact.Identity.PackId["rules-lab.content.breakdown-turn-boundary.".Length..^3];
        return CreateSetup($"rules-lab.breakdown.turn-boundary.{variant}.v1",
            variant == "combat.gt1" ? "Rules Lab: Combat Turn Boundary GT1" : $"Rules Lab: Turn Boundary GT{turn}",
            artifact, $"turn-boundary.{variant}.v1", initiative: new ContestedInitiative(new AxisInitiativeSourceFacts(
                AxisInitiativeLocation.OffMapOrUnavailable, [AxisInitiativeLocation.QualifyingGameMap])),
            openingPreamble: TurnBoundaryPreamblePolicy);
    }

    private static CampaignSetupDefinitionV6 CreateRunnerSetup(ContentPackV6Artifact artifact, ContentScenario scenario)
    {
        var variant = scenario.ScenarioId == "breakdown-battalion-contested"
            ? "battalion-contested" : artifact.Identity.PackId["rules-lab.content.breakdown-".Length..^3];
        InitiativePolicy? initiative = variant == "battalion-contested"
            ? new ContestedInitiative(new AxisInitiativeSourceFacts(AxisInitiativeLocation.OffMapOrUnavailable,
                [AxisInitiativeLocation.QualifyingGameMap])) : null;
        return CreateSetup($"rules-lab.breakdown.{variant}.v1", $"Rules Lab: Certified Breakdown {variant}",
            artifact, $"breakdown.runner.{variant}.v1", scenario, initiative);
    }
}
