// -----------------------------------------------------------------------
// <copyright file="ItemData.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Data
{
    public class ItemData
    {
        public string SubtypeId { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public double MassKg { get; set; }
        public double VolumeLiters { get; set; }
        
        public string Key => $"{Kind}/{SubtypeId}";
        public string Display => $"{SubtypeId} ({Kind}) - {MassKg} kg / {VolumeLiters} L";
    }
}