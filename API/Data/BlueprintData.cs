// -----------------------------------------------------------------------
// <copyright file="BlueprintData.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia.Media.Imaging;

namespace SEUtilityTools.API.Data
{
    public class BlueprintData
    {
        public required Bitmap Icon { get; set; }
        public string Folder { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public List<BlockData> Blocks { get; set; } = [];
        public List<PlacedBlock> PlacedBlocks { get; set; } = [];
        public int TotalPCU { get; set; }
        public int BlockCount { get; set; }
    }
}