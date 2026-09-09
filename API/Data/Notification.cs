using SEUtilityTools.API.Enum;

namespace SEUtilityTools.API.Data;

public class Notification
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationSeverity Severity { get; set; } = NotificationSeverity.Info;
    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(5);
    public DateTime CreatedAt { get; } = DateTime.UtcNow;
    public List<NotificationAction> Actions { get; set; } = [];
    public bool IsInteractive => Actions.Count > 0;
}