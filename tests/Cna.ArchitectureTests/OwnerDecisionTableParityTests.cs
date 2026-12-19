using System.Reflection;
using System.Text.RegularExpressions;
using Cna.Core.Hosting;
using Cna.Core.Legality;

namespace Cna.ArchitectureTests;

// Single-source legality, issue #726, slice L1.
//
// The Host keeps the facts about an owner opening in several hand-maintained tables. Cna.Core.Legality
// carries the same facts once, as data. Until the later slices make the Host tables projections of that
// data, these tests hold every Host copy equal to it, so a kind, stage, slot or position added to one
// place and forgotten in another fails here instead of in play.
//
// The Host copies are private members, inline switch arms and inline `is` patterns, so they are read
// from source text. Each parser asserts how many entries it found: a refactor that changes the shape of
// a Host table fails loudly here and cannot pass by matching nothing.
//
// When a test here fails after a Host change: add or change the matching row in the named
// src/Cna.Core/Legality table. When it fails after a table change: the Host copy named in the
// message still needs the same entry.
public sealed partial class OwnerDecisionTableParityTests
{
    private const string Journal = "src/Cna.OrleansHost/Api/CampaignDurableAuthorityJournal.";
    private const string DecisionTable = "src/Cna.Core/Legality/OwnerDecisionTable.cs";
    private const string SlotTable = "src/Cna.Core/Legality/CombatSelectionSlotTable.cs";
    private const string PositionTable = "src/Cna.Core/Legality/SystemStepPositionTable.cs";

    [Fact]
    public void OpeningStageDescriptorsEqualTheDecisionTable()
    {
        var keys = OpeningKeyConstant().Matches(Read(Journal + "Openings.cs"))
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value, StringComparer.Ordinal);
        var host = OpeningStageDescriptor().Matches(Read(Journal + "OpenForSeat.cs")).Select(match => string.Join('|',
            match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value,
            match.Groups[4].Value == "null" ? "<per-element>" : keys[match.Groups[4].Value])).ToArray();
        var table = OwnerDecisionTable.Rows.Select(row => string.Join('|',
            row.OpeningStage, row.ActionStage, row.OpeningKindName, row.ElementKey ?? "<per-element>")).ToArray();
        Assert.True(host.Length >= 46, $"Parsed only {host.Length} OpeningStages descriptors from {Journal}OpenForSeat.cs.");
        AssertSame(host, table, $"{Journal}OpenForSeat.cs OpeningStages (order matters: it is the discovery order)", DecisionTable);
    }

    [Fact]
    public void OpeningKindEnumEqualsTheDecisionTable()
    {
        var source = Read(Journal + "Openings.cs");
        var start = source.IndexOf("internal enum CampaignOwnerOpeningKind", StringComparison.Ordinal);
        Assert.True(start >= 0, "CampaignOwnerOpeningKind was not found.");
        var body = source[source.IndexOf('{', start)..source.IndexOf('}', start)];
        var host = Identifier().Matches(body).Select(match => match.Value).ToArray();
        Assert.Equal(host.Length, host.Distinct(StringComparer.Ordinal).Count());
        AssertSameSet(host, OwnerDecisionTable.Rows.Select(row => row.OpeningKindName),
            $"{Journal}Openings.cs CampaignOwnerOpeningKind", DecisionTable);
    }

    [Fact]
    public void DraftBuilderRegistryEqualsTheDecisionTable()
    {
        var host = DraftBuilderEntry().Matches(Read(Journal + "OwnerOpeningQueries.cs"))
            .Select(match => $"{match.Groups[1].Value} -> {match.Groups[2].Value}").ToArray();
        Assert.True(host.Length >= 46, $"Parsed only {host.Length} openingQueries entries.");
        AssertSameSet(host, OwnerDecisionTable.Rows.Select(row => $"{row.OpeningKindName} -> {row.DraftBuilderName}"),
            $"{Journal}OwnerOpeningQueries.cs openingQueries", DecisionTable);
    }

    [Fact]
    public void SubmitSwitchEqualsTheDecisionTable()
    {
        var source = Read(Journal + "Submissions.cs");
        var start = source.IndexOf("var result = kind switch", StringComparison.Ordinal);
        Assert.True(start >= 0, "The submit switch was not found.");
        var body = source[start..source.IndexOf("if (!result.IsAccepted)", start, StringComparison.Ordinal)];
        var host = SubmitArm().Matches(body).Select(match => $"{match.Groups[1].Value} -> {match.Groups[2].Value}").ToList();
        // The switch's discard arm is the Movement opening.
        var fallback = SubmitDefaultArm().Match(body);
        Assert.True(fallback.Success, "The submit switch has no discard arm.");
        host.Add($"Movement -> {fallback.Groups[1].Value}");
        Assert.True(host.Count >= 46, $"Parsed only {host.Count} submit switch arms.");
        AssertSameSet(host, OwnerDecisionTable.Rows.Select(row => $"{row.OpeningKindName} -> {row.SubmitMethodName}"),
            $"{Journal}Submissions.cs submit switch", DecisionTable);
    }

    [Fact]
    public void AcceptedStepKindsEqualTheDecisionTable()
    {
        var source = Read(Journal + "Submissions.cs");
        var start = source.IndexOf("private static string AcceptedKind(", StringComparison.Ordinal);
        Assert.True(start >= 0, "AcceptedKind was not found.");
        var body = source[start..source.IndexOf("};", start, StringComparison.Ordinal)];
        var host = AcceptedKindArm().Matches(body)
            .Select(match => $"{match.Groups[1].Value} -> {StepKind(match.Groups[2].Value)}").ToArray();
        Assert.True(host.Length >= 46, $"Parsed only {host.Length} AcceptedKind arms.");
        AssertSameSet(host, OwnerDecisionTable.Rows.Select(row => $"{row.OpeningKindName} -> {row.AcceptedStepKind}"),
            $"{Journal}Submissions.cs AcceptedKind", DecisionTable);
        // The one opening that persists a second accepted-step kind.
        Assert.Equal(CampaignHostAcceptedStep.NativeReactionKind, OwnerDecisionTable.NativeReactionAcceptedStepKind);
        var alternates = AlternateAcceptedKind().Matches(source);
        Assert.True(alternates.Count >= 1 && alternates.All(match => match.Groups[1].Value == "Reaction"
                && match.Groups[2].Value == nameof(CampaignHostAcceptedStep.NativeReactionKind)),
            $"{Journal}Submissions.cs persists an alternate accepted-step kind other than the Reaction row's "
            + $"{nameof(OwnerDecisionTable.NativeReactionAcceptedStepKind)}; record it in {DecisionTable}.");
    }

    [Fact]
    public void OutwardRouteStageNamesEqualTheDecisionTable()
    {
        var source = Read("src/Cna.OrleansHost/Api/CampaignDurableOutwardApi.cs");
        var start = source.IndexOf("var stageKnown = stage is", StringComparison.Ordinal);
        Assert.True(start >= 0, "stageKnown was not found.");
        var host = StringLiteral().Matches(source[start..source.IndexOf(';', start)]).Select(match => match.Groups[1].Value).ToArray();
        AssertSameSet(host, OwnerDecisionTable.Rows.Select(row => row.ActionStage),
            "src/Cna.OrleansHost/Api/CampaignDurableOutwardApi.cs stageKnown", DecisionTable);
    }

    [Fact]
    public void GrainStageDispatchesEqualTheDecisionTable()
    {
        const string path = "src/Cna.OrleansHost/Campaigns/CampaignGrain.cs";
        var source = Read(path);
        var query = source.IndexOf("QueryOwnerOpeningAsync(string stage", StringComparison.Ordinal);
        Assert.True(query >= 0, "The grain's opening dispatch was not found.");
        var submit = GrainArm().Matches(source[..query]).Select(match => match.Groups[1].Value).ToArray();
        var open = GrainArm().Matches(source[query..]).Select(match => match.Groups[1].Value).ToArray();
        AssertSameSet(submit, OwnerDecisionTable.Rows.Select(row => row.ActionStage), $"{path} submit dispatch", DecisionTable);
        AssertSameSet(open, OwnerDecisionTable.Rows.Select(row => row.OpeningStage), $"{path} opening dispatch", DecisionTable);
    }

    [Fact]
    public void SelectionSlotListsEqualTheSlotTable()
    {
        string[] Slots(NoAttackContinuation continuation) => CombatSelectionSlotTable.Rows
            .Where(row => row.NoAttackContinuation == continuation).Select(row => row.Slot.ToString()).ToArray();
        var native = Slots(NoAttackContinuation.Native);
        var second = Slots(NoAttackContinuation.SecondSide);
        var repeat = CombatSelectionSlotTable.Rows.Where(row => row.SupportsRepeat).Select(row => row.Slot.ToString()).ToArray();

        var submissions = Read(Journal + "Submissions.cs");
        var rounds = Read(Journal + "SelectionRounds.cs");
        // The journal names the four later-turn slots once, in a helper, and calls it from its lists.
        var helper = SlotLists(rounds, "IsSuccessorSelectionSlot(CampaignCombatSelectionSlot? slot) =>", []);
        Assert.Single(helper);
        var explicitMembers = helper[0].Length;
        List<string[]> Lists(string source, string opener)
        {
            var lists = SlotLists(source, opener, helper[0]);
            explicitMembers += SlotReference().Count(string.Concat(SlotListTexts(source, opener)));
            return lists;
        }

        var nativeLists = Lists(submissions, "var usesNativeSelection = selectionSlot is");
        Assert.Single(nativeLists);
        AssertSameSet(nativeLists[0], native, $"{Journal}Submissions.cs usesNativeSelection", SlotTable);
        var secondLists = Lists(submissions, "else if (selectionSlot is");
        Assert.Equal(2, secondLists.Count);
        foreach (var list in secondLists)
            AssertSameSet(list, second, $"{Journal}Submissions.cs second-side continuation", SlotTable);

        var timeoutSecond = Lists(rounds, "if (slot is");
        Assert.Single(timeoutSecond);
        AssertSameSet(timeoutSecond[0], second, $"{Journal}SelectionRounds.cs second-side timeout", SlotTable);
        var timeoutRepeat = Lists(rounds, "var repeated = ");
        Assert.Single(timeoutRepeat);
        AssertSameSet(timeoutRepeat[0], repeat, $"{Journal}SelectionRounds.cs repeated timeout", SlotTable);

        // Every slot member the journal names belongs to the helper or to one of the five lists above.
        var total = SlotReference().Count(submissions) + SlotReference().Count(rounds);
        Assert.True(total == explicitMembers,
            $"The journal names {total} slot members, {explicitMembers} of them in known lists; "
            + $"a new membership list needs a column in {SlotTable}.");
    }

    [Fact]
    public void SystemStepPositionSwitchEqualsThePositionTable()
    {
        const string path = "src/Cna.Core/Hosting/CampaignHostAdapter.cs";
        var host = PositionArm().Matches(Read(path))
            .Select(match => $"{match.Groups[1].Value} -> {StepKind(match.Groups[2].Value)}").ToArray();
        Assert.True(host.Length >= 19, $"Parsed only {host.Length} position arms from {path}.");
        AssertSame(host, SystemStepPositionTable.Rows.Select(row => $"{row.PositionId} -> {row.AcceptedStepKind}").ToArray(),
            $"{path} TryCompleteStageEntrySystemStep position switch", PositionTable);
    }

    // The text of each membership list that starts at `opener`. A list ends where its pattern ends:
    // at the statement end, the condition's `&&`, or the first `)`.
    private static IEnumerable<string> SlotListTexts(string source, string opener)
    {
        for (var at = source.IndexOf(opener, StringComparison.Ordinal); at >= 0;
            at = source.IndexOf(opener, at + 1, StringComparison.Ordinal))
        {
            var rest = source[(at + opener.Length)..];
            var end = SlotListEnd().Match(rest);
            yield return end.Success ? rest[..end.Index] : rest;
        }
    }

    // The members of each list: those it names, plus the helper's when it calls the helper.
    private static List<string[]> SlotLists(string source, string opener, string[] helper) =>
        SlotListTexts(source, opener).Select(text => SlotReference().Matches(text).Select(match => match.Groups[1].Value)
            .Concat(text.Contains("IsSuccessorSelectionSlot(", StringComparison.Ordinal) ? helper : []).ToArray()).ToList();

    private static string StepKind(string constant) =>
        typeof(CampaignHostAcceptedStep).GetField(constant, BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string
        ?? throw new InvalidOperationException($"CampaignHostAcceptedStep.{constant} is not a public string constant.");

    private static void AssertSame(string[] host, string[] table, string hostName, string tablePath) =>
        Assert.True(host.SequenceEqual(table, StringComparer.Ordinal), Difference(host, table, hostName, tablePath));

    private static void AssertSameSet(IEnumerable<string> host, IEnumerable<string> table, string hostName, string tablePath)
    {
        var left = host.Order(StringComparer.Ordinal).ToArray();
        var right = table.Order(StringComparer.Ordinal).ToArray();
        Assert.True(left.SequenceEqual(right, StringComparer.Ordinal), Difference(left, right, hostName, tablePath));
    }

    private static string Difference(string[] host, string[] table, string hostName, string tablePath) =>
        $"{hostName} and {tablePath} disagree.\n  Only in the Host copy: [{string.Join(", ", host.Except(table, StringComparer.Ordinal))}]"
        + $"\n  Only in the table: [{string.Join(", ", table.Except(host, StringComparer.Ordinal))}]"
        + $"\n  Host copy: [{string.Join(", ", host)}]\n  Table: [{string.Join(", ", table)}]";

    private static string Read(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Sandtable.slnx")))
            directory = directory.Parent;
        var root = directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        return File.ReadAllText(Path.Combine(root, relativePath));
    }

    [GeneratedRegex("""private const string (\w+OpeningKey) = "([^"]+)";""")]
    private static partial Regex OpeningKeyConstant();

    [GeneratedRegex("""new\("([^"]+)", "([^"]+)", CampaignOwnerOpeningKind\.(\w+), (\w+)\)""")]
    private static partial Regex OpeningStageDescriptor();

    [GeneratedRegex(@"\b[A-Z]\w*\b")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"\[CampaignOwnerOpeningKind\.(\w+)\] = \(session, audience, actingElementId\) =>\s*\{\s*var draft = CampaignHostAdapter\.(\w+)\(")]
    private static partial Regex DraftBuilderEntry();

    [GeneratedRegex(@"CampaignOwnerOpeningKind\.(\w+) =>\s*CampaignHostAdapter\.(\w+)\(")]
    private static partial Regex SubmitArm();

    [GeneratedRegex(@"_ => CampaignHostAdapter\.(\w+)\(")]
    private static partial Regex SubmitDefaultArm();

    [GeneratedRegex(@"CampaignOwnerOpeningKind\.(\w+) =>\s*CampaignHostAcceptedStep\.(\w+)")]
    private static partial Regex AcceptedKindArm();

    [GeneratedRegex(@"kind == CampaignOwnerOpeningKind\.(\w+)[^?;]*\?\s*CampaignHostAcceptedStep\.(\w+) : AcceptedKind\(kind\)")]
    private static partial Regex AlternateAcceptedKind();

    [GeneratedRegex("""
        "([^"]+)"
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex StringLiteral();

    [GeneratedRegex("""
        "([a-z0-9-]+)"\s=>\sstore\.
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex GrainArm();

    [GeneratedRegex(@"CampaignCombatSelectionSlot\.(\w+)")]
    private static partial Regex SlotReference();

    [GeneratedRegex(@";|&&|\)")]
    private static partial Regex SlotListEnd();

    [GeneratedRegex("""
        "(land\.position\.[a-z0-9.-]+)"\s=>\s\(CampaignHostAcceptedStep\.(\w+),
        """, RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PositionArm();
}
