using SmartCampus.Client.GUI.Dialogs;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.GUI.Pages;

public sealed class RoomsPage : CampusPage
{
    private readonly TextBox _searchBox = new();
    private readonly ComboBox _statusBox = new();
    private readonly Button _addButton = new();
    private readonly Button _editButton = new();
    private readonly Button _deleteButton = new();
    private readonly Button _refreshButton = new();
    private readonly DataGridView _grid = new();
    private readonly Label _summaryLabel = new();
    private List<Room> _rooms = new();

    public RoomsPage(ICampusDataService dataService) : base(dataService)
    {
        Padding = new Padding(6);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        Controls.Add(root);

        var filterGroup = new GroupBox
        {
            Text = "Filters",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 6, 8, 6)
        };
        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };
        _searchBox.Width = 240;
        _statusBox.Width = 120;
        _statusBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _statusBox.Items.AddRange(new object[] { "All rooms", "Active", "Inactive" });
        _statusBox.SelectedIndex = 0;

        var resetButton = new Button
        {
            Text = "Reset",
            Width = 70,
            Height = 25
        };
        resetButton.Click += (_, _) =>
        {
            _searchBox.Clear();
            _statusBox.SelectedIndex = 0;
        };
        filters.Controls.Add(CreateFilterLabel("Search:"));
        filters.Controls.Add(_searchBox);
        filters.Controls.Add(CreateFilterLabel("Status:"));
        filters.Controls.Add(_statusBox);
        filters.Controls.Add(resetButton);
        filterGroup.Controls.Add(filters);
        root.Controls.Add(filterGroup, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        _addButton.Text = "Add Room";
        _addButton.Width = 100;
        _addButton.Height = 28;
        _editButton.Text = "Edit";
        _editButton.Width = 80;
        _editButton.Height = 28;
        _deleteButton.Text = "Delete";
        _deleteButton.Width = 80;
        _deleteButton.Height = 28;
        _refreshButton.Text = "Refresh";
        _refreshButton.Width = 80;
        _refreshButton.Height = 28;
        _addButton.Click += async (_, _) => await AddRoomAsync();
        _editButton.Click += async (_, _) => await EditRoomAsync();
        _deleteButton.Click += async (_, _) => await DeleteRoomAsync();
        _refreshButton.Click += async (_, _) => await RefreshAsync();
        actions.Controls.Add(_addButton);
        actions.Controls.Add(_editButton);
        actions.Controls.Add(_deleteButton);
        actions.Controls.Add(_refreshButton);
        root.Controls.Add(actions, 0, 1);

        var gridGroup = new GroupBox
        {
            Text = "Room list",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        FormHelper.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.RoomNumber), "Room", 70, 75, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.Building), "Building", 110, 110));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.RoomType), "Type", 90, 90));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.Status), "Status", 70, 75, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.Capacity), "Capacity", 60, 65, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.Occupied), "Occupied", 60, 65, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.Utilization), "Use", 55, 60, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Room.IsActive), "Active", 55, 60, true));
        _grid.CellFormatting += GridOnCellFormatting;
        _grid.SelectionChanged += (_, _) => UpdateButtons();
        _grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                await EditRoomAsync();
            }
        };
        gridGroup.Controls.Add(_grid);
        root.Controls.Add(gridGroup, 0, 2);

        _summaryLabel.Dock = DockStyle.Fill;
        _summaryLabel.ForeColor = SystemColors.GrayText;
        root.Controls.Add(_summaryLabel, 0, 3);

        _searchBox.TextChanged += (_, _) => ApplyFilter();
        _statusBox.SelectedIndexChanged += (_, _) => ApplyFilter();
        UpdateButtons();
    }

    public override IReadOnlyCollection<CampusDataChange> WatchedChanges => new[]
    {
        CampusDataChange.Rooms,
        CampusDataChange.Students
    };

    protected override async Task LoadAsync()
    {
        _refreshButton.Enabled = false;
        try
        {
            var selectedId = (_grid.CurrentRow?.DataBoundItem as Room)?.RoomId;
            _rooms = await DataService.GetRoomsAsync(includeInactive: true);
            ApplyFilter(selectedId);
        }
        finally
        {
            _refreshButton.Enabled = true;
            UpdateButtons();
        }
    }

    private static Label CreateFilterLabel(string text)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Margin = new Padding(0, 6, 4, 0)
        };
    }

    private void ApplyFilter(int? selectedId = null)
    {
        selectedId ??= (_grid.CurrentRow?.DataBoundItem as Room)?.RoomId;
        IEnumerable<Room> rooms = _rooms;

        if (!string.IsNullOrWhiteSpace(_searchBox.Text))
        {
            var search = _searchBox.Text.Trim();
            rooms = rooms.Where(room =>
                room.RoomNumber.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                room.Building.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                room.RoomType.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        rooms = _statusBox.SelectedIndex switch
        {
            1 => rooms.Where(room => room.IsActive),
            2 => rooms.Where(room => !room.IsActive),
            _ => rooms
        };

        var list = rooms.OrderBy(room => room.Building).ThenBy(room => room.RoomNumber).ToList();
        _grid.DataSource = list;
        _summaryLabel.Text =
            $"{list.Count} rooms shown. {list.Sum(room => room.Occupied)} of {list.Sum(room => room.Capacity)} seats occupied.";

        if (selectedId.HasValue)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.DataBoundItem is Room room && room.RoomId == selectedId)
                {
                    row.Selected = true;
                    _grid.CurrentCell = row.Cells[0];
                    break;
                }
            }
        }

        UpdateButtons();
    }

    private void GridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].DataBoundItem is not Room room)
        {
            return;
        }

        var column = _grid.Columns[e.ColumnIndex].Name;
        if (column == nameof(Room.Utilization))
        {
            e.Value = $"{room.Utilization:0.#}%";
            e.FormattingApplied = true;
        }
        else if (column == nameof(Room.IsActive))
        {
            e.Value = room.IsActive ? "Yes" : "No";
            e.FormattingApplied = true;
        }
    }

    private void UpdateButtons()
    {
        var selected = _grid.CurrentRow?.DataBoundItem is Room;
        _editButton.Enabled = selected;
        _deleteButton.Enabled = selected && DataService.CurrentUser?.Role == UserRole.Admin;
    }

    private async Task AddRoomAsync()
    {
        using var dialog = new RoomDialog(null);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result is null)
        {
            return;
        }

        try
        {
            await DataService.CreateRoomAsync(dialog.Result);
            await RefreshAsync();
            _summaryLabel.Text = "Room added.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task EditRoomAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Room room)
        {
            return;
        }

        using var dialog = new RoomDialog(room);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result is null)
        {
            return;
        }

        try
        {
            await DataService.UpdateRoomAsync(dialog.Result);
            await RefreshAsync();
            _summaryLabel.Text = "Room updated.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task DeleteRoomAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Room room)
        {
            return;
        }

        if (!FormHelper.Confirm(
                FindForm(),
                $"Delete room {room.RoomNumber}? Assigned students and attendance records will be unassigned."))
        {
            return;
        }

        try
        {
            await DataService.DeleteRoomAsync(room.RoomId);
            await RefreshAsync();
            _summaryLabel.Text = "Room deleted.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }
}

