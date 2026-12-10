using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UniversalDisplay.Core;

public enum MessageType : byte
{
    Hello = 1,
    Accepted = 2,
    PairingRequired = 3,
    Image = 4,
    Clear = 5,
    Ping = 6,
    Pong = 7,
    Rejected = 8,
    Capabilities = 9,
    Audio = 10,
    AudioReset = 11
}

public readonly record struct WireMessage(MessageType Type, byte[] Payload)
{
    public static WireMessage Json<T>(MessageType type, T value) =>
        new(type, JsonSerializer.SerializeToUtf8Bytes(value, WireProtocol.JsonOptions));

    public static WireMessage Empty(MessageType type) => new(type, []);
}

public static class WireProtocol
{
    public const int Version = 1;
    public const int MaximumImageBytes = 8_388_608;
    internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 16
    };

    public static async ValueTask<WireMessage?> ReadAsync(Stream stream, CancellationToken token = default)
    {
        var header = new byte[5];
        if (await stream.ReadAsync(header.AsMemory(0, 1), token).ConfigureAwait(false) == 0) return null;
        await stream.ReadExactlyAsync(header.AsMemory(1), token).ConfigureAwait(false);
        var type = (MessageType)header[0];
        uint length = BinaryPrimitives.ReadUInt32BigEndian(header.AsSpan(1));
        CheckLength(type, length);
        var bytes = GC.AllocateUninitializedArray<byte>((int)length);
        await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
        return new WireMessage(type, bytes);
    }

    public static async ValueTask WriteAsync(Stream stream, WireMessage message, CancellationToken token = default)
    {
        uint length = (uint)message.Payload.Length;
        CheckLength(message.Type, length);
        var header = new byte[5];
        header[0] = (byte)message.Type;
        BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(1), length);
        await stream.WriteAsync(header, token).ConfigureAwait(false);
        if (length != 0) await stream.WriteAsync(message.Payload, token).ConfigureAwait(false);
    }

    private static void CheckLength(MessageType type, uint length)
    {
        bool valid = type switch
        {
            MessageType.Hello or MessageType.Accepted or MessageType.Rejected or MessageType.Capabilities =>
                length is > 0 and <= 65_536,
            MessageType.Image => length is > 0 and <= MaximumImageBytes,
            MessageType.Audio => length is > 0 and <= 19_200 && length % 4 == 0,
            MessageType.Ping or MessageType.Pong => length == 8,
            MessageType.PairingRequired or MessageType.Clear or MessageType.AudioReset => length == 0,
            _ => false
        };
        if (!valid) throw new InvalidDataException("Invalid Universal Display message type or length.");
    }
}

public static class Secret
{
    public static string Create() => Encode(RandomNumberGenerator.GetBytes(32));

    public static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static bool TryDecode(string? value, out byte[] bytes)
    {
        bytes = [];
        if (value is not { Length: 43 }) return false;
        var destination = new byte[32];
        if (!Convert.TryFromBase64String(value.Replace('-', '+').Replace('_', '/') + "=", destination, out int count) ||
            count != 32 || Encode(destination) != value) return false;
        bytes = destination;
        return true;
    }
}
