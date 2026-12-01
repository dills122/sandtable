using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;

namespace Cna.Core.Hosting;

/// <summary>
/// The single registry that says which Host owner-opening stages can be open at a given
/// <see cref="CheckpointKey"/> position. It backs the read-only "what is open for my seat"
/// derivation (issue #621): the Host narrows its in-memory opening probes to the candidate
/// stages named here, so a client never has to guess the stage ladder.
///
/// Every observable checkpoint key family and explicitly shadowed key MUST have exactly one row in
/// <see cref="Rows"/>: either its candidate Host stages, or an explicit exception reason
/// (<see cref="CampaignOpenSeatRow.Unwired"/> when no Host opening kind exists yet,
/// <see cref="CampaignOpenSeatRow.SystemOnly"/> when Core completes it without a human).
/// Parity tests in Cna.Core.Tests verify the complete key inventory against the frozen compatibility catalog.
/// </summary>
public static class CampaignOpenSeatCatalog
{
    private static readonly string[] CombatChain =
    [
        "combat-selection", "retreat-before-assault", "force-assignment", "post-assault-retreat",
        "custody", "reserve-release", "cycle-control", "repeat-movement", "repeat-combat-selection",
    ];

    private static readonly string[] StageEntryReserve = ["stage-entry-reserve", "stage-entry-movement", "stage-entry-movement-completion"];
    private static readonly string[] StageEntryMove = ["stage-entry-movement", "stage-entry-movement-completion", "reaction"];
    private static readonly string[] StageEntryTail = ["reserve-release", "cycle-control", "truck-convoy-pass", "post-combat-pass"];

    /// <summary>
    /// When adding a checkpoint key: add a row with <c>CampaignOpenSeatRow.Unwired("reason")</c> (or
    /// <c>.Stages(...)</c> / <c>.SystemOnly("reason")</c>) to this dictionary.
    /// </summary>
    internal static readonly IReadOnlyDictionary<CheckpointKey, CampaignOpenSeatRow> Rows =
        new Dictionary<CheckpointKey, CampaignOpenSeatRow>
        {
            // E4b (#655): an open native Reaction window belongs to the reacting seat, whatever the stage.
            [new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.NativeReaction)] = CampaignOpenSeatRow.Stages("reaction"),
            // Stage 3 second side.
            [new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.CombatSelection)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.TurnSuccessor)] = CampaignOpenSeatRow.Stages(StageEntryReserve),
            [new CheckpointKey(CheckpointOccurrence.TurnBoundary, CheckpointMechanic.TurnBoundary)] = CampaignOpenSeatRow.Stages("stage-entry-initiative-declaration", "stage-entry-reserve"),
            [new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault)] = CampaignOpenSeatRow.Stages(StageEntryTail),
            [new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.NoAttack)] = CampaignOpenSeatRow.SystemOnly("No-attack auto-completes."),
            [new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Breakdown)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.MovementCompletion)] = CampaignOpenSeatRow.SystemOnly("Stage 3 Breakdown auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Move)] = CampaignOpenSeatRow.Stages(StageEntryMove),
            [new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Reserve)] = CampaignOpenSeatRow.Stages(StageEntryReserve),
            // Stage 3 first side.
            [new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Assault)] = CampaignOpenSeatRow.Stages(StageEntryTail),
            [new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.NoAttack)] = CampaignOpenSeatRow.SystemOnly("No-attack auto-completes."),
            [new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.CombatSelection)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Breakdown)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.MovementCompletion)] = CampaignOpenSeatRow.SystemOnly("Stage 3 Breakdown auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Move)] = CampaignOpenSeatRow.Stages(StageEntryMove),
            [new CheckpointKey(CheckpointOccurrence.ThirdStage, CheckpointMechanic.Reserve)] = CampaignOpenSeatRow.Stages(StageEntryReserve),
            // Stage 2 -> 3 entry-bridge preamble.
            [new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetRepair)] = CampaignOpenSeatRow.Stages("stage-entry-reserve"),
            [new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment)] = CampaignOpenSeatRow.SystemOnly("Stage 3 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival)] = CampaignOpenSeatRow.SystemOnly("Stage 3 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization)] = CampaignOpenSeatRow.SystemOnly("Stage 3 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather)] = CampaignOpenSeatRow.SystemOnly("Stage 3 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.InitiativeDeclaration)] = CampaignOpenSeatRow.SystemOnly("Stage 3 preamble auto-drains."),
            // Stage 2 second side.
            [new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault)] = CampaignOpenSeatRow.Stages(StageEntryTail),
            [new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.NoAttack)] = CampaignOpenSeatRow.SystemOnly("No-attack auto-completes."),
            [new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.CombatSelection)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Breakdown)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.MovementCompletion)] = CampaignOpenSeatRow.SystemOnly("Stage 2 Breakdown auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Move)] = CampaignOpenSeatRow.Stages(StageEntryMove),
            [new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Reserve)] = CampaignOpenSeatRow.Stages(StageEntryReserve),
            // Stage 2 first side.
            [new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Assault)] = CampaignOpenSeatRow.Stages(StageEntryTail),
            [new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.NoAttack)] = CampaignOpenSeatRow.SystemOnly("No-attack auto-completes."),
            [new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.CombatSelection)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Breakdown)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.MovementCompletion)] = CampaignOpenSeatRow.SystemOnly("Stage 2 Breakdown auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Move)] = CampaignOpenSeatRow.Stages(StageEntryMove),
            [new CheckpointKey(CheckpointOccurrence.StageEntry, CheckpointMechanic.Reserve)] = CampaignOpenSeatRow.Stages(StageEntryReserve),
            // Prior cycle's second-acting side tail (Stage 1).
            [new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Assault)] = CampaignOpenSeatRow.Stages([.. CombatChain, "truck-convoy-pass", "post-combat-pass", "stage-entry-initiative-declaration"]),
            [new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.NoAttack)] = CampaignOpenSeatRow.Stages(CombatChain),
            [new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.CombatSelection)] = CampaignOpenSeatRow.Stages(CombatChain),
            [new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Breakdown)] = CampaignOpenSeatRow.Stages("combat-selection"),
            [new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.MovementCompletion)] = CampaignOpenSeatRow.SystemOnly("Breakdown is a System step the Host auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Move)] = CampaignOpenSeatRow.Stages("second-movement", "second-movement-completion", "reaction"),
            [new CheckpointKey(CheckpointOccurrence.Second, CheckpointMechanic.Reserve)] = CampaignOpenSeatRow.Stages("second-reserve", "second-movement", "second-movement-completion"),
            // Stage 1 -> 2 entry-bridge preamble.
            [new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetRepair)] = CampaignOpenSeatRow.Stages("stage-entry-reserve"),
            [new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.FleetAssignment)] = CampaignOpenSeatRow.SystemOnly("Stage 2 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.NavalConvoyArrival)] = CampaignOpenSeatRow.SystemOnly("Stage 2 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Organization)] = CampaignOpenSeatRow.SystemOnly("Stage 2 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.Weather)] = CampaignOpenSeatRow.SystemOnly("Stage 2 preamble auto-drains."),
            [new CheckpointKey(CheckpointOccurrence.Stage2Preamble, CheckpointMechanic.InitiativeDeclaration)] = CampaignOpenSeatRow.SystemOnly("Stage 2 preamble auto-drains."),
            // Prior stage's close-out.
            [new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.PostCombatPass)] = CampaignOpenSeatRow.Stages("post-combat-pass", "second-reserve"),
            [new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.TruckConvoyPass)] = CampaignOpenSeatRow.Stages("post-combat-pass"),
        };

    /// <summary>Every Host stage name any row references (for the Host's own table-coverage test).</summary>
    public static IReadOnlyList<string> ReferencedStageNames { get; } =
        Rows.Values.SelectMany(row => row.StageNames).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    /// <summary>
    /// Candidate stages for the session's current position. <see cref="CampaignOpenSeatCandidates.IsLegacyChain"/>
    /// is true when no typed checkpoint applies (pregame/source setup and the pre-#394 Stage 1
    /// first-side chain): the caller then probes every registered stage.
    /// </summary>
    public static CampaignOpenSeatCandidates CandidatesFor(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var pending = session.PendingCheckpoint;
        if (pending is null) return new CampaignOpenSeatCandidates(true, [], null);
        var row = RowFor(pending.Key);
        // The retained key describes the last accepted event, not necessarily the new
        // decision at the cursor. In particular the first role's final pass leaves an Assault
        // key at the second role's Reserve Designation. Use the exact catalog position
        // for Stages 2 and 3, including the inter-stage declaration boundary.
        // Reaction overlays the suspended catalog position rather than advancing its cursor.
        // Probing that position would offer the phasing route instead of the reacting seat.
        if (pending.Key.Mechanic == CheckpointMechanic.NativeReaction)
            return new CampaignOpenSeatCandidates(false, row.StageNames, null);
        if (session.SuccessorRepeat?.Runtime is { Control.Choice: CampaignNativeCycleControlChoiceV28.Repeat } repeated)
        {
            if (repeated.Movement is null)
                return new CampaignOpenSeatCandidates(false, ["repeat-movement"], null);
            if (repeated.Breakdown is null)
                return new CampaignOpenSeatCandidates(false, [], "Repeat Breakdown is a System step.");
            if (repeated.Selection is null)
                return new CampaignOpenSeatCandidates(false, ["repeat-combat-selection"], null);
        }
        var gameTurn = CampaignGameTurn.CurrentGameTurn(session);
        var checkpoint = CampaignExercises.QueryCheckpoint(session);
        var position = Cna1979LandSequence.CreateTurn(gameTurn).SingleOrDefault(p => p.PositionId == checkpoint.PositionId);
        var cursorStages = position is null ? null : StagesAt(position, CampaignGameTurn.IsInitialTurn(session));
        if (cursorStages is null) return new CampaignOpenSeatCandidates(false, row.StageNames, row.ExceptionReason);
        var reason = cursorStages.Count > 0 ? null
            : row.ExceptionReason ?? "No wired owner opening at this position.";
        return new CampaignOpenSeatCandidates(false, cursorStages, reason);
    }

    // Reaction is the single occurrence-independent compatibility row, but only
    // actual role occurrences may address it. Other mechanics match the exact key.
    internal static CampaignOpenSeatRow RowFor(CheckpointKey key)
    {
        var rowKey = key is
        {
            Mechanic: CheckpointMechanic.NativeReaction, Occurrence: CheckpointOccurrence.Second
                or CheckpointOccurrence.StageEntry or CheckpointOccurrence.StageEntrySecond
                or CheckpointOccurrence.ThirdStage or CheckpointOccurrence.ThirdStageSecond or CheckpointOccurrence.TurnSuccessor
        }
            ? new CheckpointKey(CheckpointOccurrence.Legacy, CheckpointMechanic.NativeReaction)
            : key is
            {
                Occurrence: CheckpointOccurrence.TurnSuccessor, Mechanic: CheckpointMechanic.Breakdown
                or CheckpointMechanic.CombatSelection or CheckpointMechanic.Assault or CheckpointMechanic.NoAttack or CheckpointMechanic.Repeat
            }
                ? CheckpointKey.TurnSuccessor : key;
        return Rows.TryGetValue(rowKey, out var row) ? row
            : throw new InvalidOperationException($"Checkpoint key {key} has no CampaignOpenSeatCatalog row.");
    }

    // null means use the key row; an empty list means no wired owner opening at this cursor.
    internal static IReadOnlyList<string>? StagesAt(LandSequencePosition position, bool isFirstTurn)
    {
        if (position.PhaseId == LandPhaseIds.EndOfTurn) return [];
        if (!isFirstTurn)
            return position.OperationStage == 1 ? position.PhaseId switch
            {
                LandPhaseIds.InitiativeDeclaration => ["stage-entry-initiative-declaration"],
                LandPhaseIds.ReserveDesignation when position.ActorRole == LandActorRole.FirstActingSide => ["stage-entry-reserve"],
                LandPhaseIds.MovementAndCombat when position.ActorRole == LandActorRole.FirstActingSide
                    && position.SegmentId == LandSegmentIds.Movement => ["stage-entry-movement", "stage-entry-movement-completion"],
                LandPhaseIds.MovementAndCombat when position.ActorRole == LandActorRole.FirstActingSide
                    && position.SegmentId == LandSegmentIds.Combat && position.StepId == LandStepIds.PositionDetermination => ["combat-selection"],
                LandPhaseIds.MovementAndCombat when position.ActorRole == LandActorRole.FirstActingSide
                    && position.SegmentId == LandSegmentIds.Combat && position.StepId == LandStepIds.RetreatBeforeAssault => ["retreat-before-assault"],
                LandPhaseIds.MovementAndCombat when position.ActorRole == LandActorRole.FirstActingSide
                    && position.SegmentId == LandSegmentIds.Combat && position.StepId == LandStepIds.ForceAssignment => ["force-assignment"],
                LandPhaseIds.MovementAndCombat when position.ActorRole == LandActorRole.FirstActingSide
                    && position.SegmentId == LandSegmentIds.Combat && position.StepId == LandStepIds.CloseAssault => ["post-assault-retreat", "custody"],
                LandPhaseIds.MovementAndCombat when position.ActorRole == LandActorRole.FirstActingSide
                    && position.SegmentId == LandSegmentIds.ReserveRelease => ["reserve-release", "cycle-control"],
                LandPhaseIds.TruckConvoyMovement when position.ActorRole == LandActorRole.FirstActingSide => ["truck-convoy-pass"],
                LandPhaseIds.CommonwealthRailMovement or LandPhaseIds.Repair or LandPhaseIds.Patrol
                    when position.ActorRole == LandActorRole.FirstActingSide => ["post-combat-pass"],
                _ => [],
            } : [];
        if (position.OperationStage < 2) return null;
        if (position.PhaseId == LandPhaseIds.InitiativeDeclaration) return ["stage-entry-initiative-declaration"];
        if (PendingOccurrenceTable.Find(position.OperationStage, position.ActorRole, isFirstTurn) is null) return [];
        return position.PhaseId switch
        {
            LandPhaseIds.ReserveDesignation => ["stage-entry-reserve"],
            LandPhaseIds.MovementAndCombat => position.SegmentId switch
            {
                LandSegmentIds.Movement => StageEntryMove,
                LandSegmentIds.Combat when position.StepId == LandStepIds.PositionDetermination => ["combat-selection"],
                LandSegmentIds.Combat when position.StepId == LandStepIds.RetreatBeforeAssault => ["retreat-before-assault"],
                LandSegmentIds.Combat when position.StepId == LandStepIds.ForceAssignment => ["force-assignment"],
                LandSegmentIds.Combat when position.StepId == LandStepIds.CloseAssault => ["post-assault-retreat", "custody"],
                LandSegmentIds.ReserveRelease => ["reserve-release", "cycle-control"],
                _ => [],
            },
            LandPhaseIds.TruckConvoyMovement => ["truck-convoy-pass"],
            LandPhaseIds.CommonwealthRailMovement or LandPhaseIds.Repair or LandPhaseIds.Patrol => ["post-combat-pass"],
            _ => [],
        };
    }

    /// <summary>
    /// Independently owned element ids of the audience's side, ordinal-sorted, for per-element
    /// stages. Empty when the session carries no admitted content artifact (setup/source tracks).
    /// </summary>
    public static IReadOnlyList<string> OwnedElementIds(ExerciseSession session, CampaignActionAudience audience)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (audience is not (CampaignActionAudience.Axis or CampaignActionAudience.Commonwealth)) return [];
        if (session.Context.ArtifactV6 is not { } artifact) return [];
        var sideId = CampaignSnapshotSerializer.FormatSide(
            audience == CampaignActionAudience.Axis ? Rules.LandSide.Axis : Rules.LandSide.Commonwealth);
        return artifact.Definition.LegacyDefinition.Elements
            .Where(element => element.SideId == sideId && element.PlacementMode == ContentPlacementMode.Independent)
            .Select(element => element.ElementId)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}

/// <summary>Result of <see cref="CampaignOpenSeatCatalog.CandidatesFor"/>.</summary>
public sealed record CampaignOpenSeatCandidates(
    bool IsLegacyChain, IReadOnlyList<string> Stages, string? ExceptionReason);

/// <summary>One registry row: candidate Host stages, or an explicit exception reason.</summary>
internal sealed record CampaignOpenSeatRow(IReadOnlyList<string> StageNames, string? ExceptionReason)
{
    internal static CampaignOpenSeatRow Stages(params string[] stages) => new(stages, null);

    internal static CampaignOpenSeatRow Unwired(string reason) => new([], Reason(reason));

    internal static CampaignOpenSeatRow SystemOnly(string reason) => new([], Reason(reason));

    private static string Reason(string reason) =>
        string.IsNullOrWhiteSpace(reason) ? throw new ArgumentException("An exception reason is required.") : reason;
}
