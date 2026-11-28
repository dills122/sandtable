using System.Reflection;
using System.Runtime.CompilerServices;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Tests.Exercises.Sequencing;

namespace Cna.Core.Tests.Exercises;

// Historical, reflection-only ordering regressions. These sessions deliberately have no
// accepted history or catalog position. They exercise the frozen legacy oracle, not the
// production cursor resolver; history-backed stale-field tests cover production in S3.
public sealed class ExerciseSessionPendingTests
{
    private static ExerciseSession NewBareSession() =>
        (ExerciseSession)RuntimeHelpers.GetUninitializedObject(typeof(ExerciseSession));

    private static T NewBareRecord<T>() where T : class =>
        (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static void SetCurrent(ExerciseSession session, string propertyName, object? value)
    {
        var property = typeof(ExerciseSession).GetProperty(propertyName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            ?? throw new MissingMemberException(nameof(ExerciseSession), propertyName);
        property.SetValue(session, value);
    }

    // Finding 2: "StageEntrySecond group internally misordered" --
    // CurrentStageEntrySecondBreakdown was checked before the chronologically
    // later CurrentStageEntrySecondCombatDecision (and Assault/NoAttack). A
    // session that has progressed past second-side Breakdown to Combat
    // Decision still has both fields non-null (fields never reset).
    [Fact]
    public void PendingResolvesToTheLaterCombatDecisionNotTheEarlierBreakdown()
    {
        var session = NewBareSession();
        SetCurrent(session, "CurrentStageEntrySecondBreakdown",
            NewBareRecord<CampaignNativeSecondBreakdownV46>());
        SetCurrent(session, "CurrentStageEntrySecondCombatDecision",
            NewBareRecord<CampaignNativeSecondCombatDecisionStateV47>());

        Assert.IsType<StageEntrySecondCombatSelectionPending>(LegacyPendingOracle.Resolve(session));
    }

    // Finding 3 (CRITICAL): the six-mechanic preamble chain was checked
    // earliest-first (InitiativeDeclaration first) instead of
    // most-recent-first. A session that has progressed all the way to
    // NoObligationFleetRepair (the last of the six) still has
    // CurrentInitiativeDeclaration (the first of the six) non-null too.
    [Fact]
    public void PendingResolvesToTheLatestPreambleMechanicNotTheEarliestInitiativeDeclaration()
    {
        var session = NewBareSession();
        SetCurrent(session, "CurrentInitiativeDeclaration",
            NewBareRecord<CampaignNativeInitiativeDeclarationV49>());
        SetCurrent(session, "CurrentNoObligationFleetRepair",
            NewBareRecord<CampaignNativeNoObligationFleetRepairV54>());

        Assert.IsType<NoObligationFleetRepairPending>(LegacyPendingOracle.Resolve(session));
    }

    // Same preamble chain, a step short of Finding 3's full span: confirms
    // the whole six-mechanic order is most-recent-first, not just the two
    // endpoints.
    [Fact]
    public void PendingResolvesToTheLatestPreambleMechanicAmongAnyPrefix()
    {
        var session = NewBareSession();
        SetCurrent(session, "CurrentInitiativeDeclaration",
            NewBareRecord<CampaignNativeInitiativeDeclarationV49>());
        SetCurrent(session, "CurrentStageEntryWeather",
            NewBareRecord<CampaignNativeWeatherDeterminationV50>());
        SetCurrent(session, "CurrentNoObligationOrganization",
            NewBareRecord<CampaignNativeNoObligationOrganizationV51>());

        Assert.IsType<NoObligationOrganizationPending>(LegacyPendingOracle.Resolve(session));
    }

    // Sanity check: with nothing #394-onward set, Pending is null and both
    // cascades fall through to the untouched pre-#394 chain.
    [Fact]
    public void PendingIsNullWhenNoPostHash394MechanicIsSet()
    {
        var session = NewBareSession();

        Assert.Null(LegacyPendingOracle.Resolve(session));
    }

    // Critical finding from a follow-up audit of ComputePending() itself:
    // only CurrentSecondAssault's arm carried the
    // "CurrentInitiativeDeclaration is null &&" guard against staleness --
    // the six OTHER second-side fields chronologically before it in the same
    // cascade (SecondNoAttackCompletion/SecondCombatDecision/SecondBreakdown/
    // SecondMovementCompletion/SecondMove/SecondReserve) had no such guard,
    // even though they never reset either and are guaranteed non-null by the
    // time CurrentInitiativeDeclaration exists (WithInitiativeDeclaration
    // requires CurrentSecondAssault.PostCombatPasses non-empty, which itself
    // requires the full SecondReserve->...->SecondAssault chain to have run).
    // Without the guard, Pending permanently misreports every session that
    // ever had a second-side combat as still being in that combat, making the
    // entire newly-wired preamble/StageEntry chain unreachable via Pending.
    [Fact]
    public void PendingResolvesToInitiativeDeclarationNotAStaleSecondCombatDecision()
    {
        var session = NewBareSession();
        SetCurrent(session, "CurrentSecondCombatDecision",
            NewBareRecord<CampaignNativeSecondCombatDecisionStateV47>());
        SetCurrent(session, "CurrentInitiativeDeclaration",
            NewBareRecord<CampaignNativeInitiativeDeclarationV49>());

        Assert.IsType<InitiativeDeclarationPending>(LegacyPendingOracle.Resolve(session));
    }

    // Same bug, a different one of the six unguarded arms: SecondBreakdown is
    // chronologically earlier still (SecondReserve -> SecondMove ->
    // SecondMovementCompletion -> SecondBreakdown -> SecondCombatDecision ->
    // SecondAssault), so it's just as permanently non-null once
    // CurrentInitiativeDeclaration exists.
    [Fact]
    public void PendingResolvesToInitiativeDeclarationNotAStaleSecondBreakdown()
    {
        var session = NewBareSession();
        SetCurrent(session, "CurrentSecondBreakdown",
            NewBareRecord<CampaignNativeSecondBreakdownV46>());
        SetCurrent(session, "CurrentInitiativeDeclaration",
            NewBareRecord<CampaignNativeInitiativeDeclarationV49>());

        Assert.IsType<InitiativeDeclarationPending>(LegacyPendingOracle.Resolve(session));
    }
}
