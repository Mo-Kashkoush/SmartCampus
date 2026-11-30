using System.Data;
using SmartCampus.Client.Helpers;
using SmartCampus.Client.Services;

namespace SmartCampus.Client.Forms.Pages;

public sealed class ReportsPage : CampusPage
{
    private readonly DateTimePicker _fromPicker = new();
    private readonly DateTimePicker _toPicker = new();
    private readonly Button _refreshButton = new();
    private readonly DataGridView _roomGrid = new();
    private readonly DataGridView _attendanceGrid = new();
    private readonly BindingSource _roomSource = new();
    private readonly BindingSource _attendanceSource = new();
    private readonly Label _summaryLabel = new();
    private bool _loaded;

    public ReportsPage(ICampusDataService dataService) : base(dataService)
    {
        Padding = new Padding(6);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        Controls.Add(root);

        var filterGroup = new GroupBox
        {
            Text = "Report filters",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 6, 8, 6)
        };
        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };

        _fromPicker.Format = DateTimePickerFormat.Short;
        _fromPicker.Value = DateTime.Today.AddDays(-6);
        _fromPicker.MaxDate = DateTime.Today;
        _fromPicker.MinDate = DateTime.Today.AddYears(-5);
        _fromPicker.Width = 110;
        _fromPicker.Margin = new Padding(0, 6, 16, 0);

        _toPicker.Format = DateTimePickerFormat.Short;
        _toPicker.Value = DateTime.Today;
        _toPicker.MaxDate = DateTime.Today;
        _toPicker.MinDate = DateTime.Today.AddYears(-5);
        _toPicker.Width = 110;
        _toPicker.Margin = new Padding(0, 6, 16, 0);

        _refreshButton.Text = "Refresh Reports";
        _refreshButton.Width = 120;
        _refreshButton.Height = 27;
        _refreshButton.Margin = new Padding(0, 4, 0, 0);

        filters.Controls.Add(CreateFilterLabel("From:"));
        filters.Controls.Add(_fromPicker);
        filters.Controls.Add(CreateFilterLabel("To:"));
        filters.Controls.Add(_toPicker);
        filters.Controls.Add(_refreshButton);
        filterGroup.Controls.Add(filters);
        root.Controls.Add(filterGroup, 0, 0);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));

        var roomGroup = new GroupBox
        {
            Text = "Room utilization report",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        ConfigureReportGrid(_roomGrid);
        _roomGrid.DataSource = _roomSource;
        roomGroup.Controls.Add(_roomGrid);
        content.Controls.Add(roomGroup, 0, 0);

        var attendanceGroup = new GroupBox
        {
            Text = "Department attendance report",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        ConfigureReportGrid(_attendanceGrid);
        _attendanceGrid.DataSource = _attendanceSource;
        attendanceGroup.Controls.Add(_attendanceGrid);
        content.Controls.Add(attendanceGroup, 1, 0);
        root.Controls.Add(content, 0, 1);

        _summaryLabel.Dock = DockStyle.Fill;
        _summaryLabel.ForeColor = SystemColors.GrayText;
        root.Controls.Add(_summaryLabel, 0, 2);

        _fromPicker.ValueChanged += OnFilterChanged;
        _toPicker.ValueChanged += OnFilterChanged;
        _refreshButton.Click += async (_, _) => await RefreshAsync();
    }

    public override IReadOnlyCollection<CampusDataChange> WatchedChanges => new[]
    {
        CampusDataChange.Rooms,
        CampusDataChange.Students,
        CampusDataChange.Attendance
    };

    protected override async Task LoadAsync()
    {
        _refreshButton.Enabled = false;
        try
        {
            if (_fromPicker.Value.Date > _toPicker.Value.Date)
            {
                _summaryLabel.Text = "The From date must be before the To date.";
                return;
            }

            var reports = await DataService.GetReportsAsync(
                _fromPicker.Value.Date,
                _toPicker.Value.Date);
            var roomReport = reports.Tables["RoomUtilization"];
            var attendanceReport = reports.Tables["DepartmentAttendance"];
            if (roomReport is null || attendanceReport is null)
            {
                throw new InvalidOperationException("The report tables were not returned by the database.");
            }

            _roomSource.DataSource = roomReport;
            _attendanceSource.DataSource = attendanceReport;

            var totalRecords = attendanceReport.Rows
                .Cast<DataRow>()
                .Sum(row => Convert.ToInt32(row["Records"]));

            _summaryLabel.Text =
                $"{roomReport.Rows.Count} rooms. {attendanceReport.Rows.Count} departments. " +
                $"{totalRecords} attendance records in the selected period.";
            _loaded = true;
        }
        finally
        {
            _refreshButton.Enabled = true;
        }
    }

    private static Label CreateFilterLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 9, 4, 0)
        };
    }

    private static void ConfigureReportGrid(DataGridView grid)
    {
        FormHelper.StyleGrid(grid);
        grid.AutoGenerateColumns = true;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    }

    private void OnFilterChanged(object? sender, EventArgs e)
    {
        if (_loaded)
        {
            _ = RefreshAsync();
        }
    }
}
