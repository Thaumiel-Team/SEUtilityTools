// -----------------------------------------------------------------------
// <copyright file="PlacedBlock.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Data
{
    public class PlacedBlock
    {
        public required BlockData Block { get; set; }
        public string Forward { get; set; } = "Forward";
        public string Up { get; set; } = "Up";
        public int GridIndex { get; set; }

        public IReadOnlyList<InventoryItemData> InventoryItems { get; set; } = [];
        
        public double InventoryVolumeM3 { get; set; }

        public bool PushesUp
            => Forward.Equals("Down", StringComparison.OrdinalIgnoreCase);
    }
}