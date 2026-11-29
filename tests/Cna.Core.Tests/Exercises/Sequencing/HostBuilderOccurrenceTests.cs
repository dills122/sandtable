using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;

namespace Cna.Core.Tests.Exercises.Sequencing;

public sealed class HostBuilderOccurrenceTests
{
    // Canonical command and receipt hashes captured from unmodified merged S6b.
    [Theory]
    [InlineData("real-attack", "complete-combat-force-assignment", 20, "native-combat-anti-armor", "b6340d595eb54d2c0473dc6fefa513fdffa83c2f65ee1ff61e568fca5ad07137", "0681d0890deb4460b546eb6a156aed14e88b2d326e96885ee1ab34d6ae7e0a76")]
    [InlineData("real-attack", "complete-combat-anti-armor", 21, "native-combat-assault-result", "fb3acf0446cb78599f0dee457a016aea96d5d51baf46c713b0e76e829a3df619", "20d73b5a0b5000a2bcf0029ff8db0bd5d44b9dc050d244212d2966b49c9c0ba0")]
    [InlineData("real-attack", "select-contact-assault", 15, "native-combat-barrage", "86ca50acda5fd1458044c07cdabc3d6b546e705511ccf194730f2513c460ec67", "26b1e1e20fa7664b4c95fb84914d8ffbe0989c1a11a868ab2630a34078f3edd9")]
    [InlineData("real-attack", "settle-combat-world", 24, "native-combat-custody-timeout", "f6685f0249ba11bb8a6acc2235e911e78f896441ed517b239dba821db8612342", "f9f2c17f066765080b53ddfdedd9f4bea0bccbe5d42a144aa08ec0061a3643c3")]
    [InlineData("real-attack", "decline-retreat-before-assault", 17, "native-combat-force-cancellation", "d3b5365de2d8da93ce8bd1ae446ce2a126535795231c4a4b548f4716f86c0450", "f5fff85c2935d8bae2e705e2c1c84556897f821911b5474d562a71f04b8c0baa")]
    [InlineData("real-attack", "seal-combat-force-assignment", 19, "native-combat-force-completion", "4b1bb45d424c4c4eb1a32b95adcda9297816f95e3185f120ade5f3fcb8e7ef75", "53056d4fd785d788161f58f8c40fbe053baf90fc2faf37e77adb0de217d4e917")]
    [InlineData("pregame-no-attack", "op1.first.combat-selection", 14, "native-combat-no-attack", "ed5d43f2a1cc3bfad100904b3d8281c05150598629165039da2ff38e65f2c1ba", "8011e905d0d14b0d93764f2e51666cb9323b30b7b0ea3665a2f3cfa07917161a")]
    [InlineData("pregame-no-attack", "op2.first.combat-selection", 46, "native-combat-no-attack", "5a807dfb8a2660ee9f18bdcbf8b9b9cb56ca9ef64b029f3e3152b1be0b16bcde", "cc5c5dfff25bb76fa1dd2731cd99807a2d05f696e54b0c71066726a657e1a3b6")]
    [InlineData("pregame-no-attack", "op3.first.combat-selection", 78, "native-combat-no-attack", "2f1e4ada4783f1864e4f1eb27f6c0772ac70cd9e4d98da670f546671e98026a9", "6f95225f6537d595dafbed433f7b6a4d84e0c16f646a0796374a373f6bd0e777")]
    [InlineData("real-attack", "resolve-combat-assault", 22, "native-combat-no-post-assault-retreat", "5251fb740e2e9f2a0adb6b8ceebf331bfdb2198af8399ad3430965c1398f8fd0", "2f31969389d512cfdd4d427aaf485fa3b423c29e9075175b87e255c05873de0f")]
    [InlineData("real-attack", "complete-combat-barrage", 16, "native-combat-rba-cancellation", "4f0d1948ec915d8622a26016bed323a25d7808f3914d934baecae4428c2e53b7", "c1fdb059c7bea9cd62cff6aab75734ed7f2ec48b190616d6da34cb18254dd574")]
    [InlineData("pregame-no-attack", "op1.first.legacy.step-11", 13, "native-combat-selection-timeout", "0c58d70114414ec223d131430e9ad97e168e7a5ac56c2b1d161a562552020340", "2aac283da9db77f3b5dabd79845e7fb77c27d37d606038413cdd7ee7d34f3572")]
    [InlineData("pregame-no-attack", "op1.second.breakdown", 26, "native-combat-selection-timeout", "40d1a61cca7ed4ad10ed7c4c2f9342bafd93404fde8555cc5c05cf5e4c5fc9fa", "9e18b9fa185448e135d4f745ef9f8e7d63fce786160ebcf96bb2ce37d452033e")]
    [InlineData("pregame-no-attack", "op2.first.breakdown", 45, "native-combat-selection-timeout", "26bca5303ed16b43da81c43a3017de869541ed68f2b4276c533025435b3f78bf", "7d391e000fa8b007011a3cdd89099031f11197cf57e644fbfca97ff4dad9e9e8")]
    [InlineData("pregame-no-attack", "op2.second.breakdown", 58, "native-combat-selection-timeout", "16d737a4ceff45604fbb7a34d989fb19941591ff913ac92e12febf039203da79", "8a392c7108c475c957e3ffdfde6d242b66d5acf4e95bf5a2c5e679aaa1e88b14")]
    [InlineData("pregame-no-attack", "op3.first.breakdown", 77, "native-combat-selection-timeout", "099a9d8a098f18df3a31b12b72f377bfcfce23cefce1872adb97d0d953c6f127", "171e0d9506b7f2b6f2da89bbd463ef2e13332c30e95fcffd7428ac721eba4d6d")]
    [InlineData("pregame-no-attack", "op3.second.breakdown", 89, "native-combat-selection-timeout", "e30b3599b38938d33af8e022240d246d0d9b8336ea34e48b1f54710821abf3f8", "830c862c5abefdef12a816e707713dab9b141324231738ea1b94648350cf8666")]
    [InlineData("real-attack", "combat-custody-leave-unguarded", 25, "native-combat-successor", "21c8ea604ad84a2521b9d6c6f6644be5567b30691c0cc52d6cdfdd735186a3f0", "f9376eb675ee0d8b911a90f7826e8d33e241093f4cd9b44928a126088dd6cec3")]
    [InlineData("real-attack", "complete-combat-no-retreat", 23, "native-combat-world-settlement", "609a01c5900b0f12969db2e5089aa1f239034f6ba9da7781bf8f9fc6830c33e7", "7fed4163338d8fa11522b1006a2c49a6ed26a3d4dc82adef232d6999b22cd374")]
    [InlineData("pregame-no-attack", "op1.first.reserve-release", 16, "native-cycle-control-timeout", "efc1870fcc8a70a0e0d36275397637f3921f5832b4da075f6d847c62d4c1853f", "acf488725bc433d3f490fab40e173f7947b5635ff4011f680a534d66b6bd7f6c")]
    [InlineData("pregame-no-attack", "op1.second.reserve-release", 29, "native-cycle-control-timeout", "20d98ca15d3e019c0b5e3b0a4fdf3c00db26e4fb54bf0fd4dac61e3f65fc71df", "fc5f2480590eae3dd3a9d08c263730e44ee75dc242a5edcfbeae1eefaa9d3094")]
    [InlineData("pregame-no-attack", "op2.first.reserve-release", 48, "native-cycle-control-timeout", "fd1906bd787b9595e9e7c83c0b7d2538f15ca223f637de71191783eb164ab07d", "388ea67923390c1a3f99441b839f721441d79b5288fc75252669b16c05ff5a4a")]
    [InlineData("pregame-no-attack", "op2.second.reserve-release", 61, "native-cycle-control-timeout", "b6c2a2d8ec370f2dc29eebc6c0fe3f7004abf19c89dd46605869742afc790a0f", "c2a9e95fbf774c0f8df44993c766894e599ecca65bfd2bb6821708618714c558")]
    [InlineData("pregame-no-attack", "op3.first.reserve-release", 80, "native-cycle-control-timeout", "0004cbda5acc62441dbab8190753749fd30f14df378da88f07f27fd4df2d8b26", "c3142a8a1e42725c767fc0bf5e8ebbb5fc7c4c882302879fa3607bbf76fafe9e")]
    [InlineData("pregame-no-attack", "op3.second.reserve-release", 92, "native-cycle-control-timeout", "8c63969f194e7db62cdaedcd70444794f5d8d4d4d31c874238e0eae0bab8c6e7", "fd7ccc95f18637cb51b38cc51b14f31e8614407843fb4d24183c398ac2603c35")]
    [InlineData("pregame-no-attack", "op1.first.combat-no-attack", 15, "native-reserve-release-completion", "5476186f9b19c5ca03e975d803b0beb0be98041348c3ca31e604954b9632170b", "cab5dfa0ab8bad6f9a35c4692da510622d31b4bf4c7bbc8c84936d29e8f427cd")]
    [InlineData("real-attack", "complete-combat-successor", 26, "native-reserve-release-timeout", "cea77d682ad62796da068ea6128d9ef84d23408bd8e35892def1ba5cc387f17b", "789aaa757a3ef2e1ba48c52543490bface6ff630f8d4cc95f31f7724f393a501")]
    [InlineData("real-attack", "complete-second-side-combat-no-attack", 41, "native-reserve-release-timeout", "23847b5f7526cbf91766d69535a511d5c073a6f8cacc38962d9b5b04eaf0dc19", "3ae9173aaa23f4bf01b6c17c05d9a2a4380cd2654d8360f1a5bab80ba78f4aa1")]
    [InlineData("pregame-no-attack", "op1.second.combat-selection", 27, "native-second-combat-no-attack", "b60db3e539bb90f267b858025ccbcdee36f35d232df1620d64003f4fd0fce404", "8d74732b24fe5196851bdae94490db127984f4804d307f1211db729e2008dad5")]
    [InlineData("pregame-no-attack", "op2.second.combat-selection", 59, "native-second-combat-no-attack", "d2c019e3a489df0da1438964e68c4bfa7265dc92f63af35c2bfa8b26257c2735", "2c35afa30b1ac35722d33360574f0e273690062873f56d42e4292612f1a6f5f9")]
    [InlineData("pregame-no-attack", "op3.second.combat-selection", 90, "native-second-combat-no-attack", "a1070a13154541a30bb1ef69f7c604289294dfbd8f3f4716ac8debd74b933d81", "a9c1277843abac825d1d845fca63492414a90d4279b71c6baa29ccd6956b9c03")]
    public void SystemBuilderMatchesMergedS6bGolden(string scenario, string label, long stateVersion,
        string kind, string commandHash, string receiptHash)
    {
        var session = SequencingScenarios.All.Single(value => value.Samples[0].Scenario == scenario)
            .Samples.Single(value => value.Label == label && CampaignExercises.QueryCheckpoint(value.Session).StateVersion == stateVersion).Session;
        HostBuilderEquivalenceAssertions.AssertGolden(session, kind, commandHash, receiptHash);
    }

    [Theory]
    [InlineData("op1.second", "Second", true)]
    [InlineData("op2.first", "StageEntry", false)]
    [InlineData("op2.second", "StageEntrySecond", true)]
    [InlineData("op3.first", "ThirdStage", false)]
    [InlineData("op3.second", "ThirdStageSecond", true)]
    public void NoAttackCompletionCannotUseAnotherOccurrenceEvent(string label, string occurrence, bool second)
    {
        var predecessor = Sample(label + ".combat-selection");
        var accepted = second ? CampaignHostAdapter.CompleteSecondCombatNoAttack(predecessor)
            : CampaignHostAdapter.CompleteNativeCombatNoAttack(predecessor);
        Assert.True(accepted.IsAccepted);
        var successor = accepted.SuccessorSession!;
        var key = new CheckpointKey(Enum.Parse<CheckpointOccurrence>(occurrence), CheckpointMechanic.NoAttack);
        var entry = Assert.IsType<RetainedOccurrenceEvent>(successor.RetainedEvents.Find(key));
        var wrong = key with
        {
            Occurrence = key.Occurrence == CheckpointOccurrence.ThirdStageSecond
            ? CheckpointOccurrence.StageEntrySecond : CheckpointOccurrence.ThirdStageSecond
        };
        var clone = SessionTamper.Clone(successor);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), successor.RetainedEvents
            .Set(wrong, entry).Set(key, entry with { Event = null }));
        var tampered = ExerciseStepResult.Accepted(clone, accepted.Evidence!);
        var oldError = Assert.Throws<ArgumentException>(() => second
            ? LegacyHostBuilderOracle.SecondCombatNoAttackCommand(predecessor, tampered)
            : LegacyHostBuilderOracle.NativeCombatNoAttackCommand(predecessor, tampered));
        var newError = Assert.Throws<ArgumentException>(() => second
            ? CampaignHostAdapter.SecondCombatNoAttackCommand(predecessor, tampered)
            : CampaignHostAdapter.NativeCombatNoAttackCommand(predecessor, tampered));
        Assert.Equal(oldError.Message, newError.Message);
    }

    [Theory]
    [InlineData("op1.second", "Second")]
    [InlineData("op2.first", "StageEntry")]
    [InlineData("op2.second", "StageEntrySecond")]
    [InlineData("op3.first", "ThirdStage")]
    [InlineData("op3.second", "ThirdStageSecond")]
    public void CurrentRoleRetainsFinishedOwnerWithoutReopeningRepeat(string label, string occurrence)
    {
        var session = Sample(label + ".cycle-control-finish");
        var key = new CheckpointKey(Enum.Parse<CheckpointOccurrence>(occurrence), CheckpointMechanic.Assault);
        var owner = Assert.IsType<OccurrenceAssaultOwner>(OccurrenceAssaultOwnership.SelectCurrent(session));
        Assert.Equal(key, owner.Key);
        Assert.Same(session.RetainedEvents.Find(key)?.State, owner.Runtime);
        Assert.True(owner.Runtime.IsSecondSideFinish);
        Assert.NotSame(owner.Runtime, session.CurrentRepeatAssault);
        HostBuilderEquivalenceAssertions.AssertEquivalent(session, label + "/finished");
    }

    private static ExerciseSession Sample(string label) => SequencingScenarios.All[0].Samples.Single(value => value.Label == label).Session;
}
