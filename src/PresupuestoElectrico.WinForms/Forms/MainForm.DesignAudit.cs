using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void RunThemeAuditFromUi()
    {
        try
        {
            var runtimeIssues = ThemeColorAudit.AuditControlTree(this);
            string report = ThemeColorAudit.BuildMarkdownReport(runtimeIssues);
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PresupuestoElectricoPRO", "Diagnostics");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"theme-audit-{DateTime.Now:yyyyMMdd-HHmmss}.md");
            File.WriteAllText(path, report);

            int errors = runtimeIssues.Count(x => string.Equals(x.Severity, "Error", StringComparison.OrdinalIgnoreCase));
            int warnings = runtimeIssues.Count(x => string.Equals(x.Severity, "Warning", StringComparison.OrdinalIgnoreCase));
            status.Text = $"Auditoría de tema generada: {errors:N0} errores WCAG, {warnings:N0} advertencias. {path}";
            MessageBox.Show(
                $"Auditoría de tema generada.\n\nErrores WCAG: {errors:N0}\nAdvertencias: {warnings:N0}\n\nArchivo:\n{path}",
                "Auditoría de diseño",
                MessageBoxButtons.OK,
                errors > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Auditoría de tema", showUser: true);
        }
    }
}
