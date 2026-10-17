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
    public const double GapHighlightThresholdPercent = 95.0;
    private const int GridSize = 220;

    private readonly List<(double Lat, double Lon)> _samples = new();
    private readonly bool[,] _inCircle = new bool[GridSize, GridSize];
    private readonly bool[,] _covered = new bool[GridSize, GridSize];
    private int _inCircleCount;
    private int _coveredCount;
    private readonly double _planetRadiusMeters;
    private bool _bitmapDirty = true;
    private Bitmap? _cachedBitmap;

    public string PlanetName { get; }
    public double CenterLatitude { get; }
    public double CenterLongitude { get; }
    public double RadiusKm { get; private set; }
    public int LocationNumber { get; }
    public double PlanetRadiusMeters => _planetRadiusMeters;

    /// <summary>True once every cell in the circle has been covered. Once set, samples are
    /// discarded (no longer needed) and the radius can no longer be changed for this location.</summary>
    public bool IsComplete { get; private set; }

    public IReadOnlyList<(double Lat, double Lon)> Samples => _samples;

    public ScanCircle(string planetName, double centerLat, double centerLon, double radiusKm, double planetRadiusMeters, int locationNumber, bool isComplete = false)
    {
        PlanetName = planetName;
        CenterLatitude = centerLat;
        CenterLongitude = centerLon;
        RadiusKm = radiusKm;
        LocationNumber = locationNumber;
        IsComplete = isComplete;
        _planetRadiusMeters = planetRadiusMeters;
        RebuildInCircleMask();
    }

    public double CoveragePercent => IsComplete ? 100.0 : (_inCircleCount == 0 ? 0.0 : 100.0 * _coveredCount / _inCircleCount);

    /// <summary>True once coverage is close to done (but not yet 100%) so the UI can start
    /// calling out exactly which small patches remain, rather than leaving them hidden in a
    /// mostly-green circle.</summary>
    public bool ShouldHighlightGaps => !IsComplete && CoveragePercent >= GapHighlightThresholdPercent;

    private double CellSizeMeters => (2 * RadiusKm * 1000.0) / GridSize;

    /// <summary>Local (meters, +x=east, +y=north, relative to the circle's center) positions of
    /// every currently-uncovered in-circle cell. Only meaningful to call when nearly done scanning.</summary>
    public IReadOnlyList<(double X, double Y)> GetUncoveredCellCenters()
    {
        var result = new List<(double X, double Y)>();
        double radiusM = RadiusKm * 1000.0;
        double cell = CellSizeMeters;
        for (int i = 0; i < GridSize; i++)
        {
            double x = -radiusM + (i + 0.5) * cell;
            for (int j = 0; j < GridSize; j++)
            {
                if (!_inCircle[i, j] || _covered[i, j]) continue;
                double y = -radiusM + (j + 0.5) * cell;
                result.Add((x, y));
            }
        }
        return result;
    }

    public void SetRadiusKm(double newRadiusKm)
    {
        if (IsComplete) return;
        if (newRadiusKm <= 0 || Math.Abs(newRadiusKm - RadiusKm) < 1e-9) return;
        RadiusKm = newRadiusKm;
        RebuildInCircleMask();
        RecomputeCoverageFromSamples();
    }

    /// <summary>
    /// Records a new sample position (only meaningful while in SRV/Rhino). The planet radius is
    /// pinned at construction rather than taken per-sample, so live tracking and a from-disk replay
    /// of the same samples always compute identical coverage (a live reading can jitter by a meter
    /// or two between ticks, which would otherwise nudge a handful of borderline cells differently).
    /// </summary>
    public void AddSample(double lat, double lon)
    {
        if (IsComplete) return;
        _samples.Add((lat, lon));
        MarkCovered(lat, lon);
        CheckCompletion();
    }

    private void CheckCompletion()
    {
        if (IsComplete || _inCircleCount == 0 || _coveredCount < _inCircleCount) return;
        IsComplete = true;
        _samples.Clear();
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
                int value = !_inCircle[i, j] ? transparent : ((IsComplete || _covered[i, j]) ? coveredArgb : uncoveredArgb);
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
