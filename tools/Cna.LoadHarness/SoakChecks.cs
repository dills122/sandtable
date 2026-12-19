using System.Collections.Immutable;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Hosting;
using Cna.Core.Exercises;
using Cna.OrleansHost.Api;
using Microsoft.Data.Sqlite;

namespace Cna.LoadHarness;

internal sealed record GameEnd(string? Winner, IReadOnlyDictionary<string, long> Tally);

internal interface ISoakTerminalState
{
    GameEnd? Read(JsonElement axisObservation, JsonElement commonwealthObservation);
}

// Both seats must publish the identical marker. A one-sided or differing marker is a finding.
internal sealed class SoakTerminalState : ISoakTerminalState
{
    public GameEnd? Read(JsonElement axisObservation, JsonElement commonwealthObservation)
    {
        var ended = axisObservation.TryGetProperty("terminal", out var axis);
        if (ended != commonwealthObservation.TryGetProperty("terminal", out var commonwealth)
            || ended && axis.GetRawText() != commonwealth.GetRawText())
            throw new SoakFailure("terminal-marker-mismatch");
        if (!ended) return null;
        var result = axis.GetProperty("result").GetString();
        long axisWells = axis.GetProperty("axisWells").GetInt32(), commonwealthWells = axis.GetProperty("commonwealthWells").GetInt32();
        if (result != (axisWells > commonwealthWells ? "AxisWin" : axisWells < commonwealthWells ? "CommonwealthWin" : "Draw"))
            throw new SoakFailure("terminal-result-mismatch");
        if (axis.GetProperty("turn").GetInt32() != 3) throw new SoakFailure("terminal-turn-mismatch");
        // The rehearsal reads these two counts and a null winner for a draw.
        return new(result == "Draw" ? null : result == "AxisWin" ? "axis" : "commonwealth", new Dictionary<string, long>
        {
            ["axis"] = axisWells, ["commonwealth"] = commonwealthWells,
        });
    }
}

internal sealed class SoakFailure(string code) : Exception(code);

// One live seed and one disposable branch per worker. A SQLite backup includes the
// owner's seat epoch, reference key, open revisions and timers, as well as event history.
internal sealed class SoakPrefix : IDisposable
{
    private readonly SqliteConnection saved = Open(":memory:");
    private readonly string branchName = "soak-" + Guid.NewGuid().ToString("N");
    private readonly SqliteConnection anchor;
    internal CampaignDurableAuthorityJournalStore Store { get; }

    internal SoakPrefix()
    {
        anchor = Open(branchName);
        var journal = CampaignDurableAuthorityJournal.ForWorkingSet(() => Open(branchName),
            _ => false, contentResolver: Cna1979SyntheticContentResolver.Instance);
        Store = CampaignDurableAuthorityJournalStore.ForSingleCampaign(journal);
    }

    private static SqliteConnection Open(string name)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = name, Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared,
            Pooling = false,
        }.ConnectionString);
        connection.Open();
        return connection;
    }

    internal Task CaptureAsync(InProcessDriver host, string id, CancellationToken token) =>
        host.CopyPrefixAsync(id, saved, token);

    internal void Restore() => saved.BackupDatabase(anchor);

    internal async Task CheckReplayAsync(ExerciseSession liveSession, string id)
    {
        Restore();
        var live = CampaignExercises.Reconstruct(liveSession);
        var cold = CampaignExercises.Reconstruct(await Store.ReadVerifiedAsync(id));
        if (!live.IsVerified || !cold.IsVerified || live.EventStreamHash != cold.EventStreamHash ||
            !live.ReconstructedSnapshotBytes!.AsSpan().SequenceEqual(cold.ReconstructedSnapshotBytes))
            throw new SoakFailure("cold-replay-mismatch");
    }

    public void Dispose()
    {
        anchor.Dispose();
        saved.Dispose();
    }
}

internal static class SoakChecks
{
    // Mirrors the executor's checkpoint tamper control. Change exactly one hex digit in a
    // real retained event. The clone shares immutable history and never enters a journal.
    internal static bool SampleTamper(ExerciseSession session)
    {
        const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var property = typeof(ExerciseSession).GetProperty("CurrentHistory", instance)!;
        var history = (ImmutableList<object>)property.GetValue(session)!;
        for (var i = history.Count - 1; i >= 0; i--)
        {
            var type = history[i].GetType();
            var serialize = type.GetMethod("SerializeCanonical", instance, Type.EmptyTypes);
            var deserialize = type.GetMethod("Deserialize", BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic, [typeof(ReadOnlyMemory<byte>)]);
            if (serialize is null || deserialize is null) continue;
            var bytes = ((byte[])serialize.Invoke(history[i], null)!).ToArray();
            var index = bytes.AsSpan().IndexOf("\"worldHash\":\"sha256:"u8);
            if (index < 0) continue;
            index += "\"worldHash\":\"sha256:".Length;
            bytes[index] = bytes[index] == '0' ? (byte)'1' : (byte)'0';
            var changed = deserialize.Invoke(null, [new ReadOnlyMemory<byte>(bytes)])!;
            var copy = (ExerciseSession)typeof(object).GetMethod("MemberwiseClone", instance)!.Invoke(session, null)!;
            property.SetValue(copy, history.SetItem(i, changed));
            if (CampaignExercises.Reconstruct(copy).FailureReason != ExerciseReconstructionFailureReason.InvalidHistory)
                throw new SoakFailure("tamper-not-invalid-history");
            return true;
        }
        return false;
    }

    internal static void CheckObservation(JsonElement observation, ExerciseSession live, CampaignActionAudience seat)
    {
        var expected = CampaignHostObservation.Query(live, seat);
        var projection = JsonSerializer.SerializeToElement(expected, JsonSerializerOptions.Web);
        foreach (var field in projection.EnumerateObject())
        {
            if (!observation.TryGetProperty(field.Name, out var actual) || !JsonElement.DeepEquals(actual, field.Value))
                throw new SoakFailure("seat-observation-mismatch");
        }
        foreach (var field in observation.EnumerateObject())
        {
            if (field.Name is not ("contractVersion" or "campaignId" or "audience" or "deadline" or "observationRevision")
                && !projection.TryGetProperty(field.Name, out _))
                throw new SoakFailure("unexpected-seat-observation-field");
        }
    }

    internal static Action<string, string, JsonElement> PrivacyOracle(CampaignCreationRequest creation, HashSet<string> credentials)
    {
        var elements = Cna1979SyntheticContentResolver.Instance.ResolveV6(creation.ContentPackId, creation.ContentHash)
            .Artifact!.Definition.LegacyDefinition.Elements;
        var privateIds = elements.GroupBy(e => e.SideId).ToDictionary(g => g.Key, g =>
            g.SelectMany(e => new[] { e.ElementId, e.ParentFormationId, e.OrganizationId }).ToHashSet(StringComparer.Ordinal));
        return (operation, seat, payload) =>
        {
            var other = seat == "axis" ? "commonwealth" : "axis";
            foreach (var field in payload.EnumerateObject())
            {
                var publicField = operation switch
                {
                    "discover" => field.Name is "campaignId" or "audience" or "open" or "terminal",
                    "open" => field.Name is "campaignId" or "audience" or "stage" or "actingElementId"
                        or "revision" or "visibleCutBase64" or "publicActionRefs",
                    "submit" => field.Name is "accepted" or "openingRevision" or "publicActionRef",
                    "error" => field.Name is "code" or "requestId",
                    "observation" => true, // Full shape and nested values verified against the seat projection.
                    _ => false,
                };
                if (!publicField && !field.NameEquals("contractVersion"))
                    throw new SoakFailure("unexpected-seat-response-field");
            }
            if (operation == "discover")
                foreach (var entry in payload.GetProperty("open").EnumerateArray())
                    foreach (var field in entry.EnumerateObject())
                        if (field.Name is not ("openingStage" or "actionStage" or "actingElementIds" or "ruleNotImplemented"))
                            throw new SoakFailure("unexpected-discovery-field");
            Visit(payload);
            void Visit(JsonElement node)
            {
                switch (node.ValueKind)
                {
                    case JsonValueKind.Object:
                        foreach (var field in node.EnumerateObject())
                        {
                            if (field.NameEquals("visibleCutBase64"))
                            {
                                using var cut = JsonDocument.Parse(field.Value.GetBytesFromBase64());
                                Visit(cut.RootElement);
                            }
                            else Visit(field.Value);
                        }
                        break;
                    case JsonValueKind.Array:
                        foreach (var child in node.EnumerateArray()) Visit(child);
                        break;
                    case JsonValueKind.String:
                        var text = node.GetString()!;
                        if (credentials.Any(secret => text.Contains(secret, StringComparison.Ordinal)))
                            throw new SoakFailure("seat-secret-in-response");
                        if (privateIds[other].Contains(text) && !privateIds[seat].Contains(text))
                            throw new SoakFailure("opposing-private-id");
                        break;
                }
            }
        };
    }

    // Ignore transport identities and round clocks. Preserve game turn, position, both
    // visible worlds, and the actual contents of offers (including resources/choices).
    internal static string ProgressKey(IEnumerable<JsonElement> views)
    {
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes))
        {
            writer.WriteStartArray();
            foreach (var view in views) Write(view);
            writer.WriteEndArray();
            void Write(JsonElement value)
            {
                if (value.ValueKind == JsonValueKind.Object)
                {
                    writer.WriteStartObject();
                    foreach (var field in value.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                    {
                        if (field.Name.EndsWith("revision", StringComparison.OrdinalIgnoreCase) ||
                            field.Name is "deadline" or "stateVersion" or "publicActionRef" or "actionId") continue;
                        writer.WritePropertyName(field.Name);
                        Write(field.Value);
                    }
                    writer.WriteEndObject();
                }
                else if (value.ValueKind == JsonValueKind.Array)
                {
                    writer.WriteStartArray();
                    foreach (var child in value.EnumerateArray()) Write(child);
                    writer.WriteEndArray();
                }
                else value.WriteTo(writer);
            }
        }
        return Convert.ToHexString(SHA256.HashData(bytes.ToArray()));
    }
}
