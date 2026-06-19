using System.Threading;
using QuestPDF.Infrastructure;

namespace PresupuestoElectrico;

public static class QuestPdfBootstrap
{
    private static int configured;

    public static void EnsureCommunityLicense()
    {
        if (Interlocked.Exchange(ref configured, 1) == 1)
            return;

        QuestPDF.Settings.License = LicenseType.Community;
    }
}
