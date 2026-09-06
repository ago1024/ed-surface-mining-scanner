namespace ed_surface_mining_scanner.Services;

/// <summary>
/// Spherical geometry helpers for a body of arbitrary radius (planet radius comes
/// from Status.json, in meters). All angles in/out are degrees unless noted.
/// </summary>
public static class GeoMath
{
    public static double ToRad(double deg) => deg * Math.PI / 180.0;
    public static double ToDeg(double rad) => rad * 180.0 / Math.PI;

    /// <summary>Great-circle distance in kilometers.</summary>
    public static double HaversineDistanceKm(double lat1, double lon1, double lat2, double lon2, double planetRadiusMeters)
    {
        double dLat = ToRad(lat2 - lat1);
        double dLon = ToRad(lon2 - lon1);
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return planetRadiusMeters * c / 1000.0;
    }

    /// <summary>Initial bearing in degrees (0-360, 0 = north) from point 1 to point 2.</summary>
    public static double InitialBearingDeg(double lat1, double lon1, double lat2, double lon2)
    {
        double phi1 = ToRad(lat1);
        double phi2 = ToRad(lat2);
        double dLon = ToRad(lon2 - lon1);
        double y = Math.Sin(dLon) * Math.Cos(phi2);
        double x = Math.Cos(phi1) * Math.Sin(phi2) - Math.Sin(phi1) * Math.Cos(phi2) * Math.Cos(dLon);
        double theta = Math.Atan2(y, x);
        return (ToDeg(theta) + 360.0) % 360.0;
    }

    /// <summary>Destination point given a start point, bearing and distance (km).</summary>
    public static (double Lat, double Lon) DestinationPoint(double lat1, double lon1, double bearingDeg, double distanceKm, double planetRadiusMeters)
    {
        double delta = (distanceKm * 1000.0) / planetRadiusMeters;
        double theta = ToRad(bearingDeg);
        double phi1 = ToRad(lat1);
        double lambda1 = ToRad(lon1);

        double phi2 = Math.Asin(Math.Sin(phi1) * Math.Cos(delta) + Math.Cos(phi1) * Math.Sin(delta) * Math.Cos(theta));
        double lambda2 = lambda1 + Math.Atan2(
            Math.Sin(theta) * Math.Sin(delta) * Math.Cos(phi1),
            Math.Cos(delta) - Math.Sin(phi1) * Math.Sin(phi2));

        return (ToDeg(phi2), ToDeg(lambda2));
    }

    /// <summary>
    /// Local flat-plane approximation (equirectangular projection around a center point),
    /// accurate for the small (few-km) distances involved in scan-circle coverage.
    /// Returns (x, y) meters, +x = east, +y = north.
    /// </summary>
    public static (double X, double Y) ToLocalMeters(double centerLat, double centerLon, double lat, double lon, double planetRadiusMeters)
    {
        double dLat = ToRad(lat - centerLat);
        double dLon = ToRad(lon - centerLon);
        double y = dLat * planetRadiusMeters;
        double x = dLon * planetRadiusMeters * Math.Cos(ToRad(centerLat));
        return (x, y);
    }
}
