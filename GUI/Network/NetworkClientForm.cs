using System.Net.Sockets;
using SmartCampus.Client.GUI.Helpers;
using SmartCampus.Client.Networking;
using SmartCampus.Client.Threading;
using SmartCampus.Client.Utilities;

namespace SmartCampus.Client.GUI.Network;

public sealed class NetworkClientForm : Form
{
    private readonly TextBox _hostBox = new();
    private readonly NumericUpDown _portBox = new();
    private readonly Button _connectButton = new();
    private readonly Button _disconnectButton = new();
    private readonly Label _statusLabel = new();
    private readonly TextBox _logBox = new();
    private readonly ComboBox _requestBox = new();
    private readonly TextBox _searchBox = new();
    private readonly Button _sendButton = new();
    private readonly BackgroundActivityLogger _activityLog = new("network-client");
    private CampusTcpClient? _client;
    private bool _closing;

    public NetworkClientForm()
    {
        Text = "Smart Campus TCP Client";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(840, 600);
        MinimumSize = new Size(700, 500);
        Font = new Font("Segoe UI", 9f);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 66));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        Controls.Add(root);

        var settingsGroup = new GroupBox
        {
            Text = "Connection settings",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 5, 8, 5)
        };
        var settings = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };

        _hostBox.Text = "127.0.0.1";
        _hostBox.Width = 130;
        _hostBox.Margin = new Padding(0, 6, 12, 0);
        _portBox.Minimum = 1024;
        _portBox.Maximum = 65535;
        _portBox.Value = 5000;
        _portBox.Width = 90;
        _portBox.Margin = new Padding(0, 6, 12, 0);
        _connectButton.Text = "Connect";
        _connectButton.Width = 90;
        _connectButton.Height = 27;
        _connectButton.Margin = new Padding(0, 4, 6, 0);
        _disconnectButton.Text = "Disconnect";
        _disconnectButton.Width = 100;
        _disconnectButton.Height = 27;
        _disconnectButton.Enabled = false;
        _disconnectButton.Margin = new Padding(0, 4, 12, 0);
        _statusLabel.AutoSize = true;
        _statusLabel.ForeColor = SystemColors.GrayText;
        _statusLabel.Text = "Disconnected";
        _statusLabel.Margin = new Padding(0, 9, 0, 0);

        settings.Controls.Add(new Label { Text = "Server:", AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
        settings.Controls.Add(_hostBox);
        settings.Controls.Add(new Label { Text = "Port:", AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
        settings.Controls.Add(_portBox);
        settings.Controls.Add(_connectButton);
        settings.Controls.Add(_disconnectButton);
        settings.Controls.Add(_statusLabel);
        settingsGroup.Controls.Add(settings);
        root.Controls.Add(settingsGroup, 0, 0);

        var logGroup = new GroupBox
        {
            Text = "Client communication log",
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
        root.Controls.Add(logGroup, 0, 1);

        var requestGroup = new GroupBox
        {
            Text = "Send request",
            Dock = DockStyle.Fill,
            Padding = new Padding(8, 5, 8, 5)
        };
        var requestControls = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false
        };
        _requestBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _requestBox.Width = 160;
        _requestBox.Margin = new Padding(0, 6, 12, 0);
        _requestBox.Items.AddRange(new object[]
        {
            "Campus Summary",
            "Room Status",
            "Students",
            "Today's Attendance",
            "Notifications",
            "Ping"
        });
        _requestBox.SelectedIndex = 0;
        _searchBox.Width = 180;
        _searchBox.Margin = new Padding(0, 6, 12, 0);
        _sendButton.Text = "Send Request";
        _sendButton.Width = 110;
        _sendButton.Height = 27;
        _sendButton.Enabled = false;
        _sendButton.Margin = new Padding(0, 4, 0, 0);

        requestControls.Controls.Add(new Label { Text = "Request:", AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
        requestControls.Controls.Add(_requestBox);
        requestControls.Controls.Add(new Label { Text = "Student search:", AutoSize = true, Margin = new Padding(0, 9, 4, 0) });
        requestControls.Controls.Add(_searchBox);
        requestControls.Controls.Add(_sendButton);
        requestGroup.Controls.Add(requestControls);
        root.Controls.Add(requestGroup, 0, 2);

        _connectButton.Click += async (_, _) => await ConnectAsync();
        _disconnectButton.Click += async (_, _) => await DisconnectAsync();
        _sendButton.Click += async (_, _) => await SendRequestAsync();
        FormClosing += NetworkClientForm_FormClosing;
    }

    private void NetworkClientForm_FormClosing(object? sender, FormClosingEventArgs e)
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
            if (_client is not null)
            {
                await DisconnectAsync();
            }
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT UI CLOSE: {ex}");
        }
        finally
        {
            await _activityLog.StopAsync();
            Close();
        }
    }

    private async Task ConnectAsync()
    {
        var host = _hostBox.Text.Trim();
        if (host.Length == 0)
        {
            FormHelper.ShowError(this, "Enter a server address.");
            return;
        }

        var port = (int)_portBox.Value;
        _connectButton.Enabled = false;
        _hostBox.Enabled = false;
        _portBox.Enabled = false;
        _statusLabel.Text = $"Connecting to {host}:{port}...";

        if (_client is not null)
        {
            _client.Log -= ClientOnLog;
            _client.MessageReceived -= ClientOnMessage;
            _client.Disconnected -= ClientOnDisconnected;
            await _client.DisposeAsync();
            _client = null;
        }

        var client = new CampusTcpClient();
        client.Log += ClientOnLog;
        client.MessageReceived += ClientOnMessage;
        client.Disconnected += ClientOnDisconnected;

        try
        {
            await client.ConnectAsync(host, port);
            if (IsDisposed || _closing || !client.IsConnected)
            {
                client.Log -= ClientOnLog;
                client.MessageReceived -= ClientOnMessage;
                client.Disconnected -= ClientOnDisconnected;
                await client.DisposeAsync();
                return;
            }

            _client = client;
            _disconnectButton.Enabled = true;
            _sendButton.Enabled = true;
            _statusLabel.Text = $"Connected to {host}:{port}";
            AppendLog($"Connected to {host}:{port}.");
        }
        catch (OperationCanceledException)
        {
            client.Log -= ClientOnLog;
            client.MessageReceived -= ClientOnMessage;
            client.Disconnected -= ClientOnDisconnected;
            await client.DisposeAsync();
            _statusLabel.Text = "Connection timed out";
            AppendLog("Connection timed out.");
            FormHelper.ShowError(this, "The connection attempt timed out.");
            ResetConnectionControls();
        }
        catch (SocketException ex)
        {
            client.Log -= ClientOnLog;
            client.MessageReceived -= ClientOnMessage;
            client.Disconnected -= ClientOnDisconnected;
            await client.DisposeAsync();
            _statusLabel.Text = "Connection failed";
            AppendLog($"Connection failed: {ex.Message}");
            FormHelper.ShowError(this, $"Could not connect to {host}:{port}.\n\n{ex.Message}");
            ResetConnectionControls();
        }
        catch (IOException ex)
        {
            client.Log -= ClientOnLog;
            client.MessageReceived -= ClientOnMessage;
            client.Disconnected -= ClientOnDisconnected;
            await client.DisposeAsync();
            _statusLabel.Text = "Connection failed";
            AppendLog($"Connection failed: {ex.Message}");
            FormHelper.ShowError(this, ex.Message);
            ResetConnectionControls();
        }
        catch (Exception ex)
        {
            client.Log -= ClientOnLog;
            client.MessageReceived -= ClientOnMessage;
            client.Disconnected -= ClientOnDisconnected;
            await client.DisposeAsync();
            _statusLabel.Text = "Connection failed";
            AppendLog($"Connection failed: {ex.Message}");
            FormHelper.ShowError(this, ex.Message);
            ResetConnectionControls();
        }
    }

    private async Task DisconnectAsync()
    {
        var client = _client;
        if (client is null)
        {
            return;
        }

        _disconnectButton.Enabled = false;
        _sendButton.Enabled = false;
        _connectButton.Enabled = false;
        _statusLabel.Text = "Disconnecting...";

        try
        {
            await client.DisconnectAsync();
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT UI DISCONNECT: {ex}");
            AppendLog($"Disconnect error: {ex.Message}");
        }
        finally
        {
            client.Log -= ClientOnLog;
            client.MessageReceived -= ClientOnMessage;
            client.Disconnected -= ClientOnDisconnected;
            await client.DisposeAsync();
            _client = null;
            _statusLabel.Text = "Disconnected";
            AppendLog("Disconnected.");
            ResetConnectionControls();
        }
    }

    private async Task SendRequestAsync()
    {
        if (_client is not { IsConnected: true })
        {
            FormHelper.ShowError(this, "Connect to the server first.");
            return;
        }

        if (_requestBox.SelectedItem is not string request)
        {
            FormHelper.ShowError(this, "Select a request to send.");
            return;
        }

        var action = request switch
        {
            "Campus Summary" => "SUMMARY",
            "Room Status" => "ROOMS",
            "Students" => "STUDENTS",
            "Today's Attendance" => "ATTENDANCE",
            "Notifications" => "NOTIFICATIONS",
            "Ping" => "PING",
            _ => "PING"
        };

        var data = request == "Students" ? _searchBox.Text.Trim() : string.Empty;
        var message = new NetworkMessage
        {
            Type = NetworkMessageTypes.Request,
            Action = action,
            Data = data
        };

        _sendButton.Enabled = false;
        try
        {
            await _client.SendAsync(message);
            _statusLabel.Text = "Request sent. Waiting for response...";
            AppendLog($"Sent request: {action}{(data.Length > 0 ? " " + data : string.Empty)}");
        }
        catch (OperationCanceledException)
        {
            _statusLabel.Text = "Request cancelled";
        }
        catch (InvalidOperationException ex)
        {
            AppendLog($"Send failed: {ex.Message}");
            FormHelper.ShowError(this, ex.Message);
            ResetConnectionControls();
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT UI SEND: {ex}");
            AppendLog($"Send failed: {ex.Message}");
            FormHelper.ShowError(this, ex.Message);
        }
        finally
        {
            _sendButton.Enabled = _client is { IsConnected: true };
        }
    }

    private void ClientOnLog(string message)
    {
        OnUi(() => AppendLog($"[CLIENT] {message}"));
    }

    private void ClientOnMessage(NetworkMessage message)
    {
        OnUi(() =>
        {
            switch (message.Type)
            {
                case NetworkMessageTypes.Response:
                    AppendLog($"[RESPONSE {message.Action}] {message.Data}");
                    _statusLabel.Text = "Connected - response received";
                    break;
                case NetworkMessageTypes.Broadcast:
                    AppendLog($"[BROADCAST] {message.Data}");
                    break;
                case NetworkMessageTypes.System:
                    AppendLog($"[SYSTEM] {message.Data}");
                    break;
                default:
                    AppendLog($"[{message.Type}] {message.Data}");
                    break;
            }
        });
    }

    private void ClientOnDisconnected(string reason)
    {
        OnUi(() =>
        {
            AppendLog($"[CLIENT] Disconnected: {reason}");
            _statusLabel.Text = "Disconnected";
            ResetConnectionControls();
        });
    }

    private void ResetConnectionControls()
    {
        _connectButton.Enabled = true;
        _disconnectButton.Enabled = false;
        _sendButton.Enabled = false;
        _hostBox.Enabled = true;
        _portBox.Enabled = true;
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
            ClientLog.Write($"CLIENT UI MARSHAL: {ex.Message}");
        }
    }
}
