// -----------------------------------------------------------------------
// <copyright file="BinSerializer.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Binary
{
    public static class BinSerializer
    {
        private const uint GenericMagic = 0x314E4942; // "BIN1"
        private const int GenericFormatVersion = 3;
        private const byte RootSingle = 1;
        private const byte RootList = 2;
        private const int MaxEntries = 10_000_000;

        /// <summary>
        /// Serializes a single, statically known value.
        /// </summary>
        public static byte[] Serialize<T>(T value) where T : IBinSerializable<T>
        {
            ArgumentNullException.ThrowIfNull(value);

            BinWriter writer = new(256);
            WriteHeader(ref writer, RootSingle, typeof(T).Name);
            value.Write(ref writer);
            return writer.ToArray();
        }

        /// <summary>
        /// Non-generic root serialize using the runtime type.
        /// Used by <see cref="Interface.PageData.ToBytes"/> so page data subtypes keep their type name in the file.
        /// </summary>
        public static byte[] Serialize(object value)
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value is not IBinWritable writable)
                throw new ArgumentException($"Type '{value.GetType().FullName}' is not bin serializable.", nameof(value));

            BinWriter writer = new(256);
            WriteHeader(ref writer, RootSingle, value.GetType().Name);
            writable.Write(ref writer);
            return writer.ToArray();
        }

        public static byte[] SerializeList<T>(IReadOnlyList<T> values) where T : IBinSerializable<T>
        {
            ArgumentNullException.ThrowIfNull(values);
            CheckCount(values.Count);

            BinWriter writer = new(EstimateCapacity(values.Count));
            WriteHeader(ref writer, RootList, typeof(T).Name);
            writer.WriteInt32(values.Count);

            for (int i = 0; i < values.Count; i++)
            {
                T item = values[i]??throw new InvalidDataException($"Cannot serialize a null list item at index {i}.");
                item.Write(ref writer);
            }

            return writer.ToArray();
        }

        public static T Deserialize<T>(byte[] bytes) where T : IBinSerializable<T>
        {
            ArgumentNullException.ThrowIfNull(bytes);

            BinReader reader = new(bytes);
            ReadHeader(ref reader, RootSingle, typeof(T).Name);
            return T.Read(ref reader);
        }

        public static bool TryDeserialize<T>(byte[] bytes, out T value) where T : IBinSerializable<T>
        {
            value = default!;
            try
            {
                value = Deserialize<T>(bytes);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static List<T> DeserializeList<T>(byte[] bytes) where T : IBinSerializable<T>
        {
            ArgumentNullException.ThrowIfNull(bytes);

            BinReader reader = new(bytes);
            ReadHeader(ref reader, RootList, typeof(T).Name);

            int count = reader.ReadCount();
            List<T> values = new(count);
            for (int i = 0; i < count; i++)
                values.Add(T.Read(ref reader));

            return values;
        }

        public static bool TryDeserializeList<T>(byte[] bytes, out List<T>? values) where T : IBinSerializable<T>
        {
            values = null;
            try
            {
                values = DeserializeList<T>(bytes);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void SerializeToFile<T>(string path, T value) where T : IBinSerializable<T>
        {
            ArgumentNullException.ThrowIfNull(value);

            BinWriter writer = new(256);
            WriteHeader(ref writer, RootSingle, typeof(T).Name);
            value.Write(ref writer);
            WriteFile(path, writer.WrittenSpan);
        }

        public static void SerializeListToFile<T>(string path, IReadOnlyList<T> values) where T : IBinSerializable<T>
        {
            ArgumentNullException.ThrowIfNull(values);
            CheckCount(values.Count);

            BinWriter writer = new(EstimateCapacity(values.Count));
            WriteHeader(ref writer, RootList, typeof(T).Name);
            writer.WriteInt32(values.Count);

            for (int i = 0; i < values.Count; i++)
            {
                T item = values[i]??throw new InvalidDataException($"Cannot serialize a null list item at index {i}.");
                item.Write(ref writer);
            }

            WriteFile(path, writer.WrittenSpan);
        }

        public static T DeserializeFromFile<T>(string path) where T : IBinSerializable<T>
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Bin file not found: {path}", path);

            return Deserialize<T>(ReadFileBytes(path));
        }

        public static List<T> DeserializeListFromFile<T>(string path) where T : IBinSerializable<T>
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Bin file not found: {path}", path);

            return DeserializeList<T>(ReadFileBytes(path));
        }

        public static bool TryDeserializeFromFile<T>(string path, out T value) where T : IBinSerializable<T>
        {
            value = default!;
            try
            {
                if (!File.Exists(path))
                    return false;

                value = Deserialize<T>(ReadFileBytes(path));
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryDeserializeListFromFile<T>(string path, out List<T>? values) where T : IBinSerializable<T>
        {
            values = null;
            try
            {
                if (!File.Exists(path))
                    return false;

                values = DeserializeList<T>(ReadFileBytes(path));
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void WriteHeader(ref BinWriter writer, byte rootKind, string typeName)
        {
            writer.WriteUInt32(GenericMagic);
            writer.WriteInt32(GenericFormatVersion);
            writer.WriteByte(rootKind);
            writer.WriteString(typeName);
        }

        private static void ReadHeader(ref BinReader reader, byte expectedRootKind, string expectedTypeName)
        {
            uint magic = reader.ReadUInt32();
            if (magic != GenericMagic)
                throw new InvalidDataException($"Invalid bin file (bad magic 0x{magic:X8}).");

            int version = reader.ReadInt32();
            if (version != GenericFormatVersion)
                throw new InvalidDataException($"Unsupported bin version: {version}.");

            byte rootKind = reader.ReadByte();
            if (rootKind != expectedRootKind)
                throw new InvalidDataException($"Unexpected bin root kind {rootKind} (expected {expectedRootKind}).");

            string typeName = reader.ReadString();
            if (!string.Equals(typeName, expectedTypeName, StringComparison.Ordinal))
                throw new InvalidDataException($"Bin payload type '{typeName}' does not match '{expectedTypeName}'.");
        }

        private static byte[] ReadFileBytes(string path)
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024, FileOptions.SequentialScan);
            long length = stream.Length;
            if (length < 0 || length > int.MaxValue)
                throw new InvalidDataException($"Bin file is too large: {length} bytes.");

            byte[] bytes = GC.AllocateUninitializedArray<byte>((int)length);
            stream.ReadExactly(bytes);
            return bytes;
        }

        private static void WriteFile(string path, ReadOnlySpan<byte> bytes)
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string tempPath = path + ".tmp";
            try
            {
                using (FileStream stream = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, FileOptions.SequentialScan))
                    stream.Write(bytes);

                File.Move(tempPath, path, overwrite: true);
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath))
                        File.Delete(tempPath);
                }
                catch
                {
                }

                throw;
            }
        }

        private static int EstimateCapacity(int count)
        {
            long estimate = 256L + (long)count * 24L;
            return (int)Math.Min(estimate, 16L * 1024 * 1024);
        }

        private static void CheckCount(int count)
        {
            if (count < 0 || count > MaxEntries)
                throw new InvalidDataException($"Invalid bin collection count: {count}.");
        }
    }
}