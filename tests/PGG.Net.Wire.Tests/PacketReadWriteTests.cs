using System.Text;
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
        w.WriteSingle(float.NaN);
        w.WriteDouble(double.PositiveInfinity);

        var r = new PacketReader(w.WrittenSpan);
        Assert.Equal((byte)0xAB, r.PeekByte());
        Assert.True(r.TryPeekByte(out var peeked) && peeked == 0xAB);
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
        Assert.True(float.IsNaN(r.ReadSingle()));
        Assert.True(double.IsPositiveInfinity(r.ReadDouble()));
        Assert.Equal(0, r.Remaining);
        Assert.Equal(w.Written, r.Consumed);
    }

    [Fact]
    public void TryRead_AllScalarTypes_AndBoolStrictness()
    {
        Span<byte> buf = stackalloc byte[64];
        var w = new PacketWriter(buf);
        w.WriteSByte(-5);
        w.WriteBool(true);
        w.WriteInt16(-321);
        w.WriteInt32(-654321);
        w.WriteUInt32(42u);
        w.WriteUInt64(99UL);
        w.WriteInt64(-99L);
        w.WriteSingle(float.NegativeInfinity);
        w.WriteDouble(double.NaN);

        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadSByte(out var sb) && sb == -5);
        Assert.True(r.TryReadBool(out var b) && b);
        Assert.True(r.TryReadInt16(out var s) && s == -321);
        Assert.True(r.TryReadInt32(out var i) && i == -654321);
        Assert.True(r.TryReadUInt32(out var u) && u == 42u);
        Assert.True(r.TryReadUInt64(out var ul) && ul == 99UL);
        Assert.True(r.TryReadInt64(out var l) && l == -99L);
        Assert.True(r.TryReadSingle(out var f) && float.IsNegativeInfinity(f));
        Assert.True(r.TryReadDouble(out var d) && double.IsNaN(d));
        Assert.False(r.TryPeekByte(out _));
        Assert.False(r.TrySkip(1));
        Assert.True(r.TrySkip(0));
        Assert.False(r.TrySkip(-1));

        // Invalid boolean bytes (> 1) rejected and position rewound.
        ReadOnlySpan<byte> badBool = stackalloc byte[] { 0x02, 0xFF };
        var rBad = new PacketReader(badBool);
        Assert.False(rBad.TryReadBool(out _));
        Assert.Equal(0, rBad.Position);

        bool threw = false;
        try { _ = rBad.ReadBool(); } catch (FormatException) { threw = true; }
        Assert.True(threw);
        Assert.Equal(0, rBad.Position);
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
    public void ZigZag16_RoundTrips_AllExtremes_AndRejectsOverflow()
    {
        foreach (short v in new short[] { short.MinValue, -1000, -2, -1, 0, 1, 2, 1000, short.MaxValue })
            Assert.Equal(v, ZigZag.Decode16(ZigZag.Encode16(v)));

        Assert.Throws<ArgumentOutOfRangeException>(() => ZigZag.Decode16((uint)ushort.MaxValue + 1u));
    }

    [Fact]
    public void VarUInt_OverflowAndNonCanonical_RejectedSafely()
    {
        // 5th byte has upper nibble set (> 32 bits)
        ReadOnlySpan<byte> bad32 = stackalloc byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x10 };
        var r = new PacketReader(bad32);
        Assert.False(r.TryReadVarUInt32(out _));
        Assert.Equal(0, r.Position);

        var r2 = new PacketReader(bad32);
        bool threw = false;
        try { r2.ReadVarUInt32(); } catch (FormatException) { threw = true; }
        Assert.True(threw);
        Assert.Equal(0, r2.Position);

        // Non-canonical overlong encodings (0x80 0x00 and 0x81 0x80 0x00)
        ReadOnlySpan<byte> overlongZero = stackalloc byte[] { 0x80, 0x00 };
        ReadOnlySpan<byte> overlongOne = stackalloc byte[] { 0x81, 0x80, 0x00 };
        var rOv1 = new PacketReader(overlongZero);
        Assert.False(rOv1.TryReadVarUInt32(out _));
        Assert.Equal(0, rOv1.Position);
        var rOv2 = new PacketReader(overlongOne);
        Assert.False(rOv2.TryReadVarUInt64(out _));
        Assert.Equal(0, rOv2.Position);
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

        var rThrow = new PacketReader(overflow);
        bool threw = false;
        try { _ = rThrow.ReadVarUInt64(); } catch (FormatException) { threw = true; }
        Assert.True(threw);
        Assert.Equal(0, rThrow.Position);
    }

    [Fact]
    public void BytesLengthPrefixed_RoundTrip_Boundaries_AndRewind()
    {
        byte[] buf = new byte[70_000];
        var w = new PacketWriter(buf);
        byte[] b8 = new byte[255];
        Array.Fill(b8, (byte)0x5A);
        byte[] b16 = new byte[300];
        Array.Fill(b16, (byte)0x3C);
        byte[] b32 = new byte[4];
        b32[0] = 1; b32[3] = 4;

        w.WriteBytes8(b8);
        w.WriteBytes16(b16);
        w.WriteBytes32(b32);

        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadBytes8(out var got8) && got8.SequenceEqual(b8));
        Assert.True(r.TryReadBytes16(out var got16) && got16.SequenceEqual(b16));
        Assert.True(r.TryReadBytes32(out var got32) && got32.SequenceEqual(b32));
        Assert.Equal(0, r.Remaining);

        var rThrow = new PacketReader(w.WrittenSpan);
        Assert.True(rThrow.ReadBytes8().SequenceEqual(b8));
        Assert.True(rThrow.ReadBytes16().SequenceEqual(b16));
        Assert.True(rThrow.ReadBytes32().SequenceEqual(b32));

        // WriteBytes8/16 over max length throw ArgumentOutOfRangeException
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(new byte[300]).WriteBytes8(new byte[256]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(new byte[70_000]).WriteBytes16(new byte[65_536]));

        // ReadBytes32 > int.MaxValue rejects and rewinds
        ReadOnlySpan<byte> huge32 = stackalloc byte[] { 0x00, 0x00, 0x00, 0x80 };
        var rHuge = new PacketReader(huge32);
        Assert.False(rHuge.TryReadBytes32(out _));
        Assert.Equal(0, rHuge.Position);
        bool threw = false;
        try { _ = rHuge.ReadBytes32(); } catch (FormatException) { threw = true; }
        Assert.True(threw);
        Assert.Equal(0, rHuge.Position);
    }

    [Fact]
    public void Strings_EmptyNullUtf8_Boundaries_AndInvalidUtf8Rejected()
    {
        byte[] buf = new byte[140_000];
        var w = new PacketWriter(buf);
        w.WriteString16("hello 🌍");
        w.WriteString16(null);
        w.WriteString16OrNull(null);
        w.WriteString16OrNull(string.Empty);
        w.WriteString16OrNull("world");
        string maxOrNull = new('a', 65534);
        w.WriteString16OrNull(maxOrNull);

        var r = new PacketReader(w.WrittenSpan);
        Assert.True(r.TryReadString16(out var s1) && s1 == "hello 🌍");
        Assert.True(r.TryReadString16(out var s2) && s2 == string.Empty);
        Assert.True(r.TryReadString16OrNull(out var s3) && s3 is null);
        Assert.True(r.TryReadString16OrNull(out var s4) && s4 == string.Empty);
        Assert.True(r.TryReadString16OrNull(out var s5) && s5 == "world");
        Assert.True(r.TryReadString16OrNull(out var s6) && s6 == maxOrNull);
        Assert.Equal(0, r.Remaining);

        // 65535 bytes collides with null sentinel in WriteString16OrNull
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(new byte[70_000]).WriteString16OrNull(new string('a', 65535)));

        // Invalid UTF-8 rejected safely and position rewound
        ReadOnlySpan<byte> badUtf8 = stackalloc byte[] { 0x02, 0x00, 0xC0, 0xAF };
        var rBad = new PacketReader(badUtf8);
        Assert.False(rBad.TryReadString16(out _));
        Assert.Equal(0, rBad.Position);
        Assert.False(rBad.TryReadString16OrNull(out _));
        Assert.Equal(0, rBad.Position);

        bool t1 = false, t2 = false;
        try { _ = rBad.ReadString16(); } catch (FormatException) { t1 = true; }
        try { _ = rBad.ReadString16OrNull(); } catch (FormatException) { t2 = true; }
        Assert.True(t1 && t2);
        Assert.Equal(0, rBad.Position);

        // Truncated string rewinds
        ReadOnlySpan<byte> trunc = stackalloc byte[] { 0x05, 0x00, (byte)'a' };
        var rTrunc = new PacketReader(trunc);
        Assert.False(rTrunc.TryReadString16(out _));
        Assert.Equal(0, rTrunc.Position);
        bool t3 = false;
        try { _ = rTrunc.ReadString16(); } catch (EndOfStreamException) { t3 = true; }
        Assert.True(t3);
        Assert.Equal(0, rTrunc.Position);
    }

    [Fact]
    public void WriteString16_InsufficientBuffer_DoesNotPartiallyAdvancePosition()
    {
        byte[] buf = new byte[4];
        var w = new PacketWriter(buf);
        bool threw = false;
        try { w.WriteString16("too long"); } catch (InvalidOperationException) { threw = true; }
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
        int u32Mark = w.Reserve(4);
        w.WriteByte(0x55);
        w.BackfillUInt32(u32Mark, 0x11223344u);
        w.EndFrame16(frame);
        w.Align(8);

        Assert.Equal(0, w.Position % 8);
        w.Align(1); // no-op

        var r = new PacketReader(w.WrittenSpan);
        Assert.Equal((byte)0x01, r.ReadByte());
        Assert.Equal((ushort)5, r.ReadUInt16());
        Assert.Equal(0x11223344u, r.ReadUInt32());
        Assert.Equal((byte)0x55, r.ReadByte());
    }

    [Fact]
    public void NegativeCounts_AndInvalidAlign_ThrowArgumentOutOfRange()
    {
        byte[] buf = new byte[16];
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(buf).Reserve(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(buf).Skip(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(buf).Align(-4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(buf).Align(3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketWriter(buf).Align(0));

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new PacketReader(buf).ReadBytes(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PacketReader(buf).Skip(-1));
        Assert.False(new PacketReader(buf).CanRead(-1));
    }

    [Fact]
    public void TryRead_FuzzTruncatedBuffers_NeverThrow_AndRewindOnFailure()
    {
        var rng = new Random(42);
        byte[] data = new byte[32];
        for (int i = 0; i < 1000; i++)
        {
            int len = rng.Next(0, 16);
            rng.NextBytes(data.AsSpan(0, len));
            var r = new PacketReader(data.AsSpan(0, len));
            int pos = r.Position;
            if (!r.TryReadByte(out _)) Assert.Equal(pos, r.Position);
            pos = r.Position;
            if (!r.TryReadUInt16(out _)) Assert.Equal(pos, r.Position);
            pos = r.Position;
            if (!r.TryReadVarUInt32(out _)) Assert.Equal(pos, r.Position);
            pos = r.Position;
            if (!r.TryReadVarInt64(out _)) Assert.Equal(pos, r.Position);
            pos = r.Position;
            if (!r.TryReadBytes8(out _)) Assert.Equal(pos, r.Position);
            pos = r.Position;
            if (!r.TryReadBytes16(out _)) Assert.Equal(pos, r.Position);
            pos = r.Position;
            if (!r.TryReadBytes32(out _)) Assert.Equal(pos, r.Position);
            pos = r.Position;
            if (!r.TryReadString16OrNull(out _)) Assert.Equal(pos, r.Position);
        }
    }

    [Fact]
    public void PooledBuffer_Rent_ReturnsUsableOwner()
    {
        using var owner = PooledBuffer.Rent(256);
        Assert.True(owner.Memory.Length >= 256);
    }

    [Fact]
    public void Ensure_IntMaxOverflow_ThrowsInvalidOperationWithoutCorruptingPosition()
    {
        byte[] buf = new byte[16];
        var w = new PacketWriter(buf);
        w.WriteByte(0x01);

        bool skipThrew = false;
        try { w.Skip(int.MaxValue); } catch (InvalidOperationException) { skipThrew = true; }
        Assert.True(skipThrew);
        Assert.Equal(1, w.Position);

        bool reserveThrew = false;
        try { w.Reserve(int.MaxValue); } catch (InvalidOperationException) { reserveThrew = true; }
        Assert.True(reserveThrew);
        Assert.Equal(1, w.Position);
    }

    [Fact]
    public void WriteVarUInt32_InsufficientSpace_DoesNotPartiallyAdvancePosition()
    {
        byte[] buf = new byte[2];
        var w = new PacketWriter(buf);
        bool threw = false;
        try { w.WriteVarUInt32(uint.MaxValue); } catch (InvalidOperationException) { threw = true; }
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
    public void EndFrame16_DefaultAndOverflow_AndBackfillBounds_Throw()
    {
        byte[] buf = new byte[70_000];
        var w = new PacketWriter(buf);
        w.WriteUInt32(0x12345678u);

        bool endThrew = false;
        try { w.EndFrame16(default); } catch (InvalidOperationException) { endThrew = true; }
        Assert.True(endThrew);

        bool bf16 = false, bf32 = false;
        try { w.BackfillUInt16(4, 0x99); } catch (ArgumentOutOfRangeException) { bf16 = true; }
        try { w.BackfillUInt32(-1, 0x99); } catch (ArgumentOutOfRangeException) { bf32 = true; }
        Assert.True(bf16 && bf32);

        var big = w.BeginFrame16();
        w.Skip(65_536);
        bool overflowed = false;
        try { w.EndFrame16(big); } catch (OverflowException) { overflowed = true; }
        Assert.True(overflowed);
    }
}
