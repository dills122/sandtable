using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Cna.Core.Tests.Exercises.Sequencing;

// Opt-in raw differential capture; never changes a production serializer or fixture.
public static class S7cPrefixCapture
{
    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };

    public static bool Enabled => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("S7C_CAPTURE_DIRECTORY"));

    public static void Write<T>(string category, string address, T value)
    {
        if (Environment.GetEnvironmentVariable("S7C_CAPTURE_DIRECTORY") is not { Length: > 0 } directory) return;
        var name = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(address)));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { Address = address, Value = value }, Options);
        var path = Path.Combine(directory, category, name + ".json");
        lock (Gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path))
                Assert.Equal(File.ReadAllBytes(path), bytes);
            else
                File.WriteAllBytes(path, bytes);
        }
    }
}
