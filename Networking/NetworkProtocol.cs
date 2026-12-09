using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace SmartCampus.Client.Networking;

public static class NetworkMessageTypes
{
    public const string Request = "request";
    public const string Response = "response";
    public const string Broadcast = "broadcast";
    public const string System = "system";
}

public sealed class NetworkMessage
{
    public string Type { get; set; } = NetworkMessageTypes.Request;
    public string Action { get; set; } = string.Empty;
    public string Data { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

public static class NetworkProtocol
{
    private const int MaxFrameSize = 1024 * 1024;

    public static async Task SendAsync(
        NetworkStream stream,
        NetworkMessage message,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(message);
        var payload = Encoding.UTF8.GetBytes(json);
        if (payload.Length == 0 || payload.Length > MaxFrameSize)
        {
            throw new InvalidDataException("The network message size is invalid.");
        }

        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, payload.Length);

        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    public static async Task<NetworkMessage?> ReceiveAsync(
        NetworkStream stream,
        CancellationToken cancellationToken)
    {
        var header = new byte[4];
        if (!await ReadExactAsync(stream, header, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length <= 0 || length > MaxFrameSize)
        {
            throw new InvalidDataException("The network frame length is invalid.");
        }

        var payload = new byte[length];
        if (!await ReadExactAsync(stream, payload, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var json = Encoding.UTF8.GetString(payload);
        var message = JsonSerializer.Deserialize<NetworkMessage>(json);
        return message ?? throw new InvalidDataException("The network message could not be decoded.");
    }

    private static async Task<bool> ReadExactAsync(
        NetworkStream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream
                .ReadAsync(buffer.AsMemory(offset, buffer.Length - offset), cancellationToken)
                .ConfigureAwait(false);

            if (read == 0)
            {
                return false;
            }

            offset += read;
        }

        return true;
    }
}
