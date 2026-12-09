using SmartCampus.Client.GUI.Dialogs;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.GUI.Pages;

public sealed class NotificationsPage : CampusPage
{
    private readonly TextBox _searchBox = new();
    private readonly ComboBox _audienceBox = new();
    private readonly CheckBox _unreadBox = new();
    private readonly Button _newButton = new();
    private readonly Button _editButton = new();
    private readonly Button _deleteButton = new();
    private readonly Button _markReadButton = new();
    private readonly Button _markAllButton = new();
    private readonly Button _refreshButton = new();
    private readonly DataGridView _grid = new();
    private readonly Label _titleLabel = new();
    private readonly Label _metaLabel = new();
    private readonly TextBox _messageBox = new();
    private readonly Label _summaryLabel = new();
    private bool _suppressFilters;
    private bool _loaded;

    public NotificationsPage(ICampusDataService dataService) : base(dataService)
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
        _searchBox.Width = 220;
        _audienceBox.Width = 130;
        _audienceBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _audienceBox.Items.AddRange(new object[] { "All audiences", "Admin", "Staff" });
        _audienceBox.SelectedIndex = 0;
        _unreadBox.Text = "Unread only";
        _unreadBox.AutoSize = true;
        _unreadBox.Margin = new Padding(8, 6, 8, 0);

        var resetButton = new Button
        {
            Text = "Reset",
            Width = 70,
            Height = 25
        };
        resetButton.Click += (_, _) =>
        {
            _suppressFilters = true;
            _searchBox.Clear();
            _audienceBox.SelectedIndex = 0;
            _unreadBox.Checked = false;
            _suppressFilters = false;
            _ = RefreshAsync();
        };

        filters.Controls.Add(CreateFilterLabel("Search:"));
        filters.Controls.Add(_searchBox);
        filters.Controls.Add(CreateFilterLabel("Audience:"));
        filters.Controls.Add(_audienceBox);
        filters.Controls.Add(_unreadBox);
        filters.Controls.Add(resetButton);
        filterGroup.Controls.Add(filters);
        root.Controls.Add(filterGroup, 0, 0);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        _newButton.Text = "New Notification";
        _newButton.AutoSize = true;
        _newButton.AutoSizeMode = AutoSizeMode.GrowOnly;
        _newButton.MinimumSize = new Size(0, 28);
        _editButton.Text = "Edit";
        _editButton.Width = 80;
        _editButton.Height = 28;
        _deleteButton.Text = "Delete";
        _deleteButton.Width = 80;
        _deleteButton.Height = 28;
        _markReadButton.Text = "Mark Read";
        _markReadButton.Width = 90;
        _markReadButton.Height = 28;
        _markAllButton.Text = "Mark All Read";
        _markAllButton.AutoSize = true;
        _markAllButton.AutoSizeMode = AutoSizeMode.GrowOnly;
        _markAllButton.MinimumSize = new Size(0, 28);
        _refreshButton.Text = "Refresh";
        _refreshButton.Width = 80;
        _refreshButton.Height = 28;
        _newButton.Click += async (_, _) => await NewNotificationAsync();
        _editButton.Click += async (_, _) => await EditNotificationAsync();
        _deleteButton.Click += async (_, _) => await DeleteNotificationAsync();
        _markReadButton.Click += async (_, _) => await MarkReadAsync();
        _markAllButton.Click += async (_, _) => await MarkAllReadAsync();
        _refreshButton.Click += async (_, _) => await RefreshAsync();
        actions.Controls.Add(_newButton);
        actions.Controls.Add(_editButton);
        actions.Controls.Add(_deleteButton);
        actions.Controls.Add(_markReadButton);
        actions.Controls.Add(_markAllButton);
        actions.Controls.Add(_refreshButton);
        root.Controls.Add(actions, 0, 1);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));

        var listGroup = new GroupBox
        {
            Text = "Notifications",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        FormHelper.StyleGrid(_grid);
        _grid.Dock = DockStyle.Fill;
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Notification.Priority), "Priority", 60, 65, true));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Notification.Title), "Title", 170, 150));
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Notification.Audience), "Audience", 65, 70, true));
        var createdColumn = FormHelper.TextColumn(nameof(Notification.CreatedAt), "Created", 95, 100, true);
        createdColumn.DefaultCellStyle.Format = "dd/MM/yyyy HH:mm";
        _grid.Columns.Add(createdColumn);
        _grid.Columns.Add(FormHelper.TextColumn(nameof(Notification.IsRead), "Read", 45, 50, true));
        _grid.CellFormatting += GridOnCellFormatting;
        _grid.SelectionChanged += (_, _) => UpdateDetails();
        _grid.CellDoubleClick += async (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                await MarkReadAsync();
            }
        };
        listGroup.Controls.Add(_grid);
        content.Controls.Add(listGroup, 0, 0);

        var detailsGroup = new GroupBox
        {
            Text = "Details",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };
        var details = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        details.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        details.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _titleLabel.Dock = DockStyle.Fill;
        _titleLabel.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        _titleLabel.Text = "Select a notification";
        _metaLabel.Dock = DockStyle.Fill;
        _metaLabel.ForeColor = SystemColors.GrayText;
        _messageBox.Dock = DockStyle.Fill;
        _messageBox.Multiline = true;
        _messageBox.ReadOnly = true;
        _messageBox.ScrollBars = ScrollBars.Vertical;
        _messageBox.BackColor = Color.White;

        details.Controls.Add(_titleLabel, 0, 0);
        details.Controls.Add(_metaLabel, 0, 1);
        details.Controls.Add(_messageBox, 0, 2);
        detailsGroup.Controls.Add(details);
        content.Controls.Add(detailsGroup, 1, 0);
        root.Controls.Add(content, 0, 2);

        _summaryLabel.Dock = DockStyle.Fill;
        _summaryLabel.ForeColor = SystemColors.GrayText;
        root.Controls.Add(_summaryLabel, 0, 3);

        _searchBox.TextChanged += OnFilterChanged;
        _audienceBox.SelectedIndexChanged += OnFilterChanged;
        _unreadBox.CheckedChanged += OnFilterChanged;

        UpdateButtons();
    }

    public override IReadOnlyCollection<CampusDataChange> WatchedChanges => new[]
    {
        CampusDataChange.Notifications
    };

    protected override async Task LoadAsync()
    {
        _refreshButton.Enabled = false;
        try
        {
            var selectedId = (_grid.CurrentRow?.DataBoundItem as Notification)?.NotificationId;
            var audience = _audienceBox.SelectedIndex > 0 ? _audienceBox.SelectedItem?.ToString() : null;
            var notifications = await DataService.GetNotificationsAsync(new NotificationQuery
            {
                Search = string.IsNullOrWhiteSpace(_searchBox.Text) ? null : _searchBox.Text.Trim(),
                Audience = audience,
                UnreadOnly = _unreadBox.Checked,
                Take = 150
            });

            _grid.DataSource = notifications;
            _summaryLabel.Text =
                $"{notifications.Count} notifications. {notifications.Count(n => !n.IsRead)} unread.";
            _loaded = true;

            if (selectedId.HasValue)
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    if (row.DataBoundItem is Notification item && item.NotificationId == selectedId)
                    {
                        row.Selected = true;
                        _grid.CurrentCell = row.Cells[0];
                        break;
                    }
                }
            }

            if (_grid.Rows.Count > 0 && _grid.CurrentRow is null)
            {
                _grid.Rows[0].Selected = true;
                _grid.CurrentCell = _grid.Rows[0].Cells[0];
            }

            UpdateDetails();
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

    private void OnFilterChanged(object? sender, EventArgs e)
    {
        if (!_suppressFilters && _loaded)
        {
            _ = RefreshAsync();
        }
    }

    private void GridOnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].DataBoundItem is not Notification item)
        {
            return;
        }

        if (_grid.Columns[e.ColumnIndex].Name == nameof(Notification.IsRead))
        {
            e.Value = item.IsRead ? "Yes" : "No";
            e.FormattingApplied = true;
        }
    }

    private void UpdateDetails()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Notification item)
        {
            _titleLabel.Text = "Select a notification";
            _metaLabel.Text = string.Empty;
            _messageBox.Text = string.Empty;
            UpdateButtons();
            return;
        }

        _titleLabel.Text = item.Title;
        _metaLabel.Text =
            $"{item.Priority} priority, {item.Audience}, {item.CreatedAt:dd/MM/yyyy HH:mm}, {item.CreatedBy}";
        _messageBox.Text = item.Message;
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var item = _grid.CurrentRow?.DataBoundItem as Notification;
        var admin = DataService.CurrentUser?.Role == UserRole.Admin;
        _editButton.Enabled = item is not null && admin;
        _deleteButton.Enabled = item is not null && admin;
        _markReadButton.Enabled = item is { IsRead: false };
    }

    private async Task NewNotificationAsync()
    {
        using var dialog = new NotificationDialog(null);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result is null)
        {
            return;
        }

        try
        {
            await DataService.CreateNotificationAsync(dialog.Result);
            await RefreshAsync();
            _summaryLabel.Text = "Notification published.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task EditNotificationAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Notification item)
        {
            return;
        }

        using var dialog = new NotificationDialog(item);
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK || dialog.Result is null)
        {
            return;
        }

        try
        {
            await DataService.UpdateNotificationAsync(dialog.Result);
            await RefreshAsync();
            _summaryLabel.Text = "Notification updated.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task DeleteNotificationAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Notification item)
        {
            return;
        }

        if (!FormHelper.Confirm(FindForm(), $"Delete notification \"{item.Title}\"?"))
        {
            return;
        }

        try
        {
            await DataService.DeleteNotificationAsync(item.NotificationId);
            await RefreshAsync();
            _summaryLabel.Text = "Notification deleted.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task MarkReadAsync()
    {
        if (_grid.CurrentRow?.DataBoundItem is not Notification { IsRead: false } item)
        {
            return;
        }

        try
        {
            await DataService.MarkNotificationReadAsync(item.NotificationId);
            await RefreshAsync();
            _summaryLabel.Text = "Notification marked as read.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }

    private async Task MarkAllReadAsync()
    {
        try
        {
            await DataService.MarkAllNotificationsReadAsync();
            await RefreshAsync();
            _summaryLabel.Text = "All visible notifications marked as read.";
        }
        catch (Exception ex)
        {
            FormHelper.ShowError(FindForm(), ex.Message);
        }
    }
}

