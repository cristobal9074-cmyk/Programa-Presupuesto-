using System;

namespace PresupuestoElectrico;

internal sealed class ProjectOpenRequest
{
    internal string? KeepProjectPath { get; init; }
    internal IProgress<(float Percent, string Message)>? Progress { get; init; }
    internal bool HubNavigation { get; init; }
    internal bool SyncSqliteAfterJsonLoad { get; init; } = true;
    internal bool MarkDirtyAfterSqliteLoad { get; init; } = true;
}
