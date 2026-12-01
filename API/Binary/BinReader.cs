// -----------------------------------------------------------------------
// <copyright file="BinReader.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;

namespace SEUtilityTools.API.Binary;

public ref struct BinReader
{
    public const int MaxEntries = 10_000_000;

    private readonly ReadOnlySpan<byte> _data;
    private int _offset;

    public BinReader(ReadOnlySpan<byte> data)
    {
        _data = data;
        _offset = 0;
    }

    public readonly int Remaining => _data.Length - _offset;

    public readonly bool End => _offset >= _data.Length;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public byte ReadByte()
    {
        Ensure(1);
        return _data[_offset++];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ReadBoolean() => ReadByte() != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadInt32()
    {
        Ensure(sizeof(int));
        int value = BinaryPrimitives.ReadInt32LittleEndian(_data.Slice(_offset, sizeof(int)));
        _offset += sizeof(int);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint ReadUInt32()
    {
        Ensure(sizeof(uint));
        uint value = BinaryPrimitives.ReadUInt32LittleEndian(_data.Slice(_offset, sizeof(uint)));
        _offset += sizeof(uint);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadInt64()
    {
        Ensure(sizeof(long));
        long value = BinaryPrimitives.ReadInt64LittleEndian(_data.Slice(_offset, sizeof(long)));
        _offset += sizeof(long);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong ReadUInt64()
    {
        Ensure(sizeof(ulong));
        ulong value = BinaryPrimitives.ReadUInt64LittleEndian(_data.Slice(_offset, sizeof(ulong)));
        _offset += sizeof(ulong);
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float ReadSingle() => BitConverter.Int32BitsToSingle(ReadInt32());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double ReadDouble() => BitConverter.Int64BitsToDouble(ReadInt64());

    public int ReadCount()
    {
        int count = ReadInt32();
        if (count < 0 || count > MaxEntries)
            throw new InvalidDataException($"Invalid bin collection count: {count}.");

        return count;
    }

    public string ReadString()
    {
        int byteCount = Read7BitEncodedInt();
        Ensure(byteCount);

        string value = Encoding.UTF8.GetString(_data.Slice(_offset, byteCount));
        _offset += byteCount;
        return value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly void Ensure(int count)
    {
        if (count < 0 || _offset > _data.Length - count)
            throw new InvalidDataException("Truncated bin file (unexpected end of stream).");
    }

    private int Read7BitEncodedInt()
    {
        int result = 0;
        int shift = 0;

        for (int i = 0; i < 5; i++)
        {
            byte current = ReadByte();
            result |= (current & 0x7F) << shift;

            if ((current & 0x80) == 0)
            {
                if (result < 0)
                    throw new InvalidDataException("Invalid bin string length.");

                return result;
            }

            shift += 7;
        }

        throw new InvalidDataException("Invalid bin string length.");
    }
}