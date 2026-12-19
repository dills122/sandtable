using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    private enum TerminalLeg { Whole, Prefix, Result }

    // These seed-104 cuts contain only accepted steps and completed rounds, never credentials,
    // openings or reference keys. The prefix rows pin the exact canonical events. The result
    // rows restore into fresh campaigns and pass the normal journal verification before play.
    // To regenerate, read the prefix fixture at the split before comparison. Gzip a JSON
    // object with Steps (accepted_steps ordered by sequence), Cycles and Selections
    // (cycle_rounds and selection_rounds ordered by entry_state_version). Each row is
    // SELECT * in schema order, with BLOBs represented as { "bytes": "<base64>" }.
    private sealed record TerminalCheckpoint(JsonElement[][] Steps, JsonElement[][] Cycles, JsonElement[][] Selections)
    {
        // Rows use the journal schema column order. owner_public_ref marks HTTP submissions.
        public int OwnerSteps => Steps.Count(row => row[4].ValueKind != JsonValueKind.Null);
        public IEnumerable<byte[]> CanonicalEvents => Steps.Select(row => row[9].GetProperty("bytes").GetBytesFromBase64());
    }

    private static TerminalCheckpoint ReadTerminalCheckpoint(string campaignId)
    {
        using var resource = typeof(CampaignDurableAuthorityJournalTests).Assembly.GetManifestResourceStream(
            $"Cna.OrleansHost.Tests.Fixtures.{campaignId}.json.gz");
        Assert.NotNull(resource);
        using var gzip = new GZipStream(resource, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<TerminalCheckpoint>(gzip)!;
    }

    private static async Task RestoreTerminalCheckpoint(JournalFixture fixture, string campaignId, TerminalCheckpoint cut)
    {
        var token = TestContext.Current.CancellationToken;
        using var workingSet = fixture.MartenBackend is { } backend
            ? await backend.OpenAsync([campaignId], () => throw new InvalidOperationException("Missing reference key."), token)
            : null;
        using var connection = workingSet?.Connect() ?? new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = fixture.Path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
        if (workingSet is null) connection.Open();
        using var transaction = connection.BeginTransaction();
        Insert("accepted_steps", cut.Steps);
        Insert("cycle_rounds", cut.Cycles);
        Insert("selection_rounds", cut.Selections);
        using var update = connection.CreateCommand();
        update.Transaction = transaction;
        update.CommandText = """
            UPDATE campaigns SET head_sequence=$count,
                head_hash=(SELECT record_hash FROM accepted_steps WHERE campaign_id=$id AND sequence=$count)
            WHERE campaign_id=$id AND head_sequence=0
            """;
        update.Parameters.AddWithValue("$id", campaignId);
        update.Parameters.AddWithValue("$count", cut.Steps.Length);
        Assert.Equal(1, update.ExecuteNonQuery());
        transaction.Commit();
        if (workingSet is not null) await workingSet.FlushAsync(token);

        void Insert(string table, JsonElement[][] rows)
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = $"INSERT INTO {table} VALUES ({string.Join(",", rows[0].Select((_, i) => $"$p{i}"))})";
            foreach (var row in rows)
            {
                insert.Parameters.Clear();
                for (var i = 0; i < row.Length; i++)
                    insert.Parameters.AddWithValue($"$p{i}", row[i].ValueKind switch
                    {
                        JsonValueKind.Null => DBNull.Value,
                        JsonValueKind.Number => row[i].GetInt64(),
                        JsonValueKind.Object => row[i].GetProperty("bytes").GetBytesFromBase64(),
                        _ => row[i].GetString()!,
                    });
                insert.ExecuteNonQuery();
            }
        }
    }
}
