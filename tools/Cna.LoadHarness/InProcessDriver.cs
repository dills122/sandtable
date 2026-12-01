using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Rules;
using Cna.OrleansHost.Api;
using Cna.OrleansHost.Campaigns;
using Cna.OrleansHost.Timeouts;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.Data.Sqlite;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Orleans;
using Orleans.Hosting;

namespace Cna.LoadHarness;

internal sealed class InProcessDriver(HarnessConfig config) : IAsyncDisposable, ICampaignDriver
{
    internal const string SetupId = "rules-lab.breakdown.reaction.combat-infantry.v1";
    internal const string TurnBoundarySetupId = "rules-lab.breakdown.turn-boundary.gt1.v1";
    internal const string CombatGt1SetupId = "rules-lab.breakdown.turn-boundary.combat.gt1.v1";
    internal const string RaceToTheWellsSetupId = "tp.race-to-the-wells.v1";
    internal const string ContactLabSetupId = "tp.race-to-the-wells.contact-lab.v1";
    internal const string RaceToTheWellsV2SetupId = "tp.race-to-the-wells.v2";
    internal const ulong LabSeed = 12345;
    internal const int BudgetMs = 3_600_000;
    internal const string Boundary = "land.position.operation-2.initiative-declaration";
    private readonly string directory = Path.Combine(Path.GetTempPath(), "sandtable-load-" + Guid.NewGuid().ToString("N"));
    private readonly string operatorSecret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
    private IHost? silo;
    internal string OperatorSecret => config.BaseUrl is null ? operatorSecret
        : Environment.GetEnvironmentVariable("SANDTABLE_LOAD_OPERATOR_SECRET")!;
    internal Uri? Address { get; private set; }
    internal CancellationToken ApplicationStopping => silo!.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
    private PostgresBacking? postgres;
    internal PostgresBacking? Postgres => postgres;
    private CampaignDurableAuthorityJournalStore? store;
    private CampaignDurableAuthorityJournalStore Store => store ?? throw new InvalidOperationException("Silo not started.");
    private IGrainFactory Grains => silo!.Services.GetRequiredService<IGrainFactory>();

    // LocalCampaignSimulator bootstrap. HTTP mode runs the actual outward route map on a loopback Kestrel listener.
    internal async Task StartAsync(CancellationToken cancellationToken, CampaignDurableAuthorityJournalStore? probeStore = null)
    {
        if (config.BaseUrl is not null)
        {
            Address = config.BaseUrl;
            return;
        }
        if (probeStore is not null) store = probeStore;
        else if (config.Store == "postgres")
        {
            postgres = new PostgresBacking(config.HotPool);
            await postgres.StartAsync(cancellationToken).ConfigureAwait(false);
            store = await postgres.CreateStoreAsync(operatorSecret, cancellationToken).ConfigureAwait(false);
        }
        else
            store = new(directory, operatorSecret, contentResolver: Cna1979SyntheticContentResolver.Instance);
        if (config.Driver == "http")
        {
            var web = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            web.Configuration["CampaignJournal:EnableOutwardApi"] = "true";
            web.Configuration["CampaignJournal:OperatorSecret"] = operatorSecret;
            web.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
            web.Services.AddSingleton(Store);
            web.Services.AddSingleton<ICampaignRoundDeadlineSink, MartenCampaignRoundDeadlineSink>();
            web.Logging.SetMinimumLevel(LogLevel.Warning);
            web.Host.UseOrleans(ConfigureSilo);
            var app = web.Build();
            silo = app;
            if (web.Configuration.GetValue<bool>("CampaignJournal:EnableOutwardApi"))
                app.MapDurableCampaignApi();
            await app.StartAsync(cancellationToken).ConfigureAwait(false);
            Address = new Uri(app.Services.GetRequiredService<IServer>().Features
                .Get<IServerAddressesFeature>()!.Addresses.Single());
            return;
        }

        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddSingleton(Store);
        builder.Services.AddSingleton<ICampaignRoundDeadlineSink, MartenCampaignRoundDeadlineSink>();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.UseOrleans(ConfigureSilo);
        silo = builder.Build();
        await silo.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void ConfigureSilo(ISiloBuilder s)
    {
        s.UseLocalhostClustering(siloPort: FreePort(), gatewayPort: 0);
        s.AddReminders();
        s.UseInMemoryReminderService();
    }

    internal static (CampaignCreationRequest Request, CampaignDecisionTimingConfigurationV1 Timing) Creation(HarnessConfig config, string id, int ordinal = 0)
    {
        var request = config.RaceToTheWellsV2
            ? new CampaignCreationRequest(1, id, Cna1979Ruleset.Manifest.Hash, EngineSeed(config, ordinal), RaceToTheWellsV2SetupId,
                "sha256:57ca00e4c329fcea5ed1c5efdb1073d2847eb01adbe2f5ee7c30f00dd035dc8e",
                "rules-lab.content.race-to-the-wells.v2",
                "sha256:d8acd7cc8f5ea1dcacdc3166a8caf1981b79ce40e23acba5f8b47df7a886e360",
                "race-to-the-wells-v2")
            : config.ContactLab
            ? new CampaignCreationRequest(1, id, Cna1979Ruleset.Manifest.Hash, EngineSeed(config, ordinal), ContactLabSetupId,
                "sha256:45949317b83635769298a708370530a085c0aba56628cb7fa0de8b79cab65e17",
                "rules-lab.content.race-to-the-wells.contact-lab.v1",
                "sha256:b0fa34eed06568260c862e4f4bc7b147e07f0c5f3e5f675d98e478709517cb56",
                "race-to-the-wells-contact-lab")
            : config.RaceToTheWells
            ? new CampaignCreationRequest(1, id, Cna1979Ruleset.Manifest.Hash, EngineSeed(config, ordinal), RaceToTheWellsSetupId,
                "sha256:d61102e6537885077a8a6a6914a2f08af13cec4b2b0b5ef69e5f68149834f518",
                "rules-lab.content.race-to-the-wells.v1",
                "sha256:c302d76fe7c024e9fe3c8b8bbf3c42fbf415a941af4df929b6f75cc392c3800e",
                "race-to-the-wells")
            : config.CombatGt1
            ? new CampaignCreationRequest(1, id, Cna1979Ruleset.Manifest.Hash, LabSeed, CombatGt1SetupId,
                "sha256:f5e5b4a48ca9da4f7bbfa48e56183a9ca3f22b1acb735a8500a78a0b241083d4",
                "rules-lab.content.breakdown-turn-boundary.combat.gt1.v1",
                "sha256:37724a4ae5e69acdd71e30e458029a9d74bb93df90caca7d922c259014cdde04",
                "breakdown-turn-boundary-combat-gt1")
            : config.Until != "stage2"
            ? new CampaignCreationRequest(1, id, Cna1979Ruleset.Manifest.Hash, LabSeed, TurnBoundarySetupId,
                "sha256:e6f9d8de65a7f01fec9089d3f58e8f94871214a7d628c52508c9aecadca68dc6",
                "rules-lab.content.breakdown-turn-boundary.gt1.v1",
                "sha256:b0ac6f247766a4fbf45f11dae2d69c2893af0128f834a3c5683e6642522563aa",
                "breakdown-turn-boundary-gt1")
            : new CampaignCreationRequest(1, id, Cna1979Ruleset.Manifest.Hash, LabSeed, SetupId,
            "sha256:18734d3693747a35d855205f869917dc53dfdbdb9333ee32cb7764cbddaff3ac",
            "rules-lab.content.breakdown-reaction.combat-infantry.v1",
            "sha256:f6c8e7cbed61be1e99c877323471857b2d6b43a5bcfbe9475a59df9599e3498e",
            "breakdown-reaction-combat-infantry");
        var timing = new CampaignDecisionTimingConfigurationV1("rules-lab.campaign-timing.1", request.RulesetHash,
            request.ContentHash, [new("custody", BudgetMs, "leave-unguarded"),
                new("cycle-control", BudgetMs, "finish-phase"),
                new("force-assignment", BudgetMs, "cancel-incomplete-voluntary-round"),
                new("rba", BudgetMs, "cancel-without-decline"),
                new("reserve-release", BudgetMs, "convert-unresolved-i-retain-ii"),
                new("retreat", BudgetMs, "refuse-retreat"), new("selection", BudgetMs, "no-selection")]);
        return (request, timing);
    }

    internal static ulong EngineSeed(HarnessConfig config, int ordinal) =>
        config.RaceToTheWells ? checked(config.RootSeed + (ulong)ordinal) : LabSeed;

    public async Task<CampaignSeatCredential[]> CreateAsync(string id)
    {
        var (request, timing) = Creation(config, id);
        return await CreateAsync(request, timing).ConfigureAwait(false);
    }

    internal async Task<CampaignSeatCredential[]> CreateAsync(CampaignCreationRequest request, CampaignDecisionTimingConfigurationV1 timing)
    {
        await Store.CreateCampaignAsync(request, timing).ConfigureAwait(false);
        return await IssueSeatsAsync(request.CampaignId).ConfigureAwait(false);
    }

    internal async Task<CampaignSeatCredential[]> IssueSeatsAsync(string id)
    {
        var seats = new List<CampaignSeatCredential>();
        foreach (var audience in new[] { CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth })
        {
            var grant = await Store.IssueSeatGrantAsync(id, audience, operatorSecret).ConfigureAwait(false);
            seats.Add(await Store.RedeemSeatGrantAsync(grant).ConfigureAwait(false)
                ?? throw new InvalidOperationException("Seat grant was not redeemed."));
        }
        return [.. seats];
    }

    public Task<CampaignOpenSeatResult> DiscoverAsync(CampaignSeatCredential seat) => Store.QueryOpenForSeatAsync(seat);
    public Task<CampaignGrainOpeningResult> OpenAsync(CampaignSeatCredential seat, string stage, string element, string operation) =>
        Grains.GetGrain<ICampaignGrain>(seat.CampaignId).QueryOwnerOpeningAsync(stage, seat, element);
    public async Task<Submission> SubmitAsync(CampaignSeatCredential seat, string stage,
        string element, long revision, string reference)
    {
        var result = await Grains.GetGrain<ICampaignGrain>(seat.CampaignId)
            .SubmitOwnerActionAsync(stage, seat, element, revision, reference).ConfigureAwait(false);
        return new(result.IsAccepted, result.RejectionCode, result.IsAccepted
            ? CampaignActionAcceptanceReceiptSerializer.DeserializeCanonical(result.CanonicalReceipt!).CommittedStateVersion
            : null);
    }

    // Authoritative read is used exclusively for terminal verification, never to select bot actions.
    internal async Task<bool> AtBoundaryAsync(string id, string position = Boundary)
    {
        var session = await Store.ReadVerifiedAsync(id).ConfigureAwait(false);
        return CampaignExercises.QueryCheckpoint(session).PositionId == position
            && CampaignExercises.Reconstruct(session).IsVerified;
    }

    internal async Task<bool> VerifyReplayAsync(string id, ActionCoverage coverage)
    {
        var session = await Store.ReadVerifiedAsync(id).ConfigureAwait(false);
        var verified = CampaignExercises.Reconstruct(session).IsVerified;
        if (verified) coverage.RecordJournal(await ReadCanonicalEventsAsync(id).ConfigureAwait(false));
        return verified;
    }

    internal async Task CopyPrefixAsync(string id, SqliteConnection target, CancellationToken cancellation)
    {
        if (postgres is not null)
        {
            await postgres.CopyPrefixAsync(id, target, cancellation);
            return;
        }
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, id + CampaignDurableAuthorityJournal.CampaignFileExtension),
            Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ConnectionString);
        source.Open();
        source.BackupDatabase(target);
    }

    internal Task<ExerciseSession> LiveSessionAsync(string id) => Store.ReadVerifiedAsync(id);

    private async Task<byte[][]> ReadCanonicalEventsAsync(string id)
    {
        if (postgres is not null) return await postgres.ReadCanonicalEventsAsync(id).ConfigureAwait(false);
        var path = Path.Combine(directory, id + CampaignDurableAuthorityJournal.CampaignFileExtension);
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT canonical FROM (
                SELECT 0 AS sequence, creation_event AS canonical FROM campaigns WHERE campaign_id=$id
                UNION ALL
                SELECT sequence, canonical_event FROM accepted_steps WHERE campaign_id=$id
            ) ORDER BY sequence
            """;
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        var records = new List<byte[]>();
        while (await reader.ReadAsync().ConfigureAwait(false)) records.Add((byte[])reader.GetValue(0));
        return records.ToArray();
    }

#if CAPACITY_PROBE
    internal Task<ExerciseSession> CreateProbeCampaignAsync(CampaignCreationRequest request,
        CampaignDecisionTimingConfigurationV1 timing) => Store.CreateCampaignAsync(request, timing);

    internal sealed record ProbeEvidenceRow(long Sequence, string Kind, long Command, long EventBytes,
        long Receipt, long Checkpoint, long Contacts, string? CommandHash, string EventHash,
        string? ReceiptHash, string CheckpointHash, string ContactsHash);

    internal async Task<IReadOnlyList<ProbeEvidenceRow>> ProbeEvidenceLengthsAsync(string id)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, id + CampaignDurableAuthorityJournal.CampaignFileExtension),
            Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT 0, 'genesis', NULL, creation_event, NULL, initial_snapshot, initial_contacts
            FROM campaigns WHERE campaign_id=$id
            UNION ALL
            SELECT sequence, action_kind, canonical_command, canonical_event,
                canonical_receipt, snapshot_checkpoint, canonical_contacts
            FROM accepted_steps WHERE campaign_id=$id ORDER BY 1
            """;
        command.Parameters.AddWithValue("$id", id);
        await using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        var rows = new List<ProbeEvidenceRow>();
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var payloads = Enumerable.Range(2, 5).Select(index => reader.IsDBNull(index)
                ? null : (byte[])reader.GetValue(index)).ToArray();
            static string? Hash(byte[]? payload) => payload is null ? null : Convert.ToHexStringLower(SHA256.HashData(payload));
            rows.Add(new(reader.GetInt64(0), reader.GetString(1), payloads[0]?.LongLength ?? 0,
                payloads[1]!.LongLength, payloads[2]?.LongLength ?? 0, payloads[3]!.LongLength,
                payloads[4]!.LongLength, Hash(payloads[0]), Hash(payloads[1])!, Hash(payloads[2]),
                Hash(payloads[3])!, Hash(payloads[4])!));
        }
        return rows;
    }

    internal ExerciseSession ColdLoad(string id) => CampaignDurableAuthorityJournal.OpenExisting(
        Path.Combine(directory, id + CampaignDurableAuthorityJournal.CampaignFileExtension),
        contentResolver: Cna1979SyntheticContentResolver.Instance).ReadVerified(id);
#endif

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (silo is not null)
            {
                try { await silo.StopAsync().ConfigureAwait(false); }
                finally
                {
                    if (silo is WebApplication app) await app.DisposeAsync().ConfigureAwait(false);
                    else silo.Dispose();
                }
            }
        }
        finally
        {
            try
            {
                if (postgres is not null) await postgres.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            }
        }
    }
}
