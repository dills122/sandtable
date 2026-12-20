using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cna.Core.Content;
using Cna.Core.Rules;
using Cna.Core.Visibility;

namespace Cna.Core.Campaigns;

internal sealed class CampaignCycleControlOwnerCutV28
{
    private CampaignCycleControlOwnerCutV28(string campaignId, LandSide side,
        int cycleOrdinal, IReadOnlyList<CampaignNativeCycleControlChoiceV28> choices,
        bool repeatSupported)
    {
        CampaignId = campaignId;
        Side = side;
        CycleOrdinal = cycleOrdinal;
        Choices = Array.AsReadOnly(choices.Where(choice => repeatSupported
            || choice != CampaignNativeCycleControlChoiceV28.Repeat).ToArray());
        VisibleBytes = SerializeVisible(lowercaseSide: true, Choices);
        // CMB-CON-005 successor freeze (2026-11-20): outward bytes spell the side lowercase like every
        // other owner cut. The private action-ID preimage keeps the original enum spelling, so action
        // IDs in retained contact-cycle-control commands and receipts still replay (DET-001).
        // #719: also retain the original (pre-filter) choice list in the private preimage.
        // A formerly offered but unsupported Repeat must not invalidate accepted Finish commands.
        var actionPreimage = SerializeVisible(lowercaseSide: false, choices);
        ActionIds = Array.AsReadOnly(Choices.Select(choice =>
            "sha256:" + Convert.ToHexStringLower(SHA256.HashData(
                (byte[])[.. actionPreimage, 0, .. Encoding.UTF8.GetBytes(choice.ToString())])))
            .ToArray());
    }

    internal string CampaignId { get; }
    internal LandSide Side { get; }
    internal int CycleOrdinal { get; }
    internal IReadOnlyList<CampaignNativeCycleControlChoiceV28> Choices { get; }
    internal byte[] VisibleBytes { get; }
    internal IReadOnlyList<string> ActionIds { get; }

    internal static CampaignCycleControlOwnerCutV28 Project(
        CampaignNativeReserveReleaseStateV27 release,
        CampaignContentContext context,
        CampaignContactJournal contacts, LandSide side, IReadOnlyList<object>? history = null, bool retained = false)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(contacts);
        if (side != release.ActingSide || !release.Completed
            || contacts.AuthorityVersion != release.StateVersion)
            throw new InvalidOperationException("Cycle control belongs to the completed owner cut.");
        var choices = new List<CampaignNativeCycleControlChoiceV28>();
        if (CampaignNativeCycleControlV28.RepeatWitness(release, context, contacts) is not null)
            choices.Add(CampaignNativeCycleControlChoiceV28.Repeat);
        choices.Add(CampaignNativeCycleControlChoiceV28.Finish);
        return new(release.CampaignId, side, release.CycleOrdinal, choices,
            // Import of accepted history (#789) also admits a Repeat that was accepted before #784.
            repeatSupported: CampaignNativeCycleControlV28.SupportsRepeatRole(release, history)
                || retained && CampaignNativeCycleControlV28.AcceptedRepeatRoleBeforeNarrowing(release, history));
    }

    private byte[] SerializeVisible(bool lowercaseSide, IReadOnlyList<CampaignNativeCycleControlChoiceV28> choices)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("contractVersion", CampaignNativeCycleControlV28.CurrentContractVersion);
            writer.WriteString("campaignId", ContentContractGuards.RequireStableId(
                CampaignId, nameof(CampaignId)));
            writer.WriteString("side", lowercaseSide
                ? CampaignSnapshotSerializer.FormatSide(Side) : Side.ToString());
            writer.WriteNumber("cycleOrdinal", CycleOrdinal);
            writer.WriteStartArray("choices");
            foreach (var choice in choices)
                writer.WriteStringValue(choice.ToString());
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return stream.ToArray();
    }
}
