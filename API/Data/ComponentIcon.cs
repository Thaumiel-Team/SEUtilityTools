// -----------------------------------------------------------------------
// <copyright file="ComponentIcon.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Data
{
    public class ComponentIcon
    {
        public Dictionary<string, string> NameToPath { get; set; } = [];

        public string Name { get; set; } = string.Empty;
        public string IconPath { get; set; } = string.Empty;
    }
}