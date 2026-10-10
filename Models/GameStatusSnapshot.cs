namespace ed_surface_mining_scanner.Models;

/// <summary>
/// Latest known game state. Fields are nullable/"Unknown" so the reader can
/// preserve last-known-good values when the source data is temporarily missing.
/// </summary>
public sealed class GameStatusSnapshot
{
    public string? BodyName { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? Heading { get; set; }
    public double? PlanetRadiusMeters { get; set; }
    public VehicleState Vehicle { get; set; } = VehicleState.Unknown;
    public DateTime? LastUpdateUtc { get; set; }

    public bool HasPosition => Latitude.HasValue && Longitude.HasValue && PlanetRadiusMeters.HasValue;

    public GameStatusSnapshot Clone() => (GameStatusSnapshot)MemberwiseClone();
}
