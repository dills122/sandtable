using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.OrleansHost.Api;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace Cna.OrleansHost.Embedded;

internal static class EmbeddedMaproom
{
    private const string CampaignId = "technical-preview";
    private const UnixFileMode PrivateFile = UnixFileMode.UserRead | UnixFileMode.UserWrite;
    private static string Bundle => Path.Combine(AppContext.BaseDirectory, "maproom-client", "browser");

    internal static string PrepareDirectory(string? configured)
    {
        if (!File.Exists(Path.Combine(Bundle, "index.html")) || !File.Exists(Path.Combine(Bundle, "notices", "NOTICE.txt")))
            throw new InvalidOperationException("Maproom build missing. Run scripts/build-play.sh first.");
        var directory = configured ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Sandtable Saves", "Technical Preview");
        if (!Path.IsPathFullyQualified(directory))
            throw new InvalidOperationException("SANDTABLE_LOCAL_PLAY_DATA must be an absolute directory path.");
        // The build owns the public bundle. Saves must never be placed inside it.
        var relative = Path.GetRelativePath(Bundle, directory);
        if (!IsOutsideBundle(relative, Path.DirectorySeparatorChar, Path.IsPathRooted(relative)))
            throw new InvalidOperationException("Choose a save directory outside the public Maproom build.");
        if (OperatingSystem.IsWindows())
            PrepareWindowsDirectory(new DirectoryInfo(directory));
        else
            Directory.CreateDirectory(directory, PrivateFile | UnixFileMode.UserExecute);
        return directory;
    }

    internal static bool IsOutsideBundle(string relative, char separator, bool rooted) =>
        rooted || relative == ".." || relative.StartsWith(".." + separator, StringComparison.Ordinal);

    [SupportedOSPlatform("windows")]
    internal static void PrepareWindowsDirectory(DirectoryInfo directory)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var user = identity.User ?? throw new InvalidOperationException("Missing Windows user identity.");
        if (!directory.Exists)
        {
            var access = new DirectorySecurity();
            access.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            access.SetOwner(user);
            access.AddAccessRule(new FileSystemAccessRule(user, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                PropagationFlags.None, AccessControlType.Allow));
            directory.Parent!.Create();
            directory.Create(access);
        }
        // Validate existing/restored files before trusting credentials or SQLite sidecars.
        CheckWindowsAccess(directory, directory.GetAccessControl(), user);
        foreach (var file in directory.GetFiles())
            CheckWindowsAccess(file, file.GetAccessControl(), user);
    }

    [SupportedOSPlatform("windows")]
    private static void CheckWindowsAccess(FileSystemInfo entry, FileSystemSecurity security, SecurityIdentifier user)
    {
        var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>();
        var grants = rules.Where(rule => rule.AccessControlType == AccessControlType.Allow)
            .Select(rule => new SaveGrant(user.Equals(rule.IdentityReference),
                (rule.FileSystemRights & FileSystemRights.FullControl) == FileSystemRights.FullControl,
                rule.InheritanceFlags.HasFlag(InheritanceFlags.ObjectInherit)
                    && rule.InheritanceFlags.HasFlag(InheritanceFlags.ContainerInherit)
                    && rule.PropagationFlags == PropagationFlags.None));
        CheckSaveAccess(entry.Attributes, user.Equals(security.GetOwner(typeof(SecurityIdentifier))), grants);
    }

    internal readonly record struct SaveGrant(bool CurrentUser, bool FullControl, bool Inheritable);

    internal static void CheckSaveAccess(FileAttributes attributes, bool ownedByUser, IEnumerable<SaveGrant> grants)
    {
        if (attributes.HasFlag(FileAttributes.ReparsePoint) || !ownedByUser)
            throw new InvalidOperationException("Use a private Windows save directory owned by the current user.");
        var privateAccess = false;
        foreach (var grant in grants)
        {
            if (!grant.CurrentUser)
                throw new InvalidOperationException("Windows saves require a directory and files accessible only to the current user.");
            if (grant.FullControl && (!attributes.HasFlag(FileAttributes.Directory) || grant.Inheritable))
                privateAccess = true;
        }
        if (!privateAccess)
            throw new InvalidOperationException("Windows saves require inheritable private access for the current user.");
    }

    internal static string ReadOperatorSecret(string directory)
    {
        var path = Path.Combine(directory, "operator.key");
        if (File.Exists(path)) return File.ReadAllText(path);
        if (Directory.EnumerateFileSystemEntries(directory).Any(entry => Path.GetFileName(entry) != ".local-play.lock"))
            throw new InvalidOperationException("Save directory already contains files. Restore its operator.key or choose an empty directory.");
        var secret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        WritePrivate(path, secret);
        return secret;
    }

    internal static async Task PrepareAsync(WebApplication app, LocalPlayPilot pilot)
    {
        var seatsPath = Path.Combine(pilot.DirectoryPath, "seats.jsonl");
        var journal = app.Services.GetRequiredService<CampaignDurableAuthorityJournalStore>();
        if (File.Exists(seatsPath) && !File.Exists(Path.Combine(pilot.DirectoryPath,
                CampaignId + CampaignDurableAuthorityJournal.CampaignFileExtension)))
            throw new InvalidOperationException("Saved campaign journal is missing. Restore the complete save directory.");
        var request = EmbeddedDemoFixture.Request(CampaignId);
        // Creation is idempotent, including after a crash between creation and issuing both seats.
        await journal.CreateCampaignAsync(request, EmbeddedDemoFixture.Timing(request));
        var seats = new List<string>(2);
        foreach (var audience in new[] { CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth })
        {
            var grant = await journal.IssueSeatGrantAsync(CampaignId, audience, pilot.OperatorSecret);
            var seat = await journal.RedeemSeatGrantAsync(grant)
                ?? throw new InvalidOperationException("Could not prepare local seat.");
            seats.Add(JsonSerializer.Serialize(new
            {
                campaignId = seat.CampaignId,
                audience = audience == CampaignActionAudience.Axis ? "axis" : "commonwealth",
                epoch = seat.Epoch,
                secret = seat.Secret,
                expiresUnixMs = seat.ExpiresUnixMs
            }));
        }
        WritePrivate(seatsPath, string.Join('\n', seats) + "\n");

        var files = new PhysicalFileProvider(Bundle);
        app.Lifetime.ApplicationStopped.Register(files.Dispose);
        app.Use(async (context, next) =>
        {
            context.Response.Headers.ContentSecurityPolicy =
                "connect-src 'self'; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            await next();
        });
        // Only the build's public asset types are served, even if the save path aliases the bundle.
        var contentTypes = new FileExtensionContentTypeProvider(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".html"] = "text/html",
            [".js"] = "text/javascript",
            [".css"] = "text/css",
            [".woff"] = "font/woff",
            [".woff2"] = "font/woff2",
            [".txt"] = "text/plain"
        });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = files, ContentTypeProvider = contentTypes });
        app.MapGet("/", () => Results.Redirect("/hot-seat"));
        app.MapGet("/hot-seat", () => Results.File(Path.Combine(Bundle, "index.html"), "text/html"));
        if (app.Configuration["SANDTABLE_PREVIEW_BROWSER"] == "1")
            ConfigureBrowserLaunch(app, pilot.DirectoryPath, string.Join('\n', seats));
        app.Lifetime.ApplicationStarted.Register(() =>
            Console.WriteLine($"Open {app.Urls.Single()}/hot-seat\nChoose the private seat file: {seatsPath}\nCtrl+C saves and closes the host."));
    }

    internal sealed class LaunchTicket(TimeProvider clock)
    {
        private readonly DateTimeOffset expires = clock.GetUtcNow().AddMinutes(2);
        private int claimed;
        internal string Token { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        internal bool TryConsume(string candidate) => clock.GetUtcNow() < expires
            && string.Equals(Token, candidate, StringComparison.Ordinal)
            && Interlocked.Exchange(ref claimed, 1) == 0;
    }

    private static void ConfigureBrowserLaunch(WebApplication app, string directory, string seats)
    {
        var clock = app.Services.GetRequiredService<TimeProvider>();
        LaunchTicket? liveTicket = null;
        app.MapPost("/local-play/start", async (HttpContext context) =>
        {
            var origin = $"http://127.0.0.1:{context.Connection.LocalPort}";
            var request = context.Request;
            context.Response.Headers.CacheControl = "no-store";
            if (context.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote)
                || origin != $"http://{request.Host}" || request.Headers.Origin != origin
                || request.Headers["Sec-Fetch-Site"] != "same-origin"
                || request.ContentLength != 64)
                return Results.NotFound();
            var body = new byte[64];
            await request.Body.ReadExactlyAsync(body, context.RequestAborted);
            if (Volatile.Read(ref liveTicket)?.TryConsume(Encoding.ASCII.GetString(body)) != true)
                return Results.NotFound();
            return Results.Text(seats, "text/plain");
        });

        // .htm opens in the desktop browser but is excluded from the static-file allowlist.
        var path = Path.Combine(directory, "open-preview.htm");
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            var address = app.Urls.Single();
            var ticket = new LaunchTicket(clock);
            Volatile.Write(ref liveTicket, ticket);
            WritePrivate(path, $"<!doctype html><meta name=referrer content=no-referrer><script>location.replace('{address}/hot-seat#launch={ticket.Token}')</script>");
            // The desktop sees only a private file path. The token never enters process arguments.
            var start = new ProcessStartInfo();
            if (OperatingSystem.IsWindows())
            {
                start.FileName = path;
                start.UseShellExecute = true;
            }
            else
            {
                start.FileName = OperatingSystem.IsMacOS() ? "open" : "xdg-open";
                start.ArgumentList.Add(path);
            }
            try
            {
                using var browser = Process.Start(start);
            }
            catch (Win32Exception)
            {
                Console.Error.WriteLine("Automatic browser launch unavailable. Open the printed URL and choose the seat file.");
            }
        });
        app.Lifetime.ApplicationStopped.Register(() => File.Delete(path));
    }

    private static void WritePrivate(string path, string contents)
    {
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = PrivateFile;
            using (var stream = new FileStream(temp, options))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(contents);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
