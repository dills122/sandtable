using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Observations;
using Cna.Core.Rules;
using Cna.Core.Visibility;

namespace Cna.Core.Hosting;

// These are display facts, not action capabilities. In particular, contact handles
// are not private representation IDs and the read never derives movement offers.
public sealed record CampaignHostObservationPosition(int GameTurn, int OperationStage,
    string PositionId, string? ActiveSide);
public sealed record CampaignHostObservationLocation(string LocationId, string Label);
public sealed record CampaignHostObservationEdge(string FirstLocationId, string SecondLocationId);
public sealed record CampaignHostObservationElement(string ElementId, string ParentFormationId,
    string CurrentLocationId, string DisplayLabel);
public sealed record CampaignHostObservationContact(string Handle, string ObserverFormationId,
    string ApparentLocationId, string Identification, string Access, bool IsCurrent);

/// <summary>The same final result for both seats once the scenario's last turn has ended.</summary>
public sealed record CampaignHostTerminal(string Result, int AxisWells, int CommonwealthWells, int Turn);

public sealed record CampaignHostObservation(CampaignHostObservationPosition? Position,
    bool WorldAvailable, IReadOnlyList<CampaignHostObservationLocation> VisibleLocations,
    IReadOnlyList<CampaignHostObservationEdge> VisibleEdges,
    IReadOnlyList<CampaignHostObservationElement> OwnElements,
    IReadOnlyList<CampaignHostObservationContact> ApparentContacts)
{
    /// <summary>
    /// Null until the game is over. A terminal game offers no decision to either seat.
    /// Omitted from JSON while null, so every earlier observation keeps its bytes.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public CampaignHostTerminal? Terminal { get; init; }

    /// <summary>
    /// The Race to the Wells v2 scenario cut, null for every other campaign. Never written into
    /// this record's JSON, so the retained observation bytes of every campaign are unchanged.
    /// The outward observation publishes it as separate optional fields.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public CampaignHostScenario? Scenario { get; init; }

    public static CampaignHostObservation Unavailable(CampaignHostObservationPosition? position = null) =>
        new(position, false, [], [], [], []);

    /// <summary>Side-only display cut from a retained, verified exercise session.</summary>
    public static CampaignHostObservation Query(ExerciseSession session, CampaignActionAudience audience)
    {
        ArgumentNullException.ThrowIfNull(session);
        var side = audience switch
        {
            CampaignActionAudience.Axis => LandSide.Axis,
            CampaignActionAudience.Commonwealth => LandSide.Commonwealth,
            _ => throw new ArgumentOutOfRangeException(nameof(audience)),
        };
        if (session.SourceTurn is { } source)
            return Unavailable(new(source.Position.GameTurn, source.Position.OperationStage,
                source.Position.PositionId, Side(source.Position.ActiveSide)));
        if (session.Pregame is not null || session.Context.ArtifactV6 is not { } artifact)
            return Unavailable();

        var checkpoint = CampaignExercises.QueryCheckpoint(session);
        if (checkpoint.StateVersion != session.CurrentContacts.AuthorityVersion)
            throw new InvalidOperationException("Observation requires one coherent retained contact cut.");
        var snapshot = session.CurrentSnapshot;
        var turn = CampaignGameTurn.CurrentGameTurn(session);
        var position = Cna1979LandSequence.CreateTurn(turn)
            .SingleOrDefault(value => value.PositionId == checkpoint.PositionId);
        var sequence = snapshot.CurrentPosition.SequenceContext;
        var stage = position?.OperationStage ?? sequence.OperationStage;
        var order = session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>()
            .LastOrDefault(value => value.GameTurn == turn && value.OperationStage == stage)?.ToOrder()
            ?? snapshot.OperationStageOrders.SingleOrDefault(value =>
                value.GameTurn == turn && value.OperationStage == stage);
        var initiative = session.CurrentHistory.OfType<CampaignNativeTurnInitiativeV56>().LastOrDefault();
        // V55 advances the card before V56 determines the new turn's initiative.
        var cardHolder = CampaignGameTurn.IsInitialTurn(session)
            ? snapshot.InitiativeHolder
            : initiative?.GameTurn == turn ? initiative.Holder : null;
        var active = position?.ActorRole switch
        {
            LandActorRole.InitiativeHolder => initiative?.Holder ?? snapshot.InitiativeHolder,
            LandActorRole.FirstActingSide => order?.FirstSide,
            LandActorRole.SecondActingSide => order?.SecondSide,
            LandActorRole.Commonwealth => LandSide.Commonwealth,
            _ => null,
        };
        var cursor = new CampaignHostObservationPosition(turn, stage, checkpoint.PositionId, Side(active));

        // The V11 snapshot is frozen at the Stage 1 cut once native continuation
        // begins. Select the currently retained world, never construct a new V11.
        var world = CurrentWorld(session);
        if (world is null || !MatchesRetainedWorld(session, world)) return Unavailable(cursor);
        var definition = artifact.Definition.LegacyDefinition;
        var own = CampaignOwnElementProjection.ProjectPlaced(definition, world, side)
            .OrderBy(value => value.ElementId, StringComparer.Ordinal).ToArray();
        // Same formation-scoped contact knowledge consumed by the per-element
        // owner cuts. Union only views accessible to this seat's placed formations.
        var contacts = own.Select(value => value.ParentFormationId).Distinct(StringComparer.Ordinal)
            .SelectMany(formation => session.CurrentContacts.ObserveFor(side, formation).Contacts)
            .Distinct().OrderBy(value => value.Handle, StringComparer.Ordinal)
            .ThenBy(value => value.ObserverFormationId, StringComparer.Ordinal)
            .Select(value => new CampaignHostObservationContact(value.Handle, value.ObserverFormationId,
                value.ApparentLocationId, CampaignContactTransitionCodec.Identification(value.Identification),
                value.Access == CampaignContactAccess.Side ? "side" : "observer", value.IsCurrent))
            .ToArray();
        var terminal = CampaignHostAdapter.QueryTerminal(session);
        return new CampaignHostObservation(cursor, true,
            definition.Locations.OrderBy(value => value.LocationId, StringComparer.Ordinal)
                .Select(value => new CampaignHostObservationLocation(value.LocationId, value.LocationId)).ToArray(),
            definition.Edges.Select(value => new CampaignObservationEdge(value.FirstLocationId,
                    value.SecondLocationId, []))
                .OrderBy(value => value.FirstLocationId, StringComparer.Ordinal)
                .ThenBy(value => value.SecondLocationId, StringComparer.Ordinal)
                .Select(value => new CampaignHostObservationEdge(value.FirstLocationId, value.SecondLocationId)).ToArray(),
            own.Select(value => new CampaignHostObservationElement(value.ElementId, value.ParentFormationId,
                value.CurrentLocationId, value.ElementId)).ToArray(), contacts)
        {
            Terminal = terminal,
            Scenario = CampaignHostScenario.Project(session, world, side, turn, stage, cardHolder, terminal),
        };
    }

    private static string? Side(LandSide? side) => side switch
    {
        LandSide.Axis => "axis",
        LandSide.Commonwealth => "commonwealth",
        _ => null,
    };

    private static CampaignWorldSnapshotV6? AssaultWorld(CampaignNativeRepeatAssaultRuntime? assault) =>
        assault?.Release?.World ?? assault?.CustodyWorld ?? assault?.SettledWorld
        ?? assault?.PaidWorld ?? assault?.RetreatWorld ?? assault?.Selection.World;

    // Native events with an explicit result-world hash bind the view to the
    // last accepted event, not merely to a non-null older occurrence slot.
    private static bool MatchesRetainedWorld(ExerciseSession session, CampaignWorldSnapshotV6 world)
    {
        var expected = session.CurrentHistory.LastOrDefault() switch
        {
            CampaignNativeSecondReserveV43 reserve => reserve.ResultWorldHash,
            CampaignNativeSecondMoveV44 move => move.ResultWorldHash,
            CampaignNativeSecondMovementCompletedV45 completed => completed.WorldHash,
            CampaignNativeSecondBreakdownV46 breakdown => breakdown.WorldHash,
            CampaignNativeReactionMoveV59 reaction => reaction.ResultWorldHash,
            CampaignNativeReactionClosedV60 closed => closed.ResultWorldHash,
            CampaignNativeReserveReleaseEventV27 release => release.ResultWorldHash,
            CampaignNativeCycleControlV28 control => control.ResultWorldHash,
            CampaignNativeRepeatMovementV29 repeat => repeat.ResultWorldHash,
            CampaignNativeRepeatBreakdownV30 repeatBreakdown => repeatBreakdown.WorldHash,
            CampaignNativeTruckConvoyPassV41 convoy => convoy.WorldHash,
            CampaignNativePostCombatPassV42 pass => pass.WorldHash,
            CampaignNativeInitiativeDeclarationV49 or CampaignNativeWeatherDeterminationV50
                or CampaignNativeNoObligationOrganizationV51 or CampaignNativeNoObligationNavalConvoyArrivalV52
                or CampaignNativeNoObligationFleetAssignmentV53 or CampaignNativeNoObligationFleetRepairV54
                or CampaignNativeEndOfTurnV55 or CampaignNativeTurnInitiativeV56
                or CampaignNativeNoObligationTurnPhaseV57 =>
                CampaignGameTurn.BoundaryInfo(session.CurrentHistory[^1]).WorldHash,
            _ => null,
        };
        return expected is null || expected == CampaignNativeCombatPaidWorldV22.Hash(world);
    }

    // Each native occurrence has its own retained slots; later occurrences never
    // reset the earlier ones. Select in chronological occurrence order, as the
    // checkpoint does. The later-turn prelude carries the settled prior world.
    private static CampaignWorldSnapshotV6? CurrentWorld(ExerciseSession session)
    {
        if (session.NativeReaction is { } reaction) return reaction.World;
        if (OccurrenceAssaultOwnership.SelectSuccessorRepeat(session) is { } repeated) return AssaultWorld(repeated.ActiveAssault) ?? repeated.World;
        if (session.PendingCheckpoint?.Key is
            {
                Occurrence: CheckpointOccurrence.TurnSuccessor, Mechanic: CheckpointMechanic.Breakdown
            or CheckpointMechanic.CombatSelection or CheckpointMechanic.Assault or CheckpointMechanic.NoAttack or CheckpointMechanic.Repeat
            })
            return AssaultWorld(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.Assault))
                ?? session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.CombatSelection)?.World
                ?? session.RetainedWorld(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.Breakdown);
        if (session.PendingCheckpoint?.Key == CheckpointKey.TurnSuccessor)
            return session.RetainedTurnEvent(CheckpointKey.TurnSuccessor)?.World;
        if (session.PendingCheckpoint?.Key == CheckpointKey.TurnBoundary)
        {
            return session.RetainedTurnEvent(CheckpointKey.TurnBoundary)?.World
                ?? session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault)?.Release?.World;
        }
        return AssaultWorld(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault))
            ?? session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection)?.World
            ?? session.RetainedWorld(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Move) ?? session.RetainedWorld(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve)
            ?? AssaultWorld(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault)) ?? session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection)?.World
            ?? session.RetainedWorld(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move) ?? session.RetainedWorld(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve)
            ?? AssaultWorld(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault))
            ?? session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection)?.World
            ?? session.RetainedWorld(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move) ?? session.RetainedWorld(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve)
            ?? AssaultWorld(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault)) ?? session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection)?.World
            ?? session.RetainedWorld(CheckpointOccurrence.StageEntry, CheckpointMechanic.Move) ?? session.RetainedWorld(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve)
            ?? AssaultWorld(session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.Second, CheckpointMechanic.Assault)) ?? session.RetainedState<CampaignNativeSecondCombatDecisionStateV47>(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection)?.World
            ?? session.RetainedWorld(CheckpointOccurrence.Second, CheckpointMechanic.Move) ?? session.RetainedWorld(CheckpointOccurrence.Second, CheckpointMechanic.Reserve)
            ?? AssaultWorld(session.CurrentPostRepeat?.ActiveAssault) ?? session.CurrentPostRepeat?.World
            ?? AssaultWorld(session.CurrentFirstRepeatAssault) ?? session.CurrentRepeatMoveWorld
            ?? session.CurrentReserveRelease?.World ?? session.CurrentCombatCustodyWorld
            ?? session.CurrentCombatSettledWorld ?? session.CurrentCombatPaidWorld
            ?? session.CurrentCombatRetreatWorld ?? session.CurrentCombatDecision?.PriorSnapshot.World
            ?? session.CurrentSnapshot.World;
    }
}
