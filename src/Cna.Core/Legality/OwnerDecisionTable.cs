using System.Collections.Frozen;
using Cna.Core.Actions;
using Cna.Core.Exercises;
using Cna.Core.Hosting;

namespace Cna.Core.Legality;

/// <summary>The owner-visible bytes, authority version and ordered private action ids of one opening.</summary>
public sealed record OwnerDecisionDraft(byte[] VisibleBytes, long AuthorityVersion, IReadOnlyList<string> ActionIds);

/// <summary>Builds the draft of one opening. Throws when the opening is not available at this cut.</summary>
public delegate OwnerDecisionDraft OwnerDecisionDraftQuery(
    ExerciseSession session, CampaignActionAudience audience, string actingElementId);

/// <summary>Submits one private action id of an opening to the Core authority.</summary>
public delegate ExerciseStepResult OwnerDecisionSubmit(
    ExerciseSession session, CampaignActionSubmission submission, string actingElementId);

/// <summary>
/// One Host owner opening. <paramref name="OpeningKindName"/> is the name of the Host's
/// <c>CampaignOwnerOpeningKind</c> member. <paramref name="ElementKey"/> is the fixed acting element id
/// of a singleton opening and null for a per-element opening. <paramref name="AcceptedStepKind"/> is the
/// persisted accepted-step kind string. <paramref name="DraftBuilderName"/> and
/// <paramref name="SubmitMethodName"/> name the <see cref="CampaignHostAdapter"/> methods that
/// <paramref name="QueryDraft"/> and <paramref name="Submit"/> call.
/// </summary>
public sealed record OwnerDecisionRow(
    string OpeningStage,
    string ActionStage,
    string OpeningKindName,
    DecisionKind Kind,
    DecisionSlotFamily Family,
    string? ElementKey,
    string AcceptedStepKind,
    string DraftBuilderName,
    string SubmitMethodName,
    OwnerDecisionDraftQuery QueryDraft,
    OwnerDecisionSubmit Submit);

/// <summary>
/// The single data table of Host owner openings (single-source legality, issue #726, slice L1).
///
/// It consolidates, as data, facts that the Host keeps in parallel tables today: the opening stage
/// descriptors, the kind-to-draft-builder registry, the kind-to-submit switch, the kind-to-accepted-step
/// mapping, the outward route's accepted stage names and the grain's two stage dispatches. Parity tests
/// prove this table equals each of them. No production code reads it yet, so it cannot change behaviour;
/// later slices make the Host tables projections of it.
///
/// To add an opening: add one row here. The parity tests then name every Host table that still needs
/// the matching entry.
/// </summary>
public static class OwnerDecisionTable
{
    /// <summary>
    /// The Reaction opening persists this accepted-step kind instead of its row's
    /// <see cref="OwnerDecisionRow.AcceptedStepKind"/> while a native Reaction window is pending.
    /// </summary>
    public const string NativeReactionAcceptedStepKind = CampaignHostAcceptedStep.NativeReactionKind;

    /// <summary>Every owner opening exactly once, in the Host's discovery order.</summary>
    public static IReadOnlyList<OwnerDecisionRow> Rows { get; } =
    [
        new("movement", "movement", "Movement", DecisionKind.Movement, DecisionSlotFamily.InitialFirstSide, null,
            CampaignHostAcceptedStep.ContactMovementKind,
            nameof(CampaignHostAdapter.QueryContactOwnerDraft), nameof(CampaignHostAdapter.SubmitContactOwnerMovement),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryContactOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion,
                    [.. draft.PrivateMovementActions.OrderBy(value => value.OriginLocationId, StringComparer.Ordinal)
                        .ThenBy(value => value.DestinationLocationId, StringComparer.Ordinal).Select(value => value.ActionId)]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitContactOwnerMovement(session, submission, element)),
        new("initiative-order", "initiative-order", "InitiativeOrder", DecisionKind.InitiativeDeclaration, DecisionSlotFamily.InitialFirstSide, "land.initiative-order",
            CampaignHostAcceptedStep.ContactInitiativeOrderKind,
            nameof(CampaignHostAdapter.QueryInitiativeOrderOwnerDraft), nameof(CampaignHostAdapter.SubmitInitiativeOrder),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryInitiativeOrderOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitInitiativeOrder(session, submission)),
        new("reserve-designation", "reserve-designation", "ReserveDesignation", DecisionKind.Reserve, DecisionSlotFamily.InitialFirstSide, "land.reserve-designation",
            CampaignHostAcceptedStep.ContactReserveDesignationKind,
            nameof(CampaignHostAdapter.QueryReserveDesignationOwnerDraft), nameof(CampaignHostAdapter.SubmitReserveDesignation),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryReserveDesignationOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitReserveDesignation(session, submission)),
        new("reaction", "reaction", "Reaction", DecisionKind.Reaction, DecisionSlotFamily.AnyOccurrence, "land.reaction",
            CampaignHostAcceptedStep.ContactReactionKind,
            nameof(CampaignHostAdapter.QueryReactionOwnerDraft), nameof(CampaignHostAdapter.SubmitReaction),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryReactionOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitReaction(session, submission)),
        new("movement-segment-completion", "movement-segment-completion", "MovementSegmentCompletion", DecisionKind.MovementCompletion, DecisionSlotFamily.InitialFirstSide, "land.movement-segment-completion",
            CampaignHostAcceptedStep.ContactMovementSegmentCompletionKind,
            nameof(CampaignHostAdapter.QueryMovementSegmentCompletionOwnerDraft), nameof(CampaignHostAdapter.SubmitMovementSegmentCompletion),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryMovementSegmentCompletionOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitMovementSegmentCompletion(session, submission)),
        new("combat-selection", "combat-selection", "CombatSelection", DecisionKind.CombatSelection, DecisionSlotFamily.AnyOccurrence, null,
            CampaignHostAcceptedStep.ContactCombatSelectionKind,
            nameof(CampaignHostAdapter.QueryContactCombatOwnerDraft), nameof(CampaignHostAdapter.SubmitContactOwnerCombatSelection),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryContactCombatOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateCombatActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitContactOwnerCombatSelection(session, submission, element)),
        new("retreat-before-assault", "rba-decline", "RetreatBeforeAssault", DecisionKind.RetreatBeforeAssault, DecisionSlotFamily.AnyOccurrence, null,
            CampaignHostAcceptedStep.ContactRbaDeclineKind,
            nameof(CampaignHostAdapter.QueryContactRbaDeclineOwnerDraft), nameof(CampaignHostAdapter.SubmitContactDefenderRbaDecline),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryContactRbaDeclineOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitContactDefenderRbaDecline(session, submission, element)),
        new("force-assignment", "force-assignment", "ForceAssignment", DecisionKind.ForceAssignment, DecisionSlotFamily.AnyOccurrence, null,
            CampaignHostAcceptedStep.ContactForceSealKind,
            nameof(CampaignHostAdapter.QueryContactForceOwnerDraft), nameof(CampaignHostAdapter.SubmitContactOwnerForceSeal),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryContactForceOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitContactOwnerForceSeal(session, submission, element)),
        new("post-assault-retreat", "post-assault-retreat", "PostAssaultRetreat", DecisionKind.PostAssaultRetreat, DecisionSlotFamily.AnyOccurrence, null,
            CampaignHostAcceptedStep.ContactPostAssaultRetreatKind,
            nameof(CampaignHostAdapter.QueryContactPostAssaultRetreatOwnerDraft), nameof(CampaignHostAdapter.SubmitContactPostAssaultRetreat),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryContactPostAssaultRetreatOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitContactPostAssaultRetreat(session, submission, element)),
        new("custody", "custody", "Custody", DecisionKind.Custody, DecisionSlotFamily.AnyOccurrence, null,
            CampaignHostAcceptedStep.ContactCombatCustodyKind,
            nameof(CampaignHostAdapter.QueryContactCustodyOwnerDraft), nameof(CampaignHostAdapter.SubmitNativeCombatCustody),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryContactCustodyOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitNativeCombatCustody(session, submission, element)),
        new("reserve-release", "reserve-release", "ReserveRelease", DecisionKind.ReserveRelease, DecisionSlotFamily.AnyOccurrence, null,
            CampaignHostAcceptedStep.ContactReserveReleaseChoiceKind,
            nameof(CampaignHostAdapter.QueryNativeReserveReleaseOwnerDraft), nameof(CampaignHostAdapter.SubmitNativeReserveReleaseChoice),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryNativeReserveReleaseOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitNativeReserveReleaseChoice(session, submission, element)),
        new("cycle-control", "cycle-control", "CycleControl", DecisionKind.CycleControl, DecisionSlotFamily.AnyOccurrence, "land.cycle-control",
            CampaignHostAcceptedStep.ContactCycleControlKind,
            nameof(CampaignHostAdapter.QueryNativeCycleControlOwnerDraft), nameof(CampaignHostAdapter.SubmitNativeCycleControl),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitNativeCycleControl(session, submission)),
        new("truck-convoy-pass", "truck-convoy-pass", "TruckConvoyPass", DecisionKind.TruckConvoyPass, DecisionSlotFamily.AnyOccurrence, "land.truck-convoy-pass",
            CampaignHostAcceptedStep.ContactTruckConvoyPassKind,
            nameof(CampaignHostAdapter.QueryTruckConvoyPassOwnerDraft), nameof(CampaignHostAdapter.SubmitTruckConvoyPass),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryTruckConvoyPassOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitTruckConvoyPass(session, submission)),
        new("post-combat-pass", "post-combat-pass", "PostCombatPass", DecisionKind.PostCombatPass, DecisionSlotFamily.AnyOccurrence, "land.post-combat-pass",
            CampaignHostAcceptedStep.ContactPostCombatPassKind,
            nameof(CampaignHostAdapter.QueryPostCombatPassOwnerDraft), nameof(CampaignHostAdapter.SubmitPostCombatPass),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryPostCombatPassOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitPostCombatPass(session, submission)),
        new("second-reserve", "second-reserve", "SecondReserve", DecisionKind.Reserve, DecisionSlotFamily.InitialSecondSide, "land.second-reserve",
            CampaignHostAcceptedStep.ContactSecondReserveKind,
            nameof(CampaignHostAdapter.QuerySecondReserveOwnerDraft), nameof(CampaignHostAdapter.SubmitSecondReserve),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySecondReserveOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSecondReserve(session, submission)),
        new("stage-entry-reserve", "stage-entry-reserve", "StageEntryReserve", DecisionKind.Reserve, DecisionSlotFamily.StageEntry, "land.stage-entry-reserve",
            CampaignHostAcceptedStep.ContactStageEntryReserveKind,
            nameof(CampaignHostAdapter.QueryStageEntryReserveOwnerDraft), nameof(CampaignHostAdapter.SubmitStageEntryReserve),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitStageEntryReserve(session, submission)),
        new("second-movement", "second-movement", "SecondMovement", DecisionKind.Movement, DecisionSlotFamily.InitialSecondSide, null,
            CampaignHostAcceptedStep.ContactSecondMovementKind,
            nameof(CampaignHostAdapter.QuerySecondMovementOwnerDraft), nameof(CampaignHostAdapter.SubmitSecondMovement),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySecondMovementOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSecondMovement(session, submission, element)),
        new("stage-entry-movement", "stage-entry-movement", "StageEntryMovement", DecisionKind.Movement, DecisionSlotFamily.StageEntry, null,
            CampaignHostAcceptedStep.ContactStageEntryMovementKind,
            nameof(CampaignHostAdapter.QueryStageEntryMovementOwnerDraft), nameof(CampaignHostAdapter.SubmitStageEntryMovement),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitStageEntryMovement(session, submission, element)),
        new("second-movement-completion", "second-movement-completion", "SecondMovementCompletion", DecisionKind.MovementCompletion, DecisionSlotFamily.InitialSecondSide, "land.second-movement-completion",
            CampaignHostAcceptedStep.ContactSecondMovementCompletionKind,
            nameof(CampaignHostAdapter.QuerySecondMovementCompletionOwnerDraft), nameof(CampaignHostAdapter.SubmitSecondMovementCompletion),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySecondMovementCompletionOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSecondMovementCompletion(session, submission)),
        new("stage-entry-movement-completion", "stage-entry-movement-completion", "StageEntryMovementCompletion", DecisionKind.MovementCompletion, DecisionSlotFamily.StageEntry, "land.stage-entry-movement-completion",
            CampaignHostAcceptedStep.ContactStageEntryMovementCompletionKind,
            nameof(CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft), nameof(CampaignHostAdapter.SubmitStageEntryMovementCompletion),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitStageEntryMovementCompletion(session, submission)),
        new("stage-entry-initiative-declaration", "stage-entry-initiative-declaration", "StageEntryInitiativeDeclaration", DecisionKind.InitiativeDeclaration, DecisionSlotFamily.StageEntry, "land.stage-entry-initiative-declaration",
            CampaignHostAcceptedStep.ContactStageEntryInitiativeDeclarationKind,
            nameof(CampaignHostAdapter.QueryStageEntryInitiativeDeclarationOwnerDraft), nameof(CampaignHostAdapter.SubmitStageEntryInitiativeDeclaration),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryStageEntryInitiativeDeclarationOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitStageEntryInitiativeDeclaration(session, submission)),
        new("repeat-movement", "repeat-movement", "RepeatMovement", DecisionKind.RepeatMovement, DecisionSlotFamily.RepeatCycle, "land.repeat-movement",
            CampaignHostAcceptedStep.ContactRepeatMovementKind,
            nameof(CampaignHostAdapter.QueryNativeRepeatMovementOwnerDraft), nameof(CampaignHostAdapter.SubmitNativeRepeatMovement),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryNativeRepeatMovementOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitNativeRepeatMovement(session, submission)),
        new("repeat-combat-selection", "repeat-combat-selection", "RepeatCombatSelection", DecisionKind.RepeatCombatSelection, DecisionSlotFamily.RepeatCycle, null,
            CampaignHostAcceptedStep.ContactRepeatCombatSelectionKind,
            nameof(CampaignHostAdapter.QueryNativeRepeatCombatOwnerDraft), nameof(CampaignHostAdapter.SubmitNativeRepeatCombat),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryNativeRepeatCombatOwnerDraft(session, audience, element);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateCombatActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitNativeRepeatCombat(session, submission, element)),
        new("pregame-axis-supply", "pregame-axis-supply", "PregameAxisSupply", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.pregame-axis-supply",
            CampaignHostAcceptedStep.PregameAxisSupplyKind,
            nameof(CampaignHostAdapter.QueryPregameAxisSupplyOwnerDraft), nameof(CampaignHostAdapter.Submit),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryPregameAxisSupplyOwnerDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.Submit(session, submission)),
        new("pregame-axis-supply-finish", "pregame-axis-supply-finish", "PregameAxisSupplyFinish", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.pregame-axis-supply-finish",
            CampaignHostAcceptedStep.PregameAxisSupplyFinishKind,
            nameof(CampaignHostAdapter.QueryPregameAxisSupplyFinishDraft), nameof(CampaignHostAdapter.FinishPregameAxisSupply),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QueryPregameAxisSupplyFinishDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.FinishPregameAxisSupply(session, submission)),
        new("source-axis-dump", "source-axis-dump", "SourceAxisDump", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-dumps",
            CampaignHostAcceptedStep.SourceAxisDumpKind,
            nameof(CampaignHostAdapter.QuerySourceAxisDumpDraft), nameof(CampaignHostAdapter.PlaceSourceAxisDump),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceAxisDumpDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.PlaceSourceAxisDump(session, submission)),
        new("source-commonwealth-supply", "source-commonwealth-supply", "SourceCommonwealthSupply", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-supply",
            CampaignHostAcceptedStep.SourceCommonwealthSupplyKind,
            nameof(CampaignHostAdapter.QuerySourceCommonwealthSupplyDraft), nameof(CampaignHostAdapter.PlaceSourceCommonwealthSupply),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceCommonwealthSupplyDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.PlaceSourceCommonwealthSupply(session, submission)),
        new("source-dummy", "source-dummy", "SourceDummy", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-dummy-groups",
            CampaignHostAcceptedStep.SourceDummyKind,
            nameof(CampaignHostAdapter.QuerySourceDummyDraft), nameof(CampaignHostAdapter.DecideSourceDummy),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceDummyDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.DecideSourceDummy(session, submission)),
        new("source-motorization", "source-motorization", "SourceMotorization", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-motorization",
            CampaignHostAcceptedStep.SourceMotorizationKind,
            nameof(CampaignHostAdapter.QuerySourceMotorizationDraft), nameof(CampaignHostAdapter.AdjustSourceMotorization),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceMotorizationDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.AdjustSourceMotorization(session, submission)),
        new("source-unattached-cargo", "source-unattached-cargo", "SourceUnattachedCargo", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-unattached-cargo",
            CampaignHostAcceptedStep.SourceUnattachedCargoKind,
            nameof(CampaignHostAdapter.QuerySourceUnattachedCargoDraft), nameof(CampaignHostAdapter.SubmitSourceUnattachedCargo),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceUnattachedCargoDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceUnattachedCargo(session, submission)),
        new("source-actions", "source-actions", "SourceActions", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-source-actions",
            CampaignHostAcceptedStep.SourceActionsKind,
            nameof(CampaignHostAdapter.QuerySourceActionsDraft), nameof(CampaignHostAdapter.Submit),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceActionsDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.Submit(session, submission)),
        new("source-axis-gt1-supply", "source-axis-gt1-supply", "SourceAxisGt1Supply", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-gt1-supply",
            CampaignHostAcceptedStep.SourceAxisGt1SupplyKind,
            nameof(CampaignHostAdapter.QuerySourceAxisGt1SupplyDraft), nameof(CampaignHostAdapter.SubmitSourceAxisGt1Supply),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceAxisGt1SupplyDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceAxisGt1Supply(session, submission)),
        new("source-commonwealth-supply-plan", "source-commonwealth-supply-plan", "SourceCommonwealthSupplyPlan", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-supply-plan",
            CampaignHostAcceptedStep.SourceCommonwealthSupplyPlanKind,
            nameof(CampaignHostAdapter.QuerySourceCommonwealthSupplyPlanDraft), nameof(CampaignHostAdapter.SubmitSourceCommonwealthSupplyPlan),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceCommonwealthSupplyPlanDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceCommonwealthSupplyPlan(session, submission)),
        new("source-autoblinda", "source-autoblinda", "SourceAutoblinda", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-autoblinda",
            CampaignHostAcceptedStep.SourceAutoblindaKind,
            nameof(CampaignHostAdapter.QuerySourceAutoblindaDraft), nameof(CampaignHostAdapter.SubmitSourceAutoblinda),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceAutoblindaDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceAutoblinda(session, submission)),
        new("source-priority-motorization", "source-priority-motorization", "SourcePriorityMotorization", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-priority-motorization",
            CampaignHostAcceptedStep.SourcePriorityMotorizationChoiceKind,
            nameof(CampaignHostAdapter.QuerySourcePriorityMotorizationDraft), nameof(CampaignHostAdapter.AdjustSourcePriorityMotorization),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourcePriorityMotorizationDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.AdjustSourcePriorityMotorization(session, submission)),
        new("source-attached-initial-loads", "source-attached-initial-loads", "SourceAttachedInitialLoads", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-attached-initial-loads",
            CampaignHostAcceptedStep.SourceAttachedInitialLoadsChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceAttachedInitialLoadsDraft), nameof(CampaignHostAdapter.SubmitSourceAttachedInitialLoads),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceAttachedInitialLoadsDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceAttachedInitialLoads(session, submission)),
        new("source-initial-wrecks", "source-initial-wrecks", "SourceInitialWrecks", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-initial-wrecks",
            CampaignHostAcceptedStep.SourceInitialWrecksChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceInitialWrecksDraft), nameof(CampaignHostAdapter.PlaceSourceInitialWreck),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceInitialWrecksDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.PlaceSourceInitialWreck(session, submission)),
        new("source-axis-free-setup", "source-axis-free-setup", "SourceAxisFreeSetup", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-free-setup",
            CampaignHostAcceptedStep.SourceAxisFreeSetupChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceAxisFreeSetupDraft), nameof(CampaignHostAdapter.PlaceSourceAxisFreeUnit),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceAxisFreeSetupDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.PlaceSourceAxisFreeUnit(session, submission)),
        new("source-axis-corps-setup", "source-axis-corps-setup", "SourceAxisCorpsSetup", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-corps-setup",
            CampaignHostAcceptedStep.SourceAxisCorpsSetupChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceAxisCorpsSetupDraft), nameof(CampaignHostAdapter.PlaceSourceAxisCorpsUnit),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceAxisCorpsSetupDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.PlaceSourceAxisCorpsUnit(session, submission)),
        new("source-maletti-hierarchy", "source-maletti-hierarchy", "SourceMalettiHierarchy", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-maletti-hierarchy",
            CampaignHostAcceptedStep.SourceMalettiHierarchyChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceMalettiHierarchyDraft), nameof(CampaignHostAdapter.SubmitSourceMalettiHierarchy),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceMalettiHierarchyDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceMalettiHierarchy(session, submission)),
        new("source-gt2-correction", "source-gt2-correction", "SourceGt2Correction", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-gt2-correction",
            CampaignHostAcceptedStep.SourceGt2CorrectionChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceGt2CorrectionDraft), nameof(CampaignHostAdapter.SubmitSourceGt2Correction),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceGt2CorrectionDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceGt2Correction(session, submission)),
        new("source-cw-priority-catalog", "source-cw-priority-catalog", "SourceCwPriorityCatalog", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-priority-catalog",
            CampaignHostAcceptedStep.SourceCwPriorityCatalogChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceCwPriorityCatalogDraft), nameof(CampaignHostAdapter.SubmitSourceCwPriorityCatalog),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceCwPriorityCatalogDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceCwPriorityCatalog(session, submission)),
        new("source-matruh-formation", "source-matruh-formation", "SourceMatruhFormation", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-matruh-formation",
            CampaignHostAcceptedStep.SourceMatruhFormationChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceMatruhFormationDraft), nameof(CampaignHostAdapter.SubmitSourceMatruhFormation),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceMatruhFormationDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceMatruhFormation(session, submission)),
        new("source-cw-free-guns", "source-cw-free-guns", "SourceCwFreeGuns", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-free-guns",
            CampaignHostAcceptedStep.SourceCwFreeGunsChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceCwFreeGunsDraft), nameof(CampaignHostAdapter.PlaceSourceCwFreeGun),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceCwFreeGunsDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.PlaceSourceCwFreeGun(session, submission)),
        new("source-axis-priority-motorization", "source-axis-priority-motorization", "SourceAxisPriority", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-axis-priority-motorization",
            CampaignHostAcceptedStep.SourceAxisPriorityChoiceKind,
            nameof(CampaignHostAdapter.QuerySourceAxisPriorityDraft), nameof(CampaignHostAdapter.SubmitSourceAxisPriority),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceAxisPriorityDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.SubmitSourceAxisPriority(session, submission)),
        new("source-cairo-setup", "source-cairo-setup", "SourceCairoSetup", DecisionKind.Setup, DecisionSlotFamily.Setup, "land.graziani-commonwealth-cairo-setup",
            CampaignHostAcceptedStep.SourceCairoUnitKind,
            nameof(CampaignHostAdapter.QuerySourceCairoSetupDraft), nameof(CampaignHostAdapter.PlaceSourceCairoUnit),
            (session, audience, element) =>
            {
                var draft = CampaignHostAdapter.QuerySourceCairoSetupDraft(session, audience);
                return new OwnerDecisionDraft(draft.VisibleBytes, draft.AuthorityVersion, [.. draft.PrivateActionIds]);
            },
            (session, submission, element) => CampaignHostAdapter.PlaceSourceCairoUnit(session, submission)),
    ];

    private static readonly FrozenDictionary<string, OwnerDecisionRow> ByOpeningStage =
        Rows.ToFrozenDictionary(row => row.OpeningStage, StringComparer.Ordinal);

    private static readonly FrozenDictionary<string, OwnerDecisionRow> ByActionStage =
        Rows.ToFrozenDictionary(row => row.ActionStage, StringComparer.Ordinal);

    /// <summary>The row an opening query names, or null for an unknown stage.</summary>
    public static OwnerDecisionRow? FindByOpeningStage(string openingStage) =>
        ByOpeningStage.GetValueOrDefault(openingStage);

    /// <summary>The row an action submission names, or null for an unknown stage.</summary>
    public static OwnerDecisionRow? FindByActionStage(string actionStage) =>
        ByActionStage.GetValueOrDefault(actionStage);
}
