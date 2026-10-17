using System.Text.Json;
using ed_surface_mining_scanner.Models;

namespace ed_surface_mining_scanner.Services;

public sealed class MiningLocationSampleData
{
    public double Lat { get; set; }
    public double Lon { get; set; }
}

public sealed class MiningLocationData
{
    public string PlanetName { get; set; } = "";
    public double CenterLatitude { get; set; }
    public double CenterLongitude { get; set; }
    public double RadiusKm { get; set; }
    public double PlanetRadiusMeters { get; set; }
    public int LocationNumber { get; set; }
    public bool IsComplete { get; set; }
    public List<MiningLocationSampleData> Samples { get; set; } = new();
}

/// <summary>Persists all defined mining locations (including their scan progress) so they survive app restarts.</summary>
public static class MiningLocationService
{
    private static readonly string AppDataDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EdSurfaceMiningScanner");
    private static readonly string LocationsFile = Path.Combine(AppDataDir, "mining_locations.json");

    public static List<ScanCircle> Load()
    {
        var result = new List<ScanCircle>();
        try
        {
            if (File.Exists(LocationsFile))
            {
                var json = File.ReadAllText(LocationsFile);
                var data = JsonSerializer.Deserialize<List<MiningLocationData>>(json);
                if (data != null)
                {
                    foreach (var loc in data)
                    {
                        if (string.IsNullOrEmpty(loc.PlanetName) || loc.RadiusKm <= 0 || loc.PlanetRadiusMeters <= 0) continue;

                        var circle = new ScanCircle(loc.PlanetName, loc.CenterLatitude, loc.CenterLongitude,
                            loc.RadiusKm, loc.PlanetRadiusMeters, loc.LocationNumber, loc.IsComplete);
                        foreach (var sample in loc.Samples)
                            circle.AddSample(sample.Lat, sample.Lon);
                        result.Add(circle);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Fall through to whatever was parsed so far (possibly empty).
        }
        return result;
    }

    public static void Save(IEnumerable<ScanCircle> locations)
    {
        try
        {
            Directory.CreateDirectory(AppDataDir);
            var data = locations.Select(c => new MiningLocationData
            {
                PlanetName = c.PlanetName,
                CenterLatitude = c.CenterLatitude,
                CenterLongitude = c.CenterLongitude,
                RadiusKm = c.RadiusKm,
                PlanetRadiusMeters = c.PlanetRadiusMeters,
                LocationNumber = c.LocationNumber,
                IsComplete = c.IsComplete,
                Samples = c.Samples.Select(s => new MiningLocationSampleData { Lat = s.Lat, Lon = s.Lon }).ToList()
            }).ToList();
            var json = JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(LocationsFile, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Non-fatal: locations just won't persist this run.
        }
    }
}
