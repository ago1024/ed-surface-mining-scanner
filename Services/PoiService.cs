using System.Globalization;
using System.Text;
using System.Text.Json;
using ed_surface_mining_scanner.Models;

namespace ed_surface_mining_scanner.Services;

public sealed class PoiImportResult
{
    public int Imported { get; init; }
    public int Skipped { get; init; }
}

/// <summary>Loads/saves the POI list and handles tab-separated clipboard import/export.</summary>
public static class PoiService
{
    private static readonly string AppDataDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EdSurfaceMiningScanner");
    private static readonly string PoiFile = Path.Combine(AppDataDir, "pois.json");

    public static List<PoiEntry> Load()
    {
        try
        {
            if (File.Exists(PoiFile))
            {
                var json = File.ReadAllText(PoiFile);
                var list = JsonSerializer.Deserialize<List<PoiEntry>>(json);
                if (list != null) return list;
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Fall through to empty list.
        }
        return new List<PoiEntry>();
    }

    public static void Save(IEnumerable<PoiEntry> pois)
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);
            var json = JsonSerializer.Serialize(pois.ToList(), new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(PoiFile, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Non-fatal: POIs just won't persist this run.
        }
    }

    /// <summary>Builds tab-separated "Name\tPlanet\tLat\tLon\tLocation#" text for clipboard export.</summary>
    public static string ToClipboardCsv(IEnumerable<PoiEntry> pois)
    {
        var sb = new StringBuilder();
        foreach (var poi in pois)
        {
            sb.Append(poi.Name).Append('\t')
              .Append(poi.PlanetName).Append('\t')
              .Append(poi.Latitude.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(poi.Longitude.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(poi.MiningLocationNumber?.ToString(CultureInfo.InvariantCulture) ?? "")
              .Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>
    /// Parses clipboard text as "Name{tab-or-semicolon}Planet{...}Lat{...}Lon{...}Location#" lines,
    /// skipping blank/invalid/header lines. Never throws on bad input. The location number column
    /// is optional, so rows from the older 4-column format import fine (with no location number).
    /// When <paramref name="currentPlanetFilter"/> is non-empty, rows for other planets
    /// are ignored (per the "only consider POIs for the current planet" requirement).
    /// </summary>
    public static PoiImportResult ImportFromClipboardCsv(string text, List<PoiEntry> targetList, string? currentPlanetFilter = null)
    {
        int imported = 0, skipped = 0;
        var lines = text.Split('\n');

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim('\r', '\n', ' ');
            if (line.Length == 0) continue;

            var parts = line.Split('\t');
            if (parts.Length < 4) parts = line.Split(';');
            if (parts.Length < 4) { skipped++; continue; }

            var name = parts[0].Trim();
            var planet = parts[1].Trim();

            if (name.Equals("POI name", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("Name", StringComparison.OrdinalIgnoreCase))
                continue; // header line

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(planet))
            {
                skipped++;
                continue;
            }

            if (!double.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(parts[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            {
                skipped++;
                continue;
            }

            if (lat is < -90 or > 90 || lon is < -180 or > 180)
            {
                skipped++;
                continue;
            }

            if (!string.IsNullOrEmpty(currentPlanetFilter) && !planet.Equals(currentPlanetFilter, StringComparison.OrdinalIgnoreCase))
            {
                skipped++;
                continue;
            }

            int? locationNumber = parts.Length >= 5 && int.TryParse(parts[4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var num)
                ? num
                : null;

            targetList.Add(new PoiEntry { Name = name, PlanetName = planet, Latitude = lat, Longitude = lon, MiningLocationNumber = locationNumber });
            imported++;
        }

        return new PoiImportResult { Imported = imported, Skipped = skipped };
    }
}
