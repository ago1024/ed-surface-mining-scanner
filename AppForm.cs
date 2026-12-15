using System.Runtime.InteropServices;
using ed_surface_mining_scanner.Dialogs;
using ed_surface_mining_scanner.Models;
using ed_surface_mining_scanner.Services;

namespace ed_surface_mining_scanner;

public partial class AppForm : Form
{
    private const double TestCircleLat = -52.527431;
    private const double TestCircleLon = -173.698532;
    private const double TestCircleRadiusKm = 6.5;

    private const double AutoSwitchRadiusKm = 20.0;

    private StatusJournalService _statusService = null!;
    private string _saveDirectory = "";
    private GameStatusSnapshot _status = new();
    private readonly List<PoiEntry> _pois;
    private readonly List<ScanCircle> _locations;
    private ScanCircle? _activeLocation;
    private (double Lat, double Lon)? _lastSample;
    private DateTime _lastErrorUtc = DateTime.MinValue;
    private DateTime _lastLocationsSaveUtc = DateTime.MinValue;
    private string? _lastPoiListPlanet;

    public AppForm()
    {
        InitializeComponent();

        _pois = PoiService.Load();
        RefreshPoiListView();

        _locations = MiningLocationService.Load();

        WireEvents();
        StartStatusService();
        UpdateAddButtonsEnabled();
        RefreshMapAndCoverageUi();

        Load += (_, _) =>
        {
            splitContainerMain.Panel2MinSize = 320;
            splitContainerMain.SplitterDistance = Math.Max(300, splitContainerMain.Width - 380);
        };
    }

    private void StartStatusService()
    {
        var settings = SettingsService.Load();
        _saveDirectory = settings.SaveDirectory is { Length: > 0 } dir && Directory.Exists(dir)
            ? dir
            : SettingsService.DefaultSaveDirectory;

        _statusService = new StatusJournalService(_saveDirectory);
        _statusService.StatusChanged += OnStatusChanged;
        _statusService.Error += OnServiceError;
    }

    private void WireEvents()
    {
        setSaveDirMenuItem.Click += OnSetSaveDirectory;
        exitMenuItem.Click += (_, _) => Close();

        btnSetCircle.Click += OnSetCircle;
        numRadiusKm.ValueChanged += OnRadiusChanged;

        btnAddPoi.Click += OnAddPoi;

        renamePoiMenuItem.Click += OnRenamePoi;
        removePoiMenuItem.Click += OnRemovePoi;
        poiContextMenu.Opening += (_, e) => e.Cancel = lvPois.SelectedItems.Count == 0;

        btnExportCsv.Click += OnExportPois;
        btnImportCsv.Click += OnImportPois;

        FormClosed += (_, _) =>
        {
            SaveLocations();
            _statusService.Dispose();
        };
    }

    // ----- Status handling -----

    private void OnStatusChanged(GameStatusSnapshot snapshot)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(() => OnStatusChanged(snapshot)); return; }

        _status = snapshot;
        UpdateStatusLabels();
        TryAutoSwitchActiveLocation();
        MaybeRecordCoverageSample();
        UpdateAddButtonsEnabled();
        RefreshMapAndCoverageUi();

        if (!string.Equals(_lastPoiListPlanet, _status.BodyName, StringComparison.OrdinalIgnoreCase))
        {
            _lastPoiListPlanet = _status.BodyName;
            RefreshPoiListView();
        }

        if ((DateTime.UtcNow - _lastErrorUtc).TotalSeconds > 2)
            lblStatusMessage.Text = $"Watching {_saveDirectory} — last update {DateTime.Now:T}";
    }

    private void OnServiceError(string message)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(() => OnServiceError(message)); return; }
        lblStatusMessage.Text = message;
        _lastErrorUtc = DateTime.UtcNow;
    }

    private void UpdateStatusLabels()
    {
        lblPlanetValue.Text = _status.BodyName ?? "(unknown)";
        lblLatValue.Text = _status.Latitude.HasValue ? _status.Latitude.Value.ToString("F6") : "-";
        lblLonValue.Text = _status.Longitude.HasValue ? _status.Longitude.Value.ToString("F6") : "-";
        lblHeadingValue.Text = _status.Heading.HasValue ? _status.Heading.Value.ToString("F0") : "-";
        lblVehicleValue.Text = _status.Vehicle switch
        {
            VehicleState.Ship => "Ship",
            VehicleState.SRV => "SRV / Rhino",
            _ => "(unknown)"
        };
        lblPlanetRadiusValue.Text = _status.PlanetRadiusMeters.HasValue ? $"{_status.PlanetRadiusMeters/1000.0:F1} km" : "-";
    }

    /// <summary>
    /// Picks the nearest saved location (same planet, within <see cref="AutoSwitchRadiusKm"/>) as the
    /// active one. Each location keeps its own independent scan progress, so flying near a different
    /// saved location never resets or overwrites the one you just switched away from.
    /// </summary>
    private void TryAutoSwitchActiveLocation()
    {
        if (!_status.HasPosition || string.IsNullOrEmpty(_status.BodyName)) return;

        ScanCircle? nearest = null;
        double nearestDistanceKm = double.MaxValue;

        foreach (var location in _locations)
        {
            if (!string.Equals(location.PlanetName, _status.BodyName, StringComparison.OrdinalIgnoreCase)) continue;

            double distanceKm = GeoMath.HaversineDistanceKm(
                location.CenterLatitude, location.CenterLongitude,
                _status.Latitude!.Value, _status.Longitude!.Value,
                _status.PlanetRadiusMeters!.Value);

            if (distanceKm <= AutoSwitchRadiusKm && distanceKm < nearestDistanceKm)
            {
                nearest = location;
                nearestDistanceKm = distanceKm;
            }
        }

        if (nearest == null || ReferenceEquals(nearest, _activeLocation)) return;

        _activeLocation = nearest;
        _lastSample = null;
        SyncRadiusControl();
        RefreshCircleInfoLabel();
    }

    private void MaybeRecordCoverageSample()
    {
        if (_activeLocation == null) return;
        if (_activeLocation.IsComplete) return;
        if (_status.Vehicle != VehicleState.SRV) return;
        if (!_status.HasPosition) return;
        if (!string.Equals(_status.BodyName, _activeLocation.PlanetName, StringComparison.OrdinalIgnoreCase)) return;

        double lat = _status.Latitude!.Value;
        double lon = _status.Longitude!.Value;
        if (_lastSample.HasValue && _lastSample.Value.Lat == lat && _lastSample.Value.Lon == lon) return;

        // Ignore samples far outside the active location's own circle, so driving away to another
        // saved location (or nowhere in particular) never pollutes this location's progress data.
        double distanceFromCenterKm = GeoMath.HaversineDistanceKm(
            _activeLocation.CenterLatitude, _activeLocation.CenterLongitude, lat, lon, _status.PlanetRadiusMeters!.Value);
        if (distanceFromCenterKm > _activeLocation.RadiusKm + ScanCircle.ScanRadiusKm)
        {
            _lastSample = (lat, lon);
            return;
        }

        _activeLocation.AddSample(lat, lon);
        _lastSample = (lat, lon);
        SaveLocationsThrottled();
    }

    // ----- Save directory -----

    private void OnSetSaveDirectory(object? sender, EventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Select the Elite Dangerous save directory (contains Status.json)",
            SelectedPath = Directory.Exists(_saveDirectory) ? _saveDirectory : SettingsService.DefaultSaveDirectory
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        _statusService.StatusChanged -= OnStatusChanged;
        _statusService.Error -= OnServiceError;
        _statusService.Dispose();

        _saveDirectory = dialog.SelectedPath;
        SettingsService.Save(new AppSettings { SaveDirectory = _saveDirectory });

        _statusService = new StatusJournalService(_saveDirectory);
        _statusService.StatusChanged += OnStatusChanged;
        _statusService.Error += OnServiceError;
    }

    // ----- Circle management -----

    private void OnSetCircle(object? sender, EventArgs e)
    {
        bool hasPosition = _status.HasPosition && !string.IsNullOrEmpty(_status.BodyName);

        var result = MiningLocationDialog.Prompt(this, hasPosition,
            hasPosition ? _status.Latitude : null,
            hasPosition ? _status.Longitude : null,
            hasPosition ? _status.Heading : null);
        if (result == null) return;

        string? planetName = _status.BodyName;

        if (result.UseCurrentLocation || result.UseDistanceBearing)
        {
            if (!hasPosition)
            {
                MessageBox.Show(this, "Current position/planet is not known yet. Wait for game data or use manual lat/lon.",
                    "Cannot set mining location", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!_status.PlanetRadiusMeters.HasValue)
            {
                MessageBox.Show(this, "Planet radius is not known yet. Wait for game data.",
                    "Cannot set mining location", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        double centerLat, centerLon;
        if (result.UseCurrentLocation)
        {
            centerLat = _status.Latitude!.Value;
            centerLon = _status.Longitude!.Value;
        }
        else if (result.UseDistanceBearing)
        {
            (centerLat, centerLon) = GeoMath.DestinationPoint(
                _status.Latitude!.Value, _status.Longitude!.Value,
                result.BearingDeg, result.DistanceKm,
                _status.PlanetRadiusMeters!.Value);
        }
        else
        {
            centerLat = result.Latitude;
            centerLon = result.Longitude;
        }

        if (string.IsNullOrEmpty(planetName))
        {
            MessageBox.Show(this, "Current planet is not known yet, so the mining location can't be associated with a body.",
                "Cannot set mining location", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!_status.PlanetRadiusMeters.HasValue)
        {
            MessageBox.Show(this, "Planet radius is not known yet. Wait for game data.",
                "Cannot set mining location", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _locations.RemoveAll(l => l.LocationNumber == result.LocationNumber
            && string.Equals(l.PlanetName, planetName, StringComparison.OrdinalIgnoreCase));
        _activeLocation = new ScanCircle(planetName, centerLat, centerLon, result.RadiusKm, _status.PlanetRadiusMeters.Value, result.LocationNumber);
        _locations.Add(_activeLocation);
        _lastSample = null;
        SyncRadiusControl();
        RefreshCircleInfoLabel();
        SaveLocations();
        RefreshMapAndCoverageUi();
    }

    private void OnRadiusChanged(object? sender, EventArgs e)
    {
        if (_activeLocation == null) return;
        _activeLocation.SetRadiusKm((double)numRadiusKm.Value);
        RefreshCircleInfoLabel();
        SaveLocations();
        RefreshMapAndCoverageUi();
    }

    private void SyncRadiusControl()
    {
        if (_activeLocation == null)
        {
            numRadiusKm.Enabled = false;
            return;
        }
        numRadiusKm.Value = (decimal)_activeLocation.RadiusKm;
        numRadiusKm.Enabled = !_activeLocation.IsComplete;
    }

    private void RefreshCircleInfoLabel()
    {
        if (_activeLocation == null)
        {
            lblCircleInfo.Text = "No mining location set.";
            return;
        }

        string completeSuffix = _activeLocation.IsComplete ? " · fully scanned" : "";
        lblCircleInfo.Text = $"Location #{_activeLocation.LocationNumber} · {_activeLocation.PlanetName} · radius {_activeLocation.RadiusKm:F1} km{completeSuffix}";
    }

    private void SaveLocations()
    {
        MiningLocationService.Save(_locations);
        _lastLocationsSaveUtc = DateTime.UtcNow;
    }

    private void SaveLocationsThrottled()
    {
        if ((DateTime.UtcNow - _lastLocationsSaveUtc).TotalSeconds > 10)
            SaveLocations();
    }

    private void RefreshMapAndCoverageUi()
    {
        if (_activeLocation != null)
        {
            progressBarCoverage.Value = Math.Clamp((int)Math.Round(_activeLocation.CoveragePercent * 10), 0, progressBarCoverage.Maximum);
            lblCoveragePercent.Text = $"{_activeLocation.CoveragePercent:F1}%";
        }
        else
        {
            progressBarCoverage.Value = 0;
            lblCoveragePercent.Text = "0.0%";
        }

        var poisOnPlanet = _activeLocation == null
            ? Array.Empty<PoiEntry>()
            : _pois.Where(p => string.Equals(p.PlanetName, _activeLocation.PlanetName, StringComparison.OrdinalIgnoreCase)).ToArray();

        mapPanel.SetData(_activeLocation, _status, poisOnPlanet);
    }

    // ----- POIs -----

    private void UpdateAddButtonsEnabled()
    {
        bool hasPosition = _status.HasPosition && !string.IsNullOrEmpty(_status.BodyName);
        btnAddPoi.Enabled = hasPosition;
    }

    private void OnAddPoi(object? sender, EventArgs e)
    {
        bool hasPosition = _status.HasPosition && !string.IsNullOrEmpty(_status.BodyName);
        if (!hasPosition)
        {
            MessageBox.Show(this, "Current position/planet is not known yet. Wait for game data.",
                "Cannot add POI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var result = PoiDialog.Prompt(this, hasPosition, _activeLocation?.LocationNumber, hasPosition ? _status.Heading : null);
        if (result == null) return;

        double lat, lon;
        if (result.UseCurrentLocation)
        {
            lat = _status.Latitude!.Value;
            lon = _status.Longitude!.Value;
        }
        else
        {
            (lat, lon) = GeoMath.DestinationPoint(
                _status.Latitude!.Value, _status.Longitude!.Value,
                result.BearingDeg, result.DistanceKm,
                _status.PlanetRadiusMeters!.Value);
        }

        var poi = new PoiEntry
        {
            Name = result.Name,
            PlanetName = _status.BodyName!,
            Latitude = lat,
            Longitude = lon,
            MiningLocationNumber = result.MiningLocationNumber
        };
        AddPoi(poi);
    }

    private void AddPoi(PoiEntry poi)
    {
        _pois.Add(poi);
        PoiService.Save(_pois);
        RefreshPoiListView();
        RefreshMapAndCoverageUi();
    }

    private void RefreshPoiListView()
    {
        var visiblePois = string.IsNullOrEmpty(_status.BodyName)
            ? _pois
            : _pois.Where(p => string.Equals(p.PlanetName, _status.BodyName, StringComparison.OrdinalIgnoreCase));

        lvPois.BeginUpdate();
        lvPois.Items.Clear();
        foreach (var poi in visiblePois)
        {
            var item = new ListViewItem(poi.Name);
            item.SubItems.Add(poi.PlanetName);
            item.SubItems.Add(poi.Latitude.ToString("F6"));
            item.SubItems.Add(poi.Longitude.ToString("F6"));
            item.SubItems.Add(poi.MiningLocationNumber?.ToString() ?? "-");
            item.Tag = poi;
            lvPois.Items.Add(item);
        }
        lvPois.EndUpdate();
    }

    private void OnRenamePoi(object? sender, EventArgs e)
    {
        if (lvPois.SelectedItems.Count == 0) return;
        var item = lvPois.SelectedItems[0];
        var poi = (PoiEntry)item.Tag!;

        var newName = InputBoxForm.Prompt(this, "Rename POI", "New name:", poi.Name);
        if (newName == null) return;

        poi.Name = newName;
        PoiService.Save(_pois);
        RefreshPoiListView();
        RefreshMapAndCoverageUi();
    }

    private void OnRemovePoi(object? sender, EventArgs e)
    {
        if (lvPois.SelectedItems.Count == 0) return;
        var poi = (PoiEntry)lvPois.SelectedItems[0].Tag!;

        var confirm = MessageBox.Show(this, $"Remove POI \"{poi.Name}\"?", "Remove POI",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        _pois.Remove(poi);
        PoiService.Save(_pois);
        RefreshPoiListView();
        RefreshMapAndCoverageUi();
    }

    private void OnExportPois(object? sender, EventArgs e)
    {
        if (_pois.Count == 0)
        {
            lblStatusMessage.Text = "No POIs to export.";
            return;
        }
        Clipboard.SetText(PoiService.ToClipboardCsv(_pois));
        lblStatusMessage.Text = $"Exported {_pois.Count} POI(s) to clipboard.";
    }

    private void OnImportPois(object? sender, EventArgs e)
    {
        string text;
        try
        {
            text = Clipboard.GetText(TextDataFormat.UnicodeText);
        }
        catch (Exception ex) when (ex is ExternalException or ArgumentException)
        {
            lblStatusMessage.Text = "Clipboard is not accessible.";
            return;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            lblStatusMessage.Text = "Clipboard is empty.";
            return;
        }

        var result = PoiService.ImportFromClipboardCsv(text, _pois, _status.BodyName);
        PoiService.Save(_pois);
        RefreshPoiListView();
        RefreshMapAndCoverageUi();
        lblStatusMessage.Text = $"Imported {result.Imported} POI(s), skipped {result.Skipped} (invalid or other planet).";
    }
}
