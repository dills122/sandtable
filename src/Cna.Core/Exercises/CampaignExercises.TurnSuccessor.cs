using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;
using Cna.Core.Setups;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

// Successor-turn play (Turn N+1 after End of Turn): Reserve Designation, Movement and Movement completion for the
// two acting sides. Every step derives its cut from the latest accepted event and replays from its predecessor
// session; nothing here reads or writes an earlier turn's retained per-stage fields.
public static partial class CampaignExercises
{
    private static RetainedOccurrenceEvent? RolloverInto(ExerciseSession session, int turn)
    {
        var address = new OccurrenceEventAddress(CheckpointKey.TurnBoundary, turn - 1, "land.position.initiative-determination");
        var entry = session.RetainedEvents.Find(address);
        return entry?.Event is CampaignNativeEndOfTurnV55 end && end.GameTurn == address.GameTurn
            && end.NextGameTurn == turn && end.NextPositionId == address.PositionId ? entry : null;
    }

    private static bool ClosesInitialTurn(RetainedOccurrenceEvent? rollover) =>
        rollover?.Predecessor?.PendingCheckpoint?.Key == new CheckpointKey(CheckpointOccurrence.ThirdStageSecond, CheckpointMechanic.Assault);

    private static CampaignActionSubmissionRejectionReason SuccessorTurnRejection(ExerciseSession session, int turn)
    {
        var rollover = RolloverInto(session, turn);
        if (ClosesInitialTurn(rollover))
            return CampaignActionSubmissionRejectionReason.None;

        // Every stage of the turn after the second rollover is playable. A further intact
        // rollover is the next unsupported Reserve; anything else is malformed authority.
        if (rollover?.Predecessor is not { } predecessor || !IsSuccessorEndOfTurn(predecessor)
            || RolloverInto(session, turn - 1) is not { } prior)
            return CampaignActionSubmissionRejectionReason.InvalidAuthority;
        if (ClosesInitialTurn(prior))
            return CampaignActionSubmissionRejectionReason.None;
        return prior.Predecessor is { } earlier && IsSuccessorEndOfTurn(earlier)
            ? CampaignActionSubmissionRejectionReason.RuleNotImplemented
            : CampaignActionSubmissionRejectionReason.InvalidAuthority;
    }

    internal static bool IsUnsupportedSuccessorReserve(ExerciseSession session) =>
        session.PendingCheckpoint?.Key == CheckpointKey.TurnBoundary
        && session.CurrentHistory[^1] is CampaignNativeNoObligationFleetRepairV54 repair
        && SuccessorTurnRejection(session, repair.GameTurn)
            == CampaignActionSubmissionRejectionReason.RuleNotImplemented;

    private static LandSide? SuccessorReserveOwner(ExerciseSession session, string positionId, int? operationStage = null)
    {
        var turn = CampaignGameTurn.CurrentGameTurn(session);
        var positions = Cna1979LandSequence.CreateTurn(turn);
        var position = positions.SingleOrDefault(value => value.PositionId == positionId);
        if (position is not { PhaseId: LandPhaseIds.ReserveDesignation }
            || operationStage.HasValue && operationStage != position.OperationStage
            || SuccessorTurnRejection(session, turn) != CampaignActionSubmissionRejectionReason.None
            || PendingOccurrenceTable.Find(position.OperationStage, position.ActorRole, false)?.Slot != CheckpointOccurrence.TurnSuccessor)
            return null;
        var firstReserve = positions.Single(value => value.OperationStage == position.OperationStage
            && value.PhaseId == LandPhaseIds.ReserveDesignation && value.ActorRole == LandActorRole.FirstActingSide);
        var address = new OccurrenceEventAddress(CheckpointKey.TurnBoundary, turn, firstReserve.PositionId);
        if (session.RetainedEvents.Find(address)?.Event is not CampaignNativeNoObligationFleetRepairV54 order
            || order.GameTurn != turn || order.OperationStage != position.OperationStage
            || order.NextPositionId != firstReserve.PositionId)
            return null;
        return position.ActorRole == LandActorRole.FirstActingSide ? order.FirstSide : order.SecondSide;
    }

    private static LandSide? OwnerSide(CampaignActionAudience audience) => audience switch
    {
        CampaignActionAudience.Axis => LandSide.Axis,
        CampaignActionAudience.Commonwealth => LandSide.Commonwealth,
        _ => null,
    };

    internal static (object Predecessor, CampaignWorldSnapshotV6 World) QueryTurnSuccessorSource(ExerciseSession session)
    {
        if (session.IsTurnSuccessorHead)
        {
            if (session.NativeReaction is { Slot: CheckpointOccurrence.TurnSuccessor, IsOpen: false } reaction)
                return (reaction.Last, reaction.World);
            if (session.RetainedTurnEvent(CheckpointKey.TurnSuccessor) is not { Event: { } retained, World: { } retainedWorld }
                || !Equals(retained, session.CurrentHistory[^1]))
                throw new InvalidOperationException("Successor-turn event or World is missing.");
            return (retained, retainedWorld);
        }
        if (session.PendingCheckpoint?.Key is
            {
                Occurrence: CheckpointOccurrence.TurnSuccessor,
                Mechanic: CheckpointMechanic.Assault or CheckpointMechanic.Repeat
            }
            && session.CurrentHistory[^1] is CampaignNativePostCombatPassV42 pass
            && SuccessorReserveOwner(session, pass.NextPositionId) is not null)
            return (pass, SettledSuccessorWorld(session));
        var (repair, world) = QueryTurnStartReserve(session);
        return (repair, world);
    }

    private static CampaignWorldSnapshotV6 SettledSuccessorWorld(ExerciseSession session)
    {
        var owner = OccurrenceAssaultOwnership.Select(session, OccurrenceAssaultSelection.PostCombatRead, out var repeat);
        return repeat?.World ?? owner?.Runtime.Release?.World
            ?? throw new InvalidOperationException("Post-Combat requires the settled successor World.");
    }

    private static (object Event, CampaignWorldSnapshotV6? World, CampaignContactJournal Contacts) ReplayTurnSuccessor(
        ExerciseSession predecessor, object candidate)
    {
        var (source, world) = QueryTurnSuccessorSource(predecessor);
        var orders = TurnStartOrders(predecessor);
        var turn = CampaignGameTurn.CurrentGameTurn(predecessor);
        var version = predecessor.CurrentContacts.AuthorityVersion;
        switch (candidate)
        {
            case CampaignNativeSecondReserveV43 reserve:
                {
                    var (replayed, result) = CampaignNativeSecondReserveV43.Create(source, world, predecessor.Context,
                        orders, reserve.Side, reserve.ElementId, turn, version);
                    return (replayed, result, predecessor.CurrentContacts.AdvanceSecondReserve(replayed));
                }
            case CampaignNativeSecondMoveV44 move:
                {
                    var (replayed, result) = CampaignNativeSecondMoveV44.Create(source, world, predecessor.Context, orders,
                        predecessor.CurrentContacts, move.Side, turn, move.ElementId, move.ActionId,
                        predecessor.CurrentSnapshot.RulesetHash);
                    return (replayed, result, predecessor.CurrentContacts.AppendNativeSecondMove(world, result, replayed, predecessor.Context));
                }
            case CampaignNativeSecondMovementCompletedV45 completion:
                {
                    var replayed = CampaignNativeSecondMovementCompletedV45.Create(source, world, predecessor.Context,
                        orders, completion.Side, turn, version);
                    return (replayed, world, predecessor.CurrentContacts.AdvanceSecondMovementCompletion(replayed));
                }
            case CampaignNativeSecondBreakdownV46:
                {
                    var replayed = CampaignNativeSecondBreakdownV46.CreateForTurnSuccessor(predecessor);
                    return (replayed, world, predecessor.CurrentContacts.AdvanceSecondBreakdown(replayed));
                }
            default:
                throw new InvalidCampaignHistoryException("Unsupported successor-turn event.");
        }
    }

    private static ExerciseStepResult AcceptTurnSuccessor(ExerciseSession session, object candidate,
        CampaignActionAudience audience, string actionId)
    {
        var (campaignEvent, world, contacts) = ReplayTurnSuccessor(session, candidate);
        var key = campaignEvent is CampaignNativeSecondBreakdownV46 ? CheckpointKey.TurnSuccessorBreakdown : CheckpointKey.TurnSuccessor;
        var next = session.WithTurnEvent(key, campaignEvent, contacts, world);
        var bytes = CampaignCurrentEventSerializer.Serialize(campaignEvent, session.Context);
        var checkpoint = QueryCheckpoint(next);
        var receipt = new CampaignActionAcceptanceReceipt(checkpoint.CampaignId, session.CurrentContacts.AuthorityVersion,
            checkpoint.StateVersion, checkpoint.PositionId, audience, actionId);
        return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
    }

    internal static ExerciseStepResult SubmitSuccessorReserve(ExerciseSession session, CampaignActionSubmission submission, int? operationStage = null) =>
        SubmitTurnStartReserve(session, submission, operationStage) ?? ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.RuleNotImplemented);

    private static ExerciseStepResult? SubmitTurnStartReserve(ExerciseSession session, CampaignActionSubmission submission, int? operationStage)
    {
        if (session.CurrentHistory.Count == 0 || session.CurrentHistory[^1] is not (CampaignNativeNoObligationFleetRepairV54 or CampaignNativePostCombatPassV42
            or CampaignNativeSecondReserveV43 { Completed: false })
            || !Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(session.CurrentSnapshot.Setup))
            return null;
        if (!CampaignActionContractValidator.IsValidSubmission(submission))
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidSubmission);
        var checkpoint = QueryCheckpoint(session);
        if (SuccessorReserveOwner(session, checkpoint.PositionId, operationStage) is not { } side) return null;
        if (submission.CampaignId != checkpoint.CampaignId)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.CampaignMismatch);
        if (submission.ExpectedStateVersion != checkpoint.StateVersion)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.StaleState);
        if (submission.ExpectedPositionId != checkpoint.PositionId)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.UnexpectedPosition);
        try
        {
            if (OwnerSide(submission.Audience) != side)
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.ActionNotLegal);
            var (source, world) = QueryTurnSuccessorSource(session);
            var candidates = StageEntryReserveCandidates(session, world, side)
                .SingleOrDefault(value => value.ActionId == submission.ActionId);
            if (candidates is null) return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.ActionNotLegal);
            var (reserve, _) = CampaignNativeSecondReserveV43.Create(source, world, session.Context, TurnStartOrders(session),
                side, candidates is DesignateReserveAction designated ? designated.ElementId : null,
                CampaignGameTurn.CurrentGameTurn(session), session.CurrentContacts.AuthorityVersion);
            return AcceptTurnSuccessor(session, reserve, submission.Audience, submission.ActionId);
        }
        catch (CampaignRuleNotImplementedException)
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.RuleNotImplemented); }
        catch (Exception error) when (IsExpectedCampaignException(error))
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority); }
    }

    internal static CampaignActionCandidate[] StageEntryReserveCandidates(ExerciseSession session,
        CampaignWorldSnapshotV6 world, LandSide side) =>
        session.Context.ArtifactV6!.Definition.LegacyDefinition.Elements
            .Where(element => CampaignNativeSecondReserveV43.CanDesignate(world, element, side))
            .Select(element => (CampaignActionCandidate)new DesignateReserveAction(element.ElementId))
            .Append(new CompleteReserveDesignationAction()).ToArray();

    private static CampaignLegalActionQueryResult QueryTurnStartReserveActions(ExerciseSession session,
        CampaignActionAudience audience)
    {
        if (!Enum.IsDefined(audience))
            return CampaignLegalActionQueryResult.Rejected(CampaignLegalActionQueryRejectionReason.InvalidAudience);
        var checkpoint = QueryCheckpoint(session);
        if (!Cna1979BreakdownSetupCatalog.AdmitsLaterTurnPasses(session.CurrentSnapshot.Setup))
            return CampaignLegalActionQueryResult.Rejected(CampaignLegalActionQueryRejectionReason.InvalidState);
        if (SuccessorReserveOwner(session, checkpoint.PositionId, operationStage: 1) is not { } side)
            return CampaignLegalActionQueryResult.Rejected(session.PendingCheckpoint?.Key == CheckpointKey.TurnSuccessor
                ? CampaignLegalActionQueryRejectionReason.UnsupportedOpening
                : CampaignLegalActionQueryRejectionReason.InvalidState);
        var (_, world) = QueryTurnSuccessorSource(session);
        var candidates = OwnerSide(audience) == side
            ? StageEntryReserveCandidates(session, world, side) : [];
        return CampaignLegalActionQueryResult.Success(new CampaignLegalActionSet(checkpoint.CampaignId,
            checkpoint.StateVersion, checkpoint.RulesetHash, checkpoint.PositionId, audience, candidates,
            CampaignLegalActionSet.CombatExercisePolicyId));
    }

    internal static CampaignContactOwnerMovementCut QueryTurnSuccessorMovementCut(ExerciseSession session,
        LandSide side, string elementId)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!session.IsTurnSuccessorHead)
            throw new InvalidOperationException("Successor-turn Movement requires a successor-turn cut.");
        var (source, world) = QueryTurnSuccessorSource(session);
        var (_, _, position) = CampaignNativeSecondMoveV44.Source(source, world, session.Context,
            TurnStartOrders(session), side, CampaignGameTurn.CurrentGameTurn(session), session.CurrentContacts.AuthorityVersion);
        return CampaignContactOwnerMovementCut.ProjectSecondMovement(world, position, session.Context,
            session.CurrentContacts, side, elementId);
    }

    internal static ExerciseStepResult SubmitTurnSuccessorMovement(ExerciseSession session,
        CampaignActionAudience audience, string actionId, string elementId)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            if (!session.IsTurnSuccessorHead || OwnerSide(audience) is not { } side)
                throw new InvalidOperationException("Successor-turn Movement requires a successor-turn cut and an owner.");
            var (source, world) = QueryTurnSuccessorSource(session);
            var (move, _) = CampaignNativeSecondMoveV44.Create(source, world, session.Context, TurnStartOrders(session),
                session.CurrentContacts, side, CampaignGameTurn.CurrentGameTurn(session), elementId, actionId,
                session.CurrentSnapshot.RulesetHash);
            return AcceptTurnSuccessor(session, move, audience, actionId);
        }
        catch (CampaignRuleNotImplementedException)
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.RuleNotImplemented); }
        catch (Exception error) when (IsExpectedCampaignException(error))
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority); }
    }

    internal static ExerciseStepResult CompleteTurnSuccessorMovement(ExerciseSession session,
        CampaignActionAudience audience, string actionId)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            if (!session.IsTurnSuccessorHead || OwnerSide(audience) is not { } side)
                throw new InvalidOperationException("Successor-turn Movement completion requires a successor-turn cut and an owner.");
            var (source, world) = QueryTurnSuccessorSource(session);
            var completed = CampaignNativeSecondMovementCompletedV45.Create(source, world, session.Context,
                TurnStartOrders(session), side, CampaignGameTurn.CurrentGameTurn(session), session.CurrentContacts.AuthorityVersion);
            return AcceptTurnSuccessor(session, completed, audience, actionId);
        }
        catch (CampaignRuleNotImplementedException)
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.RuleNotImplemented); }
        catch (Exception error) when (IsExpectedCampaignException(error))
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority); }
    }

    private static (CampaignWorldSnapshotV6 World, LandSequencePosition Position)
        QueryTurnSuccessorCombatWorldAndPosition(ExerciseSession session)
    {
        var breakdown = session.RetainedEvent<CampaignNativeSecondBreakdownV46>(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.Breakdown)
            ?? throw new InvalidOperationException("Successor selection requires a completed Breakdown.");
        var world = session.RetainedWorld(CheckpointOccurrence.TurnSuccessor, CheckpointMechanic.Breakdown)
            ?? throw new InvalidOperationException("Successor selection requires a retained World.");
        var catalog = Cna1979LandSequenceV4.CreateTurn(CampaignGameTurn.CurrentGameTurn(session))
            .Single(value => value.PositionId == breakdown.NextPositionId);
        return (world, new LandSequencePosition(catalog.ContractVersion, catalog.PositionId, catalog.GameTurn,
            catalog.OperationStage, catalog.StageId, catalog.PhaseId, catalog.SegmentId, catalog.StepId,
            catalog.ActorRole, breakdown.Side, catalog.Sources));
    }

    private static ExerciseStepResult SubmitTurnSuccessorSelection(ExerciseSession session,
        CampaignActionSubmission submission, string actingElementId)
    {
        if (session.PendingCheckpoint?.Key != CheckpointKey.TurnSuccessorBreakdown
            || session.Context.ArtifactV6 is not { } artifact
            || !CampaignSnapshotV11Admission.IsValid(session.CurrentSnapshot, artifact, session.Context.Scenario))
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        var checkpoint = QueryCheckpoint(session);
        if (submission.CampaignId != checkpoint.CampaignId)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.CampaignMismatch);
        if (submission.ExpectedStateVersion != checkpoint.StateVersion)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.StaleState);
        if (submission.ExpectedPositionId != checkpoint.PositionId)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.UnexpectedPosition);
        if (OwnerSide(submission.Audience) is not { } side)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.ActionNotLegal);
        try
        {
            var cut = QueryContactOwnerCombatCut(session, side, actingElementId);
            if (!cut.AssaultOffers.Any(offer => offer.ActionId == submission.ActionId)
                && cut.FinishOffer?.ActionId != submission.ActionId)
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.ActionNotLegal);
            var (world, position) = QueryTurnSuccessorCombatWorldAndPosition(session);
            var selected = CampaignNativeSecondCombatDecisionStateV47.Select(world, position,
                session.CurrentSnapshot, ExerciseSession.LatestCursor(session.CurrentSnapshot.RandomState, session.CurrentHistory),
                session.Context, session.CurrentContacts, side, actingElementId, submission.ActionId);
            var contacts = session.CurrentContacts.AdvanceSecondCombatSelection(selected.Decision);
            var next = session.WithTurnSuccessorCombatSelection(selected, contacts);
            var bytes = selected.Decision.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(selected.CampaignId, selected.Decision.PriorStateVersion,
                selected.StateVersion, selected.Decision.PositionId, submission.Audience, submission.ActionId);
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
        }
        catch (CampaignRuleNotImplementedException)
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.RuleNotImplemented); }
        catch (Exception error) when (IsExpectedCampaignException(error))
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority); }
    }

    internal static ExerciseStepResult CompleteTurnSuccessorBreakdown(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        try
        {
            var transition = CampaignNativeSecondBreakdownV46.CreateForTurnSuccessor(session);
            return AcceptTurnSuccessor(session, transition, CampaignActionAudience.System,
                $"sha256:{Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(transition.SerializeCanonical()))}");
        }
        catch (Exception error) when (IsExpectedCampaignException(error))
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority); }
    }

    private static ExerciseReconstructionResult ReconstructSuccessorRepeat(ExerciseSession session, bool includeStreamHash, bool predecessorVerified)
    {
        var expectedHash = Hash([]);
        try
        {
            var retained = session.RetainedRoleEntry(CheckpointKey.TurnSuccessorRepeat)
                ?? throw new InvalidCampaignHistoryException("Missing successor Repeat event.");
            var predecessor = retained.Predecessor ?? throw new InvalidCampaignHistoryException("Missing successor Repeat predecessor.");
            if (!predecessorVerified && !Reconstruct(predecessor, includeStreamHash: false).IsVerified)
                throw new InvalidCampaignHistoryException("Successor Repeat predecessor did not replay.");
            var candidate = retained.Event ?? throw new InvalidCampaignHistoryException("Missing successor Repeat head.");
            var expected = CampaignCurrentEventSerializer.Serialize(candidate, session.Context);
            expectedHash = Hash(expected);
            var anchor = predecessor.SuccessorRepeat ?? throw new InvalidCampaignHistoryException("Missing successor Repeat anchor.");
            var actual = anchor.Advance(predecessor, candidate).Runtime;
            var current = session.SuccessorRepeat?.Runtime ?? throw new InvalidCampaignHistoryException("Missing successor Repeat runtime.");
            var bytes = CampaignCurrentEventSerializer.Serialize(actual.Events[^1], session.Context);
            if (!expected.AsSpan().SequenceEqual(bytes) || current.World != actual.World
                || session.CurrentContacts.AuthorityVersion != actual.Contacts.AuthorityVersion
                || session.CurrentContacts.Records.Count != actual.Contacts.Records.Count
                || session.CurrentContacts.Records.Zip(actual.Contacts.Records).Any(pair => !pair.First.AsSpan().SequenceEqual(pair.Second)))
                throw new InvalidCampaignHistoryException("Successor Repeat differs from replay.");
            var streamHash = includeStreamHash ? HashFramed(session.CurrentHistory.Select(value => CampaignCurrentEventSerializer.Serialize(value, session.Context))) : null;
            return new ExerciseReconstructionResult(ExerciseReconstructionFailureReason.None, bytes, streamHash, expectedHash, Hash(bytes));
        }
        catch (Exception error) when (IsExpectedCampaignException(error) || error is KeyNotFoundException)
        { return new ExerciseReconstructionResult(ExerciseReconstructionFailureReason.InvalidHistory, null, null, expectedHash, null); }
    }

    private static ExerciseReconstructionResult ReconstructTurnSuccessor(ExerciseSession session, CheckpointKey key,
        bool includeStreamHash, bool predecessorVerified)
    {
        var expectedHash = Hash([]);
        try
        {
            var predecessor = session.ReconstructionCheckpoint?.Predecessor
                ?? throw new InvalidCampaignHistoryException("Missing successor-turn predecessor.");
            if (!predecessorVerified && !Reconstruct(predecessor, includeStreamHash: false).IsVerified)
                throw new InvalidCampaignHistoryException("Successor-turn predecessor did not replay.");
            if (session.CurrentHistory.Count != predecessor.CurrentHistory.Count + 1
                || !session.CurrentHistory.Take(predecessor.CurrentHistory.Count).SequenceEqual(predecessor.CurrentHistory))
                throw new InvalidCampaignHistoryException("Successor-turn history does not extend its predecessor.");
            var candidate = session.RetainedTurnEvent(key)?.Event
                ?? throw new InvalidCampaignHistoryException("Missing retained turn event.");
            var expected = CampaignCurrentEventSerializer.Serialize(candidate, session.Context);
            expectedHash = Hash(expected);
            var (regenerated, world, contacts) = ReplayTurnSuccessor(predecessor, candidate);
            var replayed = CampaignCurrentEventSerializer.Serialize(regenerated, session.Context);
            if (!expected.AsSpan().SequenceEqual(replayed) || session.RetainedTurnEvent(key)?.World != world
                || session.CurrentContacts.AuthorityVersion != contacts.AuthorityVersion
                || session.CurrentContacts.Records.Count != contacts.Records.Count
                || session.CurrentContacts.Records.Zip(contacts.Records).Any(pair => !pair.First.AsSpan().SequenceEqual(pair.Second)))
                throw new InvalidCampaignHistoryException("Successor-turn event differs from replay.");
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
}
