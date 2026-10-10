namespace ed_surface_mining_scanner.Dialogs;

public sealed record MiningLocationResult(
    bool UseCurrentLocation,
    bool UseDistanceBearing,
    double Latitude,
    double Longitude,
    double DistanceKm,
    double BearingDeg,
    int LocationNumber,
    double RadiusKm);

/// <summary>Dialog for defining a new planetary mining location (center + radius + number).</summary>
public sealed class MiningLocationDialog : Form
{
    private readonly RadioButton _rbCurrent;
    private readonly RadioButton _rbManual;
    private readonly RadioButton _rbDistanceBearing;
    private readonly NumericUpDown _numLat;
    private readonly NumericUpDown _numLon;
    private readonly NumericUpDown _numDistanceKm;
    private readonly NumericUpDown _numBearingDeg;
    private readonly TextBox _txtLocationNumber;
    private readonly NumericUpDown _numRadiusKm;

    private MiningLocationDialog(bool hasCurrentPosition, double? currentLat, double? currentLon, double? currentHeading)
    {
        Text = "New Mining Location";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(320, 320);

        _rbCurrent = new RadioButton
        {
            Text = "Use current position as center",
            Checked = hasCurrentPosition,
            Enabled = hasCurrentPosition,
            AutoSize = true,
            Location = new Point(12, 12)
        };

        _rbDistanceBearing = new RadioButton
        {
            Text = "Distance/bearing from current position",
            Checked = false,
            Enabled = hasCurrentPosition,
            AutoSize = true,
            Location = new Point(12, 37)
        };

        var lblDistance = new Label { Text = "Distance (km):", AutoSize = true, Location = new Point(30, 65) };
        _numDistanceKm = new NumericUpDown
        {
            Minimum = 0m,
            Maximum = 10000m,
            DecimalPlaces = 3,
            Increment = 0.1m,
            Location = new Point(130, 62),
            Width = 178,
            Enabled = false
        };

        var lblBearing = new Label { Text = "Bearing (°):", AutoSize = true, Location = new Point(30, 93) };
        _numBearingDeg = new NumericUpDown
        {
            Minimum = 0m,
            Maximum = 359.9m,
            DecimalPlaces = 1,
            Increment = 1m,
            Location = new Point(130, 90),
            Width = 178,
            Value = (decimal)Math.Clamp(currentHeading ?? 0, 0, 359.9),
            Enabled = false
        };

        _rbManual = new RadioButton
        {
            Text = "Manual latitude/longitude",
            Checked = !hasCurrentPosition,
            AutoSize = true,
            Location = new Point(12, 121)
        };

        var lblLat = new Label { Text = "Latitude:", AutoSize = true, Location = new Point(30, 149) };
        _numLat = new NumericUpDown
        {
            Minimum = -90,
            Maximum = 90,
            DecimalPlaces = 6,
            Increment = 0.0001m,
            Location = new Point(130, 146),
            Width = 178,
            Value = (decimal)(currentLat ?? 0),
            Enabled = !hasCurrentPosition
        };

        var lblLon = new Label { Text = "Longitude:", AutoSize = true, Location = new Point(30, 177) };
        _numLon = new NumericUpDown
        {
            Minimum = -180,
            Maximum = 180,
            DecimalPlaces = 6,
            Increment = 0.0001m,
            Location = new Point(130, 174),
            Width = 178,
            Value = (decimal)(currentLon ?? 0),
            Enabled = !hasCurrentPosition
        };

        var lblNumber = new Label { Text = "Location number:", AutoSize = true, Location = new Point(12, 213) };
        _txtLocationNumber = new TextBox
        {
            Location = new Point(130, 210),
            Width = 178
        };

        var lblRadius = new Label { Text = "Radius (km):", AutoSize = true, Location = new Point(12, 241) };
        _numRadiusKm = new NumericUpDown
        {
            Minimum = 0.1m,
            Maximum = 500m,
            DecimalPlaces = 3,
            Increment = 0.1m,
            Location = new Point(130, 238),
            Width = 178,
            Value = 6.5m
        };

        void UpdateEnabledState()
        {
            _numLat.Enabled = _rbManual.Checked;
            _numLon.Enabled = _rbManual.Checked;
            _numDistanceKm.Enabled = _rbDistanceBearing.Checked;
            _numBearingDeg.Enabled = _rbDistanceBearing.Checked;
        }

        _rbCurrent.CheckedChanged += (_, _) => UpdateEnabledState();
        _rbManual.CheckedChanged += (_, _) => UpdateEnabledState();
        _rbDistanceBearing.CheckedChanged += (_, _) => UpdateEnabledState();

        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(152, 275), Width = 75 };
        var cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(233, 275), Width = 75 };

        Controls.Add(_rbCurrent);
        Controls.Add(_rbDistanceBearing);
        Controls.Add(lblDistance);
        Controls.Add(_numDistanceKm);
        Controls.Add(lblBearing);
        Controls.Add(_numBearingDeg);
        Controls.Add(_rbManual);
        Controls.Add(lblLat);
        Controls.Add(_numLat);
        Controls.Add(lblLon);
        Controls.Add(_numLon);
        Controls.Add(lblNumber);
        Controls.Add(_txtLocationNumber);
        Controls.Add(lblRadius);
        Controls.Add(_numRadiusKm);
        Controls.Add(okButton);
        Controls.Add(cancelButton);

        AcceptButton = okButton;
        CancelButton = cancelButton;

        FormClosing += OnFormClosing;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (DialogResult != DialogResult.OK) return;
        if (int.TryParse(_txtLocationNumber.Text.Trim(), out var number) && number is >= 1 and <= 9999) return;

        MessageBox.Show(this, "Please enter a location number (1-9999).", "Location number required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        e.Cancel = true;
        DialogResult = DialogResult.None;
    }

    /// <summary>Shows the dialog modally; returns null if the user cancelled.</summary>
    public static MiningLocationResult? Prompt(IWin32Window owner, bool hasCurrentPosition, double? currentLat, double? currentLon, double? currentHeading)
    {
        using var form = new MiningLocationDialog(hasCurrentPosition, currentLat, currentLon, currentHeading);
        if (form.ShowDialog(owner) != DialogResult.OK) return null;

        return new MiningLocationResult(
            form._rbCurrent.Checked,
            form._rbDistanceBearing.Checked,
            (double)form._numLat.Value,
            (double)form._numLon.Value,
            (double)form._numDistanceKm.Value,
            (double)form._numBearingDeg.Value,
            int.Parse(form._txtLocationNumber.Text.Trim()),
            (double)form._numRadiusKm.Value);
    }
}
