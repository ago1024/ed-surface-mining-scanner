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

    private StatusJournalService _statusService = null!;
    private string _saveDirectory = "";
    private GameStatusSnapshot _status = new();
    private readonly List<PoiEntry> _pois;
    private ScanCircle? _circle;
    private (double Lat, double Lon)? _lastSample;
    private DateTime _lastErrorUtc = DateTime.MinValue;

    public AppForm()
    {
        InitializeComponent();

        _pois = PoiService.Load();
        RefreshPoiListView();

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

        rbCenterCurrent.CheckedChanged += (_, _) => UpdateManualInputsEnabled();
        rbCenterManual.CheckedChanged += (_, _) => UpdateManualInputsEnabled();
        UpdateManualInputsEnabled();

        numRadiusKm.ValueChanged += OnRadiusChanged;
        btnSetCircle.Click += OnSetCircle;

        txtPoiName.TextChanged += (_, _) => UpdateAddButtonsEnabled();
        btnAddCurrent.Click += OnAddPoiAtCurrentLocation;
        btnAddByDistanceBearing.Click += OnAddPoiByDistanceBearing;

        renamePoiMenuItem.Click += OnRenamePoi;
        removePoiMenuItem.Click += OnRemovePoi;
        poiContextMenu.Opening += (_, e) => e.Cancel = lvPois.SelectedItems.Count == 0;

        btnExportCsv.Click += OnExportPois;
        btnImportCsv.Click += OnImportPois;

        FormClosed += (_, _) => _statusService.Dispose();
    }

    // ----- Status handling -----

    private void OnStatusChanged(GameStatusSnapshot snapshot)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(() => OnStatusChanged(snapshot)); return; }

        _status = snapshot;
        UpdateStatusLabels();
        MaybeRecordCoverageSample();
        UpdateAddButtonsEnabled();
        RefreshMapAndCoverageUi();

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
        lblVehicleValue.Text = _status.Vehicle switch
        {
            VehicleState.Ship => "Ship",
            VehicleState.SRV => "SRV / Rhino",
            _ => "(unknown)"
        };
        lblPlanetRadiusValue.Text = _status.PlanetRadiusMeters.HasValue ? $"{_status.PlanetRadiusMeters/1000.0:F1} km" : "-";
    }

    private void MaybeRecordCoverageSample()
    {
        if (_circle == null) return;
        if (_status.Vehicle != VehicleState.SRV) return;
        if (!_status.HasPosition) return;
        if (!string.Equals(_status.BodyName, _circle.PlanetName, StringComparison.OrdinalIgnoreCase)) return;

        double lat = _status.Latitude!.Value;
        double lon = _status.Longitude!.Value;
        if (_lastSample.HasValue && _lastSample.Value.Lat == lat && _lastSample.Value.Lon == lon) return;

        _circle.AddSample(lat, lon, _status.PlanetRadiusMeters!.Value);
        _lastSample = (lat, lon);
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

    private void UpdateManualInputsEnabled()
    {
        numManualLat.Enabled = rbCenterManual.Checked;
        numManualLon.Enabled = rbCenterManual.Checked;
    }

    private void OnRadiusChanged(object? sender, EventArgs e)
    {
        if (_circle == null) return;
        _circle.SetRadiusKm((double)numRadiusKm.Value);
        RefreshMapAndCoverageUi();
    }

    private void OnSetCircle(object? sender, EventArgs e)
    {
        double centerLat, centerLon;
        string? planetName = _status.BodyName;

        if (rbCenterCurrent.Checked)
        {
            if (!_status.HasPosition || string.IsNullOrEmpty(planetName))
            {
                MessageBox.Show(this, "Current position/planet is not known yet. Wait for game data or use manual lat/lon.",
                    "Cannot set circle", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            centerLat = _status.Latitude!.Value;
            centerLon = _status.Longitude!.Value;
        }
        else
        {
            centerLat = (double)numManualLat.Value;
            centerLon = (double)numManualLon.Value;
        }

        if (string.IsNullOrEmpty(planetName))
        {
            MessageBox.Show(this, "Current planet is not known yet, so the circle can't be associated with a body.",
                "Cannot set circle", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        if (!_status.PlanetRadiusMeters.HasValue)
        {
            MessageBox.Show(this, "Planet radius is not known yet. Wait for game data.",
                "Cannot set circle", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _circle = new ScanCircle(planetName, centerLat, centerLon, (double)numRadiusKm.Value, _status.PlanetRadiusMeters.Value);
        _lastSample = null;
        RefreshMapAndCoverageUi();
    }

    private void RefreshMapAndCoverageUi()
    {
        if (_circle != null)
        {
            progressBarCoverage.Value = Math.Clamp((int)Math.Round(_circle.CoveragePercent * 10), 0, progressBarCoverage.Maximum);
            lblCoveragePercent.Text = $"{_circle.CoveragePercent:F1}%";
        }
        else
        {
            progressBarCoverage.Value = 0;
            lblCoveragePercent.Text = "0.0%";
        }

        var poisOnPlanet = _circle == null
            ? Array.Empty<PoiEntry>()
            : _pois.Where(p => string.Equals(p.PlanetName, _circle.PlanetName, StringComparison.OrdinalIgnoreCase)).ToArray();

        mapPanel.SetData(_circle, _status, poisOnPlanet);
    }

    // ----- POIs -----

    private void UpdateAddButtonsEnabled()
    {
        bool hasName = !string.IsNullOrWhiteSpace(txtPoiName.Text);
        bool hasPosition = _status.HasPosition && !string.IsNullOrEmpty(_status.BodyName);
        btnAddCurrent.Enabled = hasName && hasPosition;
        btnAddByDistanceBearing.Enabled = hasName && hasPosition;
    }

    private void OnAddPoiAtCurrentLocation(object? sender, EventArgs e)
    {
        var poi = new PoiEntry
        {
            Name = txtPoiName.Text.Trim(),
            PlanetName = _status.BodyName!,
            Latitude = _status.Latitude!.Value,
            Longitude = _status.Longitude!.Value
        };
        AddPoi(poi);
    }

    private void OnAddPoiByDistanceBearing(object? sender, EventArgs e)
    {
        var (lat, lon) = GeoMath.DestinationPoint(
            _status.Latitude!.Value, _status.Longitude!.Value,
            (double)numBearingDeg.Value, (double)numDistanceKm.Value,
            _status.PlanetRadiusMeters!.Value);

        var poi = new PoiEntry
        {
            Name = txtPoiName.Text.Trim(),
            PlanetName = _status.BodyName!,
            Latitude = lat,
            Longitude = lon
        };
        AddPoi(poi);
    }

    private void AddPoi(PoiEntry poi)
    {
        _pois.Add(poi);
        PoiService.Save(_pois);
        RefreshPoiListView();
        RefreshMapAndCoverageUi();
        txtPoiName.Clear();
    }

    private void RefreshPoiListView()
    {
        lvPois.BeginUpdate();
        lvPois.Items.Clear();
        foreach (var poi in _pois)
        {
            var item = new ListViewItem(poi.Name);
            item.SubItems.Add(poi.PlanetName);
            item.SubItems.Add(poi.Latitude.ToString("F6"));
            item.SubItems.Add(poi.Longitude.ToString("F6"));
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
