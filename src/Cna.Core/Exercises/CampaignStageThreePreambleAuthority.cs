using System.Security.Cryptography;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Rules;

namespace Cna.Core.Exercises;

/// <summary>Forward authority for the existing Stage 3 preamble events.</summary>
internal static class CampaignStageThreePreambleAuthority
{
    internal static CampaignNativePostCombatPassV42 QueryStageThreeInitiativeDeclarationSource(ExerciseSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        // A retained post-combat pass alone is not enough: only the exact
        // Stage 3 declaration position may advance into the next stage.
        if (CampaignExercises.QueryCheckpoint(session).PositionId != "land.position.operation-3.initiative-declaration")
            throw new InvalidOperationException("Stage 3 Initiative Declaration is not available at this position.");
        if (session.CurrentHistory.LastOrDefault() is not CampaignNativePostCombatPassV42 predecessor
            || predecessor.StateVersion != session.CurrentContacts.AuthorityVersion)
            throw new InvalidOperationException("Initiative Declaration requires the latest completed terminal pass.");
        return predecessor;
    }

    internal static ExerciseStepResult SubmitStageThreeInitiativeDeclaration(ExerciseSession session,
        CampaignActionAudience audience, string actionId, bool actFirst) =>
        Complete(session, new CheckpointKey(CheckpointOccurrence.StageEntrySecond, CheckpointMechanic.Assault), current =>
        {
            var predecessor = QueryStageThreeInitiativeDeclarationSource(current);

            var side = audience switch
            {
                CampaignActionAudience.Axis => LandSide.Axis,
                CampaignActionAudience.Commonwealth => LandSide.Commonwealth,
                _ => throw new InvalidOperationException("Initiative Declaration requires an owner."),
            };
            var holder = CampaignGameTurn.LatestInitiativeHolder(current.CurrentHistory,
                current.CurrentSnapshot.InitiativeHolder
                    ?? throw new InvalidOperationException("Initiative Declaration requires a resolved holder."));
            if (side != holder)
                throw new InvalidOperationException("Only the initiative holder may declare.");

            var declared = CampaignNativeInitiativeDeclarationV49.Create(predecessor, holder, actFirst,
                CampaignGameTurn.CurrentGameTurn(current), current.CurrentContacts.AuthorityVersion);
            var contacts = current.CurrentContacts.AdvanceInitiativeDeclaration(declared);
            var next = current.WithPreambleEvent(CheckpointOccurrence.Stage3Preamble, declared, contacts);
            var bytes = declared.SerializeCanonical();
            var receipt = new CampaignActionAcceptanceReceipt(declared.CampaignId, declared.PriorStateVersion,
                declared.StateVersion, declared.NextPositionId, audience, actionId);
            return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
        });

    internal static ExerciseStepResult CompleteStageThreeOrganization(ExerciseSession session) =>
        Complete(session, new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather), static current =>
        {
            var resolved = CampaignNativeNoObligationOrganizationV51.Create(
                current.RetainedEvent<CampaignNativeWeatherDeterminationV50>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Weather)!, current.CurrentContacts.AuthorityVersion);
            var contacts = current.CurrentContacts.AdvanceNoObligationOrganization(resolved);
            var next = current.WithPreambleEvent(CheckpointOccurrence.Stage3Preamble, resolved, contacts);
            return Accepted(next, resolved.CampaignId, resolved.PriorStateVersion, resolved.StateVersion,
                resolved.NextPositionId, resolved.SerializeCanonical());
        });

    internal static ExerciseStepResult CompleteStageThreeNavalConvoyArrival(ExerciseSession session) =>
        Complete(session, new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization), static current =>
        {
            var resolved = CampaignNativeNoObligationNavalConvoyArrivalV52.Create(
                current.RetainedEvent<CampaignNativeNoObligationOrganizationV51>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.Organization)!, current.Context, current.CurrentContacts.AuthorityVersion);
            var contacts = current.CurrentContacts.AdvanceNoObligationNavalConvoyArrival(resolved);
            var next = current.WithPreambleEvent(CheckpointOccurrence.Stage3Preamble, resolved, contacts);
            return Accepted(next, resolved.CampaignId, resolved.PriorStateVersion, resolved.StateVersion,
                resolved.NextPositionId, resolved.SerializeCanonical());
        });

    internal static ExerciseStepResult CompleteStageThreeFleetAssignment(ExerciseSession session) =>
        Complete(session, new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival), static current =>
        {
            var resolved = CampaignNativeNoObligationFleetAssignmentV53.Create(
                current.RetainedEvent<CampaignNativeNoObligationNavalConvoyArrivalV52>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.NavalConvoyArrival)!, current.CurrentContacts.AuthorityVersion);
            var contacts = current.CurrentContacts.AdvanceNoObligationFleetAssignment(resolved);
            var next = current.WithPreambleEvent(CheckpointOccurrence.Stage3Preamble, resolved, contacts);
            return Accepted(next, resolved.CampaignId, resolved.PriorStateVersion, resolved.StateVersion,
                resolved.NextPositionId, resolved.SerializeCanonical());
        });

    internal static ExerciseStepResult CompleteStageThreeFleetRepair(ExerciseSession session) =>
        Complete(session, new CheckpointKey(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment), static current =>
        {
            var resolved = CampaignNativeNoObligationFleetRepairV54.Create(
                current.RetainedEvent<CampaignNativeNoObligationFleetAssignmentV53>(CheckpointOccurrence.Stage3Preamble, CheckpointMechanic.FleetAssignment)!, current.CurrentContacts.AuthorityVersion);
            var contacts = current.CurrentContacts.AdvanceNoObligationFleetRepair(resolved);
            var next = current.WithPreambleEvent(CheckpointOccurrence.Stage3Preamble, resolved, contacts);
            return Accepted(next, resolved.CampaignId, resolved.PriorStateVersion, resolved.StateVersion,
                resolved.NextPositionId, resolved.SerializeCanonical());
        });

    private static ExerciseStepResult Complete(ExerciseSession session, CheckpointKey expectedKey,
        Func<ExerciseSession, ExerciseStepResult> complete)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.PendingCheckpoint?.Key != expectedKey)
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);

        try
        {
            return complete(session);
        }
        catch (Exception error) when (error is ArgumentException or ArithmeticException
            or InvalidCampaignHistoryException or InvalidOperationException or JsonException)
        {
            return ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
        }
    }

    private static ExerciseStepResult Accepted(ExerciseSession next, string campaignId, long priorStateVersion,
        long stateVersion, string nextPositionId, byte[] bytes)
    {
        var receipt = new CampaignActionAcceptanceReceipt(campaignId, priorStateVersion,
            stateVersion, nextPositionId, CampaignActionAudience.System,
            "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)));
        return ExerciseStepResult.Accepted(next, new ExerciseStepEvidence(receipt, bytes, bytes));
    }
}
