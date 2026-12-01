// -----------------------------------------------------------------------
// <copyright file="BinCollections.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Binary;

public static class BinCollections
{
    public static Dictionary<string, string> ReadStringDictionary(ref BinReader reader)
    {
        int count = reader.ReadCount();
        Dictionary<string, string> values = new(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string key = reader.ReadString();
            values[key] = reader.ReadString();
        }

        return values;
    }

    public static Dictionary<string, int> ReadInt32Dictionary(ref BinReader reader)
    {
        int count = reader.ReadCount();
        Dictionary<string, int> values = new(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string key = reader.ReadString();
            values[key] = reader.ReadInt32();
        }

        return values;
    }
}