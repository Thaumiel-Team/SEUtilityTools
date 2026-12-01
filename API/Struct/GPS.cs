// -----------------------------------------------------------------------
// <copyright file="GPS.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using SEUtilityTools.API.Binary;

namespace SEUtilityTools.API.Struct
{
    public struct GPS : IBinSerializable<GPS>, ILegacyBinSerializable<GPS>
    {
        public string Name { get; set; }
        public Vector3 Coordinates { get; set; }

        public GPS(string name, float x, float y, float z)
        {
            Name = name;
            Coordinates = new Vector3(x, y, z);
        }

        public GPS(string name, Vector3 coordinates)
        {
            Name = name;
            Coordinates = coordinates;
        }

        /// <summary>
        /// Returns the GPS coordinates in the Space Engineers format.
        /// </summary>
        public override string ToString() =>
            string.Create(CultureInfo.InvariantCulture, $"GPS:{Name}:{Coordinates.X}:{Coordinates.Y}:{Coordinates.Z}");

        public void Write(ref BinWriter writer)
        {
            writer.WriteString(Name);
            Coordinates.Write(ref writer);
        }

        public static GPS Read(ref BinReader reader) => new()
        {
            Name = reader.ReadString(),
            Coordinates = Vector3.Read(ref reader),
        };

        public static GPS ReadLegacy(Dictionary<string, object?> members)
        {
            string name = LegacyValues.GetString(members, "Name");
            Vector3 coordinates = LegacyValues.GetObject(members, "Coordinates") is { } coordinateValues
                ? Vector3.ReadLegacy(coordinateValues)
                : default;

            return new GPS(name, coordinates);
        }
    }
}