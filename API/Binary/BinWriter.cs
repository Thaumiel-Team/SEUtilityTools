// -----------------------------------------------------------------------
// <copyright file="BinWriter.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;

namespace SEUtilityTools.API.Binary;

public ref struct BinWriter
{
    private readonly ArrayBufferWriter<byte> _buffer;

    public BinWriter(int initialCapacity = 256)
    {
        _buffer = new ArrayBufferWriter<byte>(initialCapacity < 16 ? 16 : initialCapacity);
    }

    public readonly ReadOnlySpan<byte> WrittenSpan => _buffer.WrittenSpan;

    public readonly int Length => _buffer.WrittenCount;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteByte(byte value)
    {
        Span<byte> span = _buffer.GetSpan(1);
        span[0] = value;
        _buffer.Advance(1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteBoolean(bool value) => WriteByte(value ? (byte)1 : (byte)0);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteInt32(int value)
    {
        Span<byte> span = _buffer.GetSpan(sizeof(int));
        BinaryPrimitives.WriteInt32LittleEndian(span, value);
        _buffer.Advance(sizeof(int));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteUInt32(uint value)
    {
        Span<byte> span = _buffer.GetSpan(sizeof(uint));
        BinaryPrimitives.WriteUInt32LittleEndian(span, value);
        _buffer.Advance(sizeof(uint));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteInt64(long value)
    {
        Span<byte> span = _buffer.GetSpan(sizeof(long));
        BinaryPrimitives.WriteInt64LittleEndian(span, value);
        _buffer.Advance(sizeof(long));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteUInt64(ulong value)
    {
        Span<byte> span = _buffer.GetSpan(sizeof(ulong));
        BinaryPrimitives.WriteUInt64LittleEndian(span, value);
        _buffer.Advance(sizeof(ulong));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteSingle(float value) => WriteInt32(BitConverter.SingleToInt32Bits(value));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly void WriteDouble(double value) => WriteInt64(BitConverter.DoubleToInt64Bits(value));

    public readonly void WriteString(string? value)
    {
        value ??= string.Empty;

        int byteCount = Encoding.UTF8.GetByteCount(value);
        Write7BitEncodedInt(byteCount);
        if (byteCount == 0)
            return;

        Span<byte> span = _buffer.GetSpan(byteCount);
        Encoding.UTF8.GetBytes(value, span);
        _buffer.Advance(byteCount);
    }

    public readonly byte[] ToArray() => _buffer.WrittenSpan.ToArray();

    private readonly void Write7BitEncodedInt(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);

        uint remaining = (uint)value;
        while (remaining >= 0x80)
        {
            WriteByte((byte)(remaining | 0x80));
            remaining >>= 7;
        }

        WriteByte((byte)remaining);
    }
}
