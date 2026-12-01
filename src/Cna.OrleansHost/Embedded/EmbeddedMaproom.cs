using System.Security.Cryptography;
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
        if (OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Use the macOS or Linux launcher for this preview.");
        if (!File.Exists(Path.Combine(Bundle, "index.html")) || !File.Exists(Path.Combine(Bundle, "notices", "NOTICE.txt")))
            throw new InvalidOperationException("Maproom build missing. Run scripts/build-play.sh first.");
        var directory = configured ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Sandtable Saves", "Technical Preview");
        if (!Path.IsPathFullyQualified(directory))
            throw new InvalidOperationException("SANDTABLE_LOCAL_PLAY_DATA must be an absolute directory path.");
        // The build owns the public bundle. Saves must never be placed inside it.
        var relative = Path.GetRelativePath(Bundle, directory);
        if (relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal))
            throw new InvalidOperationException("Choose a save directory outside the public Maproom build.");
        Directory.CreateDirectory(directory, PrivateFile | UnixFileMode.UserExecute);
        return directory;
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
        app.Lifetime.ApplicationStarted.Register(() =>
            Console.WriteLine($"Open {app.Urls.Single()}/hot-seat\nChoose the private seat file: {seatsPath}\nCtrl+C saves and closes the host."));
    }

    private static void WritePrivate(string path, string contents)
    {
        if (OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                UnixCreateMode = PrivateFile
            }))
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
