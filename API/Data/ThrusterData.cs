// -----------------------------------------------------------------------
// <copyright file="ThrusterData.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using SEUtilityTools.API.Enum;

namespace SEUtilityTools.API.Data
{
    public class ThrusterData
    {
        public required BlockData BaseBlock { get; set; }
        public ThrusterType Type { get; set; } = ThrusterType.Hydrogen;
        public float LiftForce { get; set; } = 0f;
    }
}