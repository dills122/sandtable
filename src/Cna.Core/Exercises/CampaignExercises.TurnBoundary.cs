using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;
using Cna.Core.Scenario;
using Cna.Core.Setups;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

public static partial class CampaignExercises
{
    internal static ExerciseStepResult CompleteEndOfTurn(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.end-of-turn");

    internal static ExerciseStepResult CompleteTurnInitiative(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.initiative-determination");

    internal static ExerciseStepResult CompleteTurnConvoySchedule(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.naval-convoy.schedule");

    internal static ExerciseStepResult CompleteTurnTacticalShipping(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.naval-convoy.tactical-shipping");

    internal static CampaignNativeNoObligationTurnPhaseV57 QueryTurnStartDeclarationSource(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var checkpoint = QueryCheckpoint(session);
        if (session.PendingCheckpoint?.Key != CheckpointKey.TurnBoundary
            || checkpoint.PositionId != "land.position.operation-1.initiative-declaration"
            || session.CurrentHistory[^1] is not CampaignNativeNoObligationTurnPhaseV57 phase
            || phase.NextPositionId != checkpoint.PositionId || phase.StateVersion != checkpoint.StateVersion)
            throw new InvalidOperationException("Turn-start declaration is not available at this position.");
        return phase;
    }

    internal static ExerciseStepResult SubmitStageOneDeclaration(ExerciseSession session,
        CampaignActionAudience audience, string actionId, bool actFirst) =>
        CompleteTurnBoundary(session, "land.position.operation-1.initiative-declaration", audience, actionId, actFirst);

    internal static CampaignNativePostCombatPassV42 QuerySuccessorStageDeclarationSource(ExerciseSession session)
    {
        if (session.PendingCheckpoint?.Key is not
            {
                Occurrence: CheckpointOccurrence.TurnSuccessor,
                Mechanic: CheckpointMechanic.Assault or CheckpointMechanic.Repeat
            }
            || QueryLatestInitiativeDeclarationSource(session) is not
            { NextPositionId: "land.position.operation-2.initiative-declaration" or "land.position.operation-3.initiative-declaration" } pass)
            throw new InvalidOperationException("Successor stage declaration requires the terminal second-side pass.");
        return pass;
    }

    internal static ExerciseStepResult CompleteSuccessorStagePreamble(ExerciseSession session, string position,
        CampaignActionAudience audience = CampaignActionAudience.System, string? actionId = null, bool actFirst = true) =>
        CompleteTurnBoundary(session, position, audience, actionId, actFirst);

    internal static ExerciseStepResult CompleteTurnStartWeather(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.operation-1.weather-determination");

    internal static ExerciseStepResult CompleteTurnStartOrganization(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.operation-1.organization");

    internal static ExerciseStepResult CompleteTurnStartConvoyArrival(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.operation-1.naval-convoy-arrival");

    internal static ExerciseStepResult CompleteTurnStartFleetAssignment(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.operation-1.commonwealth-fleet.assignment");

    internal static ExerciseStepResult CompleteTurnStartFleetRepair(ExerciseSession session) =>
        CompleteTurnBoundary(session, "land.position.operation-1.commonwealth-fleet.repair");

    private static ExerciseStepResult CompleteTurnBoundary(ExerciseSession session, string position,
        CampaignActionAudience audience = CampaignActionAudience.System, string? actionId = null, bool actFirst = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            if (session.Pregame is not null || !Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(session.CurrentSnapshot.Setup))
                throw new CampaignRuleNotImplementedException("Content has no admitted later-turn policy.");
            if (QueryCheckpoint(session).PositionId != position)
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.UnexpectedPosition);
            var campaignEvent = CreateTurnBoundaryEvent(session, actFirst, audience);
            var info = CampaignGameTurn.BoundaryInfo(campaignEvent);
            var bytes = CampaignCurrentEventSerializer.Serialize(campaignEvent, session.Context);
            var contacts = AdvanceTurnBoundaryContacts(session.CurrentContacts, campaignEvent);
            var next = session.WithTurnEvent(CheckpointKey.TurnBoundary, campaignEvent, contacts,
                SuccessorStageWorld(session, campaignEvent));
            var receipt = new CampaignActionAcceptanceReceipt(info.CampaignId, info.PriorStateVersion,
                checked(info.PriorStateVersion + 1), info.NextPositionId, audience, actionId ?? Hash(bytes));
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
        }
        catch (CampaignRuleNotImplementedException)
        {
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.RuleNotImplemented);
        }
        catch (Exception error) when (IsExpectedCampaignException(error))
        {
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    internal static bool IsSuccessorEndOfTurn(ExerciseSession session) =>
        session.CurrentHistory.LastOrDefault() is CampaignNativePostCombatPassV42 { NextPositionId: "land.position.end-of-turn" }
        && session.PendingCheckpoint?.Key is
        {
            Occurrence: CheckpointOccurrence.TurnSuccessor,
            Mechanic: CheckpointMechanic.Assault or CheckpointMechanic.Repeat
        };

    // The scenario's last turn has no rollover. Its result is read from the terminal pass
    // and that pass's settled World, so replaying the same history yields the same result.
    internal static WellsTerminalResult? QueryTerminalResult(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!IsSuccessorEndOfTurn(session) || !WellsTally.Admits(session.Context)
            || CampaignNativeEndOfTurnV55.CanRollOver(CampaignGameTurn.CurrentGameTurn(session), session.Context.Scenario.End.GameTurn))
            return null;
        var pass = (CampaignNativePostCombatPassV42)session.CurrentHistory[^1];
        if (pass.StateVersion != session.CurrentContacts.AuthorityVersion)
            throw new InvalidOperationException("Terminal result requires the current terminal pass.");
        try { return WellsTerminalResult.Evaluate(WellsTally.Project(session.Context, SettledSuccessorWorld(session), pass)); }
        catch (ArgumentException error)
        { throw new InvalidOperationException("Terminal result requires the terminal pass's settled World.", error); }
    }

    // One row per completed turn, oldest first. Each row comes from that turn's accepted terminal
    // pass and the settled World retained beside it, so a cold replay yields the same rows. Null
    // when a completed turn's pass or World is not retained: the caller then publishes no tally.
    internal static IReadOnlyList<WellsTallyRow>? QueryCompletedWellsTallies(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!WellsTally.Admits(session.Context)) return null;
        var rows = new List<WellsTallyRow>();
        try
        {
            if (session.CurrentHistory.LastOrDefault() is CampaignNativePostCombatPassV42 { NextPositionId: "land.position.end-of-turn" })
                rows.Add(CompletedTurnTally(session));
            for (var turn = CampaignGameTurn.CurrentGameTurn(session); RolloverInto(session, turn) is { } rollover; turn--)
                rows.Add(CompletedTurnTally(rollover.Predecessor ?? throw new InvalidOperationException("Rollover has no predecessor.")));
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            return null;
        }
        rows.Reverse();
        return rows;
    }

    private static WellsTallyRow CompletedTurnTally(ExerciseSession closed)
    {
        if (closed.CurrentHistory.LastOrDefault() is not CampaignNativePostCombatPassV42 pass)
            throw new InvalidOperationException("A completed turn ends with its terminal pass.");
        var world = IsSuccessorEndOfTurn(closed) ? SettledSuccessorWorld(closed)
            : closed.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault)?.Release?.World
                ?? throw new InvalidOperationException("A completed turn retains its settled World.");
        return WellsTally.Project(closed.Context, world, pass);
    }

    private static CampaignWorldSnapshotV6? SuccessorStageWorld(ExerciseSession predecessor, object campaignEvent)
    {
        if (campaignEvent is CampaignNativeInitiativeDeclarationV49 { OperationStage: 2 or 3 }
            || campaignEvent is CampaignNativeEndOfTurnV55 && IsSuccessorEndOfTurn(predecessor))
        {
            var world = SettledSuccessorWorld(predecessor);
            if (CampaignNativeCombatPaidWorldV22.Hash(world) != CampaignGameTurn.BoundaryInfo(campaignEvent).WorldHash)
                throw new InvalidOperationException("Successor boundary requires the settled second-side World.");
            return world;
        }
        return predecessor.PendingCheckpoint?.Key == CheckpointKey.TurnBoundary
            ? predecessor.RetainedTurnEvent(CheckpointKey.TurnBoundary)?.World : null;
    }

    private static object CreateTurnBoundaryEvent(ExerciseSession session, bool actFirst, CampaignActionAudience audience)
    {
        var turn = CampaignGameTurn.CurrentGameTurn(session);
        var version = session.CurrentContacts.AuthorityVersion;
        var admitted = Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(session.CurrentSnapshot.Setup);
        var position = QueryCheckpoint(session).PositionId;
        if (position == "land.position.end-of-turn")
        {
            if (!admitted)
                throw new CampaignRuleNotImplementedException("Rollover requires explicit later-turn policy.");
            if (audience != CampaignActionAudience.System || (session.PendingCheckpoint?.Key != new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault)
                    && !IsSuccessorEndOfTurn(session))
                || session.CurrentHistory[^1] is not CampaignNativePostCombatPassV42 terminal)
                throw new InvalidOperationException("End of Turn requires the terminal pass.");
            return CampaignNativeEndOfTurnV55.Create(terminal, turn, version, session.Context.Scenario.End.GameTurn);
        }
        var stageDeclaration = position is "land.position.operation-2.initiative-declaration" or "land.position.operation-3.initiative-declaration";
        if (stageDeclaration) QuerySuccessorStageDeclarationSource(session);
        if ((!stageDeclaration && session.PendingCheckpoint?.Key != CheckpointKey.TurnBoundary) || !admitted)
            throw new CampaignRuleNotImplementedException("Later-turn prelude requires explicit later-turn policy.");
        var predecessor = session.CurrentHistory[^1];
        var holder = CampaignGameTurn.LatestInitiativeHolder(session.CurrentHistory,
            session.CurrentSnapshot.InitiativeHolder ?? throw new InvalidOperationException("Missing initial holder."));
        var random = ExerciseSession.LatestCursor(session.CurrentSnapshot.RandomState, session.CurrentHistory);
        if (stageDeclaration || position == "land.position.operation-1.initiative-declaration")
        {
            if (audience != (holder == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth))
                throw new InvalidOperationException("Only the current initiative holder may declare.");
            return CampaignNativeInitiativeDeclarationV49.Create(predecessor, holder, actFirst, turn, version);
        }
        if (audience != CampaignActionAudience.System)
            throw new InvalidOperationException("This turn position requires System authority.");
        return predecessor switch
        {
            CampaignNativeEndOfTurnV55 end when position == "land.position.initiative-determination" =>
                CampaignNativeTurnInitiativeV56.Create(end, session.CurrentSnapshot.Setup.InitialInitiative, random, version),
            CampaignNativeTurnInitiativeV56 or CampaignNativeNoObligationTurnPhaseV57
                when position is "land.position.naval-convoy.schedule" or "land.position.naval-convoy.tactical-shipping" =>
                CampaignNativeNoObligationTurnPhaseV57.Create(predecessor, admitted, version),
            CampaignNativeInitiativeDeclarationV49 declaration when position is "land.position.operation-1.weather-determination" or "land.position.operation-2.weather-determination" or "land.position.operation-3.weather-determination" =>
                CampaignNativeWeatherDeterminationV50.Create(declaration, random, turn, version),
            CampaignNativeWeatherDeterminationV50 weather when position is "land.position.operation-1.organization" or "land.position.operation-2.organization" or "land.position.operation-3.organization" =>
                CampaignNativeNoObligationOrganizationV51.Create(weather, version),
            CampaignNativeNoObligationOrganizationV51 organization when position is "land.position.operation-1.naval-convoy-arrival" or "land.position.operation-2.naval-convoy-arrival" or "land.position.operation-3.naval-convoy-arrival" =>
                CampaignNativeNoObligationNavalConvoyArrivalV52.Create(organization, session.Context, version),
            CampaignNativeNoObligationNavalConvoyArrivalV52 arrival when position is "land.position.operation-1.commonwealth-fleet.assignment" or "land.position.operation-2.commonwealth-fleet.assignment" or "land.position.operation-3.commonwealth-fleet.assignment" =>
                CampaignNativeNoObligationFleetAssignmentV53.Create(arrival, version),
            CampaignNativeNoObligationFleetAssignmentV53 assignment when position is "land.position.operation-1.commonwealth-fleet.repair" or "land.position.operation-2.commonwealth-fleet.repair" or "land.position.operation-3.commonwealth-fleet.repair" =>
                CampaignNativeNoObligationFleetRepairV54.Create(assignment, version),
            _ => throw new InvalidOperationException("Turn prelude has no supported successor."),
        };
    }

    private static CampaignContactJournal AdvanceTurnBoundaryContacts(CampaignContactJournal contacts, object campaignEvent) =>
        campaignEvent switch
        {
            CampaignNativeEndOfTurnV55 end => contacts.AdvanceEndOfTurn(end),
            CampaignNativeTurnInitiativeV56 initiative => contacts.AdvanceTurnInitiative(initiative),
            CampaignNativeNoObligationTurnPhaseV57 phase => contacts.AdvanceNoObligationTurnPhase(phase),
            CampaignNativeInitiativeDeclarationV49 declaration => contacts.AdvanceInitiativeDeclaration(declaration),
            CampaignNativeWeatherDeterminationV50 weather => contacts.AdvanceWeatherDetermination(weather),
            CampaignNativeNoObligationOrganizationV51 organization => contacts.AdvanceNoObligationOrganization(organization),
            CampaignNativeNoObligationNavalConvoyArrivalV52 arrival => contacts.AdvanceNoObligationNavalConvoyArrival(arrival),
            CampaignNativeNoObligationFleetAssignmentV53 assignment => contacts.AdvanceNoObligationFleetAssignment(assignment),
            CampaignNativeNoObligationFleetRepairV54 repair => contacts.AdvanceNoObligationFleetRepair(repair),
            _ => throw new InvalidOperationException("Invalid turn boundary event."),
        };

    private static ExerciseReconstructionResult ReconstructTurnBoundary(ExerciseSession session,
        bool includeStreamHash, bool predecessorVerified)
    {
        var expectedHash = Hash([]);
        try
        {
            var predecessor = session.ReconstructionCheckpoint?.Predecessor
                ?? throw new InvalidCampaignHistoryException("Missing turn boundary predecessor.");
            if (!predecessorVerified && !Reconstruct(predecessor, includeStreamHash: false).IsVerified)
                throw new InvalidCampaignHistoryException("Turn boundary predecessor did not replay.");
            if (session.CurrentHistory.Count != predecessor.CurrentHistory.Count + 1
                || !session.CurrentHistory.Take(predecessor.CurrentHistory.Count).SequenceEqual(predecessor.CurrentHistory))
                throw new InvalidCampaignHistoryException("Turn boundary history does not extend its predecessor.");
            var candidate = session.RetainedTurnEvent(CheckpointKey.TurnBoundary)?.Event
                ?? throw new InvalidCampaignHistoryException("Missing retained turn event.");
            var expected = CampaignCurrentEventSerializer.Serialize(candidate, session.Context);
            expectedHash = Hash(expected);
            CampaignGameTurn.RequireCurrentGameTurn(predecessor, CampaignGameTurn.BoundaryInfo(candidate).GameTurn);
            var (audience, actFirst) = candidate is CampaignNativeInitiativeDeclarationV49 declaration
                ? (declaration.DeclaringHolder == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth,
                    declaration.FirstSide == declaration.DeclaringHolder)
                : (CampaignActionAudience.System, true);
            var regenerated = CreateTurnBoundaryEvent(predecessor, actFirst, audience);
            var replayed = CampaignCurrentEventSerializer.Serialize(regenerated, session.Context);
            var contacts = AdvanceTurnBoundaryContacts(predecessor.CurrentContacts, regenerated);
            if (!expected.AsSpan().SequenceEqual(replayed)
                || session.RetainedTurnEvent(CheckpointKey.TurnBoundary)?.World != SuccessorStageWorld(predecessor, regenerated)
                || session.CurrentContacts.AuthorityVersion != contacts.AuthorityVersion
                || session.CurrentContacts.Records.Count != contacts.Records.Count
                || session.CurrentContacts.Records.Zip(contacts.Records).Any(pair => !pair.First.AsSpan().SequenceEqual(pair.Second)))
                throw new InvalidCampaignHistoryException("Turn boundary differs from replay.");
            var streamHash = includeStreamHash
                ? HashFramed(session.CurrentHistory.Select(value => CampaignCurrentEventSerializer.Serialize(value, session.Context))) : null;
            return new ExerciseReconstructionResult(ExerciseReconstructionFailureReason.None,
                replayed, streamHash, expectedHash, Hash(replayed));
        }
        catch (Exception error) when (IsExpectedCampaignException(error) || error is KeyNotFoundException)
        {
            return new ExerciseReconstructionResult(ExerciseReconstructionFailureReason.InvalidHistory,
                null, null, expectedHash, null);
        }
    }

    internal static IReadOnlyList<CampaignOperationStageOrder> TurnStartOrders(ExerciseSession session) =>
        [.. session.CurrentSnapshot.OperationStageOrders, .. session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>().Select(declaration => declaration.ToOrder())];

    internal static (CampaignNativeNoObligationFleetRepairV54 Predecessor, CampaignWorldSnapshotV6 World) QueryTurnStartReserve(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PendingCheckpoint?.Key != CheckpointKey.TurnBoundary
            || session.RetainedTurnEvent(CheckpointKey.TurnBoundary) is not { Event: CampaignNativeNoObligationFleetRepairV54 repair } entry
            || repair.StateVersion != session.CurrentContacts.AuthorityVersion || !Equals(repair, session.CurrentHistory[^1])
            || repair.GameTurn != CampaignGameTurn.CurrentGameTurn(session)
            || SuccessorReserveOwner(session, repair.NextPositionId) != repair.FirstSide)
            throw new InvalidOperationException("Reserve requires the current stage's completed prelude.");

        // Only the original rollover predates a boundary entry carrying the settled World.
        var world = entry.World;
        if (world is null && repair.OperationStage == 1 && ClosesInitialTurn(RolloverInto(session, repair.GameTurn)))
            world = session.RetainedState<CampaignNativeRepeatAssaultRuntime>(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault)?.Release?.World;
        if (world is null || CampaignNativeCombatPaidWorldV22.Hash(world) != repair.WorldHash)
            throw new InvalidOperationException("Reserve requires the completed prelude's settled World.");
        return (repair, world);
    }
}
