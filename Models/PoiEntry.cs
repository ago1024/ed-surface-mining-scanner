namespace ed_surface_mining_scanner.Models;

public sealed class PoiEntry
{
    public string Name { get; set; } = "";
    public string PlanetName { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int? MiningLocationNumber { get; set; }
}
