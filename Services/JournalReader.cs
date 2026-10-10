using System.Text;
using System.Text.Json;

namespace ed_surface_mining_scanner.Services;

/// <summary>
/// Tails the newest Journal*.log in the save directory to recover the current body name
/// when Status.json doesn't carry it. Reads only newly-appended, complete lines.
/// </summary>
public sealed class JournalReader
{
    private static readonly HashSet<string> BodyEvents = new(StringComparer.OrdinalIgnoreCase)
    {
        "ApproachBody", "Touchdown", "Liftoff", "LeaveBody", "Location", "FSDJump", "SupercruiseExit"
    };

    private readonly string _directory;
    private string? _currentFile;
    private long _offset;

    public string? LastKnownBody { get; private set; }

    public JournalReader(string directory)
    {
        _directory = directory;
    }

    public void Poll()
    {
        string? latest = FindLatestJournalFile();
        if (latest == null) return;

        if (!string.Equals(latest, _currentFile, StringComparison.OrdinalIgnoreCase))
        {
            _currentFile = latest;
            _offset = 0;
        }

        try
        {
            using var fs = new FileStream(_currentFile!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < _offset) _offset = 0;
            if (fs.Length == _offset) return;

            fs.Seek(_offset, SeekOrigin.Begin);
            int toRead = (int)(fs.Length - _offset);
            var buffer = new byte[toRead];
            int read = fs.Read(buffer, 0, toRead);

            int lastNewline = Array.LastIndexOf(buffer, (byte)'\n', read - 1 < 0 ? 0 : read - 1);
            if (lastNewline < 0) return;

            string text = Encoding.UTF8.GetString(buffer, 0, lastNewline + 1);
            foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                ProcessLine(line);

            _offset += lastNewline + 1;
        }
        catch (IOException)
        {
            // File locked/being written; try again on next poll.
        }
    }

    private void ProcessLine(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (!root.TryGetProperty("event", out var evt)) return;
            if (!BodyEvents.Contains(evt.GetString() ?? "")) return;
            if (root.TryGetProperty("Docked", out var docked) ? docked.GetBoolean() : false) return;
            if (root.TryGetProperty("Body", out var body) && body.ValueKind == JsonValueKind.String)
            {
                var name = body.GetString();
                if (!string.IsNullOrWhiteSpace(name))
                    LastKnownBody = name;
            }
        }
        catch (JsonException)
        {
            // Ignore malformed/partial line.
        }
    }

    private string? FindLatestJournalFile()
    {
        try
        {
            return Directory.GetFiles(_directory, "Journal*.log")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
