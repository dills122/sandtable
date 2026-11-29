using System.Security.Cryptography;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;

namespace Cna.Core.Tests.Exercises.Sequencing;

internal static class HostBuilderEquivalenceAssertions
{
    private sealed record Builder(
        string Kind, Func<ExerciseSession, ExerciseStepResult> Apply,
        Func<ExerciseSession, ExerciseStepResult, CampaignActionSubmission> Old,
        Func<ExerciseSession, ExerciseStepResult, CampaignActionSubmission> Current);

    private static readonly Builder[] Builders =
    [
        new(CampaignHostAcceptedStep.NativeCombatNoAttackKind, CampaignHostAdapter.CompleteNativeCombatNoAttack,
            LegacyHostBuilderOracle.NativeCombatNoAttackCommand, CampaignHostAdapter.NativeCombatNoAttackCommand),
        new(CampaignHostAcceptedStep.NativeSecondCombatNoAttackKind, CampaignHostAdapter.CompleteSecondCombatNoAttack,
            LegacyHostBuilderOracle.SecondCombatNoAttackCommand, CampaignHostAdapter.SecondCombatNoAttackCommand),
        new(CampaignHostAcceptedStep.NativeRepeatCombatNoAttackKind, CampaignHostAdapter.CompleteNativeRepeatCombatNoAttack,
            LegacyHostBuilderOracle.NativeRepeatCombatNoAttackCommand, CampaignHostAdapter.NativeRepeatCombatNoAttackCommand),
        new(CampaignHostAcceptedStep.NativeCombatBarrageKind, CampaignHostAdapter.CompleteNativeCombatBarrage,
            LegacyHostBuilderOracle.NativeCombatBarrageCommand, CampaignHostAdapter.NativeCombatBarrageCommand),
        new(CampaignHostAcceptedStep.NativeCombatForceCompletionKind, CampaignHostAdapter.CompleteNativeCombatForceAssignment,
            LegacyHostBuilderOracle.NativeCombatForceCompletionCommand, CampaignHostAdapter.NativeCombatForceCompletionCommand),
        new(CampaignHostAcceptedStep.NativeCombatForceCancellationKind, session => CampaignHostAdapter.CancelNativeCombatForceAssignment(session, null, -1, -1, -1, null, "force-unavailable"),
            LegacyHostBuilderOracle.NativeCombatForceCancellationCommand, CampaignHostAdapter.NativeCombatForceCancellationCommand),
        new(CampaignHostAcceptedStep.NativeCombatRbaCancellationKind, session => CampaignHostAdapter.CancelNativeCombatRba(session, null, -1, -1, -1, null, "rba-unavailable"),
            LegacyHostBuilderOracle.NativeCombatRbaCancellationCommand, CampaignHostAdapter.NativeCombatRbaCancellationCommand),
        new(CampaignHostAcceptedStep.NativeCombatAntiArmorKind, CampaignHostAdapter.CompleteNativeCombatAntiArmor,
            LegacyHostBuilderOracle.NativeCombatAntiArmorCommand, CampaignHostAdapter.NativeCombatAntiArmorCommand),
        new(CampaignHostAcceptedStep.NativeCombatCancelledAssaultKind, CampaignHostAdapter.CompleteNativeCombatCancelledAssault,
            LegacyHostBuilderOracle.NativeCombatCancelledAssaultCommand, CampaignHostAdapter.NativeCombatCancelledAssaultCommand),
        new(CampaignHostAcceptedStep.NativeCombatAssaultResultKind, CampaignHostAdapter.ResolveNativeCombatAssault,
            LegacyHostBuilderOracle.NativeCombatAssaultResultCommand, CampaignHostAdapter.NativeCombatAssaultResultCommand),
        new(CampaignHostAcceptedStep.NativeCombatNoPostAssaultRetreatKind, CampaignHostAdapter.CompleteNoPostAssaultRetreat,
            LegacyHostBuilderOracle.NativeCombatNoPostAssaultRetreatCommand, CampaignHostAdapter.NativeCombatNoPostAssaultRetreatCommand),
        new(CampaignHostAcceptedStep.NativeCombatSelectionTimeoutKind, session => CampaignHostAdapter.TimeoutNativeCombatSelection(session, null, -1, -1, -1, null, "selection-unavailable"),
            LegacyHostBuilderOracle.NativeCombatSelectionTimeoutCommand, CampaignHostAdapter.NativeCombatSelectionTimeoutCommand),
        new(CampaignHostAcceptedStep.NativeCombatRetreatTimeoutKind, session => CampaignHostAdapter.TimeoutNativeCombatRetreat(session, null, -1, -1, -1, null, "retreat-unavailable"),
            LegacyHostBuilderOracle.NativeCombatRetreatTimeoutCommand, CampaignHostAdapter.NativeCombatRetreatTimeoutCommand),
        new(CampaignHostAcceptedStep.NativeCombatCustodyTimeoutKind, session => CampaignHostAdapter.TimeoutNativeCombatCustody(session, null, -1, -1, -1, null, "custody-unavailable"),
            LegacyHostBuilderOracle.NativeCombatCustodyTimeoutCommand, CampaignHostAdapter.NativeCombatCustodyTimeoutCommand),
        new(CampaignHostAcceptedStep.NativeReserveReleaseTimeoutKind, session => CampaignHostAdapter.TimeoutNativeReserveRelease(session, null, -1, -1, -1, null, "reserve-release-unavailable"),
            LegacyHostBuilderOracle.NativeReserveReleaseTimeoutCommand, CampaignHostAdapter.NativeReserveReleaseTimeoutCommand),
        new(CampaignHostAcceptedStep.NativeCycleControlTimeoutKind, session => CampaignHostAdapter.TimeoutNativeCycleControl(session, null, -1, -1, -1, null, "cycle-control-unavailable"),
            LegacyHostBuilderOracle.NativeCycleControlTimeoutCommand, CampaignHostAdapter.NativeCycleControlTimeoutCommand),
        new(CampaignHostAcceptedStep.NativeReserveReleaseCompletionKind, CampaignHostAdapter.CompleteNativeReserveRelease,
            LegacyHostBuilderOracle.NativeReserveReleaseCompletionCommand, CampaignHostAdapter.NativeReserveReleaseCompletionCommand),
        new(CampaignHostAcceptedStep.NativeRepeatBreakdownKind, CampaignHostAdapter.CompleteNativeRepeatBreakdown,
            LegacyHostBuilderOracle.NativeRepeatBreakdownCommand, CampaignHostAdapter.NativeRepeatBreakdownCommand),
        new(CampaignHostAcceptedStep.NativeCombatSuccessorKind, CampaignHostAdapter.CompleteNativeCombatSuccessor,
            LegacyHostBuilderOracle.NativeCombatSuccessorCommand, CampaignHostAdapter.NativeCombatSuccessorCommand),
        new(CampaignHostAcceptedStep.NativeCombatSettlementKind, CampaignHostAdapter.SettleNativeCombatWorld,
            LegacyHostBuilderOracle.NativeCombatSettlementCommand, CampaignHostAdapter.NativeCombatSettlementCommand),
        new(CampaignHostAcceptedStep.NativeCombatNoCustodyKind, CampaignHostAdapter.CompleteNoNativeCombatCustody,
            LegacyHostBuilderOracle.NativeCombatNoCustodyCommand, CampaignHostAdapter.NativeCombatNoCustodyCommand),
    ];

    // Exercise each System transition at each prefix. Even an unavailable transition
    // must preserve the builder's rejection type and message. Keep all probes immutable.
    internal static void AssertEquivalent(ExerciseSession session, string detail, string? captureAddress = null)
    {
        if (session.Pregame is not null) return;
        List<object>? captured = S7cPrefixCapture.Enabled && captureAddress is not null ? [] : null;
        Binding(() => LegacyHostBuilderOracle.QueryNativeCombatRbaRoundBinding(session),
            () => CampaignHostAdapter.QueryNativeCombatRbaRoundBinding(session), "RBA");
        Binding(() => LegacyHostBuilderOracle.QueryNativeCombatForceRoundBinding(session),
            () => CampaignHostAdapter.QueryNativeCombatForceRoundBinding(session), "Force");
        Binding(() => LegacyHostBuilderOracle.QueryNativeCombatSelectionRoundBinding(session),
            () => CampaignHostAdapter.QueryNativeCombatSelectionRoundBinding(session), "Selection");
        Binding(() => LegacyHostBuilderOracle.QueryNativeCombatSelectionRoundBinding(session, true),
            () => CampaignExercises.QueryNativeCombatSelectionRoundBinding(session, true), "Legacy Selection");
        Binding(() => LegacyHostBuilderOracle.QueryNativeCombatRetreatRoundBinding(session),
            () => CampaignHostAdapter.QueryNativeCombatRetreatRoundBinding(session), "Retreat");
        Binding(() => LegacyHostBuilderOracle.QueryNativeCombatCustodyRoundBinding(session),
            () => CampaignHostAdapter.QueryNativeCombatCustodyRoundBinding(session), "Custody");
        Binding(() => LegacyHostBuilderOracle.QueryNativeReserveReleaseRoundBinding(session),
            () => CampaignHostAdapter.QueryNativeReserveReleaseRoundBinding(session), "Reserve Release");
        Binding(() => LegacyHostBuilderOracle.QueryNativeCycleControlRoundBinding(session),
            () => CampaignHostAdapter.QueryNativeCycleControlRoundBinding(session), "Cycle Control");

        foreach (var builder in Builders)
        {
            ExerciseStepResult? result = null;
            var error = Record.Exception(() => result = builder.Apply(session));
            if (error is not null)
            {
                Assert.True(error is ArgumentException or InvalidOperationException,
                    $"{detail}/{builder.Kind}: unexpected transition error {error}");
                result = ExerciseStepResult.Rejected(CampaignActionSubmissionRejectionReason.InvalidAuthority);
            }
            var command = Compare(builder, session, result!, detail);
            HostBuilderRoleGoldens.AssertCommand(captureAddress, builder.Kind, command, result!.Evidence);
            if (builder.Kind == CampaignHostAcceptedStep.NativeCombatForceCancellationKind && command is not null)
                AssertCancelledBranch(result!.SuccessorSession!, detail, captureAddress);
            captured?.Add(new
            {
                builder.Kind,
                result!.IsAccepted,
                result.RejectionReason,
                Error = error?.GetType().FullName,
                error?.Message,
                Command = command,
                Receipt = result.Evidence is { } evidence ? CampaignActionAcceptanceReceiptSerializer.Serialize(evidence.Receipt) : null,
                Events = result.Evidence?.EventRecords,
                Snapshot = result.Evidence?.SnapshotCheckpoint,
            });
        }

        if (captureAddress is not null && captured is not null)
            S7cPrefixCapture.Write("builders", captureAddress, captured);

        void Binding<T>(Func<T> old, Func<T> current, string kind)
        {
            T? expected = default, actual = default;
            var oldError = Record.Exception(() => expected = old());
            var newError = Record.Exception(() => actual = current());
            CompareErrors(oldError, newError, $"{detail}/{kind} binding");
            Assert.Equal(expected, actual);
            captured?.Add(new { Binding = kind, Value = actual, Error = newError?.GetType().FullName, newError?.Message });
        }
    }

    // A cancellation is an accepted immutable branch even if the archived
    // persisted history took the normal completion instead. Exercise its existing
    // System continuation independently, without changing the persisted stream.
    private static void AssertCancelledBranch(ExerciseSession session, string detail, string? address)
    {
        foreach (var kind in new[] { CampaignHostAcceptedStep.NativeCombatAntiArmorKind, CampaignHostAcceptedStep.NativeCombatCancelledAssaultKind })
        {
            var builder = Builders.Single(value => value.Kind == kind);
            var result = builder.Apply(session);
            Assert.True(result.IsAccepted, $"{detail}/cancelled branch/{kind}: {result.RejectionReason}");
            var bytes = Compare(builder, session, result, $"{detail}/cancelled branch");
            Assert.NotNull(bytes);
            HostBuilderRoleGoldens.AssertCommand(address is null ? null : $"{address}/{kind}", kind, bytes, result.Evidence);
            if (address is not null)
                S7cPrefixCapture.Write("cancelled-branch", $"{address}/{kind}", new
                {
                    Command = bytes,
                    Receipt = CampaignActionAcceptanceReceiptSerializer.Serialize(result.Evidence!.Receipt),
                });
            session = result.SuccessorSession!;
        }
    }

    internal static void AssertGolden(ExerciseSession session, string kind, string commandHash, string receiptHash)
    {
        var builder = Builders.Single(value => value.Kind == kind);
        var result = builder.Apply(session);
        Assert.True(result.IsAccepted, $"{kind}: {result.RejectionReason}");
        var command = Compare(builder, session, result, kind);
        Assert.NotNull(command);
        Assert.Equal(commandHash, Convert.ToHexStringLower(SHA256.HashData(command)));
        Assert.Equal(receiptHash, Convert.ToHexStringLower(SHA256.HashData(CampaignActionAcceptanceReceiptSerializer.Serialize(result.Evidence!.Receipt))));
    }

    // Additional legacy and repeated-path goldens captured from merged S6b.
    private static readonly Dictionary<string, (string Command, string Receipt)> TargetGoldens =
        new Dictionary<string, (string Command, string Receipt)>(StringComparer.Ordinal)
        {
            ["campaign-476-agree-11/24/native-combat-no-custody"] = ("070e5bbff3db6a43bb78b69a7d69729bcade8db0ad7e6807cebff4a5427c9c11", "49297751c9ba0d4ed85fa02181cdaa014bd410030109c96733615969d0510e6e"),
            ["campaign-476-agree-14/24/native-combat-no-custody"] = ("1cb18193d28ce00edb1a86e0e9d546614641ec6f03ac80feeaddad8f89d4e97a", "cb9b19f3430005915ee5f926357f58f5559f3848d2063e49d58e43965523aa8a"),
            ["campaign-476-agree-6/24/native-combat-no-custody"] = ("61569fa40bd92d698bf17875b3c0edd4055595f4ffdca003b246d92cfb990ed4", "42f41fd6e75e8ec886f80c5131c985f71df6b6900a2f49fa34f613e64d980a5d"),
            ["campaign-476-repeat-11/24/native-combat-no-custody"] = ("8be71301fd725ac90b6b30829fbe7b38450fe66bc833beaff8dd4341baa7d795", "0d5773304a49c8e337d3bb100bbdf91ee91579a2ad4fdd5858332d709b209f76"),
            ["campaign-476-repeat-11/34/native-combat-force-cancellation"] = ("752b024c24e75b3c35e1206e0fd43f2ddf7c48add73e8711072e78905860ebd4", "12756e5e18389063cacb3f0ec561168f55998ac42cc6c7c80ed0267160e358c8"),
            ["campaign-476-repeat-11/36/native-combat-cancelled-assault"] = ("eca268b788f6a468b0a945fa530b947b912272f3f84a377401361580ed7bd2b3", "a570af935644e601564cab58e6e461154d7920749d5d4c43d9719539622a3078"),
            ["campaign-476-repeat-14/24/native-combat-no-custody"] = ("90ed91818ebca48bb61595d01ea9c5aff09c1689ebf68f9903a14377aca15753", "2ddb509d48168bf17343610f0972fe4af432aea1ee63f37f1097bb84aaec7f5c"),
            ["campaign-476-repeat-14/34/native-combat-force-cancellation"] = ("62e8315595275f427b4528da1cc1c6f4836eedf195a97f04aa17f52b142fd127", "44fbfa5fc70ed27c90d2729b61103cfbb135b3ad46868b0d3b5a461dc22d8a45"),
            ["campaign-476-repeat-14/36/native-combat-cancelled-assault"] = ("a11aff03759ec02fc6d69372fe5f2ff383c5cd29d14070bfc3cb03362e55ccd2", "06cc4589e409ca5521b4e5aef123d1c4c33b162c331a6858533ceee5e3f4432e"),
            ["campaign-476-repeat-5/34/native-combat-force-cancellation"] = ("beac862d585430a8197c8f4392312d3de2b8ae554615f2afd71438d3c26431d9", "636dde08e3d7955a280f2c3d3825ce83ddcf3702352a657a0d9a88a09c1c2b4e"),
            ["campaign-476-repeat-5/36/native-combat-cancelled-assault"] = ("56f08478baf6714df7b567c327396c75e7c8a22db62bed3623024418b6f6393e", "5bf8a72bf3657daeb3199dd81d35527b9e04e5718aff458098f3e084cc2f5624"),
            ["campaign-476-repeat-6/24/native-combat-no-custody"] = ("2454d0945d2a56256cee02b2f3a2d07a23a14757394b67a44faaf145e9616796", "276d015f31482a055ce55777106b4a7a655de05d7b0f1696295b2a0c266a0e08"),
            ["campaign-476-repeat-6/34/native-combat-force-cancellation"] = ("6a239a4c5aad2e8b07489fc8cad46dd0d612750b5cdd3d6ac555587064c8c52c", "34f6ddd8ee4616fb2c78d732a69738cc4e81273c59ca8667397e688131c0aee3"),
            ["campaign-476-repeat-6/36/native-combat-cancelled-assault"] = ("974c7989cb89afcafcd163cb1611a2dc39db52e5dcaa9f001d92a1350ea08af7", "eedefd5c451b82f3d643eeb4cb9ecc6027ea43bf172d56c182944c43a27bcf57"),
            ["campaign-476-rules/24/native-combat-no-custody"] = ("c22bb04edcd98dc90f55e1600f1e0110eb8a0a5ca67fd0c915821d7908dbee4d", "472fbdc97b0b90e56a6c88dfcc98cbc6dc5824cdf4a4027467941653bbe0aaed"),
            ["campaign-retreat-timeout/21/native-combat-retreat-timeout"] = ("511140189e3e98e705d6bf59c737552dabd03105c6fe9df7af8bd34d1cc3a5e2", "37980d61d95ece127c436ab9aa7561ead31d6f6cb8cae1b685c78288d0de06c0"),
            ["campaign-selection-timeout/13/native-combat-selection-timeout"] = ("06df25978136bee2890163931cd56bbb845523358242fd4452cd1d1339f6de92", "3d85bb8f118ff40ac17bd72ec0d6f86e110a9a40ed01f8506886fdd23ac88b7b"),
            ["campaign-selection-timeout/14/native-combat-no-attack"] = ("d74236446d880f856f8ea7af0286ef1300f41696b75c136e1b9c378ee28d56bc", "32f8313de0be1b9b8c3a2fd439d5beeb9639fcdbd91117418cd48496ad895405"),
            ["campaign-selection-timeout/24/native-combat-no-custody"] = ("8d230a0b3614ea98c0fdf136d4dc53c2ef509ea7ccafa8aae4b73092aa35efd3", "77995c0739447e9cc505bb0b3ced68413eb1d5d2bf8fee39d25b57b2972fce7a"),
            ["campaign-selection-timeout/30/native-repeat-breakdown"] = ("fe6e87835de4bc766d2664832064a01be418aa06b9b84f1f0ca23d19a369b43b", "c359a501a68e5278336fae03d3172ca4ad98e2ad55ad0981b22bb06d873fe9fc"),
            ["campaign-selection-timeout/31/native-combat-selection-timeout"] = ("52813f28f36552ac788c3f717e303886641aec254c51439982423f97cd24c2d2", "ce577559ab78b70d184e318ac479fd05e66aa9897fdf49bdda0c339e03f46ae5"),
            ["campaign-selection-timeout/32/native-repeat-combat-no-attack"] = ("aa641b0ad4c011a7095b393c0296b4419ffd6d84bbe16129a21bd4d901887997", "7b46f62a7fc62485cfb54243e25e3a3d228572621bd2ae696a612d9354dcf5a2"),
        };

    internal static void AssertAcceptedBuilder(ExerciseSession predecessor, ExerciseStepResult result, string kind)
    {
        Assert.True(result.IsAccepted, $"{kind}: {result.RejectionReason}");
        var builder = Builders.Single(value => value.Kind == kind);
        var command = Compare(builder, predecessor, result, kind);
        Assert.NotNull(command);
        var checkpoint = CampaignExercises.QueryCheckpoint(predecessor);
        var address = $"{checkpoint.CampaignId}/{checkpoint.StateVersion}/{kind}";
        var receipt = CampaignActionAcceptanceReceiptSerializer.Serialize(result.Evidence!.Receipt);
        var golden = TargetGoldens[address];
        Assert.Equal(golden.Command, Convert.ToHexStringLower(SHA256.HashData(command)));
        Assert.Equal(golden.Receipt, Convert.ToHexStringLower(SHA256.HashData(receipt)));
        S7cPrefixCapture.Write("targeted-builder", address, new { Command = command, Receipt = receipt });
    }

    // Compare the original builder with the replacement on every actual persisted
    // System step, using the separately verified replay successor and exact receipt.
    internal static void AssertPersistedStep(ExerciseSession predecessor, ExerciseSession successor,
        CampaignHostAcceptedStep step, string address)
    {
        var builder = Builders.SingleOrDefault(value => value.Kind == step.Kind);
        if (builder is null) return;
        var evidence = new ExerciseStepEvidence(
            CampaignActionAcceptanceReceiptSerializer.DeserializeCanonical(step.CanonicalReceipt),
            Assert.Single(step.EventRecords), step.SnapshotCheckpoint);
        var result = ExerciseStepResult.Accepted(successor, evidence);
        var command = Compare(builder, predecessor, result, address);
        Assert.NotNull(command);
        var receipt = CampaignActionAcceptanceReceiptSerializer.Serialize(evidence.Receipt);
        AssertBytes(step.CanonicalCommand, command, $"{address}/{builder.Kind}/persisted command");
        AssertBytes(step.CanonicalReceipt, receipt, $"{address}/{builder.Kind}/persisted receipt");
        S7cPrefixCapture.Write("persisted-builder", address, new
        {
            builder.Kind,
            Command = command,
            Receipt = receipt,
            Events = evidence.EventRecords,
            Snapshot = evidence.SnapshotCheckpoint,
        });
        AssertWrongRuntimeSlotRefuses(builder, predecessor, successor, evidence, address);
    }

    // On a real accepted keyed completion, move only its retained runtime to a
    // different role. Neither the historical builder nor its replacement may
    // construct a command from that unrelated payload.
    private static void AssertWrongRuntimeSlotRefuses(Builder builder, ExerciseSession predecessor,
        ExerciseSession successor, ExerciseStepEvidence evidence, string address)
    {
        if (builder.Kind is not (CampaignHostAcceptedStep.NativeCombatBarrageKind
            or CampaignHostAcceptedStep.NativeCombatForceCompletionKind
            or CampaignHostAcceptedStep.NativeCombatForceCancellationKind
            or CampaignHostAcceptedStep.NativeCombatRbaCancellationKind
            or CampaignHostAcceptedStep.NativeCombatAntiArmorKind
            or CampaignHostAcceptedStep.NativeCombatCancelledAssaultKind
            or CampaignHostAcceptedStep.NativeCombatAssaultResultKind
            or CampaignHostAcceptedStep.NativeCombatNoPostAssaultRetreatKind
            or CampaignHostAcceptedStep.NativeCombatSuccessorKind
            or CampaignHostAcceptedStep.NativeCombatSettlementKind
            or CampaignHostAcceptedStep.NativeCombatNoCustodyKind)) return;
        if (predecessor.PendingCheckpoint?.Key is not
            {
                Occurrence: CheckpointOccurrence.Second or CheckpointOccurrence.StageEntry
                    or CheckpointOccurrence.StageEntrySecond or CheckpointOccurrence.ThirdStage
                    or CheckpointOccurrence.ThirdStageSecond,
                Mechanic: CheckpointMechanic.CombatSelection or CheckpointMechanic.Assault,
            } pending) return;
        var key = pending with { Mechanic = CheckpointMechanic.Assault };
        var retained = Assert.IsType<RetainedOccurrenceEvent>(successor.RetainedEvents.Find(key));
        Assert.IsType<CampaignNativeRepeatAssaultRuntime>(retained.State);
        var wrong = key with
        {
            Occurrence = key.Occurrence == CheckpointOccurrence.ThirdStageSecond
            ? CheckpointOccurrence.StageEntrySecond : CheckpointOccurrence.ThirdStageSecond
        };
        var clone = SessionTamper.Clone(successor);
        SessionTamper.Set(clone, nameof(ExerciseSession.RetainedEvents), successor.RetainedEvents
            .Set(wrong, retained).Set(key, retained with { State = null }));
        var result = ExerciseStepResult.Accepted(clone, evidence);
        Assert.Null(Compare(builder, predecessor, result, $"{address}/wrong runtime slot"));
    }

    private static byte[]? Compare(Builder builder, ExerciseSession session, ExerciseStepResult result, string detail)
    {
        byte[]? expected = null, actual = null;
        var oldError = Record.Exception(() => expected = CampaignActionSubmissionSerializer.SerializeCanonical(builder.Old(session, result)));
        var newError = Record.Exception(() => actual = CampaignActionSubmissionSerializer.SerializeCanonical(builder.Current(session, result)));
        CompareErrors(oldError, newError, $"{detail}/{builder.Kind}");
        if (expected is not null)
        {
            Assert.NotNull(actual);
            AssertBytes(expected, actual, $"{detail}/{builder.Kind}/command");
        }
        return actual;
    }

    private static void CompareErrors(Exception? old, Exception? current, string detail) =>
        Assert.True(old?.GetType() == current?.GetType() && old?.Message == current?.Message,
            $"{detail}: old={old}, new={current}");

    private static void AssertBytes(byte[] old, byte[] current, string detail)
    {
        if (!old.AsSpan().SequenceEqual(current))
            Assert.Fail($"{detail}: old={Convert.ToHexString(old)} new={Convert.ToHexString(current)}");
    }
}
