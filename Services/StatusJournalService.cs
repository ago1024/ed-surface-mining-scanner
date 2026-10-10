using System.Text.Json;
using ed_surface_mining_scanner.Models;

namespace ed_surface_mining_scanner.Services;

/// <summary>
/// Watches Status.json (and the journal, as fallback for the body name) in the Elite
/// Dangerous save directory and raises <see cref="StatusChanged"/> with a merged
/// snapshot. Missing/locked/incomplete files never clear already-known field values.
///
/// Thread-agnostic: all file I/O happens on a timer thread. Subscribers are
/// responsible for marshaling to the UI thread if needed.
/// </summary>
public sealed class StatusJournalService : IDisposable
{
    private const uint FlagInMainShip = 1u << 24;
    private const uint FlagInSrv = 1u << 26;
    private const uint FlagHasLatLong = 1u << 21;
    private const uint Flag2OnFoot = 1u << 0;

    private readonly string _statusFilePath;
    private readonly JournalReader _journal;
    private readonly System.Threading.Timer _debounceTimer;
    private readonly System.Threading.Timer _pollTimer;
    private readonly object _lock = new();
    private readonly GameStatusSnapshot _last = new();
    private FileSystemWatcher? _watcher;
    private bool _disposed;

    public event Action<GameStatusSnapshot>? StatusChanged;
    public event Action<string>? Error;

    public StatusJournalService(string saveDirectory)
    {
        _statusFilePath = Path.Combine(saveDirectory, "Status.json");
        _journal = new JournalReader(saveDirectory);

        _debounceTimer = new System.Threading.Timer(_ => RefreshNow(), null, Timeout.Infinite, Timeout.Infinite);
        _pollTimer = new System.Threading.Timer(_ => RefreshNow(), null, 2000, 2000);

        TrySetupWatcher(saveDirectory);
        RefreshNow();
    }

    private void TrySetupWatcher(string directory)
    {
        if (!Directory.Exists(directory))
        {
            _watcher = null;
            Error?.Invoke($"Save directory not found: {directory}");
            return;
        }
        try
        {
            _watcher = new FileSystemWatcher(directory)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += OnFileEvent;
            _watcher.Created += OnFileEvent;
            _watcher.Renamed += OnFileEvent;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _watcher = null;
            Error?.Invoke($"Could not watch save directory: {ex.Message}");
        }
    }

    private void OnFileEvent(object? sender, FileSystemEventArgs e)
    {
        if (_disposed) return;
        try { _debounceTimer.Change(200, Timeout.Infinite); }
        catch (ObjectDisposedException) { }
    }

    public void RefreshNow()
    {
        if (_disposed) return;
        lock (_lock)
        {
            _journal.Poll();

            bool statusOk = TryReadStatusJson(out var parsed, out var readError);

            if (statusOk)
            {
                if (parsed.Latitude.HasValue) _last.Latitude = parsed.Latitude;
                if (parsed.Longitude.HasValue) _last.Longitude = parsed.Longitude;
                if (parsed.Heading.HasValue) _last.Heading = parsed.Heading;
                if (parsed.PlanetRadiusMeters.HasValue) _last.PlanetRadiusMeters = parsed.PlanetRadiusMeters;
                if (parsed.Vehicle != VehicleState.Unknown) _last.Vehicle = parsed.Vehicle;
                if (!string.IsNullOrEmpty(parsed.BodyName)) _last.BodyName = parsed.BodyName;
            }
            else if (readError != null)
            {
                Error?.Invoke(readError);
            }

            if (string.IsNullOrEmpty(_last.BodyName) && !string.IsNullOrEmpty(_journal.LastKnownBody))
                _last.BodyName = _journal.LastKnownBody;

            _last.LastUpdateUtc = DateTime.UtcNow;
            var snapshot = _last.Clone();
            StatusChanged?.Invoke(snapshot);
        }
    }

    private bool TryReadStatusJson(out GameStatusSnapshot parsed, out string? error)
    {
        parsed = new GameStatusSnapshot();
        error = null;

        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                using var fs = new FileStream(_statusFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var doc = JsonDocument.Parse(fs);
                var root = doc.RootElement;

                uint flags = root.TryGetProperty("Flags", out var f) ? (uint)f.GetInt64() : 0;
                uint flags2 = root.TryGetProperty("Flags2", out var f2) ? (uint)f2.GetInt64() : 0;

                bool onFoot = (flags2 & Flag2OnFoot) != 0;
                bool inSrv = (flags & FlagInSrv) != 0;
                bool inShip = (flags & FlagInMainShip) != 0;

                // OnFoot is treated as SRV/Rhino per app requirements.
                if (onFoot || inSrv) parsed.Vehicle = VehicleState.SRV;
                else if (inShip) parsed.Vehicle = VehicleState.Ship;

                if ((flags & FlagHasLatLong) != 0)
                {
                    if (root.TryGetProperty("Latitude", out var lat)) parsed.Latitude = lat.GetDouble();
                    if (root.TryGetProperty("Longitude", out var lon)) parsed.Longitude = lon.GetDouble();
                    if (root.TryGetProperty("Heading", out var hd)) parsed.Heading = hd.GetDouble();
                    if (root.TryGetProperty("PlanetRadius", out var pr)) parsed.PlanetRadiusMeters = pr.GetDouble();
                }

                if (root.TryGetProperty("BodyName", out var bn) && bn.ValueKind == JsonValueKind.String)
                    parsed.BodyName = bn.GetString();

                return true;
            }
            catch (FileNotFoundException)
            {
                error = "Status.json not found in save directory.";
                return false;
            }
            catch (DirectoryNotFoundException)
            {
                error = "Save directory not found.";
                return false;
            }
            catch (IOException)
            {
                Thread.Sleep(25);
            }
            catch (JsonException)
            {
                // Caught mid-write; treat as transient, try again.
                Thread.Sleep(25);
            }
        }

        error ??= "Status.json is locked or incomplete; keeping last known values.";
        return false;
    }

    public void Dispose()
    {
        _disposed = true;
        _watcher?.Dispose();
        _debounceTimer.Dispose();
        _pollTimer.Dispose();
    }
}
