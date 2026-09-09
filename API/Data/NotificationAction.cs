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
