using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class MainFormShellLeanTests
{
    private static readonly string MainFormSource = ReadMainFormSource();

    [Theory]
    [InlineData("private DataGridView gridPartidas")]
    [InlineData("private DataGridView gridFixed")]
    [InlineData("exportAllowedFromFinalReview")]
    [InlineData("pendingFinalReviewExport")]
    [InlineData("collapsedTitleIds")]
    [InlineData("lblSelectedPartida")]
    public void MainForm_DoesNotHostWorkspaceControlState(string forbiddenFragment)
    {
        Assert.DoesNotContain(forbiddenFragment, MainFormSource, StringComparison.Ordinal);
    }

    private static string ReadMainFormSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "PresupuestoElectrico.WinForms");
            if (!Directory.Exists(candidate))
                candidate = Path.Combine(dir.FullName, "PresupuestoElectrico.WinForms");
            if (Directory.Exists(candidate))
                return File.ReadAllText(Path.Combine(candidate, "Forms", "MainForm.cs"));

            dir = dir.Parent;
        }

        throw new InvalidOperationException("No se encontró PresupuestoElectrico.WinForms.");
    }
}
