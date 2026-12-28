namespace PGG.Net.Wire;

/// <summary>
/// Optional contract for strongly typed, non-boxing packet codecs backed by <see cref="PacketWriter"/>
/// and <see cref="PacketReader"/>.
/// </summary>
/// <typeparam name="TMessage">Message type encoded and decoded by this codec.</typeparam>
public interface IPacketCodec<TMessage>
{
    /// <summary>Wire opcode identifying messages handled by this codec.</summary>
    byte OpCode { get; }

    /// <summary>Encodes <paramref name="message"/> into <paramref name="destination"/> (including header if applicable).</summary>
    /// <param name="destination">Caller-supplied output buffer.</param>
    /// <param name="message">Message instance to encode.</param>
    /// <returns>Number of bytes written to <paramref name="destination"/>.</returns>
    int Encode(Span<byte> destination, in TMessage message);

    /// <summary>Attempts to decode <paramref name="source"/> without throwing on truncated or malformed frames.</summary>
    /// <param name="source">Wire frame bytes to decode.</param>
    /// <param name="message">Decoded message when returning <c>true</c>.</param>
    /// <returns><c>true</c> if decoding succeeded; otherwise <c>false</c>.</returns>
    bool TryDecode(ReadOnlySpan<byte> source, out TMessage message);
}
