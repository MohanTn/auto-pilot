using System.Text;
using System.Text.Json;
using AutoPilot.Cli.Domain.Runs;

namespace AutoPilot.Cli.Infrastructure;

/// <summary>
/// Append-only audit.jsonl with a hash chain. The file is opened exclusively while appending,
/// so parallel sub-agent processes cannot fork the chain.
/// </summary>
public sealed class JsonlAuditLog : IAuditLog
{
    public const string FileName = "audit.jsonl";
    public const string Genesis = "genesis";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public AuditEntry Append(string runDir, string evt, string actor, string message, IReadOnlyDictionary<string, string>? data = null)
    {
        Directory.CreateDirectory(runDir);
        using var stream = OpenExclusive(Path.Combine(runDir, FileName));

        var existing = new StreamReader(stream, Encoding.UTF8, leaveOpen: true).ReadToEnd();
        var lastLine = existing.Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        var prevHash = lastLine is null ? Genesis : Deserialize(lastLine).Hash;

        var sorted = new SortedDictionary<string, string>(
            (data ?? new Dictionary<string, string>()).ToDictionary(kv => kv.Key, kv => kv.Value),
            StringComparer.Ordinal);
        var ts = DateTimeOffset.UtcNow.ToString("O");
        var entry = new AuditEntry(ts, evt, actor, message, sorted, prevHash, string.Empty);
        entry = entry with { Hash = ComputeHash(entry) };

        stream.Seek(0, SeekOrigin.End);
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(entry, Json) + "\n");
        stream.Write(bytes);
        return entry;
    }

    public IReadOnlyList<AuditEntry> Read(string runDir)
    {
        var path = Path.Combine(runDir, FileName);
        return File.Exists(path)
            ? File.ReadAllLines(path).Where(l => l.Length > 0).Select(Deserialize).ToList()
            : [];
    }

    public AuditVerification Verify(string runDir)
    {
        var prev = Genesis;
        var entries = Read(runDir);
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            if (e.PrevHash != prev || e.Hash != ComputeHash(e))
            {
                return new AuditVerification(false, prev, entries.Count, i + 1);
            }

            prev = e.Hash;
        }

        return new AuditVerification(true, prev, entries.Count, null);
    }

    internal static string ComputeHash(AuditEntry e)
    {
        var data = string.Join("\u001f", e.Data.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + "=" + kv.Value));
        return Hashing.Sha256Hex(string.Join("\u001e", e.PrevHash, e.Ts, e.Event, e.Actor, e.Message, data));
    }

    private static AuditEntry Deserialize(string line) =>
        JsonSerializer.Deserialize<AuditEntry>(line, Json) ?? throw new AutoPilotException("audit.jsonl contains an empty entry");

    private static FileStream OpenExclusive(string path)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(50);
            }
        }
    }
}
