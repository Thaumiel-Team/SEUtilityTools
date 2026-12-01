// -----------------------------------------------------------------------
// <copyright file="LegacyBinReader.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Text;
using SEUtilityTools.API.Data;
using SEUtilityTools.API.Enum;

namespace SEUtilityTools.API.Binary;

internal static class LegacyBinReader
{
    private const uint GenericMagic = 0x314E4942; // "BIN1"
    private const int LegacyFormatVersion = 1;
    private const int MaxEntries = 10_000_000;
    private const int MaxDepth = 64;

    public static bool TryRead<T>(byte[] bytes, out T? value) where T : class, ILegacyBinSerializable<T>
    {
        value = null;
        try
        {
            using MemoryStream stream = new(bytes, writable: false);
            using BinaryReader reader = new(stream, Encoding.UTF8);

            uint magic = reader.ReadUInt32();
            if (magic != GenericMagic)
                return false;

            int version = reader.ReadInt32();
            if (version != LegacyFormatVersion)
                return false;

            string? typeName = null;
            object? root = ReadValue(reader, 0, ref typeName);
            if (root is not Dictionary<string, object?> members)
                return false;

            if (typeName is not null && !MatchesType<T>(typeName))
                return false;

            value = T.ReadLegacy(members);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Reads the older, compact per-block cache format written by early SEUtilityTools versions. 
    /// It only contains the fields the old block model had: Name, GridSize, IconPath, PCU and Material.
    /// </summary>
    public static bool TryReadLegacyBlockCache(byte[] bytes, out BlockData? block)
    {
        const uint legacyMagic = 0x54554553; // "SEUT"
        block = null;
        try
        {
            using MemoryStream stream = new(bytes, writable: false);
            using BinaryReader reader = new(stream, Encoding.UTF8);

            uint magic = reader.ReadUInt32();
            if (magic != legacyMagic)
                return false;

            int version = reader.ReadInt32();
            if (version != 1)
                return false;

            string name = reader.ReadString();
            _ = reader.ReadString();
            string gridSize = reader.ReadString();
            string iconPath = reader.ReadString();
            int pcu = reader.ReadInt32();

            int materialCount = reader.ReadInt32();
            CheckCount(materialCount);
            Dictionary<string, int> material = new(materialCount, StringComparer.Ordinal);
            for (int i = 0; i < materialCount; i++)
            {
                string component = reader.ReadString();
                material[component] = reader.ReadInt32();
            }

            block = new BlockData
            {
                Name = name,
                GridSize = gridSize,
                IconPath = iconPath,
                PCU = pcu,
                Material = material,
            };
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static object? ReadValue(BinaryReader reader, int depth, ref string? runtimeTypeName)
    {
        if (depth > MaxDepth)
            throw new InvalidDataException("Legacy bin nesting is too deep.");

        BinKind kind = (BinKind)reader.ReadByte();
        switch (kind)
        {
            case BinKind.Null:
                return null;

            case BinKind.Bool:
                return reader.ReadBoolean();

            case BinKind.Byte:
                return reader.ReadByte();

            case BinKind.SByte:
                return reader.ReadSByte();

            case BinKind.Int16:
                return reader.ReadInt16();

            case BinKind.UInt16:
                return reader.ReadUInt16();

            case BinKind.Int32:
                return reader.ReadInt32();

            case BinKind.UInt32:
                return reader.ReadUInt32();

            case BinKind.Int64:
                return reader.ReadInt64();

            case BinKind.UInt64:
                return reader.ReadUInt64();

            case BinKind.Float:
                return reader.ReadSingle();

            case BinKind.Double:
                return reader.ReadDouble();

            case BinKind.Decimal:
                return reader.ReadDecimal();

            case BinKind.Char:
                return reader.ReadChar();

            case BinKind.String:
            case BinKind.Uri:
                return reader.ReadString();

            case BinKind.DateTime:
            {
                long ticks = reader.ReadInt64();
                DateTimeKind dateTimeKind = (DateTimeKind)reader.ReadByte();
                return new DateTime(ticks, dateTimeKind);
            }

            case BinKind.TimeSpan:
                return new TimeSpan(reader.ReadInt64());

            case BinKind.Guid:
                return new Guid(ReadBytesExact(reader, 16));

            case BinKind.DateTimeOffset:
            {
                long ticks = reader.ReadInt64();
                short offsetMinutes = reader.ReadInt16();
                return new DateTimeOffset(ticks, TimeSpan.FromMinutes(offsetMinutes));
            }

            case BinKind.ByteArray:
            {
                int length = reader.ReadInt32();
                CheckCount(length);
                return ReadBytesExact(reader, length);
            }

            case BinKind.List:
            {
                int count = reader.ReadInt32();
                CheckCount(count);
                List<object?> items = new(count);
                for (int i = 0; i < count; i++)
                    items.Add(ReadValue(reader, depth + 1, ref runtimeTypeName));
                return items;
            }

            case BinKind.Dictionary:
            {
                int count = reader.ReadInt32();
                CheckCount(count);
                Dictionary<object, object?> entries = new(count);
                for (int i = 0; i < count; i++)
                {
                    object? key = ReadValue(reader, depth + 1, ref runtimeTypeName);
                    object? item = ReadValue(reader, depth + 1, ref runtimeTypeName);
                    if (key is not null)
                        entries[key] = item;
                }
                return entries;
            }

            case BinKind.Object:
            {
                int count = reader.ReadInt32();
                CheckCount(count);
                Dictionary<string, object?> members = new(count, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < count; i++)
                {
                    string name = reader.ReadString();
                    members[name] = ReadValue(reader, depth + 1, ref runtimeTypeName);
                }
                return members;
            }

            case BinKind.RuntimeTyped:
            {
                string name = reader.ReadString();
                runtimeTypeName ??= name;
                return ReadValue(reader, depth + 1, ref runtimeTypeName);
            }

            default:
                throw new InvalidDataException($"Unknown legacy bin kind tag {(byte)kind}.");
        }
    }

    private static bool MatchesType<T>(string assemblyQualifiedName)
    {
        int comma = assemblyQualifiedName.IndexOf(',');
        string typePart = (comma >= 0 ? assemblyQualifiedName[..comma] : assemblyQualifiedName).Trim();

        return string.Equals(typePart, typeof(T).FullName, StringComparison.Ordinal) || string.Equals(typePart, typeof(T).Name, StringComparison.Ordinal);
    }

    private static void CheckCount(int count)
    {
        if (count < 0 || count > MaxEntries)
            throw new InvalidDataException($"Invalid legacy bin collection count: {count}.");
    }

    private static byte[] ReadBytesExact(BinaryReader reader, int count)
    {
        if (count < 0)
            throw new InvalidDataException($"Invalid byte length: {count}.");

        byte[] buffer = reader.ReadBytes(count);
        if (buffer.Length != count)
            throw new InvalidDataException($"Truncated bin file (expected {count} bytes, got {buffer.Length}).");

        return buffer;
    }
}