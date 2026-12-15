using System.Drawing.Drawing2D;
using ed_surface_mining_scanner.Models;
using ed_surface_mining_scanner.Services;

namespace ed_surface_mining_scanner.Controls;

/// <summary>
/// Draws the active scan circle, its coverage bitmap, the current position and
/// same-planet POIs. All positioning uses a local flat-plane (meters) projection
/// around the circle's center, which is accurate at the few-km scale involved.
/// </summary>
public sealed class MapPanel : Panel
{
    private ScanCircle? _circle;
    private GameStatusSnapshot? _status;
    private IReadOnlyList<PoiEntry> _pois = Array.Empty<PoiEntry>();

    public MapPanel()
    {
        DoubleBuffered = true;
        BackColor = Color.FromArgb(24, 26, 30);
        ResizeRedraw = true;
    }

    public void SetData(ScanCircle? circle, GameStatusSnapshot? status, IReadOnlyList<PoiEntry> poisOnPlanet)
    {
        _circle = circle;
        _status = status;
        _pois = poisOnPlanet;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        if (_circle == null)
        {
            DrawCenteredMessage(g, "No active scan circle.\nSet one below to start tracking coverage.");
            return;
        }

        var circle = _circle;
        double radiusM = circle.RadiusKm * 1000.0;
        double worldHalfExtent = radiusM * 1.2; // margin around the circle

        int mapAreaTop = 8;
        int mapAreaHeight = Height - 40; // leave room for the coverage/legend line at bottom
        int side = Math.Min(Width - 16, mapAreaHeight);
        if (side < 20) return;

        float pxPerMeter = (float)(side / (2 * worldHalfExtent));
        var origin = new PointF(Width / 2f, mapAreaTop + side / 2f);

        PointF WorldToPixel(double x, double y) =>
            new((float)(origin.X + x * pxPerMeter), (float)(origin.Y - y * pxPerMeter));

        // Coverage bitmap: exactly spans [-radiusM, +radiusM] in both axes.
        var bmp = circle.GetCoverageBitmap();
        var topLeft = WorldToPixel(-radiusM, radiusM);
        float sizePx = (float)(2 * radiusM * pxPerMeter);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImage(bmp, new RectangleF(topLeft, new SizeF(sizePx, sizePx)));
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        // Circle outline.
        using (var pen = new Pen(Color.FromArgb(200, 220, 220, 220), 1.5f) { DashStyle = DashStyle.Dash })
        {
            var tl = WorldToPixel(-radiusM, radiusM);
            g.DrawEllipse(pen, tl.X, tl.Y, sizePx, sizePx);
        }

        // Distance rings every 0.5 km, to make it easy to gauge distance from center at a glance.
        using (var ringPen = new Pen(Color.FromArgb(70, 200, 200, 200), 1f) { DashStyle = DashStyle.Dot })
        using (var ringFont = new Font(Font.FontFamily, 7f))
        using (var ringBrush = new SolidBrush(Color.FromArgb(170, 200, 200, 200)))
        {
            const double ringStepKm = 0.5;
            int ringCount = (int)(circle.RadiusKm / ringStepKm);
            for (int k = 1; k < ringCount; k++)
            {
                double ringKm = k * ringStepKm;
                double ringM = ringKm * 1000.0;
                var ringTopLeft = WorldToPixel(-ringM, ringM);
                float ringDiameterPx = (float)(2 * ringM * pxPerMeter);
                g.DrawEllipse(ringPen, ringTopLeft.X, ringTopLeft.Y, ringDiameterPx, ringDiameterPx);

                string ringLabel = $"{ringKm:0.#} km";
                var labelPos = WorldToPixel(0, ringM);
                var labelSize = g.MeasureString(ringLabel, ringFont);
                g.DrawString(ringLabel, ringFont, ringBrush, labelPos.X - labelSize.Width / 2f, labelPos.Y - labelSize.Height - 1);
            }
        }

        // Once coverage is nearly done, call out exactly which small patches remain — a handful of
        // leftover cells are easy to miss in an otherwise all-green circle at this pixel scale.
        if (circle.ShouldHighlightGaps)
        {
            using var gapBrush = new SolidBrush(Color.FromArgb(235, 255, 60, 60));
            const float gapMarkerRadiusPx = 3f;
            foreach (var (x, y) in circle.GetUncoveredCellCenters())
            {
                var p = WorldToPixel(x, y);
                g.FillEllipse(gapBrush, p.X - gapMarkerRadiusPx, p.Y - gapMarkerRadiusPx, gapMarkerRadiusPx * 2, gapMarkerRadiusPx * 2);
            }
        }

        // Center crosshair.
        var centerPx = WorldToPixel(0, 0);
        using (var pen = new Pen(Color.FromArgb(180, 255, 200, 60), 1.5f))
        {
            g.DrawLine(pen, centerPx.X - 6, centerPx.Y, centerPx.X + 6, centerPx.Y);
            g.DrawLine(pen, centerPx.X, centerPx.Y - 6, centerPx.X, centerPx.Y + 6);
        }

        // Project everything with the active location's own planet radius: the current body may be
        // a different planet, whose radius would distort (or be meaningless for) this location.
        double planetRadiusM = circle.PlanetRadiusMeters;
        bool onSamePlanet = _status?.HasPosition == true
            && string.Equals(_status.BodyName, circle.PlanetName, StringComparison.OrdinalIgnoreCase);

        // POIs (only ones already filtered to the current planet by the caller).
        using (var poiBrush = new SolidBrush(Color.FromArgb(230, 90, 170, 255)))
        using (var poiFont = new Font(Font.FontFamily, 7.5f))
        {
            foreach (var poi in _pois)
            {
                var (x, y) = GeoMath.ToLocalMeters(circle.CenterLatitude, circle.CenterLongitude, poi.Latitude, poi.Longitude, planetRadiusM);
                var p = WorldToPixel(x, y);
                if (!IsRoughlyOnMap(p, origin, side)) continue;
                g.FillEllipse(poiBrush, p.X - 3, p.Y - 3, 6, 6);
                g.DrawString(poi.Name, poiFont, poiBrush, p.X + 5, p.Y - 7);
            }
        }

        // Current position.
        if (onSamePlanet)
        {
            var (x, y) = GeoMath.ToLocalMeters(circle.CenterLatitude, circle.CenterLongitude, _status!.Latitude!.Value, _status.Longitude!.Value, planetRadiusM);
            var posPx = WorldToPixel(x, y);

            // 2 km scan radius around the current position — the area a sample taken right here
            // would mark covered (matches ScanCircle.ScanRadiusKm).
            using (var scanRingPen = new Pen(Color.FromArgb(150, 90, 220, 255), 1f) { DashStyle = DashStyle.Dot })
            {
                double scanRadiusM = ScanCircle.ScanRadiusKm * 1000.0;
                float scanDiameterPx = (float)(2 * scanRadiusM * pxPerMeter);
                g.DrawEllipse(scanRingPen, posPx.X - scanDiameterPx / 2f, posPx.Y - scanDiameterPx / 2f, scanDiameterPx, scanDiameterPx);
            }

            using (var brush = new SolidBrush(Color.FromArgb(255, 90, 220, 255)))
            {
                g.FillEllipse(brush, posPx.X - 5, posPx.Y - 5, 10, 10);
                g.DrawEllipse(Pens.White, posPx.X - 5, posPx.Y - 5, 10, 10);
            }

            if (_status.Heading.HasValue)
            {
                double headingRad = GeoMath.ToRad(_status.Heading.Value);
                const float arrowLen = 20f;
                var tip = new PointF(
                    posPx.X + (float)Math.Sin(headingRad) * arrowLen,
                    posPx.Y - (float)Math.Cos(headingRad) * arrowLen);

                using var headingPen = new Pen(Color.FromArgb(255, 255, 220, 60), 2f)
                {
                    CustomEndCap = new AdjustableArrowCap(4f, 6f)
                };
                g.DrawLine(headingPen, posPx, tip);
            }

            double distanceKm = GeoMath.HaversineDistanceKm(
                circle.CenterLatitude, circle.CenterLongitude,
                _status.Latitude!.Value, _status.Longitude!.Value, planetRadiusM);

            using var infoFont = new Font(Font.FontFamily, 9f);
            using var infoBrush = new SolidBrush(Color.Gainsboro);
            string headingText = _status.Heading.HasValue ? $"  Heading {_status.Heading:F0}°" : "";
            string info = $"Lat {_status.Latitude:F5}  Lon {_status.Longitude:F5}{headingText}   |   Distance to center: {distanceKm:F3} km";
            g.DrawString(info, infoFont, infoBrush, 8, 8);
        }

        // Bottom legend / coverage line.
        using (var legendFont = new Font(Font.FontFamily, 9f, FontStyle.Bold))
        using (var legendBrush = new SolidBrush(Color.WhiteSmoke))
        {
            string gapNote = circle.ShouldHighlightGaps ? "   (remaining gaps highlighted)" : "";
            string legend = $"Circle radius: {circle.RadiusKm:0.###} km   Coverage: {circle.CoveragePercent:F1}%   Planet: {circle.PlanetName}{gapNote}";
            var size = g.MeasureString(legend, legendFont);
            g.DrawString(legend, legendFont, legendBrush, (Width - size.Width) / 2f, Height - size.Height - 6);
        }
    }

    private static bool IsRoughlyOnMap(PointF p, PointF origin, int side)
    {
        float half = side / 2f + 20;
        return Math.Abs(p.X - origin.X) <= half && Math.Abs(p.Y - origin.Y) <= half;
    }

    private void DrawCenteredMessage(Graphics g, string message)
    {
        using var font = new Font(Font.FontFamily, 10f);
        using var brush = new SolidBrush(Color.Gainsboro);
        var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(message, font, brush, ClientRectangle, format);
    }
}
