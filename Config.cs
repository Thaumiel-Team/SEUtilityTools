// -----------------------------------------------------------------------
// <copyright file="Config.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools
{
    public class Config
    {
        public bool Debug { get; set; } = false;
        public bool ConvertIconsOnStart { get; set; } = true;
        public bool AutoErrorUpload { get; set; } = true;
        public string IconLocation { get; set; } = string.Empty;
        public string BlockLocation { get; set; } = string.Empty;

#if WINDOWS
        public string SpaceEngineersDirectory { get; set; } = @"C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers";
#else
        public string SpaceEngineersDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".steam", "steam", "steamapps", "common", "SpaceEngineers");
#endif
    }
}