// -----------------------------------------------------------------------
// <copyright file="VersionInfo.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace SEUtilityTools.API.NET
{
    public class VersionInfo
    {
        public Version Version { get; set; } = new();

        [JsonIgnore]
        public string Tag => Version?.ToString() ?? string.Empty;
    }
}