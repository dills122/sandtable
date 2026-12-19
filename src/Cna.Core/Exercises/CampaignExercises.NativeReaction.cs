using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Rules;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

// E4b (#655) slice R2: native Reaction Query/Submit/Reconstruct over World V6. The turn is always derived
// from accepted history (CampaignGameTurn); no stage or turn literal appears in this file.
public static partial class CampaignExercises
{
    internal static CampaignOperationStageWeather NativeReactionWeather(ExerciseSession session, int gameTurn, int stage)
    {
        if (session.CurrentHistory.OfType<CampaignNativeWeatherDeterminationV50>()
                .LastOrDefault(value => value.GameTurn == gameTurn && value.OperationStage == stage) is { } determined)
            return new CampaignOperationStageWeather(CampaignOperationStageWeather.CurrentContractVersion,
                determined.GameTurn, determined.OperationStage, determined.DeterminingSide, determined.Season,
                determined.FirstDie, determined.SecondDie, determined.Kind, determined.Scope, determined.LocationDie,
                determined.AffectedAreas, 0, 0, 0);
        return session.CurrentSnapshot.OperationStageWeather.SingleOrDefault(value =>
                value.GameTurn == gameTurn && value.OperationStage == stage)
            ?? throw new InvalidOperationException("Reaction requires the accepted Weather of its Operation Stage.");
    }

    private static (NativeReactionCut Cut, CampaignNativeReactionCut Bound, int GameTurn, CampaignOperationStageWeather Weather)
        BindNativeReaction(ExerciseSession session)
    {
        var cut = session.NativeReaction is { IsOpen: true } open ? open
            : throw new InvalidOperationException("No native Reaction window is open.");
        var gameTurn = CampaignGameTurn.CurrentGameTurn(session);
        var weather = NativeReactionWeather(session, gameTurn, cut.Window!.ReactingPosition.SuspendedMovementPosition.OperationStage);
        var bound = CampaignNativeReactionCut.Bind(cut.Last, cut.World, session.Context,
            gameTurn, session.CurrentSnapshot.RulesetHash, weather, cut.WindowId);
        return (cut, bound, gameTurn, weather);
    }

    internal static CampaignLegalActionQueryResult QueryNativeReaction(ExerciseSession session, CampaignActionAudience audience)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!Enum.IsDefined(audience))
            return CampaignLegalActionQueryResult.Rejected(CampaignLegalActionQueryRejectionReason.InvalidAudience);
        try
        {
            var (cut, bound, _, _) = BindNativeReaction(session);
            if (cut.StateVersion != session.CurrentContacts.AuthorityVersion)
                return CampaignLegalActionQueryResult.Rejected(CampaignLegalActionQueryRejectionReason.InvalidState);
            return CampaignLegalActionQueryResult.Success(new CampaignLegalActionSet(session.CurrentSnapshot.CampaignId,
                cut.StateVersion, session.CurrentSnapshot.RulesetHash, cut.PositionId, audience,
                CampaignNativeReactionActions.Derive(bound, audience)));
        }
        catch (Exception error) when (IsExpectedCampaignException(error))
        { return CampaignLegalActionQueryResult.Rejected(CampaignLegalActionQueryRejectionReason.InvalidState); }
    }

    internal static ExerciseStepResult SubmitNativeReaction(ExerciseSession session, CampaignActionSubmission submission)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(submission);
        try
        {
            var (cut, bound, _, _) = BindNativeReaction(session);
            if (submission.ContractVersion != CampaignActionSubmission.CurrentContractVersion
                || !Enum.IsDefined(submission.Audience))
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidSubmission);
            if (submission.CampaignId != session.CurrentSnapshot.CampaignId)
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.CampaignMismatch);
            if (submission.ExpectedStateVersion != cut.StateVersion || cut.StateVersion != session.CurrentContacts.AuthorityVersion)
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.StaleState);
            if (submission.ExpectedPositionId != cut.PositionId)
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.UnexpectedPosition);
            // #726 L2: the submission is admitted by the same cut that advertised it, and the event
            // factory takes the admitted option. An unadvertised id keeps its ActionNotLegal refusal.
            if (CampaignNativeReactionDecisionCut.Bind(bound, submission.Audience).Admit(submission.ActionId).Option
                is not { } candidate)
                return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.ActionNotLegal);
            ExerciseSession next;
            byte[] bytes;
            long prior;
            long version;
            if (candidate.Choice is CampaignNativeReactionChoice.Move)
            {
                var (moved, result) = CampaignNativeReactionMoveV59.Create(candidate);
                var contacts = session.CurrentContacts.AppendNativeReactionMove(cut.World, result, moved, session.Context);
                next = session.WithNativeReactionEvent(moved, contacts, result);
                (bytes, prior, version) = (moved.SerializeCanonical(), moved.PriorStateVersion, moved.StateVersion);
            }
            else
            {
                var closed = CampaignNativeReactionClosedV60.Create(candidate);
                next = session.WithNativeReactionEvent(closed, session.CurrentContacts.AdvanceNativeReactionClosed(closed));
                (bytes, prior, version) = (closed.SerializeCanonical(), closed.PriorStateVersion, closed.StateVersion);
            }
            var receipt = new CampaignActionAcceptanceReceipt(session.CurrentSnapshot.CampaignId, prior, version,
                cut.PositionId, submission.Audience, candidate.ActionId);
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
        }
        catch (Exception error) when (IsExpectedCampaignException(error))
        { return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority); }
    }

    // Replays the V59/V60 at the head of `completedSession` from its predecessor cut.
    internal static ExerciseReconstructionResult ReconstructNativeReaction(ExerciseSession completedSession,
        bool includeStreamHash, bool predecessorVerified)
    {
        var last = completedSession.CurrentHistory[^1];
        var expectedHash = string.Empty;
        try
        {
            var expected = CampaignCurrentEventSerializer.Serialize(last, completedSession.Context);
            expectedHash = Hash(expected);
            var predecessor = completedSession.ReconstructionCheckpoint?.Predecessor
                ?? throw new InvalidCampaignHistoryException("Native Reaction event has no predecessor.");
            if (!predecessorVerified && !Reconstruct(predecessor, includeStreamHash: false).IsVerified)
                throw new InvalidCampaignHistoryException("Native Reaction predecessor did not replay.");
            var (cut, bound, _, _) = BindNativeReaction(predecessor);
            byte[] bytes;
            CampaignWorldSnapshotV6 world;
            CampaignContactJournal contacts;
            switch (last)
            {
                case CampaignNativeReactionMoveV59 moved:
                    var (replayedMove, result) = CampaignNativeReactionMoveV59.Create(
                        CampaignNativeReactionDecisionCut.RequireRecordedMove(bound, moved.OpportunityId,
                            moved.DestinationLocationId));
                    bytes = replayedMove.SerializeCanonical();
                    world = result;
                    contacts = predecessor.CurrentContacts.AppendNativeReactionMove(cut.World, result, replayedMove, predecessor.Context);
                    break;
                case CampaignNativeReactionClosedV60 closed:
                    var replayedClose = CampaignNativeReactionClosedV60.Create(
                        CampaignNativeReactionDecisionCut.RequireRecordedClose(bound, closed.CloseKind,
                            closed.OpportunityId));
                    bytes = replayedClose.SerializeCanonical();
                    world = cut.World;
                    contacts = predecessor.CurrentContacts.AdvanceNativeReactionClosed(replayedClose);
                    break;
                default:
                    throw new InvalidCampaignHistoryException("Native Reaction head is not a Reaction event.");
            }
            var current = completedSession.NativeReaction
                ?? throw new InvalidCampaignHistoryException("Native Reaction head lost its window.");
            if (!expected.AsSpan().SequenceEqual(bytes)
                || CampaignNativeCombatPaidWorldV22.Hash(current.World) != CampaignNativeCombatPaidWorldV22.Hash(world)
                || completedSession.CurrentContacts.AuthorityVersion != contacts.AuthorityVersion
                || completedSession.CurrentContacts.Records.Count != contacts.Records.Count
                || completedSession.CurrentContacts.Records.Zip(contacts.Records)
                    .Any(pair => !pair.First.AsSpan().SequenceEqual(pair.Second)))
                throw new InvalidCampaignHistoryException("Native Reaction event differs from replay.");
            var streamHash = includeStreamHash
                ? HashFramed(completedSession.CurrentHistory.Select(value => CampaignCurrentEventSerializer.Serialize(value, completedSession.Context))) : null;
            return new ExerciseReconstructionResult(ExerciseReconstructionFailureReason.None,
                bytes, streamHash, expectedHash, Hash(bytes));
        }
        catch (Exception error) when (error is System.Text.Json.JsonException or InvalidCampaignHistoryException
            or ArgumentException or InvalidOperationException)
        { return new ExerciseReconstructionResult(ExerciseReconstructionFailureReason.InvalidHistory, null, null, expectedHash, null); }
    }
}
