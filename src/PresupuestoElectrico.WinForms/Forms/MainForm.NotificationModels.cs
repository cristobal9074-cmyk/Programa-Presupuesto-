using System;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private sealed class NotificationHistoryItem
    {
        public string Key { get; set; } = "";
        public string Severity { get; set; } = "Media";
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public DateTime Timestamp { get; set; } = DateTime.Now;
    }
}
