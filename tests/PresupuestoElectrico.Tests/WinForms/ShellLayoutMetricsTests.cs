using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

public sealed class ShellLayoutMetricsTests
{
  private const int HdReadyWidth = 1366;
  private const int HdReadyHeight = 768;
  private const int MainFormMinWidth = 1100;
  private const int MainFormMinHeight = 700;

  [Fact]
  public void Viewport1366x768_MeetsMainFormMinimumSize()
  {
    Assert.True(HdReadyWidth >= MainFormMinWidth);
    Assert.True(HdReadyHeight >= MainFormMinHeight);
  }

  [Fact]
  public void ShellChrome_At768Height_LeavesEnoughWorkspace()
  {
    int chrome = AppTheme.Metrics.TitleBarHeight
                 + AppNavigationBar.TotalHeight
                 + AppTheme.Metrics.StatusBarHeight
                 + AppTheme.Metrics.PageHeaderHeight;

    int usable = HdReadyHeight - chrome;
    Assert.Equal(614, usable);
    Assert.True(usable >= 600, "El area util debe alcanzar al menos 600 px en 768 px de alto.");
  }

  [Fact]
  public void ExportActionColumn_FitsWithin1366Width()
  {
    const int exportActionColumn = 270;
    const int horizontalPadding = AppTheme.SpaceMD * 2;
    int gridWidth = HdReadyWidth - exportActionColumn - horizontalPadding;
    Assert.True(gridWidth >= 900, "La grilla de exportacion debe conservar al menos 900 px de ancho.");
  }
}
