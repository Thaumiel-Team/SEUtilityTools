// -----------------------------------------------------------------------
// <copyright file="IBinSerializable.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Binary;

/// <summary>
/// Implemented by any type that can be written by <see cref="BinSerializer"/>.
/// </summary>
public interface IBinWritable
{
    void Write(ref BinWriter writer);
}

/// <summary>
/// Implement this on a type to make it loadable through <see cref="BinSerializer"/>.
/// </summary>
public interface IBinSerializable<TSelf> : IBinWritable where TSelf : IBinSerializable<TSelf>
{
    static abstract TSelf Read(ref BinReader reader);
}

/// <summary>
/// Optional second contract used only to migrate files written by the old reflection-based serializer.
/// Implementations map the parsed legacy object tree to their strongly typed representation.
/// </summary>
public interface ILegacyBinSerializable<TSelf> where TSelf : ILegacyBinSerializable<TSelf>
{
    static abstract TSelf ReadLegacy(Dictionary<string, object?> members);
}
