using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Cna.OrleansHost.Embedded;

namespace Cna.OrleansHost.Tests;

public sealed class EmbeddedPreviewTests
{
    [Fact]
    public void BrowserTicketExpiresAndCanBeClaimedOnce()
    {
        var clock = new ManualClock();
        var first = new EmbeddedMaproom.LaunchTicket(clock);
        var unused = new EmbeddedMaproom.LaunchTicket(clock);
        Assert.NotEqual(first.Token, unused.Token);
        Assert.False(first.TryConsume(unused.Token));
        Assert.True(first.TryConsume(first.Token));
        Assert.False(first.TryConsume(first.Token));
        clock.Now += TimeSpan.FromMinutes(2);
        Assert.False(unused.TryConsume(unused.Token));
    }

    [Fact]
    public void WindowsAccessPolicyRejectsNonPrivateSaves()
    {
        var owner = new EmbeddedMaproom.SaveGrant(true, true, true);
        EmbeddedMaproom.CheckSaveAccess(FileAttributes.Directory, true, [owner]);
        EmbeddedMaproom.CheckSaveAccess(FileAttributes.Normal, true, [owner with { Inheritable = false }]);
        Assert.Throws<InvalidOperationException>(() => EmbeddedMaproom.CheckSaveAccess(FileAttributes.Directory, false, [owner]));
        Assert.Throws<InvalidOperationException>(() => EmbeddedMaproom.CheckSaveAccess(FileAttributes.ReparsePoint, true, [owner]));
        Assert.Throws<InvalidOperationException>(() => EmbeddedMaproom.CheckSaveAccess(FileAttributes.Directory, true, []));
        Assert.Throws<InvalidOperationException>(() => EmbeddedMaproom.CheckSaveAccess(FileAttributes.Directory, true, [owner with { Inheritable = false }]));
        Assert.Throws<InvalidOperationException>(() => EmbeddedMaproom.CheckSaveAccess(FileAttributes.Normal, true, [owner with { FullControl = false }]));
        Assert.Throws<InvalidOperationException>(() => EmbeddedMaproom.CheckSaveAccess(FileAttributes.Normal, true, [owner, owner with { CurrentUser = false }]));
    }

    [Fact]
    public void SavePathMustLeaveThePublicBundle()
    {
        foreach (var separator in new[] { '/', '\\' })
        {
            Assert.False(EmbeddedMaproom.IsOutsideBundle(".", separator, false));
            Assert.False(EmbeddedMaproom.IsOutsideBundle("..saves", separator, false));
            Assert.False(EmbeddedMaproom.IsOutsideBundle("media" + separator + "save", separator, false));
            Assert.True(EmbeddedMaproom.IsOutsideBundle("..", separator, false));
            Assert.True(EmbeddedMaproom.IsOutsideBundle(".." + separator + "save", separator, false));
        }
        Assert.True(EmbeddedMaproom.IsOutsideBundle(@"D:\save", '\\', true));
    }

    [Theory]
    [InlineData(null, "wells-v2", "Race to the Wells v2")]
    [InlineData("combat-gt1", "combat-gt1", "Technical Preview")]
    public void PrivateSaveCredentialsCanReopen(string? initial, string resume, string expectedFolder)
    {
        var preview = EmbeddedDemoFixture.Select(initial);
        var reopened = EmbeddedDemoFixture.Select(resume);
        Assert.Equal(expectedFolder, preview.SaveFolder);
        Assert.Equal(preview, reopened);
        if (resume == "combat-gt1")
        {
            Assert.Equal(EmbeddedDemoFixture.Request("technical-preview"), preview.Campaign);
            Assert.Equal("rules-lab.breakdown.turn-boundary.combat.gt1.v1", preview.Campaign.SetupId);
            Assert.Equal(12345ul, preview.Campaign.Seed);
        }
        else
        {
            CheckWellsIdentity(preview);
        }

        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var directory = Path.Combine(temp.FullName, preview.SaveFolder);
            if (OperatingSystem.IsWindows())
            {
                CheckWindowsSave(new DirectoryInfo(directory));
            }
            else
            {
                Directory.CreateDirectory(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                var secret = EmbeddedMaproom.ReadOperatorSecret(directory);
                Assert.Equal(secret, EmbeddedMaproom.ReadOperatorSecret(Path.Combine(temp.FullName, reopened.SaveFolder)));
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite,
                    File.GetUnixFileMode(Path.Combine(directory, "operator.key")));
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
    }

    private static void CheckWellsIdentity(EmbeddedDemoFixture preview)
    {
        var request = preview.Campaign;
        Assert.Equal("technical-preview", request.CampaignId);
        Assert.Equal(100ul, request.Seed);
        Assert.Equal("tp.race-to-the-wells.v2", request.SetupId);
        Assert.Equal("sha256:57ca00e4c329fcea5ed1c5efdb1073d2847eb01adbe2f5ee7c30f00dd035dc8e", request.SetupHash);
        Assert.Equal("rules-lab.content.race-to-the-wells.v2", request.ContentPackId);
        Assert.Equal("sha256:d8acd7cc8f5ea1dcacdc3166a8caf1981b79ce40e23acba5f8b47df7a886e360", request.ContentHash);
        Assert.Equal("race-to-the-wells-v2", request.ScenarioId);
    }

    [SupportedOSPlatform("windows")]
    private static void CheckWindowsSave(DirectoryInfo directory)
    {
        EmbeddedMaproom.PrepareWindowsDirectory(directory);
        var secret = EmbeddedMaproom.ReadOperatorSecret(directory.FullName);
        EmbeddedMaproom.PrepareWindowsDirectory(directory);
        Assert.Equal(secret, EmbeddedMaproom.ReadOperatorSecret(directory.FullName));
        var file = new FileInfo(Path.Combine(directory.FullName, "operator.key"));
        var acl = file.GetAccessControl();
        acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.WorldSid, null),
            FileSystemRights.Read, AccessControlType.Allow));
        file.SetAccessControl(acl);
        Assert.Throws<InvalidOperationException>(() => EmbeddedMaproom.PrepareWindowsDirectory(directory));
    }

    private sealed class ManualClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
