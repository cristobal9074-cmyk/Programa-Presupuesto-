using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class WinFormsThemeCompletenessTests
{
    private static readonly string WinFormsRoot = FindWinFormsRoot();

    private static readonly HashSet<string> AllowedWhiteFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "AppTheme.cs",
        "ExportOrchestrator.cs",
        "AppLogo.cs",
    };

    private static readonly string[] ActiveSurfaceGlobs =
    [
        "*WorkspacePage*.cs",
        "Controls/*.cs",
        "Features/ProjectHub/*.cs",
        "Features/ShellUi/*.cs",
        "Features/Search/*.cs",
        "Forms/CompanySetupForm.cs",
        "Forms/MainForm*.cs",
        "LoadingForm.cs",
        "Onboarding/*.cs",
        "ProfessionalUiStyles.cs",
    ];

    [Fact]
    public void ActiveSurfaces_DoNotUseHardcodedWhite()
    {
        var violations = new List<string>();

        foreach (var pattern in ActiveSurfaceGlobs)
        {
            var dir = pattern.Contains('/') ? Path.Combine(WinFormsRoot, pattern[..pattern.IndexOf('/')]) : WinFormsRoot;
            var filePattern = pattern.Contains('/') ? pattern[(pattern.IndexOf('/') + 1)..] : pattern;

            if (!Directory.Exists(dir))
                continue;

            foreach (var file in Directory.EnumerateFiles(dir, filePattern, SearchOption.AllDirectories))
            {
                if (AllowedWhiteFiles.Contains(Path.GetFileName(file)))
                    continue;

                ScanForHardcodedWhite(file, violations);
            }
        }

        Assert.True(
            violations.Count == 0,
            "Color.White fuera de tokens en superficies activas:" + Environment.NewLine + string.Join(Environment.NewLine, violations));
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
