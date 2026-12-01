// -----------------------------------------------------------------------
// <copyright file="NotificationManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia.Threading;
using SEUtilityTools.API.Data;
using SEUtilityTools.API.Enum;
using System.Collections.ObjectModel;

namespace SEUtilityTools.API.Helpers;

public static class NotificationManager
{
    public static ObservableCollection<Notification> ActiveNotifications { get; } = [];

    public static event Action<Notification>? NotificationAdded;
    public static event Action<Notification>? NotificationRemoved;

    public static void Show(string message, string? title = null, NotificationSeverity severity = NotificationSeverity.Info, TimeSpan? duration = null)
    {
        Notification notification = new()
        {
            Title = title ?? severity.ToString(),
            Message = message,
            Severity = severity,
            Duration = duration ?? TimeSpan.FromSeconds(severity == NotificationSeverity.Error ? 8 : 5)
        };

        PostNotification(notification);
    }

    public static void ShowInteractive(string message, string title, params NotificationAction[] actions)
    {
        Notification notification = new()
        {
            Title = title,
            Message = message,
            Severity = NotificationSeverity.Info,
            Duration = TimeSpan.MaxValue,
            Actions = actions.ToList()
        };

        PostNotification(notification);
    }

    public static void ShowConfirm(string message, string title, Action onYes, Action? onNo = null, string yesText = "Yes", string noText = "No")
    {
        ShowInteractive(message, title,
            new NotificationAction
            {
                Text = yesText,
                Severity = NotificationSeverity.Success,
                OnClick = onYes,
                DismissOnClick = true
            },
            new NotificationAction
            {
                Text = noText,
                Severity = NotificationSeverity.Error,
                OnClick = onNo,
                DismissOnClick = true
            }
        );
    }

    public static async Task<bool> ShowConfirmBlocking(string message, string title, string yesText = "Yes", string noText = "No")
    {
        TaskCompletionSource<bool> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        ShowInteractive(message, title,
            new NotificationAction
            {
                Text = yesText,
                Severity = NotificationSeverity.Success,
                OnClick = () => tcs.TrySetResult(true),
                DismissOnClick = true
            },
            new NotificationAction
            {
                Text = noText,
                Severity = NotificationSeverity.Error,
                OnClick = () => tcs.TrySetResult(false),
                DismissOnClick = true
            }
        );

        return await tcs.Task;
    }

    public static void ShowConfirmAsync(string message, string title, Func<Task> onYes, Func<Task>? onNo = null, string yesText = "Yes", string noText = "No")
    {
        ShowInteractive(message, title,
            new NotificationAction
            {
                Text = yesText,
                Severity = NotificationSeverity.Success,
                OnClickAsync = onYes,
                DismissOnClick = true
            },
            new NotificationAction
            {
                Text = noText,
                Severity = NotificationSeverity.Error,
                OnClickAsync = onNo,
                DismissOnClick = true
            }
        );
    }

    private static void PostNotification(Notification notification)
    {
        Dispatcher.UIThread.Post(() =>
        {
            ActiveNotifications.Add(notification);
            NotificationAdded?.Invoke(notification);

            if (!notification.IsInteractive)
                DispatcherTimer.RunOnce(() => Dismiss(notification), notification.Duration);
        });
    }

    public static void Dismiss(Notification notification)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (ActiveNotifications.Remove(notification))
                NotificationRemoved?.Invoke(notification);
        });
    }

    public static void ClearAll()
    {
        Dispatcher.UIThread.Post(() =>
        {
            List<Notification> toRemove = ActiveNotifications.ToList();
            ActiveNotifications.Clear();
            foreach (Notification? n in toRemove)
            {
                NotificationRemoved?.Invoke(n);
            }
        });
    }
}