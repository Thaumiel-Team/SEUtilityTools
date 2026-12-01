// -----------------------------------------------------------------------
// <copyright file="ServerDataDto.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using SEUtilityTools.API.Binary;

namespace SEUtilityTools.API.Data
{
    public class ServerDataDto : IBinSerializable<ServerDataDto>, ILegacyBinSerializable<ServerDataDto>
    {
        public string Name { get; set; } = string.Empty;
        public int PlayerCount { get; set; }
        public int MaxPlayers { get; set; }
        public string Ip { get; set; } = string.Empty;
        public int Port { get; set; }
        public List<PlayerDto> Players { get; set; } = [];

        public void Write(ref BinWriter writer)
        {
            writer.WriteString(Name);
            writer.WriteInt32(PlayerCount);
            writer.WriteInt32(MaxPlayers);
            writer.WriteString(Ip);
            writer.WriteInt32(Port);

            writer.WriteInt32(Players.Count);
            foreach (PlayerDto player in Players)
                player.Write(ref writer);
        }

        public static ServerDataDto Read(ref BinReader reader)
        {
            string name = reader.ReadString();
            int playerCount = reader.ReadInt32();
            int maxPlayers = reader.ReadInt32();
            string ip = reader.ReadString();
            int port = reader.ReadInt32();

            int count = reader.ReadCount();
            List<PlayerDto> players = new(count);
            for (int i = 0; i < count; i++)
                players.Add(PlayerDto.Read(ref reader));

            return new ServerDataDto
            {
                Name = name,
                PlayerCount = playerCount,
                MaxPlayers = maxPlayers,
                Ip = ip,
                Port = port,
                Players = players,
            };
        }

        public static ServerDataDto ReadLegacy(Dictionary<string, object?> members) => new()
        {
            Name = LegacyValues.GetString(members, "Name"),
            PlayerCount = LegacyValues.GetInt32(members, "PlayerCount"),
            MaxPlayers = LegacyValues.GetInt32(members, "MaxPlayers"),
            Ip = LegacyValues.GetString(members, "Ip"),
            Port = LegacyValues.GetInt32(members, "Port"),
            Players = LegacyValues.GetList(members, "Players", PlayerDto.ReadLegacy),
        };
    }
}