using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Hist.: auditoría de consistencia del design system.
/// Detecta controles con colores hardcoded en runtime y Color.FromArgb(...) en código fuente.
/// No bloquea la app: entrega un reporte accionable para refactor progresivo.
/// </summary>
public sealed record ThemeColorAuditIssue(
    string Severity,
    string Scope,
    string Location,
    string Message,
    string SuggestedToken);

public static class ThemeColorAudit
{
    private static readonly Regex HardcodedColorRegex = new(@"Color\.FromArgb\s*\(", RegexOptions.Compiled);
    private static readonly Regex DirectColorRegex = new(@"Color\.(White|Black|Gray|LightGray|DarkGray|Silver|Gainsboro|Smoke|Snow|AliceBlue|Red|Green|Blue|Orange)", RegexOptions.Compiled);

    public static IReadOnlyList<ThemeColorAuditIssue> AuditControlTree(Control root)
    {
        var issues = new List<ThemeColorAuditIssue>();
        if (root == null || root.IsDisposed) return issues;

        foreach (Control control in Enumerate(root))
        {
            if (control == null || control.IsDisposed) continue;
            string path = ControlPath(control);

            if (!IsSidebar(control) && LooksLikeLightHardcoded(control.BackColor) && control.BackColor != AppTheme.Panel && control.BackColor != AppTheme.Bg)
            {
                issues.Add(new ThemeColorAuditIssue(
                    "Warning",
                    "Runtime",
                    path,
                    $"BackColor {ToRgb(control.BackColor)} parece hardcoded y puede romper dark mode.",
                    "AppTheme.Panel / AppTheme.PanelSoft / AppTheme.Bg"));
            }

            if (!IsSidebar(control) && LooksLikeDarkHardcoded(control.ForeColor) && control.ForeColor != AppTheme.TextDark && control.ForeColor != AppTheme.Muted)
            {
                issues.Add(new ThemeColorAuditIssue(
                    "Warning",
                    "Runtime",
                    path,
                    $"ForeColor {ToRgb(control.ForeColor)} parece hardcoded.",
                    "AppTheme.TextDark / AppTheme.Muted / AppTheme.ReadableTextOn(bg)"));
            }

            if (control.ForeColor != Color.Empty && control.BackColor != Color.Empty && control.BackColor != Color.Transparent)
            {
                double ratio = AppTheme.ContrastRatio(control.ForeColor, control.BackColor);
                if (ratio < 4.5D && control is Label or Button or TextBox or ComboBox or ListBox or TreeView)
                {
                    issues.Add(new ThemeColorAuditIssue(
                        "Error",
                        "WCAG",
                        path,
                        $"Contraste {ratio:N2}:1 bajo el mínimo AA 4.5:1.",
                        "AppTheme.ReadableTextOn(backColor) o ajustar token de fondo/texto"));
                }
            }
        }

        return issues;
    }

    public static IReadOnlyList<ThemeColorAuditIssue> AuditSourceDirectory(string sourceRoot)
    {
        var issues = new List<ThemeColorAuditIssue>();
        if (string.IsNullOrWhiteSpace(sourceRoot) || !Directory.Exists(sourceRoot)) return issues;

        foreach (string file in Directory.EnumerateFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            string normalized = file.Replace('\\', '/');
            if (normalized.EndsWith("/AppTheme.cs", StringComparison.OrdinalIgnoreCase)) continue;
            if (normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase) || normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)) continue;

            int lineNo = 0;
            foreach (string line in File.ReadLines(file))
            {
                lineNo++;
                string trimmed = line.Trim();
                if (trimmed.StartsWith("//", StringComparison.Ordinal)) continue;

                if (HardcodedColorRegex.IsMatch(line) || DirectColorRegex.IsMatch(line))
                {
                    issues.Add(new ThemeColorAuditIssue(
                        "Info",
                        "Source",
                        $"{Path.GetFileName(file)}:{lineNo}",
                        trimmed.Length > 180 ? trimmed[..180] + "..." : trimmed,
                        "Reemplazar por AppTheme.* o token semántico"));
                }
            }
        }

        return issues;
    }

    public static string BuildMarkdownReport(IEnumerable<ThemeColorAuditIssue> issues)
    {
        var list = issues.ToList();
        var sb = new StringBuilder();
        sb.AppendLine("# Auditoría de tema y contraste");
        sb.AppendLine();
        sb.AppendLine($"Generado: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine();
        sb.AppendLine($"Total hallazgos: **{list.Count:N0}**");
        sb.AppendLine();
        foreach (var group in list.GroupBy(i => i.Scope).OrderBy(g => g.Key))
        {
            sb.AppendLine($"## {group.Key}");
            sb.AppendLine();
            foreach (var issue in group.Take(200))
                sb.AppendLine($"- **{issue.Severity}** `{issue.Location}` — {issue.Message} → {issue.SuggestedToken}");
            if (group.Count() > 200)
                sb.AppendLine($"- ... {group.Count() - 200:N0} hallazgos adicionales omitidos en vista corta.");
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static IEnumerable<Control> Enumerate(Control root)
    {
        yield return root;
        foreach (Control child in root.Controls)
        foreach (Control nested in Enumerate(child))
            yield return nested;
    }

    private static bool IsSidebar(Control control)
    {
        Control? current = control;
        while (current != null)
        {
            if (string.Equals(current.Name, "sidebar", StringComparison.OrdinalIgnoreCase)) return true;
            current = current.Parent;
        }
        return false;
    }

    private static bool LooksLikeLightHardcoded(Color color)
    {
        if (color == Color.Empty || color == Color.Transparent) return false;
        return color.R >= 235 && color.G >= 235 && color.B >= 235;
    }

    private static bool LooksLikeDarkHardcoded(Color color)
    {
        if (color == Color.Empty || color == Color.Transparent) return false;
        return color.R <= 45 && color.G <= 55 && color.B <= 80;
    }

    private static string ControlPath(Control control)
    {
        var parts = new Stack<string>();
        Control? current = control;
        while (current != null)
        {
            string name = string.IsNullOrWhiteSpace(current.Name) ? current.GetType().Name : current.Name;
            parts.Push(name);
            current = current.Parent;
        }
        return string.Join("/", parts);
    }

    private static string ToRgb(Color color) => $"rgb({color.R},{color.G},{color.B})";
}
