// -----------------------------------------------------------------------
// <copyright file="InventoryItemData.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Data
{
    public class InventoryItemData
    {
        public string Kind { get; set; } = string.Empty;
        public string SubtypeId { get; set; } = string.Empty;
        public double Amount { get; set; }

        public string Key => $"{Kind}/{SubtypeId}";
    }
}