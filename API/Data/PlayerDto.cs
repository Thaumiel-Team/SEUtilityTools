// -----------------------------------------------------------------------
// <copyright file="PlayerDto.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using SEUtilityTools.API.Binary;

namespace SEUtilityTools.API.Data
{
    public class PlayerDto : IBinSerializable<PlayerDto>, ILegacyBinSerializable<PlayerDto>
    {
        public string Name { get; set; } = string.Empty;
        public int Score { get; set; }
        public TimeSpan Duration { get; set; }

        public void Write(ref BinWriter writer)
        {
            writer.WriteString(Name);
            writer.WriteInt32(Score);
            writer.WriteInt64(Duration.Ticks);
        }

        public static PlayerDto Read(ref BinReader reader) => new()
        {
            Name = reader.ReadString(),
            Score = reader.ReadInt32(),
            Duration = TimeSpan.FromTicks(reader.ReadInt64()),
        };

        public static PlayerDto ReadLegacy(Dictionary<string, object?> members) => new()
        {
            Name = LegacyValues.GetString(members, "Name"),
            Score = LegacyValues.GetInt32(members, "Score"),
            Duration = LegacyValues.GetTimeSpan(members, "Duration"),
        };
    }
}