using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class MainFormArchitectureGuardTests
{
    [Fact(Skip = "Pendiente del refactor por fases de MainForm.")]
    public void MainForm_NoDebeImplementarPageHosts()
    {
        var forbidden = typeof(MainForm)
            .GetInterfaces()
            .Where(x => x.Name.EndsWith("PageHost", StringComparison.Ordinal))
            .Select(x => x.Name)
            .ToArray();

        Assert.Empty(forbidden);
    }

    [Fact]
    public void WorkspacePages_NoDebenDependerDeMainForm()
    {
        var pageTypes = typeof(MainForm).Assembly
            .GetTypes()
            .Where(t => t.Name.EndsWith("WorkspacePage", StringComparison.Ordinal));

        var offenders = pageTypes
            .SelectMany(t => t.GetConstructors()
                .SelectMany(c => c.GetParameters()
                    .Where(p => p.ParameterType == typeof(MainForm))
                    .Select(_ => t.FullName)))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void PageHostInterfaces_NoDebenExponerNavigate()
    {
        var hostInterfaces = typeof(MainForm).Assembly
            .GetTypes()
            .Where(t => t.IsInterface && t.Name.EndsWith("PageHost", StringComparison.Ordinal));

        var offenders = hostInterfaces
            .SelectMany(t => t.GetMethods()
                .Where(m => string.Equals(m.Name, "Navigate", StringComparison.Ordinal))
                .Select(m => $"{t.Name}.{m.Name}"))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void MainForm_NoDebeReferenciarInfraestructuraConcreta()
    {
        var mainFormSources = LocateMainFormSources();
        var forbidden = new[]
        {
            "SQLiteProjectStore",
            "PdfExporter",
            "ExcelExporter",
            "CubicacionReportPdfExporter",
            "CubicacionReportExcelExporter",
        };

        var offenders = new List<string>();
        foreach (var source in mainFormSources)
        {
            var text = File.ReadAllText(source);
            foreach (var fragment in forbidden)
            {
                if (text.Contains(fragment, StringComparison.Ordinal))
                    offenders.Add($"{Path.GetFileName(source)} -> {fragment}");
            }
        }

        Assert.Empty(offenders);
    }

    private static IReadOnlyList<string> LocateMainFormSources()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "PresupuestoElectrico.WinForms", "Forms");
            if (Directory.Exists(candidate))
            {
                return Directory
                    .GetFiles(candidate, "MainForm*.cs", SearchOption.TopDirectoryOnly)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("No se encontró el directorio Forms de PresupuestoElectrico.WinForms.");
    }
}
