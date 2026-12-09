using System.Net;
using System.Net.Sockets;
using SmartCampus.Client.Utilities;

namespace SmartCampus.Client.Networking;

public sealed class CampusTcpServer : IAsyncDisposable
{
    private readonly Func<NetworkMessage, string, CancellationToken, Task<NetworkMessage>> _requestHandler;
    private readonly object _clientsLock = new();
    private readonly List<ClientSession> _clients = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cancellation;
    private Task? _acceptTask;
    private int _nextClientId;

    public CampusTcpServer(Func<NetworkMessage, string, CancellationToken, Task<NetworkMessage>> requestHandler)
    {
        _requestHandler = requestHandler ?? throw new ArgumentNullException(nameof(requestHandler));
    }

    public event Action<string>? Log;
    public event Action<IReadOnlyList<string>>? ClientsChanged;

    public bool IsRunning { get; private set; }
    public int Port { get; private set; }

    public int ClientCount
    {
        get
        {
            lock (_clientsLock)
            {
                return _clients.Count;
            }
        }
    }

    public Task StartAsync(int port)
    {
        if (IsRunning)
        {
            throw new InvalidOperationException("The server is already running.");
        }

        if (port is < 1024 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port), "Use a TCP port between 1024 and 65535.");
        }

        var listener = new TcpListener(IPAddress.Any, port);
        try
        {
            listener.Start();
        }
        catch
        {
            listener.Stop();
            throw;
        }

        _listener = listener;
        _cancellation = new CancellationTokenSource();
        Port = port;
        IsRunning = true;
        RaiseLog($"Server started. Listening on 0.0.0.0:{port}.");
        _acceptTask = AcceptLoopAsync(_cancellation.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (!IsRunning && _listener is null)
        {
            return;
        }

        IsRunning = false;
        var cancellation = _cancellation;
        _cancellation = null;
        cancellation?.Cancel();

        try
        {
            _listener?.Stop();
        }
        catch (Exception ex)
        {
            ClientLog.Write($"SERVER STOP LISTENER: {ex.Message}");
        }

        _listener = null;

        List<ClientSession> sessions;
        lock (_clientsLock)
        {
            sessions = _clients.ToList();
            _clients.Clear();
        }

        RaiseClientsChanged();
        foreach (var session in sessions)
        {
            session.Close();
        }

        var tasks = new List<Task>();
        if (_acceptTask is not null)
        {
            tasks.Add(_acceptTask);
        }

        tasks.AddRange(sessions
            .Where(session => session.HandlerTask is not null)
            .Select(session => session.HandlerTask!));

        if (tasks.Count > 0)
        {
            try
            {
                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                ClientLog.Write($"SERVER STOP TASKS: {ex}");
            }
        }

        _acceptTask = null;
        cancellation?.Dispose();
        RaiseLog("Server stopped.");
    }

    public async Task<int> BroadcastAsync(string text)
    {
        if (!IsRunning)
        {
            throw new InvalidOperationException("The server is not running.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Enter a broadcast message.");
        }

        var message = new NetworkMessage
        {
            Type = NetworkMessageTypes.Broadcast,
            Action = "BROADCAST",
            Data = text.Trim()
        };

        List<ClientSession> snapshot;
        lock (_clientsLock)
        {
            snapshot = _clients.ToList();
        }

        var token = _cancellation?.Token ?? CancellationToken.None;
        var sent = 0;
        foreach (var session in snapshot)
        {
            try
            {
                await SendMessageAsync(session, message, token).ConfigureAwait(false);
                sent++;
            }
            catch (Exception ex)
            {
                RaiseLog($"Broadcast to {session.Name} failed: {ex.Message}");
            }
        }

        RaiseLog($"Broadcast sent to {sent} client(s): {text.Trim()}");
        return sent;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        var listener = _listener;
        if (listener is null)
        {
            return;
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex)
            {
                RaiseLog($"Accept failed: {ex.Message}");
                break;
            }

            var session = new ClientSession(client, $"Client {Interlocked.Increment(ref _nextClientId)}");
            lock (_clientsLock)
            {
                _clients.Add(session);
            }

            RaiseClientsChanged();
            RaiseLog($"{session.Name} connected from {session.RemoteEndPoint}.");
            session.HandlerTask = HandleClientAsync(session, cancellationToken);
        }
    }

    private async Task HandleClientAsync(ClientSession session, CancellationToken cancellationToken)
    {
        try
        {
            await SendMessageAsync(
                    session,
                    new NetworkMessage
                    {
                        Type = NetworkMessageTypes.System,
                        Action = "WELCOME",
                        Data = $"{session.Name} connected. Commands: SUMMARY, ROOMS, STUDENTS, ATTENDANCE, NOTIFICATIONS, PING."
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            while (!cancellationToken.IsCancellationRequested)
            {
                var message = await NetworkProtocol
                    .ReceiveAsync(session.Stream, cancellationToken)
                    .ConfigureAwait(false);

                if (message is null)
                {
                    break;
                }

                RaiseLog($"{session.Name} -> {message.Action} {message.Data}".TrimEnd());

                NetworkMessage response;
                try
                {
                    response = await _requestHandler(message, session.Name, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    response = new NetworkMessage
                    {
                        Type = NetworkMessageTypes.Response,
                        Action = "ERROR",
                        Data = $"Server error: {ex.Message}"
                    };
                    RaiseLog($"{session.Name} request failed: {ex.Message}");
                }

                await SendMessageAsync(session, response, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException ex)
        {
            RaiseLog($"{session.Name} connection closed: {ex.Message}");
        }
        catch (SocketException ex)
        {
            RaiseLog($"{session.Name} socket error: {ex.Message}");
        }
        catch (Exception ex)
        {
            ClientLog.Write($"SERVER CLIENT {session.Name}: {ex}");
            RaiseLog($"{session.Name} failed: {ex.Message}");
        }
        finally
        {
            RemoveClient(session, "connection closed");
        }
    }

    private async Task SendMessageAsync(
        ClientSession session,
        NetworkMessage message,
        CancellationToken cancellationToken)
    {
        await session.SendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await NetworkProtocol.SendAsync(session.Stream, message, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            session.SendLock.Release();
        }
    }

    private void RemoveClient(ClientSession session, string reason)
    {
        bool removed;
        lock (_clientsLock)
        {
            removed = _clients.Remove(session);
        }

        session.Close();

        if (removed)
        {
            RaiseClientsChanged();
            RaiseLog($"{session.Name} disconnected ({reason}).");
        }
    }

    private void RaiseClientsChanged()
    {
        IReadOnlyList<string> snapshot;
        lock (_clientsLock)
        {
            snapshot = _clients
                .Select(session => $"{session.Name} - {session.RemoteEndPoint}")
                .ToList();
        }

        try
        {
            ClientsChanged?.Invoke(snapshot);
        }
        catch (Exception ex)
        {
            ClientLog.Write($"SERVER CLIENTS EVENT: {ex.Message}");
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
            ClientLog.Write($"SERVER LOG EVENT: {ex.Message}");
        }
    }

    private sealed class ClientSession
    {
        public ClientSession(TcpClient client, string name)
        {
            Client = client;
            Name = name;
            Stream = client.GetStream();
            RemoteEndPoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        }

        public TcpClient Client { get; }
        public NetworkStream Stream { get; }
        public string Name { get; }
        public string RemoteEndPoint { get; }
        public SemaphoreSlim SendLock { get; } = new(1, 1);
        public Task? HandlerTask { get; set; }

        public void Close()
        {
            try
            {
                Client.Close();
            }
            catch (Exception ex)
            {
                ClientLog.Write($"SERVER CLOSE CLIENT: {ex.Message}");
            }
        }
    }
}
