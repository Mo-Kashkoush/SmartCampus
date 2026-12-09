using System.Data;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Services;
using SmartCampus.Client.Utilities;

namespace SmartCampus.Client.GUI.Pages;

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
    private readonly Button _exportButton = new();
    private readonly Button _cancelButton = new();
    private readonly ProgressBar _exportProgress = new();
    private readonly Label _exportStatusLabel = new();
    private readonly object _exportLock = new();
    private CancellationTokenSource? _exportCancellation;
    private bool _exportRunning;
    private bool _loaded;

    public ReportsPage(ICampusDataService dataService) : base(dataService)
    {
        Padding = new Padding(6);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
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
        _fromPicker.Value = DateTime.Today.AddYears(-1);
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
            ColumnCount = 1,
            RowCount = 2
        };
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 45));

        var roomGroup = new GroupBox
        {
            Text = "Room utilization report",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        ConfigureReportGrid(_roomGrid);
        _roomGrid.DataSource = _roomSource;
        _roomGrid.DataBindingComplete += (_, _) => ApplyColumnWeights(
            _roomGrid,
            ("Room", 70),
            ("Building", 170),
            ("Type", 90),
            ("Status", 85),
            ("Capacity", 70),
            ("Used", 60),
            ("Use %", 60));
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
        _attendanceGrid.DataBindingComplete += (_, _) => ApplyColumnWeights(
            _attendanceGrid,
            ("Department", 160),
            ("Records", 75),
            ("Present", 70),
            ("Absent", 65),
            ("Late", 55),
            ("Excused", 70),
            ("Att. %", 65));
        attendanceGroup.Controls.Add(_attendanceGrid);
        content.Controls.Add(attendanceGroup, 0, 1);
        root.Controls.Add(content, 0, 1);

        var exportGroup = new GroupBox
        {
            Text = "Background export",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 5, 8, 5)
        };
        var exportControls = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };
        _exportButton.Text = "Export Data (CSV)";
        _exportButton.Width = 130;
        _exportButton.Height = 27;
        _exportButton.Margin = new Padding(0, 2, 8, 0);
        _cancelButton.Text = "Cancel Export";
        _cancelButton.Width = 110;
        _cancelButton.Height = 27;
        _cancelButton.Enabled = false;
        _cancelButton.Margin = new Padding(0, 2, 12, 0);
        _exportProgress.Width = 260;
        _exportProgress.Height = 18;
        _exportProgress.Minimum = 0;
        _exportProgress.Maximum = 100;
        _exportProgress.Style = ProgressBarStyle.Continuous;
        _exportProgress.Margin = new Padding(0, 6, 12, 0);
        _exportStatusLabel.AutoSize = true;
        _exportStatusLabel.ForeColor = SystemColors.GrayText;
        _exportStatusLabel.Margin = new Padding(0, 9, 0, 0);
        _exportStatusLabel.Text = "Ready.";

        exportControls.Controls.Add(_exportButton);
        exportControls.Controls.Add(_cancelButton);
        exportControls.Controls.Add(_exportProgress);
        exportControls.Controls.Add(_exportStatusLabel);
        exportGroup.Controls.Add(exportControls);
        root.Controls.Add(exportGroup, 0, 2);

        _summaryLabel.Dock = DockStyle.Fill;
        _summaryLabel.ForeColor = SystemColors.GrayText;
        root.Controls.Add(_summaryLabel, 0, 3);

        _fromPicker.ValueChanged += OnFilterChanged;
        _toPicker.ValueChanged += OnFilterChanged;
        _refreshButton.Click += async (_, _) => await RefreshAsync();
        _exportButton.Click += async (_, _) => await StartExportAsync();
        _cancelButton.Click += (_, _) => _exportCancellation?.Cancel();
        Disposed += (_, _) => _exportCancellation?.Cancel();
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

    private async Task StartExportAsync()
    {
        if (_fromPicker.Value.Date > _toPicker.Value.Date)
        {
            FormHelper.ShowError(FindForm(), "The From date must be before the To date.");
            return;
        }

        lock (_exportLock)
        {
            if (_exportRunning)
            {
                return;
            }

            _exportRunning = true;
        }

        var cancellation = new CancellationTokenSource();
        _exportCancellation = cancellation;
        var from = _fromPicker.Value.Date;
        var to = _toPicker.Value.Date;
        var progress = new Progress<ReportExportProgress>(UpdateExportProgress);
        SetExportRunning(true);

        try
        {
            var result = await Task.Run(() =>
                ReportExportService.ExportAsync(DataService, from, to, progress, cancellation.Token));

            if (!IsDisposed)
            {
                _exportProgress.Value = 100;
                _exportStatusLabel.Text =
                    $"Completed: {result.ProcessedRows} rows written to {result.FolderPath}";
                _summaryLabel.Text = "Export completed.";
            }
        }
        catch (OperationCanceledException)
        {
            if (!IsDisposed)
            {
                _exportProgress.Value = 0;
                _exportStatusLabel.Text = "Export cancelled.";
                _summaryLabel.Text = "Export cancelled.";
            }
        }
        catch (Exception ex)
        {
            ClientLog.Write($"EXPORT: {ex}");
            if (!IsDisposed)
            {
                _exportProgress.Value = 0;
                _exportStatusLabel.Text = "Export failed.";
                _summaryLabel.Text = "Export failed.";
                FormHelper.ShowError(FindForm(), ex.Message);
            }
        }
        finally
        {
            if (ReferenceEquals(_exportCancellation, cancellation))
            {
                _exportCancellation = null;
            }

            cancellation.Dispose();
            lock (_exportLock)
            {
                _exportRunning = false;
            }

            if (!IsDisposed)
            {
                SetExportRunning(false);
            }
        }
    }

    private void UpdateExportProgress(ReportExportProgress progress)
    {
        if (IsDisposed)
        {
            return;
        }

        _exportProgress.Value = Math.Clamp(progress.Percent, 0, 100);
        _exportStatusLabel.Text = progress.Message;
    }

    private void SetExportRunning(bool running)
    {
        _exportButton.Enabled = !running;
        _cancelButton.Enabled = running;
        _refreshButton.Enabled = !running;
        _fromPicker.Enabled = !running;
        _toPicker.Enabled = !running;

        if (running)
        {
            _exportProgress.Value = 0;
            _exportStatusLabel.Text = "Starting export...";
        }
    }

    private static void ConfigureReportGrid(DataGridView grid)
    {
        FormHelper.StyleGrid(grid);
        grid.Dock = DockStyle.Fill;
        grid.AutoGenerateColumns = true;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.DefaultCellStyle.Font = new Font("Segoe UI", 8f);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
        grid.RowTemplate.Height = 26;
    }

    private static void ApplyColumnWeights(
        DataGridView grid,
        params (string Name, int Weight)[] weights)
    {
        foreach (var (name, weight) in weights)
        {
            if (grid.Columns[name] is { } column)
            {
                column.FillWeight = weight;
            }
        }
    }

    private void OnFilterChanged(object? sender, EventArgs e)
    {
        if (_loaded)
        {
            _ = RefreshAsync();
        }
    }
}
