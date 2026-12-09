using System.Collections.Concurrent;
using SmartCampus.Client.Utilities;

namespace SmartCampus.Client.Threading;

public sealed class BackgroundActivityLogger : IAsyncDisposable
{
    private readonly BlockingCollection<string> _queue = new(new ConcurrentQueue<string>());
    private readonly object _stateLock = new();
    private readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Thread _thread;
    private readonly string _filePath;
    private bool _stopRequested;

    public BackgroundActivityLogger(string prefix)
    {
        var logDirectory = Path.Combine(AppContext.BaseDirectory, "logs");
        Directory.CreateDirectory(logDirectory);
        var fileName = $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}-{Guid.NewGuid():N}.log";
        _filePath = Path.Combine(logDirectory, fileName);

        _thread = new Thread(WriteLoop)
        {
            IsBackground = true,
            Name = "CampusActivityLogWriter"
        };
        _thread.Start();
    }

    public void Write(string message)
    {
        lock (_stateLock)
        {
            if (_stopRequested)
            {
                return;
            }
        }

        try
        {
            _queue.Add($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {message}");
        }
        catch (InvalidOperationException ex)
        {
            ClientLog.Write($"ACTIVITY LOG QUEUE: {ex.Message}");
        }
    }

    public Task StopAsync()
    {
        lock (_stateLock)
        {
            if (!_stopRequested)
            {
                _stopRequested = true;
                _queue.CompleteAdding();
            }
        }

        return _completed.Task;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    private void WriteLoop()
    {
        try
        {
            foreach (var line in _queue.GetConsumingEnumerable())
            {
                File.AppendAllText(_filePath, line + Environment.NewLine);
            }
        }
        catch (Exception ex)
        {
            ClientLog.Write($"ACTIVITY LOG WRITER: {ex}");
        }
        finally
        {
            _completed.TrySetResult();
        }
    }
}
