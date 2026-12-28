using PGG.Net.Wire;
using Xunit;

namespace PGG.Net.Wire.Tests;

public sealed class PacketReadWriteTests
{
    [Fact]
    public void FixedScalars_RoundTrip_AllTypes()
    {
        Span<byte> buf = stackalloc byte[128];
        var w = new PacketWriter(buf);
        w.WriteByte(0xAB);
        w.WriteSByte(-12);
        w.WriteBool(true);
        w.WriteBool(false);
        w.WriteUInt16(0xBEEF);
        w.WriteInt16(-12345);
        w.WriteUInt32(0xDEAD_BEEF);
        w.WriteInt32(-987_654_321);
        w.WriteUInt64(0x0102_0304_0506_0708UL);
        w.WriteInt64(-123_456_789_012_345L);
        w.WriteSingle(3.5f);
        w.WriteDouble(-123.456789);

        var r = new PacketReader(w.WrittenSpan);
        Assert.Equal((byte)0xAB, r.ReadByte());
        Assert.Equal((sbyte)-12, r.ReadSByte());
        Assert.True(r.ReadBool());
        Assert.False(r.ReadBool());
        Assert.Equal((ushort)0xBEEF, r.ReadUInt16());
        Assert.Equal((short)-12345, r.ReadInt16());
        Assert.Equal(0xDEAD_BEEFu, r.ReadUInt32());
        Assert.Equal(-987_654_321, r.ReadInt32());
        Assert.Equal(0x0102_0304_0506_0708UL, r.ReadUInt64());
        Assert.Equal(-123_456_789_012_345L, r.ReadInt64());
        Assert.Equal(3.5f, r.ReadSingle());
        Assert.Equal(-123.456789, r.ReadDouble());
        Assert.Equal(0, r.Remaining);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(127u)]
    [InlineData(128u)]
    [InlineData(16383u)]
    [InlineData(16384u)]
    [InlineData(1_000_000u)]
    [InlineData(uint.MaxValue)]
    public void VarUInt32_Boundaries_RoundTrip(uint value)
    {
        Span<byte> buf = stackalloc byte[10];
        var w = new PacketWriter(buf);
        w.WriteVarUInt32(value);

        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadVarUInt32(out var got));
        Assert.Equal(value, got);
        Assert.Equal(0, r.Remaining);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(-2)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void VarInt32_ZigZag_RoundTrips(int value)
    {
        Span<byte> buf = stackalloc byte[10];
        var w = new PacketWriter(buf);
        w.WriteVarInt32(value);

        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadVarInt32(out var got));
        Assert.Equal(value, got);
        Assert.Equal(0, r.Remaining);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(1L)]
    [InlineData(long.MinValue)]
    [InlineData(long.MaxValue)]
    public void VarInt64_ZigZag_RoundTrips(long value)
    {
        Span<byte> buf = stackalloc byte[12];
        var w = new PacketWriter(buf);
        w.WriteVarInt64(value);

        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadVarInt64(out var got));
        Assert.Equal(value, got);
        Assert.Equal(0, r.Remaining);
    }

    [Fact]
    public void ZigZag16_RoundTrips_AllExtremes()
    {
        foreach (short v in new short[] { short.MinValue, -1000, -2, -1, 0, 1, 2, 1000, short.MaxValue })
            Assert.Equal(v, ZigZag.Decode16(ZigZag.Encode16(v)));
    }

    [Fact]
    public void VarUInt32_OverflowEncoding_RejectedSafely()
    {
        // 5th byte has upper nibble set (> 32 bits)
        ReadOnlySpan<byte> bad = stackalloc byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x10 };
        var r = new PacketReader(bad);
        Assert.False(r.TryReadVarUInt32(out _));
        Assert.Equal(0, r.Position); // rewound cleanly

        var r2 = new PacketReader(bad);
        bool threw = false;
        try { r2.ReadVarUInt32(); } catch (FormatException) { threw = true; }
        Assert.True(threw);
    }

    [Fact]
    public void Strings_EmptyNullUtf8_RoundTrip()
    {
        Span<byte> buf = stackalloc byte[128];
        var w = new PacketWriter(buf);
        w.WriteString16("hello 🌍");
        w.WriteString16(null);
        w.WriteString16OrNull(null);
        w.WriteString16OrNull(string.Empty);
        w.WriteString16OrNull("world");

        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadString16(out var s1));
        Assert.Equal("hello 🌍", s1);
        Assert.True(r.TryReadString16(out var s2));
        Assert.Equal(string.Empty, s2);
        Assert.True(r.TryReadString16OrNull(out var s3));
        Assert.Null(s3);
        Assert.True(r.TryReadString16OrNull(out var s4));
        Assert.Equal(string.Empty, s4);
        Assert.True(r.TryReadString16OrNull(out var s5));
        Assert.Equal("world", s5);
        Assert.Equal(0, r.Remaining);
    }

    [Fact]
    public void WriteString16_InsufficientBuffer_DoesNotPartiallyAdvancePosition()
    {
        byte[] buf = new byte[4];
        var w = new PacketWriter(buf);
        bool threw = false;
        try { w.WriteString16("too long"); } catch (IndexOutOfRangeException) { threw = true; }
        Assert.True(threw);
        Assert.Equal(0, w.Position);
    }

    [Fact]
    public void Frame16_Backfill_And_Align_Work()
    {
        Span<byte> buf = stackalloc byte[64];
        var w = new PacketWriter(buf);
        w.WriteByte(0x01);
        var frame = w.BeginFrame16();
        w.WriteUInt32(0x11223344u);
        w.WriteByte(0x55);
        w.EndFrame16(frame);
        w.Align(4);

        Assert.Equal(0, w.Position % 4);

        var r = new PacketReader(w.WrittenSpan);
        Assert.Equal((byte)0x01, r.ReadByte());
        Assert.Equal((ushort)5, r.ReadUInt16());
        Assert.Equal(0x11223344u, r.ReadUInt32());
        Assert.Equal((byte)0x55, r.ReadByte());
    }

    [Fact]
    public void Align_NonPowerOfTwo_Throws()
    {
        byte[] buf = new byte[16];
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(buf).Align(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(buf).Align(0));
    }

    [Fact]
    public void TryRead_FuzzTruncatedBuffers_NeverThrow()
    {
        var rng = new Random(42);
        byte[] data = new byte[32];
        for (int i = 0; i < 1000; i++)
        {
            int len = rng.Next(0, 16);
            rng.NextBytes(data.AsSpan(0, len));
            var r = new PacketReader(data.AsSpan(0, len));
            _ = r.TryReadByte(out _);
            _ = r.TryReadUInt16(out _);
            _ = r.TryReadVarUInt32(out _);
            _ = r.TryReadVarInt64(out _);
            _ = r.TryReadBytes16(out _);
            _ = r.TryReadString16OrNull(out _);
        }
    }

    [Fact]
    public void PooledBuffer_Rent_ReturnsUsableOwner()
    {
        using var owner = PooledBuffer.Rent(256);
        Assert.True(owner.Memory.Length >= 256);
    }

    [Fact]
    public void Ensure_IntMaxOverflow_ThrowsWithoutCorruptingPosition()
    {
        byte[] buf = new byte[16];
        var w = new PacketWriter(buf);
        w.WriteByte(0x01);

        bool skipThrew = false;
        try { w.Skip(int.MaxValue); } catch (IndexOutOfRangeException) { skipThrew = true; }
        Assert.True(skipThrew);
        Assert.Equal(1, w.Position);

        bool reserveThrew = false;
        try { w.Reserve(int.MaxValue); } catch (IndexOutOfRangeException) { reserveThrew = true; }
        Assert.True(reserveThrew);
        Assert.Equal(1, w.Position);
    }

    [Fact]
    public void WriteVarUInt32_InsufficientSpace_DoesNotPartiallyAdvancePosition()
    {
        byte[] buf = new byte[2];
        var w = new PacketWriter(buf);
        bool threw = false;
        try { w.WriteVarUInt32(uint.MaxValue); } catch (IndexOutOfRangeException) { threw = true; }
        Assert.True(threw);
        Assert.Equal(0, w.Position);
    }

    [Fact]
    public void ReserveAndSkip_ZeroBufferBytes()
    {
        byte[] buf = new byte[8];
        Array.Fill(buf, (byte)0xFF);
        var w = new PacketWriter(buf);
        int mark = w.Reserve(4);
        w.Skip(2);
        Assert.Equal(0, mark);
        Assert.All(buf.AsSpan(0, 6).ToArray(), b => Assert.Equal((byte)0, b));
    }

    [Fact]
    public void EndFrame16_DefaultFrame_Throws_AndBackfillOutOfRange_Throws()
    {
        byte[] buf = new byte[8];
        var w = new PacketWriter(buf);
        w.WriteUInt32(0x12345678u);

        bool endThrew = false;
        try { w.EndFrame16(default); } catch (InvalidOperationException) { endThrew = true; }
        Assert.True(endThrew);

        bool backfillThrew = false;
        try { w.BackfillUInt16(4, 0x99); } catch (ArgumentOutOfRangeException) { backfillThrew = true; }
        Assert.True(backfillThrew);
    }

    [Fact]
    public void VarUInt64_MaxAndOverflow_BehaveSafely()
    {
        Span<byte> okBuf = stackalloc byte[10];
        var w = new PacketWriter(okBuf);
        w.WriteVarUInt64(ulong.MaxValue);
        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadVarUInt64(out var got));
        Assert.Equal(ulong.MaxValue, got);

        ReadOnlySpan<byte> overflow = stackalloc byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x02 };
        var rBad = new PacketReader(overflow);
        Assert.False(rBad.TryReadVarUInt64(out _));
        Assert.Equal(0, rBad.Position);
    }
}
