// -----------------------------------------------------------------------
// <copyright file="BlockData.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using SEUtilityTools.API.Binary;

namespace SEUtilityTools.API.Data
{
    public class BlockData : IBinSerializable<BlockData>, ILegacyBinSerializable<BlockData>
    {
        public string Name {  get; set; } = string.Empty;
        public string SubtypeId { get; set; } = string.Empty;
        public string DefinitionKind { get; set; } = string.Empty;
        public string DLCType { get; set; } = string.Empty;
        public string GridSize { get; set; } = string.Empty;
        public string IconPath { get; set; } = string.Empty;
        public int PCU { get; set; }
        public int SizeX { get; set; }
        public int SizeY { get; set; }
        public int SizeZ { get; set; }
        public double InvSizeX { get; set; }
        public double InvSizeY { get; set; }
        public double InvSizeZ { get; set; }
        public Dictionary<string, int> Material { get; set; }  = [];

        /// <summary>
        /// Idle draw in MW. Charge rate for batteries.
        /// </summary>
        public double RequiredPowerInput { get; set; }

        /// <summary>
        /// Additional draw in MW when active.
        /// </summary>
        public double OperationalPowerConsumption { get; set; }

        /// <summary>
        /// Rated output in MW.
        /// </summary>
        public double MaxPowerOutput { get; set; }

        /// <summary>
        /// Energy storage in MWh.
        /// </summary>
        public double MaxStoredPower { get; set; }

        /// <summary>
        /// Thruster idle draw in MW.
        /// </summary>
        public double ThrusterMaxPowerConsumption { get; set; }

        /// <summary>
        /// Thruster min draw in MW.
        /// </summary>
        public double ThrusterMinPowerConsumption { get; set; }

        public void Write(ref BinWriter writer)
        {
            writer.WriteString(Name);
            writer.WriteString(SubtypeId);
            writer.WriteString(DefinitionKind);
            writer.WriteString(DLCType);
            writer.WriteString(GridSize);
            writer.WriteString(IconPath);

            writer.WriteInt32(PCU);
            writer.WriteInt32(SizeX);
            writer.WriteInt32(SizeY);
            writer.WriteInt32(SizeZ);

            writer.WriteDouble(InvSizeX);
            writer.WriteDouble(InvSizeY);
            writer.WriteDouble(InvSizeZ);

            writer.WriteInt32(Material.Count);
            foreach ((string key, int value) in Material)
            {
                writer.WriteString(key);
                writer.WriteInt32(value);
            }

            writer.WriteDouble(RequiredPowerInput);
            writer.WriteDouble(OperationalPowerConsumption);
            writer.WriteDouble(MaxPowerOutput);
            writer.WriteDouble(MaxStoredPower);
            writer.WriteDouble(ThrusterMaxPowerConsumption);
            writer.WriteDouble(ThrusterMinPowerConsumption);
        }

        public static BlockData Read(ref BinReader reader)
        {
            BlockData block = new()
            {

                Name = reader.ReadString(),
                SubtypeId = reader.ReadString(),
                DefinitionKind = reader.ReadString(),
                DLCType = reader.ReadString(),
                GridSize = reader.ReadString(),
                IconPath = reader.ReadString(),
                PCU = reader.ReadInt32(),
                SizeX = reader.ReadInt32(),
                SizeY = reader.ReadInt32(),
                SizeZ = reader.ReadInt32(),
                InvSizeX = reader.ReadDouble(),
                InvSizeY = reader.ReadDouble(),
                InvSizeZ = reader.ReadDouble(),
                Material = BinCollections.ReadInt32Dictionary(ref reader),
                RequiredPowerInput = reader.ReadDouble(),
                OperationalPowerConsumption = reader.ReadDouble(),
                MaxPowerOutput = reader.ReadDouble(),
                MaxStoredPower = reader.ReadDouble(),
                ThrusterMaxPowerConsumption = reader.ReadDouble(),
                ThrusterMinPowerConsumption = reader.ReadDouble()
            };
            return block;
        }

        public static BlockData ReadLegacy(Dictionary<string, object?> members) => new()
        {
            Name = LegacyValues.GetString(members, "Name"),
            SubtypeId = LegacyValues.GetString(members, "SubtypeId"),
            DefinitionKind = LegacyValues.GetString(members, "DefinitionKind"),
            DLCType = LegacyValues.GetString(members, "DLCType"),
            GridSize = LegacyValues.GetString(members, "GridSize"),
            IconPath = LegacyValues.GetString(members, "IconPath"),
            PCU = LegacyValues.GetInt32(members, "PCU"),
            SizeX = LegacyValues.GetInt32(members, "SizeX"),
            SizeY = LegacyValues.GetInt32(members, "SizeY"),
            SizeZ = LegacyValues.GetInt32(members, "SizeZ"),
            InvSizeX = LegacyValues.GetDouble(members, "InvSizeX"),
            InvSizeY = LegacyValues.GetDouble(members, "InvSizeY"),
            InvSizeZ = LegacyValues.GetDouble(members, "InvSizeZ"),
            Material = LegacyValues.GetInt32Dictionary(members, "Material"),
            RequiredPowerInput = LegacyValues.GetDouble(members, "RequiredPowerInput"),
            OperationalPowerConsumption = LegacyValues.GetDouble(members, "OperationalPowerConsumption"),
            MaxPowerOutput = LegacyValues.GetDouble(members, "MaxPowerOutput"),
            MaxStoredPower = LegacyValues.GetDouble(members, "MaxStoredPower"),
            ThrusterMaxPowerConsumption = LegacyValues.GetDouble(members, "ThrusterMaxPowerConsumption"),
            ThrusterMinPowerConsumption = LegacyValues.GetDouble(members, "ThrusterMinPowerConsumption"),
        };
    }
}