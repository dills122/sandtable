using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Content;
using Cna.Core.Rules;
using Cna.Core.Visibility;

namespace Cna.Core.Campaigns;

internal enum CampaignNativeCycleControlChoiceV28
{
    Repeat,
    Finish,
}

// Reserve Release closes its own segment. This separate event chooses one of
// the two source-backed cycle edges without treating a linear catalog edge as
// an implicit player decision.
internal record CampaignNativeCycleControlV28(
    int ContractVersion, string CampaignId, long PriorStateVersion,
    string PriorEventHash, CampaignNativeCycleControlChoiceV28 Choice,
    int PriorCycleOrdinal, string ResultWorldHash,
    string NextPositionId, string? MovementWitnessActionId)
{
    internal const int CurrentContractVersion = 28;
    internal long StateVersion => checked(PriorStateVersion + 1);
    internal int NextCycleOrdinal => Choice == CampaignNativeCycleControlChoiceV28.Repeat
        ? checked(PriorCycleOrdinal + 1) : PriorCycleOrdinal;

    internal static CampaignNativeCycleControlV28 Create(
        CampaignNativeReserveReleaseStateV27 release,
        CampaignContentContext context,
        CampaignContactJournal contacts,
        CampaignNativeCycleControlChoiceV28 choice, IReadOnlyList<object>? history = null, bool retained = false)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(contacts);
        if (!Enum.IsDefined(choice) || !release.Completed
            || release.Position.SegmentId != LandSegmentIds.ReserveRelease
            || release.Position.ActorRole is not (LandActorRole.FirstActingSide
                or LandActorRole.SecondActingSide)
            || release.Pending(context).Count != 0
            || contacts.CampaignId != release.CampaignId
            || contacts.AuthorityVersion != release.StateVersion)
            throw new InvalidOperationException("Cycle control requires completed same-cut Reserve Release.");

        LandSequencePosition next;
        string? witnessActionId = null;
        if (choice == CampaignNativeCycleControlChoiceV28.Repeat)
        {
            if (!SupportsRepeatRole(release, history) && !(retained && AcceptedRepeatRoleBeforeNarrowing(release, history)))
                throw new CampaignRuleNotImplementedException(
                    "This occurrence does not support Repeat.");
            var witness = RepeatWitness(release, context, contacts)
                ?? throw new InvalidOperationException("Repeat requires a supported movement witness and retained Combat cursor.");
            witnessActionId = witness.ActionId;
            var movement = Cna1979LandSequenceV4.CreateTurn(
                release.Position.GameTurn).Single(value =>
                    value.OperationStage == release.Position.OperationStage
                    && value.ActorRole == release.Position.ActorRole
                    && value.SegmentId == LandSegmentIds.Movement);
            next = new LandSequencePosition(movement.ContractVersion,
                movement.PositionId, movement.GameTurn,
                movement.OperationStage, movement.StageId,
                movement.PhaseId, movement.SegmentId, movement.StepId,
                movement.ActorRole, release.ActingSide, movement.Sources);
            Cna1979LandSequenceV4.RequireMaterializedMovement(next);
        }
        else
        {
            next = Cna1979LandSequenceV4.GetNext(release.Position);
            if (next.PhaseId != LandPhaseIds.TruckConvoyMovement
                || next.GameTurn != release.Position.GameTurn
                || next.OperationStage != release.Position.OperationStage
                || next.ActorRole != release.Position.ActorRole)
                throw new InvalidOperationException(
                    "Finish must enter same-slot Truck Convoy Movement.");
        }
        return new(CurrentContractVersion, release.CampaignId,
            release.StateVersion, release.HeadEventHash, choice,
            release.CycleOrdinal,
            CampaignNativeCombatPaidWorldV22.Hash(release.World),
            next.PositionId, witnessActionId);
    }

    // The one answer to "can this occurrence continue after Repeat": the offer and every new
    // submission read it. A turn entered by rollover continues either role in any stage. The initial
    // turn has a repeated cycle only for Stage 1's first acting side (#779).
    internal static bool SupportsRepeatRole(CampaignNativeReserveReleaseStateV27 release, IReadOnlyList<object>? history) =>
        release.Position is { ActorRole: LandActorRole.FirstActingSide or LandActorRole.SecondActingSide, OperationStage: 1 or 2 or 3 }
        && (history?.OfType<CampaignNativeEndOfTurnV55>().LastOrDefault()?.NextGameTurn == release.Position.GameTurn
            || release.Position is { ActorRole: LandActorRole.FirstActingSide, OperationStage: 1 });

    // Replay and import only (#789). Before #784 narrowed SupportsRepeatRole, a Repeat was accepted
    // for every first acting side, including the initial turn's Stages 2 and 3. Such a retained,
    // accepted event must still replay byte for byte; it is never offered or accepted anew. This is
    // exactly the predicate that accepted it, so replay admits nothing that was not once accepted.
    internal static bool AcceptedRepeatRoleBeforeNarrowing(CampaignNativeReserveReleaseStateV27 release, IReadOnlyList<object>? history) =>
        release.Position.ActorRole == LandActorRole.FirstActingSide
        || release.Position is { ActorRole: LandActorRole.SecondActingSide, OperationStage: 1 or 2 or 3 }
            && history?.OfType<CampaignNativeEndOfTurnV55>().LastOrDefault()?.NextGameTurn == release.Position.GameTurn;

    internal static MoveElementAction? RepeatWitness(CampaignNativeReserveReleaseStateV27 release,
        CampaignContentContext context, CampaignContactJournal contacts) =>
        release.CycleOrdinal >= 1 && release.HasRetainedCombatRandomCursor
            ? CampaignCycleContinuationMovementWitnessV28.Find(release, context, contacts) : null;

    internal static CampaignNativeCycleControlV28 Replay(
        CampaignNativeReserveReleaseStateV27 release,
        CampaignContentContext context,
        CampaignContactJournal contacts,
        ReadOnlyMemory<byte> canonicalEvent, IReadOnlyList<object>? history = null)
    {
        var parsed = Deserialize(canonicalEvent);
        CampaignNativeCycleControlV28 expected = parsed is CampaignNativeCycleControlTimeoutV34 timeout
            ? CampaignNativeCycleControlTimeoutV34.Create(release, context, contacts,
                timeout.ConfigurationHash, timeout.OpenedAtUnixMilliseconds,
                timeout.DeadlineUnixMilliseconds, timeout.HighWaterUnixMilliseconds,
                timeout.CancelledAtUnixMilliseconds, timeout.Reason)
            : Create(release, context, contacts, parsed.Choice, history, retained: true);
        if (!canonicalEvent.Span.SequenceEqual(expected.SerializeCanonical()))
            throw new InvalidCampaignHistoryException(
                "Cycle control differs from completed Reserve Release authority.");
        return expected;
    }

    internal virtual byte[] SerializeCanonical()
    {
        if (ContractVersion != CurrentContractVersion || PriorStateVersion < 1
            || PriorCycleOrdinal < 1 || !Enum.IsDefined(Choice)
            || !IsHash(PriorEventHash) || !IsHash(ResultWorldHash)
            || (Choice == CampaignNativeCycleControlChoiceV28.Repeat)
                != (MovementWitnessActionId is not null)
            || MovementWitnessActionId is not null && !IsHash(MovementWitnessActionId))
            throw new JsonException("Invalid cycle control event.");
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("contractVersion", ContractVersion);
            writer.WriteString("eventType", "movement-combat-cycle-control");
            writer.WriteString("campaignId", ContentContractGuards.RequireStableId(
                CampaignId, nameof(CampaignId)));
            writer.WriteNumber("priorStateVersion", PriorStateVersion);
            writer.WriteString("priorEventHash", PriorEventHash);
            writer.WriteString("choice", Choice.ToString());
            writer.WriteNumber("priorCycleOrdinal", PriorCycleOrdinal);
            writer.WriteString("resultWorldHash", ResultWorldHash);
            writer.WriteString("nextPositionId", ContentContractGuards.RequireStableId(
                NextPositionId, nameof(NextPositionId)));
            writer.WriteString("movementWitnessActionId", MovementWitnessActionId);
            writer.WriteEndObject();
        }
        return stream.ToArray();
    }

    internal static CampaignNativeCycleControlV28 Deserialize(
        ReadOnlyMemory<byte> canonicalEvent)
    {
        try
        {
            if (canonicalEvent.Length is < 1 or > 8192)
                throw new JsonException("Cycle control event exceeds its byte bound.");
            using var document = JsonDocument.Parse(canonicalEvent);
            var root = document.RootElement;
            if (root.GetProperty("eventType").GetString() == "movement-combat-cycle-timeout")
                return CampaignNativeCycleControlTimeoutV34.Deserialize(canonicalEvent);
            CampaignSnapshotSerializer.RequireProperties(root, "contractVersion",
                "eventType", "campaignId", "priorStateVersion", "priorEventHash",
                "choice", "priorCycleOrdinal", "resultWorldHash", "nextPositionId",
                "movementWitnessActionId");
            if (root.GetProperty("eventType").GetString()
                != "movement-combat-cycle-control")
                throw new JsonException("Unknown cycle control event.");
            var parsed = new CampaignNativeCycleControlV28(
                root.GetProperty("contractVersion").GetInt32(),
                root.GetProperty("campaignId").GetString()!,
                root.GetProperty("priorStateVersion").GetInt64(),
                root.GetProperty("priorEventHash").GetString()!,
                Enum.Parse<CampaignNativeCycleControlChoiceV28>(
                    root.GetProperty("choice").GetString()!),
                root.GetProperty("priorCycleOrdinal").GetInt32(),
                root.GetProperty("resultWorldHash").GetString()!,
                root.GetProperty("nextPositionId").GetString()!,
                root.GetProperty("movementWitnessActionId").GetString());
            if (!canonicalEvent.Span.SequenceEqual(parsed.SerializeCanonical()))
                throw new JsonException("Noncanonical cycle control event.");
            return parsed;
        }
        catch (Exception exception) when (exception is ArgumentException
            or InvalidOperationException or KeyNotFoundException or FormatException
            or NullReferenceException)
        {
            throw new JsonException("Invalid cycle control event.", exception);
        }
    }

    private static bool IsHash(string? value) => value is { Length: 71 }
        && value.StartsWith("sha256:", StringComparison.Ordinal)
        && value.AsSpan(7).ToString().All(digit => digit is (>= '0' and <= '9')
            or (>= 'a' and <= 'f'));
}
