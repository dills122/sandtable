using System.Collections.Frozen;
using Cna.Core.Hosting;
using Cna.Core.Rules;

namespace Cna.Core.Legality;

/// <summary>Which System completion closes a Combat Selection that ends without an attack.</summary>
public enum NoAttackContinuation
{
    /// <summary>The native first-side completion (also used by both roles of a later turn).</summary>
    Native,

    /// <summary>The initial turn's second-side completion.</summary>
    SecondSide,
}

/// <summary>
/// One Combat Selection occurrence slot. <paramref name="OperationStage"/> is null where one slot
/// serves Stages 2 and 3. <paramref name="SupportsRepeat"/> records whether the Host consults a pending
/// repeated-cycle no-attack when this slot's Selection round times out.
/// </summary>
public sealed record CombatSelectionSlotRow(
    CampaignCombatSelectionSlot Slot,
    bool IsInitialTurn,
    int? OperationStage,
    LandActorRole Role,
    NoAttackContinuation NoAttackContinuation,
    bool SupportsRepeat);

/// <summary>
/// The two facts the Host encodes per Combat Selection slot as hand-maintained membership lists
/// (single-source legality, issue #726, slice L1). The values are copied from the Host as they are
/// today and parity tests hold them equal; this table does not decide what they should be.
/// </summary>
public static class CombatSelectionSlotTable
{
    /// <summary>Every <see cref="CampaignCombatSelectionSlot"/> exactly once, in enum order.</summary>
    public static IReadOnlyList<CombatSelectionSlotRow> Rows { get; } =
    [
        new(CampaignCombatSelectionSlot.StageOneFirst, true, 1, LandActorRole.FirstActingSide, NoAttackContinuation.Native, true),
        new(CampaignCombatSelectionSlot.StageOneSecond, true, 1, LandActorRole.SecondActingSide, NoAttackContinuation.SecondSide, false),
        new(CampaignCombatSelectionSlot.StageTwoFirst, true, 2, LandActorRole.FirstActingSide, NoAttackContinuation.Native, false),
        new(CampaignCombatSelectionSlot.StageTwoSecond, true, 2, LandActorRole.SecondActingSide, NoAttackContinuation.SecondSide, false),
        new(CampaignCombatSelectionSlot.StageThreeFirst, true, 3, LandActorRole.FirstActingSide, NoAttackContinuation.Native, false),
        new(CampaignCombatSelectionSlot.StageThreeSecond, true, 3, LandActorRole.SecondActingSide, NoAttackContinuation.SecondSide, false),
        new(CampaignCombatSelectionSlot.SuccessorStageOneFirst, false, 1, LandActorRole.FirstActingSide, NoAttackContinuation.Native, true),
        new(CampaignCombatSelectionSlot.SuccessorStageOneSecond, false, 1, LandActorRole.SecondActingSide, NoAttackContinuation.Native, true),
        new(CampaignCombatSelectionSlot.SuccessorLaterFirst, false, null, LandActorRole.FirstActingSide, NoAttackContinuation.Native, true),
        new(CampaignCombatSelectionSlot.SuccessorLaterSecond, false, null, LandActorRole.SecondActingSide, NoAttackContinuation.Native, true),
    ];

    private static readonly FrozenDictionary<CampaignCombatSelectionSlot, CombatSelectionSlotRow> BySlot =
        Rows.ToFrozenDictionary(row => row.Slot);

    public static CombatSelectionSlotRow Find(CampaignCombatSelectionSlot slot) => BySlot[slot];
}
