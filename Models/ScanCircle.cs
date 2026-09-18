using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ed_surface_mining_scanner.Services;

namespace ed_surface_mining_scanner.Models;

/// <summary>
/// A user-defined scan circle on a specific planet, tracking which parts of it have
/// been covered by 2 km-radius scan samples taken while in the SRV/Rhino.
///
/// Raw sample points are kept for the lifetime of the circle so that resizing the
/// radius can recompute coverage from scratch without discarding progress.
/// </summary>
public sealed class ScanCircle
{
    public const double ScanRadiusKm = 2.0;
    private const int GridSize = 220;

    private readonly List<(double Lat, double Lon)> _samples = new();
    private readonly bool[,] _inCircle = new bool[GridSize, GridSize];
    private readonly bool[,] _covered = new bool[GridSize, GridSize];
    private int _inCircleCount;
    private int _coveredCount;
    private double _planetRadiusMeters;
    private bool _bitmapDirty = true;
    private Bitmap? _cachedBitmap;

    public string PlanetName { get; }
    public double CenterLatitude { get; }
    public double CenterLongitude { get; }
    public double RadiusKm { get; private set; }
    public int LocationNumber { get; }

    public IReadOnlyList<(double Lat, double Lon)> Samples => _samples;

    public ScanCircle(string planetName, double centerLat, double centerLon, double radiusKm, double planetRadiusMeters, int locationNumber)
    {
        PlanetName = planetName;
        CenterLatitude = centerLat;
        CenterLongitude = centerLon;
        RadiusKm = radiusKm;
        LocationNumber = locationNumber;
        _planetRadiusMeters = planetRadiusMeters;
        RebuildInCircleMask();
    }

    public double CoveragePercent => _inCircleCount == 0 ? 0.0 : 100.0 * _coveredCount / _inCircleCount;

    private double CellSizeMeters => (2 * RadiusKm * 1000.0) / GridSize;

    public void SetRadiusKm(double newRadiusKm)
    {
        if (newRadiusKm <= 0 || Math.Abs(newRadiusKm - RadiusKm) < 1e-9) return;
        RadiusKm = newRadiusKm;
        RebuildInCircleMask();
        RecomputeCoverageFromSamples();
    }

    /// <summary>Records a new sample position (only meaningful while in SRV/Rhino).</summary>
    public void AddSample(double lat, double lon, double planetRadiusMeters)
    {
        _planetRadiusMeters = planetRadiusMeters;
        _samples.Add((lat, lon));
        MarkCovered(lat, lon);
    }

    private void RebuildInCircleMask()
    {
        _inCircleCount = 0;
        double radiusM = RadiusKm * 1000.0;
        double cell = CellSizeMeters;
        for (int i = 0; i < GridSize; i++)
        {
            double x = -radiusM + (i + 0.5) * cell;
            for (int j = 0; j < GridSize; j++)
            {
                double y = -radiusM + (j + 0.5) * cell;
                bool inside = x * x + y * y <= radiusM * radiusM;
                _inCircle[i, j] = inside;
                if (inside) _inCircleCount++;
            }
        }
        _bitmapDirty = true;
    }

    private void RecomputeCoverageFromSamples()
    {
        Array.Clear(_covered, 0, _covered.Length);
        _coveredCount = 0;
        foreach (var (lat, lon) in _samples)
            MarkCovered(lat, lon);
    }

    private void MarkCovered(double lat, double lon)
    {
        var (x, y) = GeoMath.ToLocalMeters(CenterLatitude, CenterLongitude, lat, lon, _planetRadiusMeters);
        double scanM = ScanRadiusKm * 1000.0;
        double radiusM = RadiusKm * 1000.0;
        double cell = CellSizeMeters;

        int iMin = Math.Max(0, (int)Math.Floor((x - scanM + radiusM) / cell));
        int iMax = Math.Min(GridSize - 1, (int)Math.Ceiling((x + scanM + radiusM) / cell));
        int jMin = Math.Max(0, (int)Math.Floor((y - scanM + radiusM) / cell));
        int jMax = Math.Min(GridSize - 1, (int)Math.Ceiling((y + scanM + radiusM) / cell));

        for (int i = iMin; i <= iMax; i++)
        {
            double cx = -radiusM + (i + 0.5) * cell;
            for (int j = jMin; j <= jMax; j++)
            {
                if (_covered[i, j] || !_inCircle[i, j]) continue;
                double cy = -radiusM + (j + 0.5) * cell;
                double dx = cx - x;
                double dy = cy - y;
                if (dx * dx + dy * dy <= scanM * scanM)
                {
                    _covered[i, j] = true;
                    _coveredCount++;
                }
            }
        }
        _bitmapDirty = true;
    }

    /// <summary>
    /// Renders the coverage mask as a small bitmap spanning exactly the circle's bounding
    /// box (cached and only regenerated when coverage/radius actually changes).
    /// Transparent outside the circle, translucent gray for uncovered, translucent green for covered.
    /// </summary>
    public Bitmap GetCoverageBitmap()
    {
        if (_cachedBitmap != null && !_bitmapDirty) return _cachedBitmap;

        _cachedBitmap?.Dispose();
        var bmp = new Bitmap(GridSize, GridSize, PixelFormat.Format32bppArgb);
        var rect = new Rectangle(0, 0, GridSize, GridSize);
        var data = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

        const int transparent = 0x00000000;
        const int uncoveredArgb = unchecked((int)0x50808080);
        const int coveredArgb = unchecked((int)0x6040C040);

        var pixels = new int[GridSize * GridSize];
        for (int i = 0; i < GridSize; i++)
        {
            for (int j = 0; j < GridSize; j++)
            {
                // Flip vertically: increasing j = increasing latitude (north), but
                // bitmap row 0 is the top of the image, so north must map to row 0.
                int row = GridSize - 1 - j;
                int value = !_inCircle[i, j] ? transparent : (_covered[i, j] ? coveredArgb : uncoveredArgb);
                pixels[row * GridSize + i] = value;
            }
        }
        Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        bmp.UnlockBits(data);

        _cachedBitmap = bmp;
        _bitmapDirty = false;
        return _cachedBitmap;
    }
}
