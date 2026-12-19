using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Hosting;
using Cna.OrleansHost.Api;
using Cna.OrleansHost.Campaigns;
using Microsoft.Data.Sqlite;

namespace Cna.LoadHarness;

/// <summary>
/// Records one in-process campaign walk as the accepted-step fixture that
/// <c>Cna.Core.Tests.Legality.OfferedEqualsAcceptedTests</c> replays (single-source legality, issue #726,
/// slice L0). The walk goes through the real grain and durable journal, so the fixture holds exactly the
/// steps a Host accepted, owner decisions and System continuations alike.
///
/// A fixture row is <c>[kind, actingElementId, command, event, receipt, checkpoint]</c> with the four
/// payloads in base64. Only accepted canonical records are written: no seat credential, no public
/// reference, no rejected command.
/// </summary>
internal static class LegalityFixtureRecorder
{
    internal const string Usage = "--record-legality-fixture <wells-v2|contact> <seed> "
        + "<stage2|turn2-reserve|turn2-movement-complete|turn2-first-side-complete|turn2-stage2-preamble-complete|turn2-complete|game-end|frontier> "
        + "<random|advance> <max-steps> <output.json.gz>";

    private static readonly string[] MovementStages = ["movement", "second-movement", "stage-entry-movement", "repeat-movement"];

    internal static async Task<int> RunAsync(string[] args)
    {
        if (args is not [var scenario, var seedArg, var until, var policy, var limitArg, var output]
            || scenario is not ("wells-v2" or "contact") || policy is not ("random" or "advance")
            || !ulong.TryParse(seedArg, NumberStyles.None, CultureInfo.InvariantCulture, out var seed)
            || !int.TryParse(limitArg, NumberStyles.None, CultureInfo.InvariantCulture, out var limit) || limit < 1
            || File.Exists(output))
            throw new ArgumentException("Usage: cna-load " + Usage);
        var config = HarnessConfig.Parse(["--output", Path.Combine(Path.GetTempPath(), "legality-" + Guid.NewGuid().ToString("N")),
            "--until", "turn2-reserve", "--policy", "random-legal-full"]) with
        {
            RootSeed = seed,
            RaceToTheWells = true,
            RaceToTheWellsV2 = scenario == "wells-v2",
            ContactLab = scenario == "contact",
        };
        var id = $"legality-{scenario}-{seedArg}-{policy}";
        Console.WriteLine($"{id}: starting legality walk.");
        var (creation, _) = InProcessDriver.Creation(config, id);
        var random = seed ^ 0x9e3779b97f4a7c15UL;
        var steps = 0;
        var status = "step-limit";
        await using var driver = new InProcessDriver(config);
        await driver.StartAsync(CancellationToken.None);
        var seats = await driver.CreateAsync(id);
        for (; steps < limit; steps++)
        {
            var offers = new List<(CampaignSeatCredential Seat, string Opening, string Action, string Element)>();
            try
            {
                foreach (var seat in seats)
                    foreach (var entry in (await driver.DiscoverAsync(seat)).Open.Where(entry => !entry.RuleNotImplemented))
                        foreach (var element in entry.ActingElementIds)
                            offers.Add((seat, entry.OpeningStage, entry.ActionStage, element));
            }
            catch (CampaignBoundarySystemStepRejectedException)
            {
                // The next System step is explicitly not implemented: the end of what this engine plays.
                status = "frontier";
                break;
            }
            if (offers.Count == 0)
            {
                var session = await driver.LiveSessionAsync(id);
                if (CampaignHostAdapter.QueryTerminal(session) is not null)
                {
                    status = "game-end";
                    break;
                }

                // Preserve the history and diagnostics for a genuinely stuck head.
                var where = CampaignHostObservation.Query(session, CampaignActionAudience.Axis).Position;
                Console.WriteLine($"{id}: no owner opening is advertised at game turn {where?.GameTurn} {where?.PositionId}; "
                    + $"catalog: {CampaignOpenSeatCatalog.CandidatesFor(session).ExceptionReason ?? "no reason"}.");
                status = "no-opening-advertised";
                break;
            }
            offers.Sort((left, right) => (left.Seat.Audience, left.Opening, left.Element).CompareTo((right.Seat.Audience, right.Opening, right.Element)));
            var pool = policy == "advance" && offers.Any(offer => !MovementStages.Contains(offer.Opening))
                ? offers.Where(offer => !MovementStages.Contains(offer.Opening)).ToList() : offers;
            var chosen = policy == "advance" ? pool[0] : pool[(int)(Next(ref random) % (ulong)pool.Count)];
            // Opening drains pending System steps durably, so the stop is tested on the drained head.
            var cut = await driver.OpenAsync(chosen.Seat, chosen.Opening, chosen.Element, "open");
            var position = CampaignHostObservation.Query(await driver.LiveSessionAsync(id), CampaignActionAudience.Axis).Position;
            if (until != "frontier" && position is not null && SoakSeed.AtStop(until, position.GameTurn, position.PositionId))
            {
                status = until;
                break;
            }
            var candidates = Enumerable.Range(0, cut.PublicActionRefs.Length).ToList();
            if (policy == "advance") candidates = [AdvanceChoice(chosen.Opening, cut.VisibleBytes, cut.PublicActionRefs.Length)];
            var accepted = false;
            while (candidates.Count > 0 && !accepted)
            {
                var at = (int)(Next(ref random) % (ulong)candidates.Count);
                accepted = (await driver.SubmitAsync(chosen.Seat, chosen.Action, chosen.Element, cut.Revision,
                    cut.PublicActionRefs[candidates[at]])).IsAccepted;
                candidates.RemoveAt(at);
            }
            if (!accepted)
                throw new InvalidOperationException($"No option of {chosen.Opening}/{chosen.Element} was accepted after {steps} steps.");
        }

        // The last permitted submission can end the game before discovery runs again.
        if (steps == limit && CampaignHostAdapter.QueryTerminal(await driver.LiveSessionAsync(id)) is not null)
            status = "game-end";

        using var copy = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = ":memory:" }.ConnectionString);
        copy.Open();
        await driver.CopyPrefixAsync(id, copy, CancellationToken.None);
        var rows = new List<string?[]>();
        using (var command = copy.CreateCommand())
        {
            command.CommandText = """
                SELECT action_kind, acting_element_id, canonical_command, canonical_event, canonical_receipt, snapshot_checkpoint
                FROM accepted_steps WHERE campaign_id=$id ORDER BY sequence
                """;
            command.Parameters.AddWithValue("$id", id);
            using var reader = command.ExecuteReader();
            while (reader.Read())
                rows.Add([reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1),
                    .. Enumerable.Range(2, 4).Select(column => Convert.ToBase64String((byte[])reader.GetValue(column)))]);
        }
        FileStream file;
        try
        {
            file = File.Open(output, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        catch (IOException) when (File.Exists(output))
        {
            Console.Error.WriteLine($"{id}: refusing to overwrite existing fixture {output}.");
            return 1;
        }
        await using (file)
        await using (var gzip = new GZipStream(file, CompressionLevel.SmallestSize))
            await JsonSerializer.SerializeAsync(gzip, new
            {
                format = 1,
                setupId = creation.SetupId,
                seed,
                campaignId = id,
                policy,
                until,
                status,
                rows,
            });
        Console.WriteLine($"{id}: {status} after {steps} owner steps; {rows.Count} accepted steps written to {output}.");
        return status == until ? 0 : 1;
    }

    // "advance" completes without acting: the reserve "complete" choice, a Reaction decline, the
    // first option of the sealed rounds, otherwise the last option (finish, pass, no selection).
    private static int AdvanceChoice(string stage, byte[] visibleBytes, int count)
    {
        var wanted = stage switch
        {
            "reserve-designation" or "second-reserve" or "stage-entry-reserve" => "complete",
            "reaction" => "decline",
            _ => null,
        };
        using var visible = JsonDocument.Parse(visibleBytes);
        if (wanted is not null && visible.RootElement.TryGetProperty("choices", out var choices) && choices.ValueKind == JsonValueKind.Array)
        {
            var kinds = choices.EnumerateArray().Select(choice => choice.ValueKind == JsonValueKind.Object
                && choice.TryGetProperty("kind", out var kind) ? kind.GetString() : null).ToArray();
            var index = Array.IndexOf(kinds, wanted);
            if (index >= 0) return index;
        }
        return stage is "force-assignment" or "post-assault-retreat" or "custody" ? 0 : count - 1;
    }

    // SplitMix64, the same generator the bot policy uses, seeded from the engine seed alone.
    private static ulong Next(ref ulong state)
    {
        unchecked
        {
            state += 0x9e3779b97f4a7c15UL;
            var value = state;
            value = (value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL;
            value = (value ^ (value >> 27)) * 0x94d049bb133111ebUL;
            return value ^ (value >> 31);
        }
    }
}
