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
    private Label lblHeadingValue;
    private Label lblVehicleValue;
    private Label lblPlanetRadiusValue;

    // Circle group
    private GroupBox groupBoxCircle;
    private Button btnSetCircle;
    private NumericUpDown numRadiusKm;
    private Label lblCircleInfo;
    private ProgressBar progressBarCoverage;
    private Label lblCoveragePercent;

    // Map
    private MapPanel mapPanel;

    // POI group
    private GroupBox groupBoxPoi;
    private Button btnAddPoi;
    private ListView lvPois;
    private ColumnHeader colName;
    private ColumnHeader colPlanet;
    private ColumnHeader colLat;
    private ColumnHeader colLon;
    private ColumnHeader colLocationNumber;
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
        lblHeadingValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        lblVehicleValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        lblPlanetRadiusValue = new Label { Text = "-", AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };

        AddLabelRow(statusGrid, 0, "Planet:", lblPlanetValue);
        AddLabelRow(statusGrid, 1, "Latitude:", lblLatValue);
        AddLabelRow(statusGrid, 2, "Longitude:", lblLonValue);
        AddLabelRow(statusGrid, 3, "Heading:", lblHeadingValue);
        AddLabelRow(statusGrid, 4, "Vehicle:", lblVehicleValue);
        AddLabelRow(statusGrid, 5, "Planet radius:", lblPlanetRadiusValue);

        groupBoxStatus.Controls.Add(statusGrid);

        groupBoxCircle = new GroupBox { Text = "Planetary Mining Location", Dock = DockStyle.Fill };

        btnSetCircle = new Button { Text = "New Mining Location", AutoSize = true, Anchor = AnchorStyles.Left };
        numRadiusKm = new NumericUpDown { Minimum = 0.1m, Maximum = 500m, DecimalPlaces = 3, Increment = 0.1m, Value = 6.5m, Width = 90, Enabled = false };
        lblCircleInfo = new Label { Text = "No mining location set.", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 6, 0, 0) };

        var circleLayout = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };

        var circleRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        circleRow.Controls.Add(btnSetCircle);
        circleRow.Controls.Add(new Label { Text = "Radius (km):", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 6, 4, 0) });
        circleRow.Controls.Add(numRadiusKm);
        circleLayout.Controls.Add(circleRow);

        circleLayout.Controls.Add(lblCircleInfo);

        progressBarCoverage = new ProgressBar { Minimum = 0, Maximum = 1000, Dock = DockStyle.Fill };
        lblCoveragePercent = new Label { Text = "0.0%", AutoSize = false, Width = 70, TextAlign = ContentAlignment.MiddleRight };

        var coverageRow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };
        coverageRow.Controls.Add(new Label { Text = "Coverage:", AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(0, 6, 4, 0) });
        progressBarCoverage.Width = 200;
        coverageRow.Controls.Add(progressBarCoverage);
        coverageRow.Controls.Add(lblCoveragePercent);
        circleLayout.Controls.Add(coverageRow);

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
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(6) };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        btnAddPoi = new Button { Text = "New Point of Interest", AutoSize = true, Enabled = false };
        var addRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top };
        addRow.Controls.Add(btnAddPoi);
        layout.Controls.Add(addRow, 0, 0);

        lvPois = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false };
        colName = new ColumnHeader { Text = "Name", Width = 140 };
        colPlanet = new ColumnHeader { Text = "Planet", Width = 100 };
        colLat = new ColumnHeader { Text = "Latitude", Width = 80 };
        colLon = new ColumnHeader { Text = "Longitude", Width = 80 };
        colLocationNumber = new ColumnHeader { Text = "Location #", Width = 70 };
        lvPois.Columns.AddRange(new[] { colName, colPlanet, colLat, colLon, colLocationNumber });

        poiContextMenu = new ContextMenuStrip();
        renamePoiMenuItem = new ToolStripMenuItem("Rename");
        removePoiMenuItem = new ToolStripMenuItem("Remove");
        poiContextMenu.Items.Add(renamePoiMenuItem);
        poiContextMenu.Items.Add(removePoiMenuItem);
        lvPois.ContextMenuStrip = poiContextMenu;

        layout.Controls.Add(lvPois, 0, 1);

        var ioRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Top };
        btnExportCsv = new Button { Text = "Export to Clipboard", AutoSize = true };
        btnImportCsv = new Button { Text = "Import from Clipboard", AutoSize = true };
        ioRow.Controls.Add(btnExportCsv);
        ioRow.Controls.Add(btnImportCsv);
        layout.Controls.Add(ioRow, 0, 2);

        groupBoxPoi.Controls.Add(layout);
    }
}
