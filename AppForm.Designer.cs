using ed_surface_mining_scanner.Controls;

namespace ed_surface_mining_scanner;

partial class AppForm
{
    private System.ComponentModel.IContainer components = null;

    // Menu / status bar
    private MenuStrip menuStrip1;
    private ToolStripMenuItem fileMenuItem;
    private ToolStripMenuItem setSaveDirMenuItem;
    private ToolStripMenuItem exitMenuItem;
    private StatusStrip statusStrip1;
    private ToolStripStatusLabel lblStatusMessage;

    // Status group
    private GroupBox groupBoxStatus;
    private Label lblPlanetValue;
    private Label lblLatValue;
    private Label lblLonValue;
    private Label lblVehicleValue;
    private Label lblPlanetRadiusValue;

    // Circle group
    private GroupBox groupBoxCircle;
    private RadioButton rbCenterCurrent;
    private RadioButton rbCenterManual;
    private NumericUpDown numManualLat;
    private NumericUpDown numManualLon;
    private NumericUpDown numRadiusKm;
    private Button btnSetCircle;
    private ProgressBar progressBarCoverage;
    private Label lblCoveragePercent;

    // Map
    private MapPanel mapPanel;

    // POI group
    private GroupBox groupBoxPoi;
    private TextBox txtPoiName;
    private Button btnAddCurrent;
    private NumericUpDown numDistanceKm;
    private NumericUpDown numBearingDeg;
    private Button btnAddByDistanceBearing;
    private ListView lvPois;
    private ColumnHeader colName;
    private ColumnHeader colPlanet;
    private ColumnHeader colLat;
    private ColumnHeader colLon;
    private ContextMenuStrip poiContextMenu;
    private ToolStripMenuItem renamePoiMenuItem;
    private ToolStripMenuItem removePoiMenuItem;
    private Button btnExportCsv;
    private Button btnImportCsv;

    private TableLayoutPanel tableLayoutMain;
    private Panel panelTop;
    private SplitContainer splitContainerMain;

    protected override void Dispose(bool disposing)
    {
        if (disposing && components != null)
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();

        menuStrip1 = new MenuStrip();
        fileMenuItem = new ToolStripMenuItem("&File");
        setSaveDirMenuItem = new ToolStripMenuItem("Set &Save Directory...");
        exitMenuItem = new ToolStripMenuItem("E&xit");
        fileMenuItem.DropDownItems.Add(setSaveDirMenuItem);
        fileMenuItem.DropDownItems.Add(new ToolStripSeparator());
        fileMenuItem.DropDownItems.Add(exitMenuItem);
        menuStrip1.Items.Add(fileMenuItem);
        menuStrip1.Dock = DockStyle.Top;

        statusStrip1 = new StatusStrip();
        lblStatusMessage = new ToolStripStatusLabel("Starting...");
        statusStrip1.Items.Add(lblStatusMessage);
        statusStrip1.Dock = DockStyle.Bottom;

        tableLayoutMain = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        tableLayoutMain.RowStyles.Add(new RowStyle(SizeType.Absolute, 190f));
        tableLayoutMain.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

        BuildTopPanel();
        BuildMapAndPoiSplit();

        tableLayoutMain.Controls.Add(panelTop, 0, 0);
        tableLayoutMain.Controls.Add(splitContainerMain, 0, 1);

        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1200, 780);
        MinimumSize = new Size(900, 600);
        Text = "ED Surface Mining Scanner";
        Controls.Add(tableLayoutMain);
        Controls.Add(statusStrip1);
        Controls.Add(menuStrip1);
        MainMenuStrip = menuStrip1;
    }

    private void BuildTopPanel()
    {
        panelTop = new Panel { Dock = DockStyle.Fill };

        groupBoxStatus = new GroupBox { Text = "Status", Dock = DockStyle.Left, Width = 400 };
        var statusGrid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(6) };
        statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110f));
        statusGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        for (int i = 0; i < 5; i++) statusGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 20f));

        lblPlanetValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        lblLatValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        lblLonValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        lblVehicleValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        lblPlanetRadiusValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        AddLabelRow(statusGrid, 0, "Planet:", lblPlanetValue);
        AddLabelRow(statusGrid, 1, "Latitude:", lblLatValue);
        AddLabelRow(statusGrid, 2, "Longitude:", lblLonValue);
        AddLabelRow(statusGrid, 3, "Vehicle:", lblVehicleValue);
        AddLabelRow(statusGrid, 4, "Planet radius:", lblPlanetRadiusValue);

        groupBoxStatus.Controls.Add(statusGrid);

        groupBoxCircle = new GroupBox { Text = "Surcace Mining Location", Dock = DockStyle.Fill };
        var circleLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, /*Padding = new Padding(6)*/ };
        for (int i = 0; i < circleLayout.ColumnCount; i++) circleLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / circleLayout.ColumnCount));
        for (int i = 0; i < circleLayout.RowCount; i++) circleLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / circleLayout.RowCount));

        rbCenterCurrent = new RadioButton { Text = "Use current position", Checked = true, AutoSize = true, Anchor = AnchorStyles.Left };
        rbCenterManual = new RadioButton { Text = "Manual lat/lon", AutoSize = true, Anchor = AnchorStyles.Left };

        numManualLat = new NumericUpDown { Minimum = -90, Maximum = 90, DecimalPlaces = 6, Increment = 0.0001m, Width = 110, Enabled = false };
        numManualLon = new NumericUpDown { Minimum = -180, Maximum = 180, DecimalPlaces = 6, Increment = 0.0001m, Width = 110, Enabled = false };
        numRadiusKm = new NumericUpDown { Minimum = 0.1m, Maximum = 500m, DecimalPlaces = 3, Increment = 0.1m, Value = 6.5m, Width = 90 };

        btnSetCircle = new Button { Text = "Set / Update Circle", AutoSize = true, Anchor = AnchorStyles.Left };

        progressBarCoverage = new ProgressBar { Minimum = 0, Maximum = 1000, Dock = DockStyle.Fill };
        lblCoveragePercent = new Label { Text = "0.0%", AutoSize = false, Width = 70, TextAlign = ContentAlignment.MiddleRight };

        var centerRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        centerRow.Controls.Add(rbCenterCurrent);
        centerRow.Controls.Add(rbCenterManual);
        circleLayout.Controls.Add(centerRow, 0, 0);
        circleLayout.SetColumnSpan(centerRow, 2);

        var latLonRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        latLonRow.Controls.Add(new Label { Text = "Radius (km):", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 6, 4, 0) });
        latLonRow.Controls.Add(numRadiusKm);
        latLonRow.Controls.Add(new Label { Text = "Lat:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 6, 4, 0) });
        latLonRow.Controls.Add(numManualLat);
        latLonRow.Controls.Add(new Label { Text = "Lon:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 6, 4, 0) });
        latLonRow.Controls.Add(numManualLon);
        circleLayout.Controls.Add(latLonRow, 0, 1);
        circleLayout.SetColumnSpan(latLonRow, 2);

        var buttonsRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        buttonsRow.Controls.Add(btnSetCircle);
        circleLayout.Controls.Add(buttonsRow, 0, 2);

        var coverageRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = false };
        var coverageLabel = new Label { Text = "Coverage:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 6, 4, 0) };
        coverageRow.Controls.Add(coverageLabel);
        progressBarCoverage.Width = 260;
        coverageRow.Controls.Add(progressBarCoverage);
        coverageRow.Controls.Add(lblCoveragePercent);
        circleLayout.Controls.Add(coverageRow, 0, 3);
        circleLayout.SetColumnSpan(coverageRow, 2);

        groupBoxCircle.Controls.Add(circleLayout);

        panelTop.Controls.Add(groupBoxCircle);
        panelTop.Controls.Add(groupBoxStatus);
    }

    private static void AddLabelRow(TableLayoutPanel grid, int row, string label, Control value)
    {
        grid.Controls.Add(new Label { Text = label, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font(grid.Font, FontStyle.Bold) }, 0, row);
        grid.Controls.Add(value, 1, row);
    }

    private void BuildMapAndPoiSplit()
    {
        splitContainerMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical };

        mapPanel = new MapPanel { Dock = DockStyle.Fill };
        splitContainerMain.Panel1.Controls.Add(mapPanel);

        BuildPoiGroup();
        splitContainerMain.Panel2.Controls.Add(groupBoxPoi);
    }

    private void BuildPoiGroup()
    {
        groupBoxPoi = new GroupBox { Text = "Points of Interest", Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var nameRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top };
        nameRow.Controls.Add(new Label { Text = "Name:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        txtPoiName = new TextBox { Width = 200 };
        nameRow.Controls.Add(txtPoiName);
        layout.Controls.Add(nameRow, 0, 0);

        btnAddCurrent = new Button { Text = "Add at Current Location", AutoSize = true, Enabled = false };
        var addCurrentRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top };
        addCurrentRow.Controls.Add(btnAddCurrent);
        layout.Controls.Add(addCurrentRow, 0, 1);

        var distBearingRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Top };
        numDistanceKm = new NumericUpDown { Minimum = 0m, Maximum = 10000m, DecimalPlaces = 3, Increment = 0.1m, Width = 90 };
        numBearingDeg = new NumericUpDown { Minimum = 0m, Maximum = 359.9m, DecimalPlaces = 1, Increment = 1m, Width = 90 };
        btnAddByDistanceBearing = new Button { Text = "Add by Distance/Bearing", AutoSize = true, Enabled = false };
        distBearingRow.Controls.Add(new Label { Text = "Dist (km):", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        distBearingRow.Controls.Add(numDistanceKm);
        distBearingRow.Controls.Add(new Label { Text = "Bearing (°):", AutoSize = true, Padding = new Padding(8, 6, 4, 0) });
        distBearingRow.Controls.Add(numBearingDeg);
        distBearingRow.Controls.Add(btnAddByDistanceBearing);
        layout.Controls.Add(distBearingRow, 0, 2);

        lvPois = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false };
        colName = new ColumnHeader { Text = "Name", Width = 140 };
        colPlanet = new ColumnHeader { Text = "Planet", Width = 100 };
        colLat = new ColumnHeader { Text = "Latitude", Width = 80 };
        colLon = new ColumnHeader { Text = "Longitude", Width = 80 };
        lvPois.Columns.AddRange(new[] { colName, colPlanet, colLat, colLon });

        poiContextMenu = new ContextMenuStrip();
        renamePoiMenuItem = new ToolStripMenuItem("Rename");
        removePoiMenuItem = new ToolStripMenuItem("Remove");
        poiContextMenu.Items.Add(renamePoiMenuItem);
        poiContextMenu.Items.Add(removePoiMenuItem);
        lvPois.ContextMenuStrip = poiContextMenu;

        layout.Controls.Add(lvPois, 0, 3);

        var ioRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top };
        btnExportCsv = new Button { Text = "Export to Clipboard", AutoSize = true };
        btnImportCsv = new Button { Text = "Import from Clipboard", AutoSize = true };
        ioRow.Controls.Add(btnExportCsv);
        ioRow.Controls.Add(btnImportCsv);
        layout.Controls.Add(ioRow, 0, 4);

        groupBoxPoi.Controls.Add(layout);
    }
}
