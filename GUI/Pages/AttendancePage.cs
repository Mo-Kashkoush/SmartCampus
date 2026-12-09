using SmartCampus.Client.GUI.Dialogs;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.GUI.Pages;

public sealed class AttendancePage : CampusPage
{
    private readonly DateTimePicker _fromPicker = new();
    private readonly DateTimePicker _toPicker = new();
    private readonly ComboBox _roomBox = new();
    private readonly ComboBox _statusBox = new();
    private readonly TextBox _searchBox = new();
    private readonly Button _addButton = new();
    private readonly Button _editButton = new();
    private readonly Button _deleteButton = new();
    private readonly Button _refreshButton = new();
    private readonly DataGridView _grid = new();
    private readonly Label _summaryLabel = new();
    private LookupData? _lookups;
    private bool _suppressFilters;
    private bool _loaded;

    public AttendancePage(ICampusDataService dataService) : base(dataService)
    {
        Padding = new Padding(6);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        Controls.Add(root);

        var filterGroup = new GroupBox
        {
            Text = "Filters",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 5, 8, 5)
        };
        var filters = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 2
        };
        filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        filters.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        filters.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 75));

        _fromPicker.Format = DateTimePickerFormat.Short;
        _fromPicker.Value = DateTime.Today.AddDays(-6);
        _fromPicker.MaxDate = DateTime.Today;
        _fromPicker.MinDate = DateTime.Today.AddYears(-5);
        _fromPicker.Dock = DockStyle.Fill;

        _toPicker.Format = DateTimePickerFormat.Short;
        _toPicker.Value = DateTime.Today;
        _toPicker.MaxDate = DateTime.Today;
        _toPicker.MinDate = DateTime.Today.AddYears(-5);
        _toPicker.Dock = DockStyle.Fill;

        _roomBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _roomBox.Dock = DockStyle.Fill;
        _statusBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _statusBox.Dock = DockStyle.Fill;
        _statusBox.Items.Add("All statuses");
        foreach (var status in Enum.GetValues<AttendanceStatus>())
        {
            _statusBox.Items.Add(status);
        }

        _statusBox.SelectedIndex = 0;
        _searchBox.Dock = DockStyle.Fill;

        var resetButton = new Button
        {
            Text = "Reset",
            Dock = DockStyle.Fill
        };
        resetButton.Click += async (_, _) =>
        {
            _suppressFilters = true;
            _fromPicker.Value = DateTime.Today.AddDays(-6);
            _toPicker.Value = DateTime.Today;
            _statusBox.SelectedIndex = 0;
            _searchBox.Clear();
            if (_roomBox.Items.Count > 0)
            {
                _roomBox.SelectedIndex = 0;
            }

            _suppressFilters = false;
            await RefreshAsync();
        };

        filters.Controls.Add(CreateFilterLabel("From"), 0, 0);
        filters.Controls.Add(CreateFilterLabel("To"), 1, 0);
        filters.Controls.Add(CreateFilterLabel("Room"), 2, 0);
        filters.Controls.Add(CreateFilterLabel("Status"), 3, 0);
        filters.Controls.Add(CreateFilterLabel("Student search"), 4, 0);
        filters.Controls.Add(_fromPicker, 0, 1);
        filters.Controls.Add(_toPicker, 1, 1);
        filters.Controls.Add(_roomBox, 2, 1);
        filters.Controls.Add(_statusBox, 3, 1);
        filters.Controls.Add(_searchBox, 4, 1);
        filters.Controls.Add(resetButton, 5, 1);
        filterGroup.Controls.Add(filters);
        root.Controls.Add(filterGroup, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        _addButton.Text = "Add Attendance";
        _addButton.AutoSize = true;
        _addButton.AutoSizeMode = AutoSizeMode.GrowOnly;
        _addButton.MinimumSize = new Size(0, 28);
        _editButton.Text = "Edit";
        _editButton.Width = 80;
        _editButton.Height = 28;
        _deleteButton.Text = "Delete";
        _deleteButton.Width = 80;
        _deleteButton.Height = 28;
        _refreshButton.Text = "Refresh";
        _refreshButton.Width = 80;
        _refreshButton.Height = 28;
        _addButton.Click += async (_, _) => await AddAttendanceAsync();
        _editButton.Click += async (_, _) => await EditAttendanceAsync();
        _deleteButton.Click += async (_, _) => await DeleteAttendanceAsync();
        _refreshButton.Click += async (_, _) => await RefreshAsync();
        actions.Controls.Add(_addButton);
        actions.Controls.Add(_editButton);
        actions.Controls.Add(_deleteButton);
        actions.Controls.Add(_refreshButton);
        root.Controls.Add(actions, 0, 1);

        var gridGroup = new GroupBox
        {
            Text = "Attendance records",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        FormHelper.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        var dateColumn = FormHelper.TextColumn(nameof(AttendanceRecord.AttendanceDate), "Date", 70, 80, true);
        dateColumn.DefaultCellStyle.Format = "dd/MM/yyyy";
        _grid.Columns.Add(dateColumn);
        _grid.Columns.Add(FormHelper.TextColumn(nameof(AttendanceRecord.StudentName), "Student", 120, 120));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(AttendanceRecord.StudentNumber), "Student No.", 70, 80));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(AttendanceRecord.RoomNumber), "Room", 55, 60, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(AttendanceRecord.Status), "Status", 60, 65, true));
        var checkInColumn = FormHelper.TextColumn(nameof(AttendanceRecord.CheckInTime), "Check-in", 60, 65, true);
        checkInColumn.DefaultCellStyle.Format = "HH:mm";
        _grid.Columns.Add(checkInColumn);
        _grid.Columns.Add(FormHelper.TextColumn(nameof(AttendanceRecord.Notes), "Notes", 130, 120));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(AttendanceRecord.RecordedBy), "Recorded by", 90, 90));
        _grid.CellFormatting += GridOnCellFormatting;
        _grid.SelectionChanged += (_, _) => UpdateButtons();
        _grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                await EditAttendanceAsync();
            }
        };
        gridGroup.Controls.Add(_grid);
        root.Controls.Add(gridGroup, 0, 2);

        _summaryLabel.Dock = DockStyle.Fill;
        _summaryLabel.ForeColor = SystemColors.GrayText;
        root.Controls.Add(_summaryLabel, 0, 3);

        _fromPicker.ValueChanged += OnFilterChanged;
        _toPicker.ValueChanged += OnFilterChanged;
        _roomBox.SelectedIndexChanged += OnFilterChanged;
        _statusBox.SelectedIndexChanged += OnFilterChanged;
        _searchBox.TextChanged += OnFilterChanged;

        UpdateButtons();
    }

    public override IReadOnlyCollection<CampusDataChange> WatchedChanges => new[]
    {
        CampusDataChange.Attendance,
        CampusDataChange.Students,
        CampusDataChange.Rooms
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

            var selectedId = (_grid.CurrentRow?.DataBoundItem as AttendanceRecord)?.AttendanceId;
            await LoadLookupsAsync();

            var records = await DataService.GetAttendanceAsync(new AttendanceQuery
            {
                From = _fromPicker.Value.Date,
                To = _toPicker.Value.Date,
                RoomId = _roomBox.SelectedItem is Room { RoomId: > 0 } room ? room.RoomId : null,
                Status = _statusBox.SelectedItem is AttendanceStatus status ? status : null,
                Search = string.IsNullOrWhiteSpace(_searchBox.Text) ? null : _searchBox.Text.Trim(),
                Take = 1000
            });

            _grid.DataSource = records;
            _summaryLabel.Text =
                $"{records.Count} records. Present: {records.Count(r => r.Status == AttendanceStatus.Present)}, " +
                $"Absent: {records.Count(r => r.Status == AttendanceStatus.Absent)}, " +
                $"Late: {records.Count(r => r.Status == AttendanceStatus.Late)}.";
            _loaded = true;
            SelectRecord(selectedId);
        }
        finally
        {
            _refreshButton.Enabled = true;
            UpdateButtons();
        }
    }

    private async Task LoadLookupsAsync()
    {
        var roomId = (_roomBox.SelectedItem as Room)?.RoomId;
        _lookups = await DataService.GetLookupsAsync();

        _suppressFilters = true;
        try
        {
            _roomBox.Items.Clear();
            _roomBox.Items.Add(new Room { RoomId = 0, RoomNumber = "All rooms" });
            foreach (var room in _lookups.Rooms)
            {
                _roomBox.Items.Add(room);
            }

            _roomBox.DisplayMember = nameof(Room.DisplayName);
            _roomBox.SelectedIndex = 0;

            if (roomId is > 0)
            {
                for (var index = 0; index < _roomBox.Items.Count; index++)
                {
                    if (_roomBox.Items[index] is Room candidate && candidate.RoomId == roomId)
                    {
                        _roomBox.SelectedIndex = index;
                        break;
                    }
                }
            }
        }
        finally
        {
            _suppressFilters = false;
        }
    }

    private static Label CreateFilterLabel(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft
        };
    }

    private void OnFilterChanged(object? sender, EventArgs e)
    {
        if (!_suppressFilters && _loaded)
        {
            _ = RefreshAsync();
        }
    }

    private void GridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0)
        {
            return;
        }

        var column = _grid.Columns[e.ColumnIndex].Name;
        if (column == nameof(AttendanceRecord.RoomNumber) && (e.Value is null || e.Value == DBNull.Value))
        {
            e.Value = "-";
            e.FormattingApplied = true;
        }
        else if (column == nameof(AttendanceRecord.Notes) && string.IsNullOrWhiteSpace(e.Value?.ToString()))
        {
            e.Value = "-";
            e.FormattingApplied = true;
        }
    }

    private void SelectRecord(int? attendanceId)
    {
        if (attendanceId is null)
        {
            UpdateButtons();
            return;
        }

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is AttendanceRecord record && record.AttendanceId == attendanceId)
            {
                row.Selected = true;
                _grid.CurrentCell = row.Cells[0];
                break;
            }
        }

        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var selected = _grid.CurrentRow?.DataBoundItem is AttendanceRecord;
        _editButton.Enabled = selected;
        _deleteButton.Enabled = selected;
    }

    private async Task AddAttendanceAsync()
    {
        _lookups ??= await DataService.GetLookupsAsync();
        using var dialog = new AttendanceDialog(null, _lookups);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result is null)
        {
            return;
        }

        try
        {
            await DataService.CreateAttendanceAsync(dialog.Result);
            await RefreshAsync();
            _summaryLabel.Text = "Attendance record added.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task EditAttendanceAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not AttendanceRecord record)
        {
            return;
        }

        _lookups ??= await DataService.GetLookupsAsync();
        using var dialog = new AttendanceDialog(record, _lookups);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result is null)
        {
            return;
        }

        try
        {
            await DataService.UpdateAttendanceAsync(dialog.Result);
            await RefreshAsync();
            _summaryLabel.Text = "Attendance record updated.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task DeleteAttendanceAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not AttendanceRecord record)
        {
            return;
        }

        if (!FormHelper.Confirm(
                FindForm(),
                $"Delete the {record.Status} record for {record.StudentName} on {record.AttendanceDate:dd/MM/yyyy}?"))
        {
            return;
        }

        try
        {
            await DataService.DeleteAttendanceAsync(record.AttendanceId);
            await RefreshAsync();
            _summaryLabel.Text = "Attendance record deleted.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }
}

