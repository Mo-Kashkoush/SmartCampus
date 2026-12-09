using System.Net.Sockets;
using SmartCampus.Client.Utilities;

namespace SmartCampus.Client.Networking;

public sealed class CampusTcpClient : IAsyncDisposable
{
    private readonly object _stateLock = new();
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _cancellation;
    private Task? _receiveTask;
    private bool _connected;
    private bool _disconnectRaised;

    public event Action<string>? Log;
    public event Action<NetworkMessage>? MessageReceived;
    public event Action<string>? Disconnected;

    public bool IsConnected
    {
        get
        {
            lock (_stateLock)
            {
                return _connected;
            }
        }
    }

    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new InvalidOperationException("Enter a server address.");
        }

        if (port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Enter a port between 1 and 65535.");
        }

        lock (_stateLock)
        {
            if (_connected)
            {
                throw new InvalidOperationException("The client is already connected.");
            }

            _disconnectRaised = false;
        }

        var client = new TcpClient();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            await client.ConnectAsync(host.Trim(), port, timeout.Token).ConfigureAwait(false);
        }
        catch
        {
            client.Close();
            throw;
        }

        var receiveCancellation = new CancellationTokenSource();
        lock (_stateLock)
        {
            _client = client;
            _stream = client.GetStream();
            _cancellation = receiveCancellation;
            _connected = true;
        }

        RaiseLog($"Connected to {host.Trim()}:{port}.");
        _receiveTask = ReceiveLoopAsync(client.GetStream(), receiveCancellation.Token);
    }

    public async Task SendAsync(NetworkMessage message, CancellationToken cancellationToken = default)
    {
        NetworkStream stream;
        lock (_stateLock)
        {
            if (!_connected || _stream is null)
            {
                throw new InvalidOperationException("Connect to the server first.");
            }

            stream = _stream;
        }

        await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await NetworkProtocol.SendAsync(stream, message, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException ex)
        {
            HandleDisconnected($"send failed: {ex.Message}");
            throw;
        }
        catch (SocketException ex)
        {
            HandleDisconnected($"send failed: {ex.Message}");
            throw;
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        CancellationTokenSource? cancellation;
        TcpClient? client;
        Task? receiveTask;
        lock (_stateLock)
        {
            cancellation = _cancellation;
            client = _client;
            receiveTask = _receiveTask;
            _cancellation = null;
            _receiveTask = null;
        }

        if (cancellation is null && client is null)
        {
            return;
        }

        cancellation?.Cancel();
        try
        {
            client?.Close();
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT CLOSE: {ex.Message}");
        }

        if (receiveTask is not null)
        {
            try
            {
                await receiveTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        HandleDisconnected("disconnected by user");
        cancellation?.Dispose();

        lock (_stateLock)
        {
            _client = null;
            _stream = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var message = await NetworkProtocol.ReceiveAsync(stream, cancellationToken).ConfigureAwait(false);
                if (message is null)
                {
                    break;
                }

                try
                {
                    MessageReceived?.Invoke(message);
                }
                catch (Exception ex)
                {
                    ClientLog.Write($"CLIENT MESSAGE EVENT: {ex.Message}");
                }
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                RaiseLog("The server closed the connection.");
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException ex)
        {
            RaiseLog($"Connection lost: {ex.Message}");
        }
        catch (SocketException ex)
        {
            RaiseLog($"Socket error: {ex.Message}");
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT RECEIVE: {ex}");
            RaiseLog($"Receive error: {ex.Message}");
        }
        finally
        {
            HandleDisconnected("connection closed");
        }
    }

    private void HandleDisconnected(string reason)
    {
        lock (_stateLock)
        {
            if (_disconnectRaised || !_connected)
            {
                return;
            }

            _disconnectRaised = true;
            _connected = false;
        }

        try
        {
            _client?.Close();
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT HANDLE CLOSE: {ex.Message}");
        }

        RaiseLog($"Disconnected: {reason}.");
        try
        {
            Disconnected?.Invoke(reason);
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT DISCONNECT EVENT: {ex.Message}");
        }
    }

    private void RaiseLog(string message)
    {
        try
        {
            Log?.Invoke(message);
        }
        catch (Exception ex)
        {
            ClientLog.Write($"CLIENT LOG EVENT: {ex.Message}");
        }
    }
}
