// -----------------------------------------------------------------------
// <copyright file="NotificationHost.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Optris.Icons.Avalonia;
using SEUtilityTools.API.Data;
using SEUtilityTools.API.Enum;

namespace SEUtilityTools.API.Helpers;

public class NotificationHost : ContentControl
{
    public static readonly StyledProperty<Control?> ContentAreaProperty = AvaloniaProperty.Register<NotificationHost, Control?>(nameof(ContentArea));

    public Control? ContentArea
    {
        get => GetValue(ContentAreaProperty);
        set => SetValue(ContentAreaProperty, value);
    }

    private StackPanel? _notificationContainer;

    public NotificationHost()
    {
        NotificationManager.NotificationAdded += OnNotificationAdded;
        NotificationManager.NotificationRemoved += OnNotificationRemoved;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _notificationContainer = e.NameScope.Get<StackPanel>("PART_NotificationContainer");

        foreach (Notification? notification in NotificationManager.ActiveNotifications.ToList())
            AddNotificationCard(notification);
    }

    private void OnNotificationAdded(Notification notification)
    {
        Dispatcher.UIThread.Post(() => AddNotificationCard(notification));
    }

    private void OnNotificationRemoved(Notification notification)
    {
        Dispatcher.UIThread.Post(() => RemoveNotificationCard(notification));
    }

    private void AddNotificationCard(Notification notification)
    {
        if (_notificationContainer == null)
            return;

        Border card = CreateNotificationCard(notification);
        _notificationContainer.Children.Add(card);

        AnimateOpacity(card, 0, 1, 200);
    }

    private void RemoveNotificationCard(Notification notification)
    {
        if (_notificationContainer == null)
            return;

        Border? card = _notificationContainer.Children.OfType<Border>().FirstOrDefault(b => b.Tag is Guid id && id == notification.Id);
        if (card == null)
            return;

        AnimateOpacity(card, 1, 0, 200, () => _notificationContainer.Children.Remove(card));
    }

    private static void AnimateOpacity(Control control, double from, double to, int durationMs, Action? onComplete = null)
    {
        control.Opacity = from;
        DateTime startTime = DateTime.UtcNow;
        DispatcherTimer timer = new()
        {
            Interval = TimeSpan.FromMilliseconds(16)
        };

        timer.Tick += (_, _) =>
        {
            double elapsed = (DateTime.UtcNow - startTime).TotalMilliseconds;
            double progress = Math.Min(elapsed / durationMs, 1.0);
            control.Opacity = from + (to - from) * progress;

            if (progress >= 1.0)
            {
                timer.Stop();
                onComplete?.Invoke();
            }
        };

        timer.Start();
    }

    private static Border CreateNotificationCard(Notification notification)
    {
        (string? accentColor, string? icon) = notification.Severity switch
        {
            NotificationSeverity.Success => ("#22c55e", "fa-solid fa-check-circle"),
            NotificationSeverity.Warning => ("#eab308", "fa-solid fa-triangle-exclamation"),
            NotificationSeverity.Error => ("#ef4444", "fa-solid fa-circle-xmark"),
            _ => ("#3b82f6", "fa-solid fa-circle-info")
        };

        Button dismissBtn = new()
        {
            Content = new Icon
            {
                Value = "fa-solid fa-xmark",
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.Parse("#808080"))
            },
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(4),
            Cursor = new Cursor(StandardCursorType.Hand),
            IsVisible = !notification.IsInteractive
        };
        
        dismissBtn.Click += (_, _) => NotificationManager.Dismiss(notification);

        Icon iconControl = new()
        {
            Value = icon,
            FontSize = 18,
            Foreground = new SolidColorBrush(Color.Parse(accentColor)),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 12, 0)
        };

        StackPanel textStack = new()
        {
            Spacing = 2,
            Children =
            {
                new TextBlock
                {
                    Text = notification.Title,
                    Foreground = Brushes.White,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold
                },
                new TextBlock
                {
                    Text = notification.Message,
                    Foreground = new SolidColorBrush(Color.Parse("#a0a0a0")),
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                }
            }
        };

        StackPanel? actionsPanel = null;
        if (notification.Actions.Count > 0)
        {
            actionsPanel = new StackPanel
            {
                Orientation = Avalonia.Layout.Orientation.Horizontal,
                Spacing = 8,
                Margin = new Thickness(0, 12, 0, 0)
            };

            foreach (NotificationAction action in notification.Actions)
            {
                Button actionBtn = CreateActionButton(action, notification);
                actionsPanel.Children.Add(actionBtn);
            }

            textStack.Children.Add(actionsPanel);
        }

        Grid cardGrid = new()
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            Children =
            {
                iconControl,
                textStack,
                dismissBtn
            }
        };

        Grid.SetColumn(iconControl, 0);
        Grid.SetColumn(textStack, 1);
        Grid.SetColumn(dismissBtn, 2);

        Border card = new()
        {
            Tag = notification.Id,
            Background = new SolidColorBrush(Color.Parse("#1a1a1a")),
            BorderBrush = new SolidColorBrush(Color.Parse(accentColor)),
            BorderThickness = new Thickness(1, 0, 0, 0),
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(0, 0, 0, 8),
            Padding = new Thickness(16, 12),
            MaxWidth = 380,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            BoxShadow = new BoxShadows(new BoxShadow
            {
                Color = Color.Parse("#80000000"),
                Blur = 12,
                OffsetX = 0,
                OffsetY = 4,
                Spread = 0
            }),
            Opacity = 0,
            Child = cardGrid
        };

        return card;
    }

    private static Button CreateActionButton(NotificationAction action, Notification parent)
    {
        string btnColor = action.Severity switch
        {
            NotificationSeverity.Success => "#22c55e",
            NotificationSeverity.Warning => "#eab308",
            NotificationSeverity.Error => "#ef4444",
            _ => "#3b82f6"
        };

        Button btn = new()
        {
            Content = action.Text,
            Background = new SolidColorBrush(Color.Parse(btnColor)),
            Foreground = Brushes.White,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(12, 6),
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Cursor = new Cursor(StandardCursorType.Hand)
        };

        btn.Click += async (_, _) =>
        {
            if (action.DismissOnClick)
                NotificationManager.Dismiss(parent);

            if (action.OnClickAsync != null)
            {
                await action.OnClickAsync();                
            }
            else
                action.OnClick?.Invoke();
        };

        return btn;
    }
}