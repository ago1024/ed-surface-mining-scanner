namespace ed_surface_mining_scanner.Dialogs;

public sealed record PoiDialogResult(string Name, bool UseCurrentLocation, double DistanceKm, double BearingDeg, int MiningLocationNumber);

/// <summary>Dialog for adding a new POI: name, current-position or distance/bearing, and the mining location number.</summary>
public sealed class PoiDialog : Form
{
    private readonly TextBox _txtName;
    private readonly CheckBox _cbUseCurrent;
    private readonly NumericUpDown _numDistanceKm;
    private readonly NumericUpDown _numBearingDeg;
    private readonly NumericUpDown _numLocationNumber;

    private PoiDialog(bool hasCurrentPosition, int? defaultLocationNumber, double? currentHeading)
    {
        Text = "New Point of Interest";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(340, 220);

        var lblName = new Label { Text = "Name:", AutoSize = true, Location = new Point(12, 15) };
        _txtName = new TextBox { Location = new Point(130, 12), Width = 188 };

        _cbUseCurrent = new CheckBox
        {
            Text = "Use current position",
            Checked = hasCurrentPosition,
            Enabled = hasCurrentPosition,
            AutoSize = true,
            Location = new Point(12, 47)
        };

        var lblDistance = new Label { Text = "Distance (km):", AutoSize = true, Location = new Point(12, 79) };
        _numDistanceKm = new NumericUpDown
        {
            Minimum = 0m,
            Maximum = 10000m,
            DecimalPlaces = 3,
            Increment = 0.1m,
            Location = new Point(130, 76),
            Width = 188,
            Enabled = !hasCurrentPosition
        };

        var lblBearing = new Label { Text = "Bearing (°):", AutoSize = true, Location = new Point(12, 107) };
        _numBearingDeg = new NumericUpDown
        {
            Minimum = 0m,
            Maximum = 359.9m,
            DecimalPlaces = 1,
            Increment = 1m,
            Location = new Point(130, 104),
            Width = 188,
            Value = (decimal)Math.Clamp(currentHeading ?? 0, 0, 359.9),
            Enabled = !hasCurrentPosition
        };

        var lblLocationNumber = new Label { Text = "Location #:", AutoSize = true, Location = new Point(12, 139) };
        _numLocationNumber = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 9999,
            Location = new Point(130, 136),
            Width = 188,
            Value = Math.Clamp(defaultLocationNumber ?? 1, 1, 9999)
        };

        _cbUseCurrent.CheckedChanged += (_, _) =>
        {
            _numDistanceKm.Enabled = !_cbUseCurrent.Checked;
            _numBearingDeg.Enabled = !_cbUseCurrent.Checked;
        };

        var okButton = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(172, 170), Width = 75 };
        var cancelButton = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(253, 170), Width = 75 };

        Controls.Add(lblName);
        Controls.Add(_txtName);
        Controls.Add(_cbUseCurrent);
        Controls.Add(lblDistance);
        Controls.Add(_numDistanceKm);
        Controls.Add(lblBearing);
        Controls.Add(_numBearingDeg);
        Controls.Add(lblLocationNumber);
        Controls.Add(_numLocationNumber);
        Controls.Add(okButton);
        Controls.Add(cancelButton);

        AcceptButton = okButton;
        CancelButton = cancelButton;

        FormClosing += OnFormClosing;
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (DialogResult != DialogResult.OK) return;
        if (!string.IsNullOrWhiteSpace(_txtName.Text)) return;

        MessageBox.Show(this, "Please enter a name for the POI.", "Name required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        e.Cancel = true;
        DialogResult = DialogResult.None;
    }

    /// <summary>Shows the dialog modally; returns null if the user cancelled.</summary>
    public static PoiDialogResult? Prompt(IWin32Window owner, bool hasCurrentPosition, int? defaultLocationNumber, double? currentHeading)
    {
        using var form = new PoiDialog(hasCurrentPosition, defaultLocationNumber, currentHeading);
        if (form.ShowDialog(owner) != DialogResult.OK) return null;

        return new PoiDialogResult(
            form._txtName.Text.Trim(),
            form._cbUseCurrent.Checked,
            (double)form._numDistanceKm.Value,
            (double)form._numBearingDeg.Value,
            (int)form._numLocationNumber.Value);
    }
}
