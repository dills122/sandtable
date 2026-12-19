using Cna.Core.Campaigns;
using Cna.Core.Legality;
using Cna.Core.Rules;

namespace Cna.Core.Actions;

// E4b (#655): native Reaction legal actions over World V6. The window (and its frozen opportunities)
// is the one opened by the trigger move from the pre-move World; nothing here reads a legacy snapshot.
internal static class CampaignNativeReactionActions
{
    internal static LandSide? Owner(CampaignActionAudience audience) => audience switch
    {
        CampaignActionAudience.Axis => LandSide.Axis,
        CampaignActionAudience.Commonwealth => LandSide.Commonwealth,
        _ => null,
    };

    // The advertised capabilities are the executable options of the decision cut, in its order.
    internal static CampaignActionCandidate[] Derive(CampaignNativeReactionCut cut, CampaignActionAudience audience) =>
        CampaignNativeReactionDecisionCut.Bind(cut, audience).Candidates;
}

// #726 L2: the one Reaction legality predicate for one audience at one bound window. Query advertises
// Candidates; Submit and replay obtain the option an event factory requires only through admission.
internal sealed class CampaignNativeReactionDecisionCut
    : DecisionCut<CampaignNativeReactionDecisionCut, CampaignNativeReactionChoice>
{
    private CampaignNativeReactionDecisionCut(CampaignNativeReactionCut bound, CampaignActionAudience audience,
        List<(DecisionOption<CampaignNativeReactionChoice> Option, CampaignActionCandidate Candidate)> entries)
    {
        Bound = bound;
        Audience = audience;
        Options = [.. entries.Select(entry => entry.Option)];
        Candidates = [.. entries.Where(entry => entry.Option.Support == OptionSupport.Executable)
            .Select(entry => entry.Candidate)];
    }

    internal CampaignNativeReactionCut Bound { get; }
    internal CampaignActionAudience Audience { get; }
    internal override DecisionKind Kind => DecisionKind.Reaction;
    internal override long AuthorityVersion => Bound.Version;
    internal override IReadOnlyList<DecisionOption<CampaignNativeReactionChoice>> Options { get; }

    /// <summary>The advertised capabilities: the executable options, in derivation order.</summary>
    internal CampaignActionCandidate[] Candidates { get; }

    internal static CampaignNativeReactionDecisionCut Bind(CampaignNativeReactionCut cut, CampaignActionAudience audience)
    {
        ArgumentNullException.ThrowIfNull(cut);
        var window = cut.Window;
        var windowId = window.WindowId.Value;
        var unresolved = window.FrozenOpportunities
            .Where(value => !window.ResolvedOpportunityIds.Contains(value.OpportunityId)).ToArray();
        // V60 closure uses source eligibility, not supported move count. Keep Decline (or
        // Complete for an active participant) available even if D6 filters every move.
        var anyOptions = unresolved.Any(value => cut.MoveOptions(value).Length > 0);
        var active = window.ActiveOpportunityId;
        var entries = new List<(DecisionOption<CampaignNativeReactionChoice>, CampaignActionCandidate)>();
        void Add(CampaignActionCandidate candidate, CampaignNativeReactionChoice choice,
            OptionSupport support = OptionSupport.Executable) =>
            entries.Add((new(candidate.ActionId, support, choice), candidate));
        void AddClose(CampaignActionCandidate candidate, CampaignNativeReactionCloseKind kind,
            CampaignReactionOpportunityId? participant = null) =>
            Add(candidate, new CampaignNativeReactionChoice.Close(kind, participant));

        if (audience == CampaignActionAudience.System)
        {
            if (active is null && !anyOptions)
                AddClose(new CloseReactionWindowNoEligibleAction(windowId), CampaignNativeReactionCloseKind.NoEligibleReactor);
            else
            {
                AddClose(new CloseReactionWindowUnavailableAction(windowId), CampaignNativeReactionCloseKind.ScriptedUnavailable);
                AddClose(new CloseReactionWindowTimeoutAction(windowId), CampaignNativeReactionCloseKind.Timeout);
            }
        }
        // Only the reacting side sees (or may act on) the window; the phasing side is waiting.
        else if (CampaignNativeReactionActions.Owner(audience) == window.ReactingSide)
        {
            foreach (var opportunity in unresolved)
                foreach (var option in cut.MoveOptions(opportunity))
                    // #716 (D6): a move that would open another window is source-legal but unsupported.
                    // It stays an option of the cut so that its refusal is explicit, and is never advertised.
                    Add(new MoveReactingElementAction(windowId, opportunity.OpportunityId.Value,
                            option.OriginLocationId, option.DestinationLocationId, option.CostBreakdown),
                        new CampaignNativeReactionChoice.Move(opportunity, option),
                        cut.ProjectMove(opportunity, option).WouldOpenWindow
                            ? OptionSupport.RuleNotImplemented : OptionSupport.Executable);
            if (active is null)
            {
                if (anyOptions) AddClose(new DeclineReactionWindowAction(windowId), CampaignNativeReactionCloseKind.PlayerDecline);
            }
            else
                AddClose(new CompleteReactionParticipantAction(windowId, active.Value),
                    CampaignNativeReactionCloseKind.ParticipantCompleted, active);
        }
        return new(cut, audience, entries);
    }

    // Replay: an accepted V59 records the participant and destination, not the action id. The move
    // is admitted from the reacting side's cut, exactly as its submission was.
    internal static AdmittedOption<CampaignNativeReactionDecisionCut, CampaignNativeReactionChoice> RequireRecordedMove(
        CampaignNativeReactionCut cut, CampaignReactionOpportunityId opportunityId, string destinationLocationId)
    {
        ArgumentNullException.ThrowIfNull(cut);
        var admission = Bind(cut, OwnerAudience(cut.Window.ReactingSide)).Admit(option =>
            option.Choice is CampaignNativeReactionChoice.Move move
            && move.Opportunity.OpportunityId == opportunityId
            && move.Option.DestinationLocationId == destinationLocationId);
        return admission.Outcome switch
        {
            AdmissionOutcome.Admitted => admission.Option!,
            AdmissionOutcome.RuleNotImplemented =>
                throw new CampaignRuleNotImplementedException("A Reaction move cannot open another Reaction window yet."),
            _ => throw new InvalidOperationException("The Reaction destination is not currently legal."),
        };
    }

    // Replay: an accepted V60 records its close kind and participant. A player close is admitted from
    // the reacting side's cut and a System close from the System cut, exactly as each was submitted.
    internal static AdmittedOption<CampaignNativeReactionDecisionCut, CampaignNativeReactionChoice> RequireRecordedClose(
        CampaignNativeReactionCut cut, CampaignNativeReactionCloseKind closeKind,
        CampaignReactionOpportunityId? opportunityId)
    {
        ArgumentNullException.ThrowIfNull(cut);
        var audience = closeKind is CampaignNativeReactionCloseKind.PlayerDecline
            or CampaignNativeReactionCloseKind.ParticipantCompleted
            ? OwnerAudience(cut.Window.ReactingSide) : CampaignActionAudience.System;
        var recorded = new CampaignNativeReactionChoice.Close(closeKind, opportunityId);
        return Bind(cut, audience).Admit(option => option.Choice == recorded).Option
            ?? throw new InvalidOperationException("The requested close is not a current legal capability.");
    }

    private static CampaignActionAudience OwnerAudience(LandSide side) => side switch
    {
        LandSide.Axis => CampaignActionAudience.Axis,
        LandSide.Commonwealth => CampaignActionAudience.Commonwealth,
        _ => throw new InvalidOperationException("Unknown reacting side."),
    };
}
