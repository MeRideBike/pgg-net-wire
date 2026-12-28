namespace PGG.Net.Wire;

/// <summary>
/// Optional contract for strongly typed, non-boxing packet codecs backed by <see cref="PacketWriter"/>
/// and <see cref="PacketReader"/>.
/// </summary>
public interface IPacketCodec<TMessage>
{
    byte OpCode { get; }

    /// <summary>Encodes <paramref name="message"/> into <paramref name="destination"/> (including header if applicable).</summary>
    int Encode(Span<byte> destination, in TMessage message);

    /// <summary>Attempts to decode <paramref name="source"/> without throwing on truncated or malformed frames.</summary>
    bool TryDecode(ReadOnlySpan<byte> source, out TMessage message);
}
