using SmartCampus.Client.GUI.Network;
using SmartCampus.Client.GUI.Pages;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Utilities;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.GUI;

public sealed class MainForm : Form
{
    private readonly ICampusDataService _dataService;
    private readonly UserSession _user;
    private readonly TabControl _tabs = new();
    private readonly MenuStrip _menu = new();
    private readonly ToolStripStatusLabel _userLabel = new();
    private readonly ToolStripStatusLabel _statusLabel = new();
    private readonly ToolStripStatusLabel _notificationLabel = new();
    private readonly ToolStripStatusLabel _clockLabel = new();
    private readonly System.Windows.Forms.Timer _clockTimer = new();
    private int _tickCount;
    private NetworkServerForm? _serverForm;

    public MainForm(ICampusDataService dataService, UserSession user)
    {
        _dataService = dataService;
        _user = user;

        Text = "Integrated Smart Campus System";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1200, 720);
        MinimumSize = new Size(1000, 620);
        BackColor = SystemColors.Control;
        Font = new Font("Segoe UI", 9f);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        Controls.Add(root);

        BuildMenu();
        root.Controls.Add(_menu, 0, 0);

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = FormHelper.HeaderColor,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));

        var titleLabel = new Label
        {
            Text = "Integrated Smart Campus System",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0),
            Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            ForeColor = Color.White
        };

        header.Controls.Add(titleLabel, 0, 0);
        root.Controls.Add(header, 0, 1);

        _tabs.Dock = DockStyle.Fill;
        _tabs.Padding = new Point(12, 4);
        root.Controls.Add(_tabs, 0, 2);

        AddPage(new StudentsPage(_dataService), "Students");
        AddPage(new RoomsPage(_dataService), "Rooms");
        AddPage(new CampusMapPage(_dataService), "Campus Map");
        AddPage(new AttendancePage(_dataService), "Attendance");
        AddPage(new ReportsPage(_dataService), "Reports");
        AddPage(new NotificationsPage(_dataService), "Notifications");
        _tabs.SelectedIndexChanged += async (_, _) => await LoadCurrentPageAsync();

        var statusStrip = new StatusStrip { SizingGrip = false, Dock = DockStyle.Fill };
        _userLabel.Text = $"Signed in: {_user.FullName} ({_user.Role})";
        _userLabel.BorderSides = ToolStripStatusLabelBorderSides.Right;
        _statusLabel.Text = "Ready";
        _statusLabel.Spring = true;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _clockLabel.BorderSides = ToolStripStatusLabelBorderSides.Left;
        _clockLabel.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
        _notificationLabel.BorderSides = ToolStripStatusLabelBorderSides.Left;
        _notificationLabel.Text = "Unread notifications: 0";
        statusStrip.Items.AddRange(new ToolStripItem[]
        {
            _userLabel,
            _statusLabel,
            _clockLabel,
            _notificationLabel
        });
        root.Controls.Add(statusStrip, 0, 3);

        _dataService.DataChanged += OnDataChanged;
        _dataService.NotificationPublished += OnNotificationPublished;

        _clockTimer.Interval = 1000;
        _clockTimer.Tick += ClockTimerOnTick;
        _clockTimer.Start();

        Shown += async (_, _) =>
        {
            await LoadCurrentPageAsync();
            await UpdateNotificationCountAsync();
        };
        FormClosed += (_, _) => _clockTimer.Stop();
    }

    private void BuildMenu()
    {
        _menu.Dock = DockStyle.Fill;
        MainMenuStrip = _menu;

        var fileMenu = new ToolStripMenuItem("&File");
        var refreshItem = new ToolStripMenuItem("&Refresh", null, async (_, _) => await LoadCurrentPageAsync());
        var exitItem = new ToolStripMenuItem("E&xit", null, (_, _) => Close());
        fileMenu.DropDownItems.Add(refreshItem);
        fileMenu.DropDownItems.Add(new ToolStripSeparator());
        fileMenu.DropDownItems.Add(exitItem);

        var viewMenu = new ToolStripMenuItem("&View");
        foreach (var title in new[] { "Students", "Rooms", "Campus Map", "Attendance", "Reports", "Notifications" })
        {
            var item = new ToolStripMenuItem(title);
            item.Click += (_, _) => SelectTab(title);
            viewMenu.DropDownItems.Add(item);
        }

        var networkMenu = new ToolStripMenuItem("&Network");
        var serverItem = new ToolStripMenuItem("Server Window", null, (_, _) => OpenServerWindow());
        var clientItem = new ToolStripMenuItem("New Client Window", null, (_, _) => OpenClientWindow());
        networkMenu.DropDownItems.Add(serverItem);
        networkMenu.DropDownItems.Add(clientItem);

        var helpMenu = new ToolStripMenuItem("&Help");
        var aboutItem = new ToolStripMenuItem("&About", null, (_, _) =>
            MessageBox.Show(
                this,
                "Integrated Smart Campus System\n\nWindows Forms, ADO.NET SQL Server, TCP networking and background processing.",
                "About",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information));
        helpMenu.DropDownItems.Add(aboutItem);

        _menu.Items.AddRange(new ToolStripItem[] { fileMenu, viewMenu, networkMenu, helpMenu });
    }

    private void OpenServerWindow()
    {
        if (_serverForm is { IsDisposed: false })
        {
            if (_serverForm.WindowState == FormWindowState.Minimized)
            {
                _serverForm.WindowState = FormWindowState.Normal;
            }

            _serverForm.Activate();
            return;
        }

        _serverForm = new NetworkServerForm(_dataService);
        _serverForm.FormClosed += (_, _) => _serverForm = null;
        _serverForm.Show(this);
    }

    private void OpenClientWindow()
    {
        var clientForm = new NetworkClientForm();
        clientForm.Show(this);
    }

    private void AddPage(CampusPage page, string title)
    {
        var tabPage = new TabPage(title)
        {
            BackColor = SystemColors.Control,
            Padding = new Padding(6),
            UseVisualStyleBackColor = true
        };
        page.Dock = DockStyle.Fill;
        tabPage.Controls.Add(page);
        _tabs.TabPages.Add(tabPage);
    }

    private void SelectTab(string title)
    {
        for (var index = 0; index < _tabs.TabPages.Count; index++)
        {
            if (string.Equals(_tabs.TabPages[index].Text, title, StringComparison.Ordinal))
            {
                _tabs.SelectedIndex = index;
                return;
            }
        }
    }

    private async Task LoadCurrentPageAsync()
    {
        if (_tabs.SelectedTab?.Controls.OfType<CampusPage>().FirstOrDefault() is not { } page)
        {
            return;
        }

        _statusLabel.Text = $"Viewing {_tabs.SelectedTab.Text}";
        await page.RefreshAsync();
    }

    private void ClockTimerOnTick(object? sender, EventArgs e)
    {
        _clockLabel.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
        _tickCount++;
        if (_tickCount % 5 == 0)
        {
            _ = UpdateNotificationCountAsync();
        }
    }

    private async Task UpdateNotificationCountAsync()
    {
        if (IsDisposed || _dataService.CurrentUser is null)
        {
            return;
        }

        try
        {
            var unreadCount = await _dataService.GetUnreadNotificationCountAsync();
            if (!IsDisposed)
            {
                _notificationLabel.Text = $"Unread notifications: {unreadCount}";
            }
        }
        catch (Exception ex)
        {
            ClientLog.Write($"STATUS: {ex.Message}");
        }
    }

    private void OnDataChanged(CampusDataChange change)
    {
        _statusLabel.Text = $"{change} updated at {DateTime.Now:HH:mm:ss}";

        if (change == CampusDataChange.Notifications)
        {
            _ = UpdateNotificationCountAsync();
        }

        if (_tabs.SelectedTab?.Controls.OfType<CampusPage>().FirstOrDefault() is { } page &&
            page.WatchedChanges.Contains(change))
        {
            _ = page.RefreshAsync();
        }
    }

    private void OnNotificationPublished(Notification notification)
    {
        _statusLabel.Text = $"New notification: {notification.Title}";
        _ = UpdateNotificationCountAsync();
        if (_tabs.SelectedTab?.Controls.OfType<NotificationsPage>().FirstOrDefault() is { } page)
        {
            _ = page.RefreshAsync();
        }
    }
}
