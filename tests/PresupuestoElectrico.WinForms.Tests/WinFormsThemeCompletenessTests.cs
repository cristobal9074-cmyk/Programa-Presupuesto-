using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class WinFormsThemeCompletenessTests
{
    private static readonly string WinFormsRoot = FindWinFormsRoot();

    private static readonly HashSet<string> AllowedWhiteFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "AppTheme.cs",
        "AppTheme.ThemeManagement.cs",
        "AppTheme.Drawing.cs",
        "AppTheme.Fonts.cs",
        "ExportOrchestrator.cs",
        "AppLogo.cs",
    };

    [Fact]
    public void WinFormsSources_DoNotUseHardcodedWhite_OutsideAllowList()
    {
        var violations = new List<string>();

        foreach (var file in Directory.EnumerateFiles(WinFormsRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (AllowedWhiteFiles.Contains(Path.GetFileName(file)))
                continue;

            ScanForHardcodedWhite(file, violations);
        }

        Assert.True(
            violations.Count == 0,
            "Color.White fuera de tokens:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
    }

    private static void ScanForHardcodedWhite(string file, List<string> violations)
    {
        var lines = File.ReadAllLines(file);
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (IsCommentOnly(line))
                continue;

            if (line.Contains("Color.White", StringComparison.Ordinal))
                violations.Add($"{Path.GetRelativePath(WinFormsRoot, file)}:{i + 1}: {line.Trim()}");
        }
    }

    private static bool IsCommentOnly(string line)
    {
        var trimmed = line.TrimStart();
        return trimmed.StartsWith("//", StringComparison.Ordinal);
    }

    private static string FindWinFormsRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "PresupuestoElectrico.WinForms");
            if (Directory.Exists(candidate))
                return candidate;

            candidate = Path.Combine(dir.FullName, "PresupuestoElectrico.WinForms");
            if (Directory.Exists(candidate))
                return candidate;

            dir = dir.Parent;
        }

        throw new InvalidOperationException("No se encontró PresupuestoElectrico.WinForms.");
    }
}
