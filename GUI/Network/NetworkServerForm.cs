using System.Net.Sockets;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.Networking;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Threading;
using SmartCampus.Client.Utilities;
using SmartCampus.Client.Models;

namespace SmartCampus.Client.GUI.Network;

public sealed class NetworkServerForm : Form
{
    private readonly ICampusDataService _dataService;
    private readonly NumericUpDown _portBox = new();
    private readonly Button _startButton = new();
    private readonly Button _stopButton = new();
    private readonly Label _statusLabel = new();
    private readonly ListBox _clientList = new();
    private readonly TextBox _logBox = new();
    private readonly TextBox _broadcastBox = new();
    private readonly Button _broadcastButton = new();
    private readonly BackgroundActivityLogger _activityLog = new("network-server");
    private CampusTcpServer? _server;
    private bool _closing;

    public NetworkServerForm(ICampusDataService dataService)
    {
        _dataService = dataService;

        Text = "Smart Campus TCP Server";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 620);
        MinimumSize = new Size(760, 520);
        Font = new Font("Segoe UI", 9f);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        Controls.Add(root);

        var settingsGroup = new GroupBox
        {
            Text = "Server settings",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 5, 8, 5)
        };
        var settings = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };
        _portBox.Minimum = 1024;
        _portBox.Maximum = 65535;
        _portBox.Value = 5000;
        _portBox.Width = 90;
        _portBox.Margin = new Padding(0, 6, 12, 0);
        _startButton.Text = "Start Server";
        _startButton.Width = 100;
        _startButton.Height = 27;
        _startButton.Margin = new Padding(0, 4, 6, 0);
        _stopButton.Text = "Stop Server";
        _stopButton.Width = 100;
        _stopButton.Height = 27;
        _stopButton.Enabled = false;
        _stopButton.Margin = new Padding(0, 4, 12, 0);
        _statusLabel.AutoSize = true;
        _statusLabel.ForeColor = SystemColors.GrayText;
        _statusLabel.Text = "Stopped";
        _statusLabel.Margin = new Padding(0, 9, 0, 0);

        settings.Controls.Add(new Label { Text = "Port:", AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
        settings.Controls.Add(_portBox);
        settings.Controls.Add(_startButton);
        settings.Controls.Add(_stopButton);
        settings.Controls.Add(_statusLabel);
        settingsGroup.Controls.Add(settings);
        root.Controls.Add(settingsGroup, 0, 0);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));

        var clientsGroup = new GroupBox
        {
            Text = "Connected clients",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        _clientList.Dock = DockStyle.Fill;
        _clientList.IntegralHeight = false;
        clientsGroup.Controls.Add(_clientList);
        content.Controls.Add(clientsGroup, 0, 0);

        var logGroup = new GroupBox
        {
            Text = "Server activity log",
            Dock = DockStyle.Fill,
            Padding = new Padding(8)
        };
        _logBox.Dock = DockStyle.Fill;
        _logBox.Multiline = true;
        _logBox.ReadOnly = true;
        _logBox.ScrollBars = ScrollBars.Both;
        _logBox.WordWrap = false;
        _logBox.BackColor = Color.White;
        _logBox.Font = new Font("Consolas", 9f);
        logGroup.Controls.Add(_logBox);
        content.Controls.Add(logGroup, 1, 0);
        root.Controls.Add(content, 0, 1);

        var broadcastGroup = new GroupBox
        {
            Text = "Broadcast to connected clients",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 5, 8, 5)
        };
        var broadcast = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };
        _broadcastBox.Width = 560;
        _broadcastBox.Margin = new Padding(0, 4, 8, 0);
        _broadcastButton.Text = "Broadcast";
        _broadcastButton.Width = 100;
        _broadcastButton.Height = 27;
        _broadcastButton.Enabled = false;
        _broadcastButton.Margin = new Padding(0, 2, 0, 0);
        broadcast.Controls.Add(_broadcastBox);
        broadcast.Controls.Add(_broadcastButton);
        broadcastGroup.Controls.Add(broadcast);
        root.Controls.Add(broadcastGroup, 0, 2);

        _startButton.Click += async (_, _) => await StartServerAsync();
        _stopButton.Click += async (_, _) => await StopServerAsync();
        _broadcastButton.Click += async (_, _) => await BroadcastAsync();
        FormClosing += NetworkServerForm_FormClosing;
    }

    private void NetworkServerForm_FormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        e.Cancel = true;
        _ = CloseAfterShutdownAsync();
    }

    private async Task CloseAfterShutdownAsync()
    {
        try
        {
            if (_server is not null)
            {
                await StopServerAsync();
            }
        }
        catch (Exception ex)
        {
            ClientLog.Write($"SERVER UI CLOSE: {ex}");
        }
        finally
        {
            await _activityLog.StopAsync();
            Close();
        }
    }

    private async Task StartServerAsync()
    {
        if (_server is { IsRunning: true })
        {
            return;
        }

        var port = (int)_portBox.Value;
        var server = new CampusTcpServer(HandleRequestAsync);
        server.Log += ServerOnLog;
        server.ClientsChanged += ServerOnClientsChanged;
        _startButton.Enabled = false;
        _stopButton.Enabled = false;
        _portBox.Enabled = false;
        _statusLabel.Text = $"Starting on port {port}...";

        try
        {
            await server.StartAsync(port);
            if (IsDisposed || _closing)
            {
                server.Log -= ServerOnLog;
                server.ClientsChanged -= ServerOnClientsChanged;
                await server.StopAsync();
                await server.DisposeAsync();
                return;
            }

            _server = server;
            _stopButton.Enabled = true;
            _broadcastButton.Enabled = true;
            _statusLabel.Text = $"Listening on port {port}";
            AppendLog($"Server started on port {port}.");
        }
        catch (SocketException ex)
        {
            server.Log -= ServerOnLog;
            server.ClientsChanged -= ServerOnClientsChanged;
            _statusLabel.Text = "Start failed";
            AppendLog($"Could not start server: {ex.Message}");
            FormHelper.ShowError(this, $"Could not start the server on port {port}.\n\n{ex.Message}");
            _startButton.Enabled = true;
            _portBox.Enabled = true;
        }
        catch (Exception ex)
        {
            server.Log -= ServerOnLog;
            server.ClientsChanged -= ServerOnClientsChanged;
            _statusLabel.Text = "Start failed";
            AppendLog($"Could not start server: {ex.Message}");
            FormHelper.ShowError(this, ex.Message);
            _startButton.Enabled = true;
            _portBox.Enabled = true;
        }
    }

    private async Task StopServerAsync()
    {
        var server = _server;
        if (server is null)
        {
            return;
        }

        _stopButton.Enabled = false;
        _startButton.Enabled = false;
        _broadcastButton.Enabled = false;
        _statusLabel.Text = "Stopping...";

        try
        {
            await server.StopAsync();
        }
        catch (Exception ex)
        {
            ClientLog.Write($"SERVER UI STOP: {ex}");
            AppendLog($"Stop failed: {ex.Message}");
        }
        finally
        {
            server.Log -= ServerOnLog;
            server.ClientsChanged -= ServerOnClientsChanged;
            await server.DisposeAsync();
            _server = null;
            _clientList.Items.Clear();
            _startButton.Enabled = true;
            _stopButton.Enabled = false;
            _portBox.Enabled = true;
            _broadcastButton.Enabled = false;
            _statusLabel.Text = "Stopped";
            AppendLog("Server stopped.");
        }
    }

    private async Task BroadcastAsync()
    {
        if (_server is not { IsRunning: true })
        {
            FormHelper.ShowError(this, "Start the server before broadcasting.");
            return;
        }

        var text = _broadcastBox.Text.Trim();
        if (text.Length == 0)
        {
            FormHelper.ShowError(this, "Enter a broadcast message.");
            return;
        }

        _broadcastButton.Enabled = false;
        try
        {
            var count = await _server.BroadcastAsync(text);
            _broadcastBox.Clear();
            _statusLabel.Text = $"Broadcast sent to {count} client(s).";
            AppendLog($"Broadcast: {text} ({count} client(s)).");
        }
        catch (Exception ex)
        {
            ClientLog.Write($"SERVER BROADCAST: {ex}");
            AppendLog($"Broadcast failed: {ex.Message}");
            FormHelper.ShowError(this, ex.Message);
        }
        finally
        {
            _broadcastButton.Enabled = _server is { IsRunning: true };
        }
    }

    private async Task<NetworkMessage> HandleRequestAsync(
        NetworkMessage request,
        string clientName,
        CancellationToken cancellationToken)
    {
        var action = request.Action?.Trim().ToUpperInvariant() ?? string.Empty;
        try
        {
            switch (action)
            {
                case "SUMMARY":
                {
                    var studentsTask = _dataService.GetStudentsAsync(new StudentQuery());
                    var roomsTask = _dataService.GetRoomsAsync(includeInactive: true);
                    var attendanceTask = _dataService.GetAttendanceAsync(new AttendanceQuery
                    {
                        From = DateTime.Today,
                        To = DateTime.Today,
                        Take = 1000
                    });
                    var unreadTask = _dataService.GetUnreadNotificationCountAsync();

                    await Task.WhenAll(studentsTask, roomsTask, attendanceTask, unreadTask)
                        .ConfigureAwait(false);
                    var students = await studentsTask.ConfigureAwait(false);
                    var rooms = await roomsTask.ConfigureAwait(false);
                    var attendance = await attendanceTask.ConfigureAwait(false);
                    var unread = await unreadTask.ConfigureAwait(false);

                    var text =
                        $"Campus summary ({DateTime.Now:HH:mm:ss}){Environment.NewLine}" +
                        $"Students: {students.Count} ({students.Count(student => student.IsActive)} active){Environment.NewLine}" +
                        $"Rooms: {rooms.Count}{Environment.NewLine}" +
                        $"Attendance today: {attendance.Count} records - " +
                        $"Present {attendance.Count(item => item.Status == AttendanceStatus.Present)}, " +
                        $"Absent {attendance.Count(item => item.Status == AttendanceStatus.Absent)}, " +
                        $"Late {attendance.Count(item => item.Status == AttendanceStatus.Late)}, " +
                        $"Excused {attendance.Count(item => item.Status == AttendanceStatus.Excused)}{Environment.NewLine}" +
                        $"Unread notifications: {unread}";

                    return CreateResponse(action, text);
                }
                case "ROOMS":
                {
                    var rooms = await _dataService.GetRoomsAsync(includeInactive: true)
                        .ConfigureAwait(false);
                    var text = rooms.Count == 0
                        ? "No rooms found."
                        : string.Join(Environment.NewLine, rooms.Select(room =>
                            $"{room.RoomNumber} | {room.Status} | {room.Occupied}/{room.Capacity} seats | {room.Building}"));
                    return CreateResponse(action, text);
                }
                case "STUDENTS":
                {
                    var term = request.Data?.Trim() ?? string.Empty;
                    var students = await _dataService.GetStudentsAsync(new StudentQuery
                    {
                        Search = string.IsNullOrWhiteSpace(term) ? null : term
                    }).ConfigureAwait(false);

                    if (students.Count == 0)
                    {
                        return CreateResponse(action, "No students found.");
                    }

                    var text = string.Join(Environment.NewLine, students.Take(25).Select(student =>
                        $"{student.StudentNumber} | {student.FullName} | {student.Department} | " +
                        $"{student.RoomNumber ?? "Unassigned"} | {(student.IsActive ? "Active" : "Inactive")}"));

                    if (students.Count > 25)
                    {
                        text += $"{Environment.NewLine}... {students.Count - 25} more students.";
                    }

                    return CreateResponse(action, text);
                }
                case "ATTENDANCE":
                {
                    var records = await _dataService.GetAttendanceAsync(new AttendanceQuery
                    {
                        From = DateTime.Today,
                        To = DateTime.Today,
                        Take = 1000
                    }).ConfigureAwait(false);

                    var header =
                        $"Attendance for {DateTime.Today:dd/MM/yyyy}{Environment.NewLine}" +
                        $"Present: {records.Count(item => item.Status == AttendanceStatus.Present)}, " +
                        $"Absent: {records.Count(item => item.Status == AttendanceStatus.Absent)}, " +
                        $"Late: {records.Count(item => item.Status == AttendanceStatus.Late)}, " +
                        $"Excused: {records.Count(item => item.Status == AttendanceStatus.Excused)}";

                    var details = records.Take(20).Select(record =>
                        $"{record.StudentNumber} | {record.StudentName} | {record.RoomNumber ?? "-"} | {record.Status}");
                    return CreateResponse(action, header + Environment.NewLine + string.Join(Environment.NewLine, details));
                }
                case "NOTIFICATIONS":
                {
                    var notifications = await _dataService.GetNotificationsAsync(new NotificationQuery
                    {
                        Take = 15
                    }).ConfigureAwait(false);

                    var text = notifications.Count == 0
                        ? "No notifications found."
                        : string.Join(Environment.NewLine, notifications.Select(notification =>
                            $"{notification.CreatedAt:dd/MM HH:mm} | {notification.Priority} | " +
                            $"{notification.Title} | {(notification.IsRead ? "Read" : "Unread")}"));
                    return CreateResponse(action, text);
                }
                case "PING":
                    return CreateResponse(action, "PONG");
                default:
                    return CreateResponse(
                        action,
                        "Unknown action. Use SUMMARY, ROOMS, STUDENTS, ATTENDANCE, NOTIFICATIONS, or PING.");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            ClientLog.Write($"SERVER REQUEST {action}: {ex}");
            OnUi(() => AppendLog($"Request from {clientName} failed: {ex.Message}"));
            return CreateResponse(action, $"Request failed: {ex.Message}");
        }
    }

    private static NetworkMessage CreateResponse(string action, string data)
    {
        return new NetworkMessage
        {
            Type = NetworkMessageTypes.Response,
            Action = action,
            Data = data
        };
    }

    private void ServerOnLog(string message)
    {
        OnUi(() => AppendLog($"[SERVER] {message}"));
    }

    private void ServerOnClientsChanged(IReadOnlyList<string> clients)
    {
        OnUi(() =>
        {
            _clientList.BeginUpdate();
            try
            {
                _clientList.Items.Clear();
                foreach (var client in clients)
                {
                    _clientList.Items.Add(client);
                }
            }
            finally
            {
                _clientList.EndUpdate();
            }

            if (_server is { IsRunning: true })
            {
                _statusLabel.Text = $"Listening on port {_server.Port} - {clients.Count} client(s)";
            }
        });
    }

    private void AppendLog(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        _logBox.AppendText(line + Environment.NewLine);
        _activityLog.Write(line);
    }

    private void OnUi(Action action)
    {
        if (IsDisposed || Disposing || !IsHandleCreated)
        {
            return;
        }

        try
        {
            if (InvokeRequired)
            {
                BeginInvoke(action);
            }
            else
            {
                action();
            }
        }
        catch (InvalidOperationException ex)
        {
            ClientLog.Write($"SERVER UI MARSHAL: {ex.Message}");
        }
    }
}
