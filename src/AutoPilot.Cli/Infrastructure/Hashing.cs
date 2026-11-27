using System.Security.Cryptography;
using System.Text;

namespace AutoPilot.Cli.Infrastructure;

public static class Hashing
{
    public static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static string Sha256Hex(string text) => Sha256Hex(Encoding.UTF8.GetBytes(text));

    public static string Sha256File(string path) => Sha256Hex(File.ReadAllBytes(path));
}
