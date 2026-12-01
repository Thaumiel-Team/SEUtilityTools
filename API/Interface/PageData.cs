// -----------------------------------------------------------------------
// <copyright file="PageData.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using SEUtilityTools.API.Binary;

namespace SEUtilityTools.API.Interface
{
    public abstract class PageData : IBinWritable
    {
        public abstract void Write(ref BinWriter writer);

        public byte[] ToBytes() =>
            BinSerializer.Serialize((object)this);

        public static T FromBytes<T>(byte[] bytes) where T : PageData, IBinSerializable<T>, ILegacyBinSerializable<T>
        {
            if (BinSerializer.TryDeserialize(bytes, out T value))
                return value;

            if (LegacyBinReader.TryRead(bytes, out T? legacy) && legacy is not null)
                return legacy;

            throw new InvalidDataException($"Deserialization of '{typeof(T).FullName}' failed.");
        }
    }
}