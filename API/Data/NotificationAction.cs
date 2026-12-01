// -----------------------------------------------------------------------
// <copyright file="NotificationAction.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using SEUtilityTools.API.Enum;

namespace SEUtilityTools.API.Data
{
    public class NotificationAction
    {
        public string Text { get; set; } = string.Empty;
        public NotificationSeverity Severity { get; set; } = NotificationSeverity.Info;
        public Func<Task>? OnClickAsync { get; set; }
        public Action? OnClick { get; set; }
        public bool DismissOnClick { get; set; } = true;
    }
}