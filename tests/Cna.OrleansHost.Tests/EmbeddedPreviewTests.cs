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
    public void PrivateSaveCredentialsCanReopen()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            if (OperatingSystem.IsWindows())
            {
                CheckWindowsSave(new DirectoryInfo(Path.Combine(temp.FullName, "save")));
            }
            else
            {
                var secret = EmbeddedMaproom.ReadOperatorSecret(temp.FullName);
                Assert.Equal(secret, EmbeddedMaproom.ReadOperatorSecret(temp.FullName));
                Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite,
                    File.GetUnixFileMode(Path.Combine(temp.FullName, "operator.key")));
            }
        }
        finally
        {
            temp.Delete(recursive: true);
        }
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
