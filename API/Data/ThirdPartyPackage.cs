// -----------------------------------------------------------------------
// <copyright file="ThirdPartyPackage.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

namespace SEUtilityTools.API.Data
{
    public sealed record ThirdPartyPackage(string Package, string Version, string License, string Copyright, string RepoUrl)
    {
        public static IReadOnlyList<ThirdPartyPackage> All { get; } =
        [
            new("Ab4d.SharpEngine", "4.0.9594", "Commercial (Ab4d EULA)", "Copyright (c) 2026 AB4D d.o.o.", "https://www.ab4d.com/SharpEngine.aspx"),
            new("Ab4d.SharpEngine.AvaloniaUI", "4.0.9594", "Commercial (Ab4d EULA)", "Copyright (c) 2026 AB4D d.o.o.", "https://www.ab4d.com/SharpEngine.aspx"),
            new("Avalonia", "12.1.6", "MIT", "Copyright 2013-2026 The AvaloniaUI Project", "https://github.com/AvaloniaUI/Avalonia"),
            new("Avalonia.Desktop", "12.1.6", "MIT", "Copyright 2013-2026 The AvaloniaUI Project", "https://github.com/AvaloniaUI/Avalonia"),
            new("Avalonia.Themes.Fluent", "12.1.6", "MIT", "Copyright 2013-2026 The AvaloniaUI Project", "https://github.com/AvaloniaUI/Avalonia"),
            new("Avalonia.Fonts.Inter", "12.1.6", "MIT", "Copyright 2013-2026 The AvaloniaUI Project", "https://github.com/AvaloniaUI/Avalonia"),
            new("Avalonia.Controls.WebView", "12.1.2", "MIT", "Copyright 2019-2026 AvaloniaUI OÜ", "https://avaloniaui.net/"),
            new("MessageBox.Avalonia", "3.3.1.1", "MIT", "Copyright (c) Lary", "https://github.com/CreateLab/MessageBox.Avalonia"),
            new("Optris.Icons.Avalonia", "12.1.0", "MIT", "Optris GmbH, original by Sebastian Rumohr (Projektanker GmbH)", "https://github.com/Optris/Optris.Icons.Avalonia"),
            new("Optris.Icons.Avalonia.FontAwesome", "12.1.0", "MIT", "Optris GmbH, original by Sebastian Rumohr (Projektanker GmbH)", "https://github.com/Optris/Optris.Icons.Avalonia"),
            new("SkiaSharp", "4.156.0", "MIT", "Copyright (c) Microsoft Corporation", "https://github.com/mono/SkiaSharp"),
            new("SkiaSharp.NativeAssets.Win32", "4.156.0", "MIT", "Copyright (c) Microsoft Corporation", "https://github.com/mono/SkiaSharp"),
            new("SkiaSharp.NativeAssets.Linux", "4.156.0", "MIT", "Copyright (c) Microsoft Corporation", "https://github.com/mono/SkiaSharp"),
            new("BCnEncoder.Net", "2.3.0", "MIT OR Unlicense", "Copyright (c) Nominom", "https://github.com/Nominom/BCnEncoder.NET"),
            new("YamlDotNet", "17.1.0", "MIT", "Copyright (c) Antoine Aubry and contributors", "https://github.com/aaubry/YamlDotNet"),
            new("Okolni.Source.Query", "2.1.0", "LGPL-3.0-or-later", "Copyright (c) Florian Adler", "https://github.com/Florian2406/Okolni-Source-Query"),
            new("Tmds.DBus.Protocol", "0.94.2", "MIT", "Copyright (c) Tom Deseyn", "https://github.com/tmds/Tmds.DBus")
        ];
    }
}