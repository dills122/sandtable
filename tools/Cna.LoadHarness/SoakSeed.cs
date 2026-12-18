using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.ExerciseRunner.Artifacts;
using Cna.ExerciseRunner.Execution;
using Cna.OrleansHost.Api;

namespace Cna.LoadHarness;

internal sealed record SoakChoice(string Audience, string OpeningStage, string ActionStage, string Element, int Index);
internal sealed record SoakOffer(SoakChoice Choice, CampaignSeatCredential Seat, long Revision, string Reference);
internal sealed record SoakFinding(string Code, int Step, string? Position, SoakChoice? Choice);
internal static class SoakSeed
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal static async Task<int> RunAsync(string[] args, ISoakTerminalState? terminalState = null)
    {
        if (args is not [var seedArg, var scenario, var store, var until, var intervalArg, var limitArg, var output]
            || !ulong.TryParse(seedArg, NumberStyles.None, CultureInfo.InvariantCulture, out var seed)
            || scenario is not ("wells-v2" or "contact" or "combat" or "standard")
            || store is not ("sqlite" or "postgres") || !int.TryParse(intervalArg, out var interval) || interval < 1
            || !int.TryParse(limitArg, out var limit) || limit < 1 || File.Exists(output))
            throw new ArgumentException("Use the soak.py CLI.");
        var config = HarnessConfig.Parse(["--output", output, "--driver", "http", "--store", store,
            "--until", "turn2-reserve", "--policy", "random-legal-full"]) with
        {
            RootSeed = seed, RaceToTheWells = scenario is "wells-v2" or "contact", RaceToTheWellsV2 = scenario == "wells-v2",
            ContactLab = scenario == "contact", CombatGt1 = scenario == "combat",
        };
        var id = $"soak-{scenario}-{seedArg}";
        var ledger = ExerciseSeedLedger.Create(ExerciseRunIdentity.Standalone(id, seed));
        var bots = new Dictionary<CampaignActionAudience, BotPolicy>
        {
            [CampaignActionAudience.Axis] = new("random-legal-full", ledger, ExerciseSeedRole.Axis),
            [CampaignActionAudience.Commonwealth] = new("random-legal-full", ledger, ExerciseSeedRole.Commonwealth),
        };
        var (creation, _) = InProcessDriver.Creation(config, id);
        var credentials = new HashSet<string>(StringComparer.Ordinal);
        var inspect = SoakChecks.PrivacyOracle(creation, credentials);
        var findings = new List<SoakFinding>();
        var steps = 0;
        var offersChecked = 0;
        var offersRefused = 0;
        var replayChecks = 0;
        var tamperChecks = 0;
        int? firstDeadEnd = null;
        var status = "error";
        string? position = null;
        var turn = 0;
        GameEnd? terminal = null;
        var hook = terminalState ?? new SoakTerminalState();
        var states = new HashSet<string>();
        var watch = Stopwatch.StartNew();
        using var process = Process.GetCurrentProcess();
        var cpu = process.TotalProcessorTime;
        long rss = process.WorkingSet64;
        SoakChoice? context = null;
        using var stop = new CancellationTokenSource();
        using var control = new HttpRunControl(config, stop, stop.Token);
        await using var host = new InProcessDriver(config);
        using var prefix = new SoakPrefix();
        await using var branch = new InProcessDriver(config);
        try
        {
            await host.StartAsync(stop.Token);
            using var liveStopping = host.ApplicationStopping.Register(stop.Cancel);
            await branch.StartAsync(stop.Token, prefix.Store);
            using var branchStopping = branch.ApplicationStopping.Register(stop.Cancel);
            using var http = new HttpDriver(config, host.Address!, host.OperatorSecret, control, (_, _, _, _, _) => { }, "")
                { InspectSeatResponse = inspect };
            using var alternative = new HttpDriver(config, branch.Address!, branch.OperatorSecret, control, (_, _, _, _, _) => { }, "")
                { InspectSeatResponse = inspect };
            var seats = await http.CreateAsync(id, seed);
            credentials.UnionWith(seats.Select(s => s.Secret));
            while (true)
            {
                stop.Token.ThrowIfCancellationRequested();
                context = null;
                var views = new List<JsonElement>();
                var live = await host.LiveSessionAsync(id);
                foreach (var seat in seats)
                {
                    var observation = await http.ObserveAsync(seat);
                    SoakChecks.CheckObservation(observation, live, seat.Audience);
                    views.Add(observation);
                }
                var cursor = views[0].GetProperty("position");
                if (cursor.GetRawText() != views[1].GetProperty("position").GetRawText())
                    throw new SoakFailure("seat-position-mismatch");
                turn = cursor.GetProperty("gameTurn").GetInt32();
                position = cursor.GetProperty("positionId").GetString();
                terminal = hook.Read(views[0], views[1]);
                var boundary = AtStop(until, turn, position);
                var offers = new List<SoakOffer>();
                foreach (var seat in seats)
                {
                    var discovery = await http.DiscoverAsync(seat);
                    foreach (var entry in discovery.Open.OrderBy(e => e.OpeningStage, StringComparer.Ordinal))
                    {
                        if (entry.OpeningStage == "waiting" && entry.ActingElementIds.Count == 0) continue;
                        if (entry.ActingElementIds.Count == 0) throw new SoakFailure("empty-advertised-opening");
                        foreach (var element in entry.ActingElementIds.Order(StringComparer.Ordinal))
                        {
                            context = new(seat.Audience.ToString(), entry.OpeningStage, entry.ActionStage, element, -1);
                            if (entry.RuleNotImplemented) throw new SoakFailure("unsupported-advertised-opening");
                            var cut = await http.OpenAsync(seat, entry.OpeningStage, element, "open");
                            using var visible = JsonDocument.Parse(cut.VisibleBytes);
                            views.Add(visible.RootElement.Clone());
                            for (var index = 0; index < cut.PublicActionRefs.Length; index++)
                                offers.Add(new(context with { Index = index }, seat, cut.Revision, cut.PublicActionRefs[index]));
                        }
                    }
                }
                context = null;
                var owners = offers.Select(o => o.Seat.Audience).Distinct().ToArray();
                // Both unsealed sides own a Force Assignment seal. Once either seals,
                // Core offers only the other side. Other current cuts have a single owner.
                if (owners.Length > 1 && offers.Any(o => o.Choice.OpeningStage != "force-assignment"))
                    throw new SoakFailure("waiting-seat-advertised");
                await prefix.CaptureAsync(host, id, stop.Token);
                if (steps % interval == 0 || boundary || terminal is not null || offers.Count == 0 || steps == limit)
                {
                    await prefix.CheckReplayAsync(await host.LiveSessionAsync(id), id);
                    replayChecks++;
                    if (steps > 0 && SoakChecks.SampleTamper(live)) tamperChecks++;
                }
                process.Refresh();
                rss = Math.Max(rss, process.WorkingSet64);
                if (offers.Count == 0 && !boundary && terminal is null)
                {
                    firstDeadEnd = steps;
                    throw new SoakFailure("no-owner-option");
                }
                if (!states.Add(SoakChecks.ProgressKey(views)) && !boundary && terminal is null)
                    throw new SoakFailure("cycle-without-visible-progress");

                // Sample once from the complete, stable pool. Opaque refs and verification
                // never enter RNG material. Check sibling refs before committing the live choice.
                var halt = terminal is not null || boundary || steps == limit;
                var selected = -1;
                if (!halt)
                {
                    var owner = owners[steps % owners.Length];
                    var pool = Enumerable.Range(0, offers.Count).Where(i => offers[i].Seat.Audience == owner).ToArray();
                    selected = pool[bots[owner].Choose(pool.Length)];
                }
                var acceptedAlternatives = new List<SoakOffer>();
                for (var i = 0; i < offers.Count; i++)
                {
                    if (i == selected) continue;
                    prefix.Restore();
                    if (await Submit(alternative, offers[i])) acceptedAlternatives.Add(offers[i]);
                }
                if (halt)
                {
                    status = terminal is not null ? "game-end" : boundary ? "boundary" : "step-limit";
                    break;
                }
                if (!await Submit(http, offers[selected]))
                {
                    if (acceptedAlternatives.Count == 0)
                    {
                        firstDeadEnd = steps;
                        throw new SoakFailure("no-accepted-option");
                    }
                    // A rejection must leave the live prefix unchanged before a retry.
                    await prefix.CheckReplayAsync(await host.LiveSessionAsync(id), id);
                    var retry = bots[offers[selected].Seat.Audience].Choose(acceptedAlternatives.Count);
                    if (!await Submit(http, acceptedAlternatives[retry]))
                        throw new SoakFailure("fork-live-acceptance-mismatch");
                }
                steps++;
                if (steps % interval == 0)
                    Console.WriteLine($"Seed {seed} completed {steps} steps, {offersChecked} accepted refs.");
            }

            async Task<bool> Submit(HttpDriver transport, SoakOffer offer)
            {
                context = offer.Choice;
                var result = await transport.SubmitAsync(offer.Seat, context.ActionStage, context.Element, offer.Revision, offer.Reference);
                if (!result.IsAccepted)
                {
                    findings.Add(new("advertised-refused-" + result.RejectionCode, steps, position, context));
                    offersRefused++;
                    return false;
                }
                offersChecked++;
                return true;
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { status = "cancelled"; }
        catch (SoakFailure failure) { status = "finding"; findings.Add(new(failure.Message, steps, position, context)); }
        catch (HttpRequestException error) when (context is not null && error.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
        {
            status = "finding";
            findings.Add(new("advertised-http-" + (int)error.StatusCode!, steps, position, context));
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.GetType().Name + " in " + error.StackTrace);
            findings.Add(new("infrastructure-" + error.GetType().Name, steps, position, context));
        }
        if (findings.Count > 0 && status != "error") status = "finding";
        var resultRow = new { seed, scenario, store, until, status, steps, offersChecked, offersRefused, turn, position, replayChecks,
            tamperChecks, firstDeadEnd, findings, terminal, elapsedMs = (long)watch.Elapsed.TotalMilliseconds,
            cpuMs = (long)(process.TotalProcessorTime - cpu).TotalMilliseconds, sampledPeakRssBytes = rss };
        await File.WriteAllTextAsync(output, JsonSerializer.Serialize(resultRow, Json) + "\n");
        return status is "boundary" or "game-end" ? 0 : 1;
    }

    internal static bool AtStop(string until, int turn, string? position) => until switch
    {
        "stage2" => turn == 1 && position == InProcessDriver.Boundary,
        "turn2-reserve" => turn == 2 && position == "land.position.operation-1.first-player.reserve-designation",
        "turn2-movement-complete" => turn == 2 && position == "land.position.operation-1.first-player.movement-and-combat.breakdown-determination",
        "turn2-stage2-preamble-complete" => turn == 2 && position == "land.position.operation-2.first-player.reserve-designation",
        "turn2-first-side-complete" => turn == 2 && position == "land.position.operation-1.second-player.reserve-designation",
        "turn3-stage1-complete" => turn == 3 && position == InProcessDriver.Boundary,
        "turn2-complete" => turn == 3 && position == "land.position.operation-1.initiative-declaration",
        "game-end" => false,
        _ => throw new ArgumentException("Unknown stop point."),
    };
}
