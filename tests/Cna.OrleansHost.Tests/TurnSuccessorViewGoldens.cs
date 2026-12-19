using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Tests.Exercises.Sequencing;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

// Frozen from the A1 HTTP capture at 58873188, before the shared Reserve projection.
// Each row pins both seats at one persisted successor head (Reserve, Move, completion).
// The old S7c oracle cannot describe these newly exposed heads; the golden is additive.
internal static class TurnSuccessorViewGoldens
{
    private const string MovementCatalogHash = "886edb9b379937f4a83cc51b1429b8d3135c0e7fb843b9b6b917237a4d78f338";
    private const string CompletionCatalogHash = "33c5fd15e80021229d5e304b84543f1d94ac302cca51abfa1542f254d8b0e4b7";

    private sealed record Golden(string EventStreamHash, string CatalogHash, string AxisObservation,
        string AxisDiscovery, string CommonwealthObservation, string CommonwealthDiscovery);

    private static readonly IReadOnlyDictionary<(ulong Seed, int Prefix), Golden> Expected =
        new Dictionary<(ulong Seed, int Prefix), Golden>
        {
            [(2UL, 104)] = new("sha256:8904e665cacb2a1ec36c5e9e8610d958f024eefb1135592da8089762c67c023b", MovementCatalogHash,
            "2133d7803a41ba66a338fee525ab1eff1c661b2fee6941d1b2ca621c370cb038", "40d058ea7f0053077ed663cfd5bcd27c2f37d59c1c39f24c90e909bf0a5a8331",
            "6d84cb3ef071969553e8107d82f723dcf1800542dc0359ed49e2061d9dd3317f", "c13b457911b66faea239e0acebffafd286c03f0dd3b1b0fda44989f1adffad43"),
            [(2UL, 105)] = new("sha256:5975ec6365b000a053742c70b16fa8195590948d86103bba4d176373ba796b39", MovementCatalogHash,
            "2133d7803a41ba66a338fee525ab1eff1c661b2fee6941d1b2ca621c370cb038", "40d058ea7f0053077ed663cfd5bcd27c2f37d59c1c39f24c90e909bf0a5a8331",
            "7bb2ddd412b4af30d9b120b0779b4a67a93ac69ac5f9d59bc6bf27a09a220f18", "22575b48bbbe63fa8f763fdd1d82f72936422fe40fad7ec6ced97b2083914975"),
            [(2UL, 106)] = new("sha256:388537d05676ac8d4bca3c5969c962dc651b46e0f37bc6a7957f831e4be8ff5d", CompletionCatalogHash,
            "4426b896ec04266eb2f0db48d6fc8b72a058aef4583f5acca7dce0f8ed0a05cf", "40d058ea7f0053077ed663cfd5bcd27c2f37d59c1c39f24c90e909bf0a5a8331",
            "c3145ceb57541015a755f713bb65db29bd755221b78776757f34bc8f8984bbde", "35ab24b54b3b7ba83d85e248515d537b761fc6ad607d9ed261279f1e086eb576"),
            [(3UL, 104)] = new("sha256:e967181b4073eaf227407e354575a539f228b095623fef690994ce5cb417609e", MovementCatalogHash,
            "954fe635429e1d499206b65e964b8a89c5b06cc77ae3de532f092a75c69faa17", "b08539c74cb2fcdaf8b87ff8e4db7384ec5f0108c6af5eafd774695e4f2756fa",
            "0548a0ffd33b181e6703e5efee2aeb80c35e4948ad0c0e02ff46d940454f70cb", "35ab24b54b3b7ba83d85e248515d537b761fc6ad607d9ed261279f1e086eb576"),
            [(3UL, 105)] = new("sha256:7336bdb01df639788ecb55098d14086681f32a4c2727cfdcd0d460b229a9d380", MovementCatalogHash,
            "73bb3c13d8c4e9dff5d59654265811e5bc0a0f44d66f68f002c2138b2738cd31", "52259dac10c603b5df411307fc0a412107781894a87b3fd98f2cf616f470d0c1",
            "0548a0ffd33b181e6703e5efee2aeb80c35e4948ad0c0e02ff46d940454f70cb", "35ab24b54b3b7ba83d85e248515d537b761fc6ad607d9ed261279f1e086eb576"),
            [(3UL, 106)] = new("sha256:4753124fd94c55a23a7790ff045e0ce6c8a26884b0620f0d4e7ccda3df955685", CompletionCatalogHash,
            "aa45233523929fcefc6c5d5b666c3aa7b63739e19b8176eab9369ea8464f9aeb", "40d058ea7f0053077ed663cfd5bcd27c2f37d59c1c39f24c90e909bf0a5a8331",
            "5cf607635eba77c8c348004eb58a0bb902c42ae1eff22341487e3fd8f60df444", "35ab24b54b3b7ba83d85e248515d537b761fc6ad607d9ed261279f1e086eb576"),
            [(12345UL, 104)] = new("sha256:c96efb39a218a76a6ee24cfe4a9f282228aa21cb67057da71e91b7ad41fb5348", MovementCatalogHash,
            "3f0639b7816d4713e88a6305191fd5a5e582abbda747a3b7da8536f60ea625f6", "f86d28358852a26dc1a964564b4979b2bfd1799d1f373f5830c0125d7e7d531c",
            "3c039dc8e1e49d57ec947af1c4327ed8808637229746e63de8a8fd7b1db0822b", "17e9fc49fcd444df5498658eead6481cfb81210ebe53ec2597772ee2100de8e7"),
            [(12345UL, 105)] = new("sha256:5bbe954ca76a24270863cd48a4b706f3153cb95dc0402c839382dfa13c2264cf", MovementCatalogHash,
            "3f0639b7816d4713e88a6305191fd5a5e582abbda747a3b7da8536f60ea625f6", "f86d28358852a26dc1a964564b4979b2bfd1799d1f373f5830c0125d7e7d531c",
            "f76e08466826591925fa8e6c08cf4297198b70f7f22d3f061b5913405121ef56", "ec7f512da0d9ff3d322aa667e7ec6331373744c61f0fc68f3e8cc5e831405c8c"),
            [(12345UL, 106)] = new("sha256:2a571db052ce02b2c31b4ca2ad3dd95fc1efdd4f0eac45d60234ae740ada2e57", CompletionCatalogHash,
            "7384436edf624863fef74312d702ab00ac6d62949b0a08a9e031159dfd6fe7db", "f86d28358852a26dc1a964564b4979b2bfd1799d1f373f5830c0125d7e7d531c",
            "fe1888b82ffab100f2180badb937685dc8d3797403d7538cd0cd8e265477d7f3", "e675ca8fadfbc6b3e2afe2be3e10030ab2ce977ec8fa812972ff6c9bd67b3f3f"),
        };

    // SHA-256 of the ordered raw checkpoint-record digests (live, then cold), from the
    // first successor V46 through the terminal V42 in the archived #737 tail capture.
    internal static void AssertArchivedTail(CampaignCreationRequest request, byte[] digests)
    {
        var expected = (request.CampaignId, request.Seed) switch
        {
            ("campaign-turn-boundary-combat-gt1-a2-runtime", 66UL) => "9146fa1dc13d7cd8cab42a866505a9e08a7821e5b53d9a379d13d1285a331013",
            ("campaign-turn-boundary-gt1-a2-first-side", 2UL) => "12f078167104162ae626fac66033fee9e0b58de6977b939d2452702bda521579",
            ("campaign-turn-boundary-gt1-a2-first-side", 3UL) => "5a2555b7d74ef967b69b93d705a59475f0a319f68c34f00a33a761a3f9949c1f",
            ("campaign-turn-boundary-gt12-a2-first-side", 12345UL) => "8dff84b202b4402392dcd1309c782cd1dbd05b0449961c918dfacb25c92fbf8d",
            ("campaign-turn-successor-contact-lab-a2-runtime", 100UL) => "8f2f6c2bafabd89f353816379445a5f675cc95ed7a24cc8adf853bb21a8ba3e3",
            ("campaign-turn-successor-wells-v2-a2-first-side", 106UL) => "35d9ea6d032e99ac45b6a745150e2f13b32397f42a7f59010e442133e54758ed",
            _ => throw new InvalidOperationException("Missing archived successor-tail fixture."),
        };
        Assert.Equal(expected, Hash(digests));
    }

    private sealed record DiscoveryDelta(string CampaignId, ulong Seed, int Prefix,
        [property: JsonConverter(typeof(JsonStringEnumConverter<CampaignActionAudience>))] CampaignActionAudience Owner,
        string EventStreamHash, string Baseline, string Frontier, CampaignOpenSeatEntry[] OldOpen, CampaignOpenSeatEntry[] NewOpen,
        string[]? PreviewEventStreamHashes = null);

    private static readonly Dictionary<(string CampaignId, ulong Seed, int Prefix, CampaignActionAudience Owner), DiscoveryDelta>
        DiscoveryDeltas = LoadDiscoveryDeltas();

    private static Dictionary<(string, ulong, int, CampaignActionAudience), DiscoveryDelta> LoadDiscoveryDeltas()
    {
        using var data = typeof(TurnSuccessorViewGoldens).Assembly.GetManifestResourceStream(
            typeof(TurnSuccessorViewGoldens), "SuccessorDiscoveryDeltas.json");
        return JsonSerializer.Deserialize<DiscoveryDelta[]>(data!)!
            .ToDictionary(row => (row.CampaignId, row.Seed, row.Prefix, row.Owner));
    }

    internal static IReadOnlyList<string> PreviewHashes(ExerciseSession frontier, CampaignCreationRequest request,
        CampaignActionAudience owner)
    {
        var prefix = PendingOracleAssertions.HistoryCount(frontier) - 1;
        var hashes = DiscoveryDeltas[(request.CampaignId, request.Seed, prefix, owner)].PreviewEventStreamHashes;
        Assert.NotNull(hashes);
        Assert.Equal(5, hashes.Length);
        return hashes;
    }

    internal static CampaignOpenSeatEntry AssertDiscoveryDelta(ExerciseSession frontier, CampaignCreationRequest request,
        CampaignActionAudience owner, int contractVersion)
    {
        var prefix = PendingOracleAssertions.HistoryCount(frontier) - 1;
        var delta = DiscoveryDeltas[(request.CampaignId, request.Seed, prefix, owner)];
        Assert.Equal(contractVersion, CampaignExercises.QueryCheckpoint(frontier).ContractVersion);
        Assert.Equal(delta.EventStreamHash, CampaignExercises.Reconstruct(frontier).EventStreamHash);
        var discovery = CampaignDurableAuthorityJournal.DiscoverOpenForSeat(frontier, request.CampaignId, owner);
        Assert.Empty(delta.OldOpen);
        Assert.Equal(delta.Baseline, Hash(JsonSerializer.SerializeToUtf8Bytes(discovery with { Open = delta.OldOpen })));
        Assert.Equal(delta.Frontier, Hash(JsonSerializer.SerializeToUtf8Bytes(discovery)));
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(delta.NewOpen), JsonSerializer.SerializeToUtf8Bytes(discovery.Open));
        return Assert.Single(delta.NewOpen);
    }

    internal static void AssertPrefix(ulong seed, int prefix, ExerciseSession live, ExerciseSession cold,
        HashSet<int> seen)
    {
        if (!Expected.TryGetValue((seed, prefix), out var expected)) return;
        Assert.True(seen.Add(prefix));
        foreach (var session in new[] { live, cold })
        {
            Assert.Equal(expected.EventStreamHash, CampaignExercises.Reconstruct(session).EventStreamHash);
            Assert.Equal(expected.CatalogHash, Hash(JsonSerializer.SerializeToUtf8Bytes(CampaignOpenSeatCatalog.CandidatesFor(session))));
            foreach (var audience in new[] { CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth })
            {
                var observation = CampaignHostObservation.Query(session, audience);
                var discovery = CampaignDurableAuthorityJournal.DiscoverOpenForSeat(session,
                    CampaignExercises.QueryCheckpoint(session).CampaignId, audience);
                Assert.Equal(audience == CampaignActionAudience.Axis ? expected.AxisObservation : expected.CommonwealthObservation,
                    Hash(JsonSerializer.SerializeToUtf8Bytes(observation)));
                var expectedDiscovery = audience == CampaignActionAudience.Axis ? expected.AxisDiscovery : expected.CommonwealthDiscovery;
                if (DiscoveryDeltas.TryGetValue((discovery.CampaignId, seed, prefix, audience), out var delta))
                {
                    Assert.Equal(delta.Baseline, expectedDiscovery);
                    expectedDiscovery = delta.Frontier;
                }
                Assert.Equal(expectedDiscovery, Hash(JsonSerializer.SerializeToUtf8Bytes(discovery)));
            }
        }
    }

    // Observation and discovery digests of archived A2-1 HTTP seed 2, prefixes 120–131.
    internal static void AssertReactionPrefix(int prefix, ExerciseSession live, ExerciseSession cold, HashSet<int> seen)
    {
        if (prefix is < 120 or > 131) return;
        Assert.True(seen.Add(prefix));
        foreach (var session in new[] { live, cold })
        {
            PendingOracleAssertions.AssertArchivedReactionCut(session, prefix);
            Check(CampaignActionAudience.Axis, prefix switch
            {
                120 => "591bf2cba4a1fd1e36e0b29ef032b2f136cd13f62c622333c95a0f092386edce",
                _ when prefix % 2 == 1 && prefix < 131 => "aedfe30b5bf02b17a1c84c58e29152b80258e0ef6eb556736355a731582ceb7c",
                _ => "029568e26ce702ec6ae4177b0cb2899db8f0e39c13cd35e21a55ce1da8437b73",
            }, prefix == 131 ? "6bde34bbf4c9db9f0352531517edc7877a0de70a6bf65ce5bc80bea11e74be7d" : "bda98c0f7d9cfbabad063e16f11ae713cea69dae38e857a84614717436063c03");
            Check(CampaignActionAudience.Commonwealth, prefix == 120 ? "a7a3a2612e36cec76ccc197033ce7ba8101022b3ac6aadd0db66dfdebd11d4da" : "429ad2325d890df9cebbddc1e9431414d342c2ce72704cdcb2310a66c1b548b0",
                prefix == 131 ? "ea86e96412850518901c96b856bb07f1c9d15821d9ece2caf963aeb5b74c80a8" : "71e1551c250642da1ff98528964bfa1676a7448f38092b35de509539368482b0");

            void Check(CampaignActionAudience seat, string observation, string discovery)
            {
                Assert.Equal(observation, Hash(JsonSerializer.SerializeToUtf8Bytes(CampaignHostObservation.Query(session, seat))));
                Assert.Equal(discovery, Hash(JsonSerializer.SerializeToUtf8Bytes(CampaignDurableAuthorityJournal.DiscoverOpenForSeat(
                    session, "campaign-turn-boundary-gt1-reaction", seat))));
            }
        }
    }

    internal static void AssertComplete(ulong seed, HashSet<int> seen) =>
        Assert.Equal(Expected.Keys.Where(key => key.Seed == seed).Select(key => key.Prefix).Order(), seen.Order());

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
